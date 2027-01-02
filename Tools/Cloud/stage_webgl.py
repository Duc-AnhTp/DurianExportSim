#!/usr/bin/env python3
"""从完整网页构建生成部署目录，本地构建中的原文件保持不变。"""
import hashlib
import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
NAME = "PortTrip_WebGL"
CHUNK = 16 * 1024 * 1024


def main():
    src = ROOT / "Builds" / NAME
    game = ROOT / "cloud/public/game"
    build = game / "Build"
    parts = build / "parts"
    parts.mkdir(parents=True, exist_ok=True)
    html = (src / "index.html").read_text("utf-8")
    wasm = src / "Build" / (NAME + ".wasm")
    for suffix in ("loader.js", "framework.js", "data", "wasm"):
        filename = NAME + "." + suffix
        if filename not in html:
            raise ValueError(f"网页中缺少文件引用 {filename}")
        html = html.replace(filename, filename + "?v=r9")
        if suffix != "wasm":
            shutil.copyfile(src / "Build" / filename, build / filename)
    for old in parts.glob("wasm.part[0-9][0-9]"):
        old.unlink()
    (build / wasm.name).unlink(missing_ok=True)
    manifest = {"fileName": wasm.name, "version": "r7-cloud-v9",
                "totalBytes": wasm.stat().st_size, "parts": []}
    digest = hashlib.sha256()
    with wasm.open("rb") as stream:
        while data := stream.read(CHUNK):
            part = parts / f"wasm.part{len(manifest['parts']):02d}"
            part.write_bytes(data)
            digest.update(data)
            manifest["parts"].append({"path": "/game/Build/parts/" + part.name, "bytes": len(data)})
    manifest["sha256"] = digest.hexdigest()
    (build / "wasm-manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    (game / "index.html").write_text(html, encoding="utf-8")
    print(manifest)


if __name__ == "__main__":
    main()
