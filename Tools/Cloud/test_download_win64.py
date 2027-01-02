#!/usr/bin/env python3
"""
Verify our Win64 streaming download end-to-end against SHA-256 of the source ZIP.
"""
import hashlib
import json
import sys
import urllib.request
import zipfile
import io

def main():
    base = sys.argv[1].rstrip("/")
    info = json.loads(urllib.request.urlopen(urllib.request.Request(base + "/api/download/info", headers={"User-Agent": "PortTrip-Cloud-Verifier/1.0"}), timeout=15).read())
    print(f"INFO: {info['fileName']} totalBytes={info['totalBytes']} parts={len(info['parts'])} sha256={info['sha256']}")

    req = urllib.request.Request(base + "/api/download/win64", method="GET", headers={"User-Agent": "PortTrip-Cloud-Verifier/1.0"})
    with urllib.request.urlopen(req, timeout=180) as resp:
        data = resp.read()
        cd = resp.headers.get("Content-Disposition")
        ct = resp.headers.get("Content-Type")
        cl = resp.headers.get("Content-Length")
        xsha = resp.headers.get("X-Content-SHA256")
    got_sha = hashlib.sha256(data).hexdigest()
    print(f"DOWNLOADED: {len(data)} bytes Content-Type={ct} Content-Length={cl} CD={cd}")
    if len(data) != info["totalBytes"]:
        raise AssertionError(f"Size mismatch: {len(data)} != {info['totalBytes']}")
    if got_sha != info["sha256"]:
        raise AssertionError(f"SHA256 mismatch: {got_sha} != {info['sha256']}")
    if xsha and xsha != got_sha:
        raise AssertionError(f"X-Content-SHA256 mismatch: {xsha} != {got_sha}")
    zf = zipfile.ZipFile(io.BytesIO(data))
    names = zf.namelist()
    has_exe = any(n.endswith("MuaVang.exe") for n in names)
    if not has_exe:
        raise AssertionError("ZIP missing MuaVang.exe!")
    print(f"PASS: Streaming Win64 ZIP verified! entries={len(names)} sha256={got_sha}")

if __name__ == "__main__":
    main()
