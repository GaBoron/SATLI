"""Exercise the Store transaction offline. No credentials or network calls."""

import io
import json
import sys
from pathlib import Path
from zipfile import ZipFile

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
import store_submission as store

IDENTITY = {"Name": "Example.App", "Publisher": "CN=Example", "Version": "4.10.0.0"}
APP = store.APP
DRAFT = APP + "/submissions/12"
SAS = "https://fixture.blob.core.windows.net/upload?sig=fixture"


def submission(number, status):
    return {
        "id": number, "status": status, "fileUploadUrl": SAS,
        "pricing": {"priceId": "Free"},
        "listings": {"zh-cn": {"baseListing": {"description": "Existing listing"}}},
        "applicationPackages": [
            {"fileName": "previous.msix", "fileStatus": "Uploaded", "version": "4.9.0.0", "architecture": "X64"}
        ],
    }


@pytest.fixture
def api(monkeypatch):
    app = {
        "id": store.PRODUCT, "packageIdentityName": "Example.App", "publisherName": "CN=Example",
        "lastPublishedApplicationSubmission": {"id": "11"},
    }
    replies = {
        ("GET", APP): app,
        ("GET", APP + "/submissions/11"): submission("11", "Published"),
        ("POST", APP + "/submissions"): submission("12", "PendingCommit"),
        ("PUT", SAS): None,
        ("POST", DRAFT + "/commit"): {"status": "CommitStarted"},
        ("GET", DRAFT + "/status"): {"status": "PreProcessing"},
    }
    calls = []

    def respond(method, url, headers, body=None):
        calls.append((method, url))
        if url == SAS:
            assert "Authorization" not in headers
            with ZipFile(io.BytesIO(body)) as bundle:
                assert bundle.namelist() == ["update.msix"]
                assert bundle.read("update.msix") == b"verified bytes"
        if (method, url) == ("PUT", DRAFT):
            updated = json.loads(body)
            assert updated["listings"] == submission("11", "Published")["listings"]
            assert updated["pricing"] == {"priceId": "Free"}
            assert [p["fileStatus"] for p in updated["applicationPackages"]] == ["PendingDelete", "PendingUpload"]
            return updated
        result = replies[method, url]
        if isinstance(result, Exception):
            raise result
        return result

    monkeypatch.setattr(store, "request", respond)
    monkeypatch.setattr(store.time, "sleep", lambda _: None)
    return replies, calls


def run_update():
    store.submit({"Authorization": "mock"}, IDENTITY, "update.msix", b"verified bytes")


def test_only_new_draft_is_committed_after_verified_upload(api):
    _, calls = api
    run_update()
    assert calls == [
        ("GET", APP), ("GET", APP + "/submissions/11"), ("POST", APP + "/submissions"),
        ("PUT", DRAFT), ("PUT", SAS), ("POST", DRAFT + "/commit"), ("GET", DRAFT + "/status"),
    ]


@pytest.mark.parametrize("change", [
    {"pendingApplicationSubmission": {"id": "99"}}, {"pendingApplicationSubmission": {}},
    {"lastPublishedApplicationSubmission": None}, {"id": "different"},
    {"packageIdentityName": "Other.App"}, {"publisherName": "CN=Other"},
])
def test_wrong_product_or_existing_draft_blocks_all_writes(api, change):
    replies, calls = api
    replies["GET", APP].update(change)
    with pytest.raises(store.Stop):
        run_update()
    assert calls == [("GET", APP)]


@pytest.mark.parametrize("version", ["4.10.0.0", "4.10.0.1", "5.0.0.0", "", "4.0"])
def test_version_must_increase_before_creating_a_draft(api, version):
    replies, calls = api
    replies["GET", APP + "/submissions/11"]["applicationPackages"][0]["version"] = version
    with pytest.raises(store.Stop):
        run_update()
    assert all(method == "GET" for method, _ in calls)


@pytest.mark.parametrize("stage", ["conflict", "changed", "upload", "unsupported-pricing", "multiple-packages"])
def test_failures_never_delete_or_commit_a_draft(api, stage):
    replies, calls = api
    previous = replies["GET", APP + "/submissions/11"]
    if stage == "conflict":
        replies["POST", APP + "/submissions"] = store.Stop("Conflict")
    elif stage == "changed":
        replies["POST", APP + "/submissions"]["applicationPackages"][0]["version"] = "4.9.1.0"
    elif stage == "upload":
        replies["PUT", SAS] = store.Stop("Storage failed")
    elif stage == "unsupported-pricing":
        previous["pricing"]["priceId"] = "Base"
    else:
        previous["applicationPackages"].append({"architecture": "ARM64"})
    with pytest.raises(store.Stop):
        run_update()
    assert not any(method == "DELETE" or url.endswith("/commit") for method, url in calls)


@pytest.mark.parametrize("event,branch,submit", [
    ("pull_request", "refs/heads/main", "true"),
    ("workflow_dispatch", "refs/heads/main", "false"),
    ("workflow_dispatch", "refs/heads/other", "true"),
])
def test_unapproved_run_stops_before_credentials_or_network(api, monkeypatch, event, branch, submit):
    monkeypatch.setenv("GITHUB_EVENT_NAME", event)
    monkeypatch.setenv("GITHUB_REF", branch)
    monkeypatch.setenv("GITHUB_REPOSITORY", "GaBoron/SATLI")
    monkeypatch.setenv("SUBMIT", submit)
    with pytest.raises(store.Stop, match="explicit approval"):
        store.main()
    assert not api[1]


def test_changed_package_stops_before_authentication(api, monkeypatch):
    for name, value in {
        "GITHUB_EVENT_NAME": "workflow_dispatch", "GITHUB_REF": "refs/heads/main",
        "GITHUB_REPOSITORY": "GaBoron/SATLI", "SUBMIT": "true",
    }.items():
        monkeypatch.setenv(name, value)
    monkeypatch.setattr(sys, "argv", ["store_submission.py", "SATLI-Store-v1.0.0.msix"])
    monkeypatch.setattr(store, "project_version", lambda: "1.0.0")
    monkeypatch.setattr(Path, "read_bytes", lambda self: b"changed")
    monkeypatch.setattr(Path, "read_text", lambda self, **kwargs: "0" * 64)
    with pytest.raises(store.Stop, match="checksum"):
        store.main()
    assert not api[1]


def test_commit_failure_does_not_report_success_or_retry(api):
    replies, calls = api
    replies["GET", DRAFT + "/status"] = {"status": "CommitFailed"}
    with pytest.raises(store.Stop, match="did not succeed"):
        run_update()
    assert calls.count(("POST", DRAFT + "/commit")) == 1
