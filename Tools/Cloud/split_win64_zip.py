#!/usr/bin/env python3
"""
Split a Win64 ZIP (> 25 MiB) into <= 16 MiB chunks so Cloudflare Workers Static Assets
can serve them free-tier and stream them back as a single ZIP via /api/download/win64.
"""
import hashlib
import json
import os
import sys
from datetime import datetime, timezone

CHUNK_BYTES = 16 * 1024 * 1024  # 16 MiB (strictly below Cloudflare 25 MiB per-file limit)

def main():
    if len(sys.argv) < 3:
        print("Usage: split_win64_zip.py <input.zip> <public_downloads_dir> [display_filename]")
        sys.exit(2)
    src = sys.argv[1]
    out_root = sys.argv[2]
    display_name = sys.argv[3] if len(sys.argv) >= 4 else os.path.basename(src)

    parts_dir = os.path.join(out_root, "parts")
    os.makedirs(parts_dir, exist_ok=True)
    # Clean old parts
    for fn in os.listdir(parts_dir):
        if fn.startswith("win64.zip.part"):
            os.remove(os.path.join(parts_dir, fn))

    sha = hashlib.sha256()
    total = 0
    parts = []
    idx = 0
    with open(src, "rb") as f:
        while True:
            buf = f.read(CHUNK_BYTES)
            if not buf:
                break
            sha.update(buf)
            total += len(buf)
            pname = f"win64.zip.part{idx:02d}"
            ppath = os.path.join(parts_dir, pname)
            with open(ppath, "wb") as pf:
                pf.write(buf)
            parts.append({"path": f"/downloads/parts/{pname}", "bytes": len(buf)})
            print(f"PART {pname}: {len(buf)} bytes ({len(buf)/(1024*1024):.2f} MiB)")
            idx += 1

    manifest = {
        "fileName": display_name,
        "totalBytes": total,
        "sha256": sha.hexdigest(),
        "chunkLimitBytes": CHUNK_BYTES,
        "parts": parts,
        "builtAtIso": datetime.now(timezone.utc).isoformat(),
    }
    mpath = os.path.join(out_root, "win64-manifest.json")
    with open(mpath, "w", encoding="utf-8") as mf:
        json.dump(manifest, mf, indent=2)
    print(f"MANIFEST {mpath}: total={total} bytes ({total/(1024*1024):.2f} MiB) parts={len(parts)} sha256={manifest['sha256']}")

if __name__ == "__main__":
    main()
