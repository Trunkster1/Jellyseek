#!/usr/bin/env python3
"""Add a release to manifest.json, the plugin repository file Jellyfin reads.

Run by the Release workflow. Creates manifest.json if it doesn't exist yet.
"""
import argparse
import json
import os
from datetime import datetime, timezone

GUID = "a29226c3-9596-4732-b010-edf49a33c6fb"
TARGET_ABI = "12.0.0.0"  # oldest Jellyfin this build loads on (12.x and 13 betas)

parser = argparse.ArgumentParser()
parser.add_argument("--version", required=True)
parser.add_argument("--checksum", required=True)
parser.add_argument("--url", required=True)
parser.add_argument("--owner", required=True)
parser.add_argument("--changelog", default="")
parser.add_argument("--file", default="manifest.json")
args = parser.parse_args()

manifest = []
if os.path.exists(args.file):
    with open(args.file, encoding="utf-8") as f:
        manifest = json.load(f)

plugin = next((p for p in manifest if p.get("guid") == GUID), None)
if plugin is None:
    plugin = {"guid": GUID, "versions": []}
    manifest.append(plugin)

plugin.update({
    "name": "Jellyseek",
    "description": "Search Soulseek through slskd from Jellyfin, pick a result, and the whole album "
                   "downloads and is filed into your music library.",
    "overview": "Request music from Soulseek (via slskd)",
    "owner": args.owner,
    "category": "General",
})

versions = [v for v in plugin.get("versions", []) if v.get("version") != args.version]
versions.insert(0, {
    "version": args.version,
    "changelog": args.changelog,
    "targetAbi": TARGET_ABI,
    "sourceUrl": args.url,
    "checksum": args.checksum,
    "timestamp": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
})
plugin["versions"] = versions

with open(args.file, "w", encoding="utf-8") as f:
    json.dump(manifest, f, indent=2)
    f.write("\n")

print(f"manifest.json now lists {len(versions)} version(s); newest {args.version}")
