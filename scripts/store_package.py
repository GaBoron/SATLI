"""Validate the actual Store archive before signing off on a build or contacting Partner Center."""

import io
import os
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
NS = "{http://schemas.microsoft.com/appx/manifest/foundation/windows10}"
REQUIRED = {
    "satli.exe", "satli.dll", "satli.core.dll", "satli.commandline.dll",
    "satli.pri", "resources.pri", "coreclr.dll", "system.private.corelib.dll",
    "microsoft.ui.xaml.dll", "microsoft.windowsappruntime.dll",
    "readme.md", "license", "third_party_notices.md",
}


def project_version():
    return ET.parse(ROOT / "src/Satli.Gui/Satli.Gui.csproj").findtext("PropertyGroup/Version").strip()


def private_values():
    paths = {str(ROOT), str(Path.home()), os.getenv("GITHUB_WORKSPACE", "")}
    values = {p.replace("\\", sep) for p in paths if len(p) > 3 for sep in ("\\", "/")}
    email = subprocess.run(["git", "config", "user.email"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    if email and not email.lower().endswith("@users.noreply.github.com"):
        values.add(email)
    return {value.lower().encode(codec) for value in values for codec in ("utf-8", "utf-16-le")}


def inspect_package(data, version, *, production=False):
    if len(data) > 140 * 1024**2:
        raise ValueError("MSIX exceeds 140 MiB.")
    with ZipFile(io.BytesIO(data)) as archive:
        files = {entry.filename.lower(): entry for entry in archive.infolist()}
        if len(files) != len(archive.infolist()) or sum(f.file_size for f in files.values()) > 180 * 1024**2:
            raise ValueError("Duplicate paths or unpacked size exceeds 180 MiB.")
        missing = REQUIRED - {path for path, file in files.items() if file.file_size}
        if missing:
            raise ValueError(f"Missing Store payload files: {sorted(missing)}")
        if any(name.endswith(".pdb") or name.endswith("/satli.exe") for name in files):
            raise ValueError("Unexpected debug symbols or standalone CLI host.")
        manifest = ET.fromstring(archive.read("AppxManifest.xml"))
        identity = manifest.find(NS + "Identity")
        apps = manifest.findall(f"{NS}Applications/{NS}Application")
        if (identity is None or identity.get("ProcessorArchitecture") != "x64"
                or identity.get("Version") != version + ".0"
                or not identity.get("Name") or not identity.get("Publisher")
                or (production and identity.get("Name").lower() == "satli.ci")
                or len(apps) != 1 or apps[0].get("Id") != "App"
                or apps[0].get("Executable") != "SATLI.exe"):
            raise ValueError("Unexpected Store identity, architecture, application or version.")
        if any(dep.get("Name", "").lower().startswith("microsoft.windowsappruntime")
               for dep in manifest.iter() if dep.tag.endswith("}PackageDependency")):
            raise ValueError("External Windows App Runtime dependency.")
        for logo in ("storelogo", "square44x44logo", "square150x150logo"):
            for suffix in ("", ".scale-100", ".scale-125", ".scale-150", ".scale-200", ".scale-400"):
                if f"assets/{logo}{suffix}.png" not in files:
                    raise ValueError("Missing Store icon scale.")
        for size in (16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256):
            for form in ("", "_altform-unplated", "_altform-lightunplated"):
                if f"assets/square44x44logo.targetsize-{size}{form}.png" not in files:
                    raise ValueError("Missing Store target-size icon.")
        sensitive = private_values()
        for entry in files.values():
            content = archive.read(entry).lower()
            if any(value in content for value in sensitive):
                raise ValueError("Local build path or private email found in the Store package.")
        return identity.attrib


if __name__ == "__main__":
    package = Path(sys.argv[1])
    inspect_package(package.read_bytes(), project_version())
    print(f"Verified x64 Store package {package.name} ({package.stat().st_size} bytes).")
