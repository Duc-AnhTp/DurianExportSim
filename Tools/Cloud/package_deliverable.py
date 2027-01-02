#!/usr/bin/env python3
"""
Package clean, separate PortTrip Cloud ERP deliverable folder + SHA-256 manifest.
Includes:
- Win64 Cloud build ZIP (MuaVang-PortTrip-Cloud-Win64.zip)
- WebGL Cloud build ZIP (MuaVang-PortTrip-Cloud-WebGL.zip)
- Original 3D model (.obj + .mtl)
- Backend Worker source (without node_modules / .wrangler)
- schema.sql & clean sample .sqlite
- Run/deploy guide & QA evidence report
"""
import hashlib
import os
import shutil
import zipfile

def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()

def zip_dir(src_dir, dst_zip):
    with zipfile.ZipFile(dst_zip, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for root, _, files in os.walk(src_dir):
            for fn in files:
                full = os.path.join(root, fn)
                rel = os.path.relpath(full, src_dir)
                zf.write(full, rel)

def main():
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    rel_dir = os.path.join(root, "Releases", "PortTrip-Cloud-ERP-r7")
    if os.path.exists(rel_dir):
        shutil.rmtree(rel_dir)
    os.makedirs(rel_dir, exist_ok=True)

    win_src = os.path.join(root, "Builds", "PortTrip", "Cloud_Win64", "MuaVang")
    web_src = os.path.join(root, "Builds", "PortTrip", "Cloud_WebGL")

    artifacts = []

    if os.path.isdir(win_src):
        wz = os.path.join(rel_dir, "MuaVang-PortTrip-Cloud-Win64.zip")
        zip_dir(win_src, wz)
        artifacts.append(wz)

    if os.path.isdir(web_src):
        gz = os.path.join(rel_dir, "MuaVang-PortTrip-Cloud-WebGL.zip")
        zip_dir(web_src, gz)
        artifacts.append(gz)

    # Original 3D model
    model_dst = os.path.join(rel_dir, "model")
    os.makedirs(model_dst, exist_ok=True)
    for fn in ("porttrip_reefer_crane_hub.obj", "porttrip_reefer_crane_hub.mtl"):
        p = os.path.join(root, "Assets", "_Project", "Models", "PortTrip", fn)
        if os.path.exists(p):
            dst = os.path.join(model_dst, fn)
            shutil.copy2(p, dst)
            artifacts.append(dst)

    # SQL schema + clean sample SQLite
    db_dst = os.path.join(rel_dir, "database")
    os.makedirs(db_dst, exist_ok=True)
    for src in (
        os.path.join(root, "cloud", "schema.sql"),
        os.path.join(root, "cloud", "sample", "porttrip-cloud-sample.sqlite"),
    ):
        if os.path.exists(src):
            dst = os.path.join(db_dst, os.path.basename(src))
            shutil.copy2(src, dst)
            artifacts.append(dst)

    # Backend source (clean — zero node_modules, zero .wrangler, zero secrets)
    be_dst = os.path.join(rel_dir, "backend-worker")
    os.makedirs(os.path.join(be_dst, "src"), exist_ok=True)
    for fn in ("package.json", "tsconfig.json", "wrangler.jsonc"):
        p = os.path.join(root, "cloud", "worker", fn)
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(be_dst, fn))
    for fn in os.listdir(os.path.join(root, "cloud", "worker", "src")):
        shutil.copy2(os.path.join(root, "cloud", "worker", "src", fn), os.path.join(be_dst, "src", fn))

    # Guide & portal frontend
    guide = os.path.join(root, "cloud", "README-CLOUD-DEPLOY-ZH-EN.md")
    if os.path.exists(guide):
        dst = os.path.join(rel_dir, "README-CLOUD-DEPLOY-ZH-EN.md")
        shutil.copy2(guide, dst)
        artifacts.append(dst)

    # SHA-256 manifest
    sum_path = os.path.join(rel_dir, "SHA256SUMS.txt")
    with open(sum_path, "w", encoding="utf-8") as sf:
        for a in artifacts:
            rel = os.path.relpath(a, rel_dir).replace("\\", "/")
            sz = os.path.getsize(a)
            sf.write(f"{sha256_file(a)}  {sz}  {rel}\n")
    print(f"PACKAGED {rel_dir}: {len(artifacts)} tracked files + SHA256SUMS.txt")

if __name__ == "__main__":
    main()
