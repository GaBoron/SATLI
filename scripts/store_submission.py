"""Update the single x64 package of an already published Microsoft Store app."""

import hashlib
import io
import json
import os
import re
import sys
import time
from pathlib import Path
from urllib.error import HTTPError
from urllib.parse import urlencode, urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener
from zipfile import ZipFile

from store_package import inspect_package, project_version

PRODUCT = "9PB7V9S03K80"
SERVICE = "https://manage.devcenter.microsoft.com"
APP = f"{SERVICE}/v1.0/my/applications/{PRODUCT}"


class Stop(Exception):
    """Safe to print. Never include server response bodies, credentials or signed URLs."""


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


def request(method, url, headers, body=None):
    try:
        req = Request(url, headers=headers, method=method, data=body)
        with build_opener(NoRedirect()).open(req, timeout=180) as response:
            if url.startswith(SERVICE + "/") or url.startswith("https://login.microsoftonline.com/"):
                return json.load(response)
            if response.status != 201:
                raise Stop("Package upload not acknowledged.")
    except HTTPError as error:
        raise Stop(f"Store operation failed (HTTP {error.code}). Check Partner Center before retrying.") from None


def authenticate():
    tenant = os.environ["TENANT_ID"]
    if not re.fullmatch(r"[a-fA-F0-9-]{36}", tenant) or not os.environ.get("CLIENT_ID") or not os.environ.get("CLIENT_SECRET"):
        raise Stop("Check the Microsoft Store environment credentials.")
    body = urlencode(dict(grant_type="client_credentials", resource=SERVICE,
                          client_id=os.environ["CLIENT_ID"], client_secret=os.environ["CLIENT_SECRET"]))
    token = request("POST", f"https://login.microsoftonline.com/{tenant}/oauth2/token",
                    {"Content-Type": "application/x-www-form-urlencoded"}, body.encode())["access_token"]
    return {"Authorization": f"Bearer {token}", "Content-Type": "application/json; charset=utf-8"}


def version_tuple(value):
    if not re.fullmatch(r"[0-9]+(?:\.[0-9]+){3}", value or ""):
        raise Stop("Could not determine the Store package version.")
    return tuple(map(int, value.split(".")))


def check_submission(submission, candidate_version):
    packages = submission["applicationPackages"]
    if len(packages) != 1 or packages[0]["architecture"].lower() != "x64" or packages[0]["fileStatus"] != "Uploaded":
        raise Stop("Expected one published x64 package. Review other package configurations manually.")
    if version_tuple(candidate_version) <= version_tuple(packages[0]["version"]):
        raise Stop("The MSIX version must be higher than the published Store version.")
    # Some pricing models cannot be round-tripped through the submission API.
    price = (submission.get("pricing") or {}).get("priceId")
    if not price or price.strip().lower() in ("", "base"):
        raise Stop("Cannot preserve current pricing. Use Partner Center.")
    return packages[0]


def submission_id(item):
    value = (item or {}).get("id")
    if not re.fullmatch(r"[0-9]+", value or ""):
        raise Stop("Expected an existing application submission ID.")
    return value


def submit(headers, identity, filename, data):
    print("Checking the Store product, drafts and published package.", flush=True)
    app = request("GET", APP, headers)
    if (app["id"] != PRODUCT or app["packageIdentityName"] != identity["Name"]
            or app["publisherName"] != identity["Publisher"]):
        raise Stop("Store product and package identity do not match.")
    if app.get("pendingApplicationSubmission") is not None:
        raise Stop("A submission already exists. Resolve it in Partner Center before retrying.")
    previous = submission_id(app["lastPublishedApplicationSubmission"])
    published = request("GET", f"{APP}/submissions/{previous}", headers)
    if submission_id(published) != previous or published["status"] != "Published":
        raise Stop("The current Store release could not be verified.")
    old = check_submission(published, identity["Version"])

    # Only POST can create our draft. On a concurrent edit, stop on conflict and never delete or adopt a draft.
    print("Creating a new submission. If interrupted, check Partner Center before retrying.", flush=True)
    draft = request("POST", f"{APP}/submissions", headers, b"")
    new_id = submission_id(draft)
    if new_id == previous or draft["status"] != "PendingCommit":
        raise Stop("Unexpected submission state. Check Partner Center.")
    base = f"{APP}/submissions/{new_id}"
    current = check_submission(draft, identity["Version"])
    if (current["version"] != old["version"] or current["fileName"] != old["fileName"]
            or draft["pricing"]["priceId"] != published["pricing"]["priceId"]):
        raise Stop("Store data changed during submission. Review the new draft.")
    sas = draft["fileUploadUrl"]
    target = urlsplit(sas)
    if target.scheme != "https" or not re.fullmatch(r"[a-z0-9]+\.blob\.core\.windows\.net", target.netloc):
        raise Stop("Unexpected upload destination. Review the new draft.")

    current["fileStatus"] = "PendingDelete"
    draft["applicationPackages"].append({
        "fileName": filename, "fileStatus": "PendingUpload",
        "minimumDirectXVersion": current.get("minimumDirectXVersion") or "None",
        "minimumSystemRam": current.get("minimumSystemRam") or "None",
    })
    updated = request("PUT", base, headers, json.dumps(draft, allow_nan=False).encode())
    if (submission_id(updated) != new_id or updated["status"] != "PendingCommit"
            or updated["pricing"]["priceId"] != draft["pricing"]["priceId"]
            or [(p["fileName"], p["fileStatus"]) for p in updated["applicationPackages"]
                if p["fileStatus"] != "PendingDelete"] != [(filename, "PendingUpload")]):
        raise Stop("Unexpected package or pricing in the draft. Nothing committed.")
    bundle = io.BytesIO()
    with ZipFile(bundle, "w") as archive:
        archive.writestr(filename, data)
    print("Uploading the verified MSIX.", flush=True)
    request("PUT", sas, {"x-ms-blob-type": "BlockBlob", "x-ms-version": "2021-12-02",
                         "Content-Type": "application/zip"}, bundle.getvalue())
    print("Committing the new submission.", flush=True)
    result = request("POST", base + "/commit", headers, b"")
    for _ in range(60):
        if result["status"] in {"PreProcessing", "Certification", "Release", "PendingPublication", "Publishing", "Published"}:
            print(f"Store submission {new_id} accepted ({result['status']}).")
            return
        if result["status"] not in {"PendingCommit", "CommitStarted"}:
            raise Stop("Store commit did not succeed. Check Partner Center.")
        time.sleep(10)
        result = request("GET", base + "/status", headers)
    raise Stop("Store commit still pending. Check Partner Center before retrying.")


def main():
    if (os.getenv("GITHUB_EVENT_NAME") != "workflow_dispatch" or os.getenv("GITHUB_REF") != "refs/heads/main"
            or os.getenv("GITHUB_REPOSITORY") != "GaBoron/SATLI" or os.getenv("SUBMIT") != "true"):
        raise Stop("Submission requires explicit approval from the main workflow.")
    package = Path(sys.argv[1])
    version = project_version()
    data = package.read_bytes()
    expected = Path(str(package) + ".sha256").read_text(encoding="ascii").strip()
    if package.name != f"SATLI-Store-v{version}.msix" or hashlib.sha256(data).hexdigest() != expected.lower():
        raise Stop("Package name or checksum changed after build.")
    identity = inspect_package(data, version, production=True)
    submit(authenticate(), identity, package.name, data)


if __name__ == "__main__":
    try:
        main()
    except Stop as error:
        sys.exit(str(error))
    except Exception:
        sys.exit("Store operation interrupted. Verify configuration and Partner Center state before retrying.")
