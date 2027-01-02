#!/usr/bin/env python3
import json
import os
import sys

def main():
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    tag = sys.argv[1] if len(sys.argv) >= 2 else "6"
    game_dir = os.path.join(root, "cloud", "public", "game")
    build_dir = os.path.join(game_dir, "Build")
    src = os.path.join(build_dir, "Cloud_WebGL.wasm")
    with open(src, "rb") as f:
        raw = f.read()

    pdir = os.path.join(build_dir, "parts")
    os.makedirs(pdir, exist_ok=True)
    half = 16 * 1024 * 1024
    p0, p1 = raw[:half], raw[half:]
    with open(os.path.join(pdir, "wasm.part00"), "wb") as f:
        f.write(p0)
    with open(os.path.join(pdir, "wasm.part01"), "wb") as f:
        f.write(p1)
    os.remove(src)

    manifest = {
        "fileName": "Cloud_WebGL.wasm",
        "version": f"r7-cloud-v{tag}",
        "totalBytes": len(raw),
        "parts": [
            {"path": "/game/Build/parts/wasm.part00", "bytes": len(p0)},
            {"path": "/game/Build/parts/wasm.part01", "bytes": len(p1)},
        ],
    }
    with open(os.path.join(build_dir, "wasm-manifest.json"), "w", encoding="utf-8") as mf:
        json.dump(manifest, mf, indent=2)

    hp = os.path.join(game_dir, "index.html")
    with open(hp, "r", encoding="utf-8") as hf:
        html = hf.read()
    for fn in ("Cloud_WebGL.loader.js", "Cloud_WebGL.data", "Cloud_WebGL.framework.js", "Cloud_WebGL.wasm"):
        html = html.replace(f'buildUrl + "/{fn}"', f'buildUrl + "/{fn}?v={tag}"')
    with open(hp, "w", encoding="utf-8") as hf:
        hf.write(html)

    data_bytes = os.path.getsize(os.path.join(build_dir, "Cloud_WebGL.data"))
    print(f"V{tag} STAGED: wasm={len(raw)} ({len(raw)/1048576:.2f} MiB -> part00={len(p0)}, part01={len(p1)}), data={data_bytes} ({data_bytes/1048576:.2f} MiB)")

if __name__ == "__main__":
    main()
