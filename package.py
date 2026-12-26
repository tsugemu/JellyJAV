#!/usr/bin/env python
import xml.etree.ElementTree as ET
from datetime import datetime
from pathlib import Path
from hashlib import md5
import json
import re
import subprocess
import shutil

tree = ET.parse("JellyJAV/JellyJAV.csproj")
version = tree.find("./PropertyGroup/AssemblyVersion").text
targetAbi = tree.find("./ItemGroup/*[@Include='Jellyfin.Controller']").attrib["Version"]
targetAbi = re.sub(r"-w+", "", targetAbi) # Remove trailing release candidate version.
timestamp = datetime.now().strftime("%Y-%m-%dT%H:%M:%SZ")

meta = {
    "category": "Metadata",
    "guid": "a8363e2f-5990-421a-b73e-16bb1630f40c",
    "name": "JellyJAV",
    "description": "JAV metadata providers for Jellyfin.",
    "owner": "tsugemu",
    "overview": "JAV metadata providers for Jellyfin.",
    "targetAbi": f"{targetAbi}.0",
    "timestamp": timestamp,
    "version": version,
    "imagePath": "thumb.png"
}

Path(f"release/{version}").mkdir(parents=True, exist_ok=True)
print(json.dumps(meta, indent=4), file=open(f"release/{version}/meta.json", "w"))

subprocess.run([
    "dotnet",
    "build",
    "JellyJAV/JellyJAV.csproj",
    "--configuration",
    "Release"
])

shutil.copy("JellyJAV/bin/Release/net80/JellyJAV.dll", f"release/{version}/")
shutil.copy(f"{Path.home()}/.nuget/packages/anglesharp/1.1.2/lib/netstandard2.0/AngleSharp.dll", f"release/{version}/")
shutil.copy("docs/img/thumb.png", f"release/{version}/")

shutil.make_archive(f"release/jellyjav_{version}", "zip", f"release/{version}/")

entry = {
    "checksum": md5(open(f"release/jellyjav_{version}.zip", "rb").read()).hexdigest(),
    "changelog": "",
    "targetAbi": f"{targetAbi}.0",
    "sourceUrl": f"https://github.com/tsugemu/JellyJAV/releases/download/{version}/jellyjav_{version}.zip",
    "timestamp": timestamp,
    "version": version
}

manifest = json.loads(open("manifest.json", "r").read())

if manifest[0]["versions"] and manifest[0]["versions"][0]["version"] == version:
    del manifest[0]["versions"][0]

manifest[0]["versions"].insert(0, entry)
print(json.dumps(manifest, indent=4), file=open("manifest.json", "w"))
