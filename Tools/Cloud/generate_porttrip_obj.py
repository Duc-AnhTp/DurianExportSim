#!/usr/bin/env python3
"""
Generate an original, clean, sunlit maritime low-poly OBJ+MTL 3D model:
PortTrip Reefer Terminal Hub & Container Monument (porttrip_reefer_crane_hub.obj).
Author: PortTrip Cloud ERP project (original procedural geometry, zero third-party assets).
"""
import json
import math
import os
import hashlib

MATERIALS = {
    "DockSlate":    (0.32, 0.38, 0.46),
    "MaritimeBlue": (0.145, 0.388, 0.922),  # #2563EB
    "ReeferWhite":  (0.95, 0.97, 0.99),
    "CargoOrange":  (0.918, 0.345, 0.047),  # #EA580C
    "TealAccent":   (0.055, 0.545, 0.467),  # #0E8B77
    "CabGlass":     (0.45, 0.78, 0.96),
    "GoldSafety":   (0.96, 0.74, 0.12),
}

class ObjBuilder:
    def __init__(self):
        self.verts = []
        self.norms = []
        self.uvs = []
        self.groups = []  # (name, mat, faces)
        self._cur_faces = None

    def start_group(self, name, mat):
        self._cur_faces = []
        self.groups.append((name, mat, self._cur_faces))

    def _add_quad(self, p0, p1, p2, p3, n):
        base_v = len(self.verts) + 1
        base_n = len(self.norms) + 1
        base_t = len(self.uvs) + 1
        self.verts.extend([p0, p1, p2, p3])
        self.norms.append(n)
        self.uvs.extend([(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)])
        self._cur_faces.append(((base_v, base_t, base_n), (base_v + 1, base_t + 1, base_n), (base_v + 2, base_t + 2, base_n)))
        self._cur_faces.append(((base_v, base_t, base_n), (base_v + 2, base_t + 2, base_n), (base_v + 3, base_t + 3, base_n)))

    def add_box(self, cx, cy, cz, sx, sy, sz, rot_z=0.0):
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        cs, sn = math.cos(rot_z), math.sin(rot_z)

        def xf(x, y, z):
            rx = x * cs - y * sn
            ry = x * sn + y * cs
            return (round(cx + rx, 4), round(cy + ry, 4), round(cz + z, 4))

        def rn(x, y, z):
            return (round(x * cs - y * sn, 4), round(x * sn + y * cs, 4), round(z, 4))

        faces = [
            ((-hx, -hy,  hz), ( hx, -hy,  hz), ( hx,  hy,  hz), (-hx,  hy,  hz), ( 0,  0,  1)),  # +Z
            (( hx, -hy, -hz), (-hx, -hy, -hz), (-hx,  hy, -hz), ( hx,  hy, -hz), ( 0,  0, -1)),  # -Z
            (( hx, -hy,  hz), ( hx, -hy, -hz), ( hx,  hy, -hz), ( hx,  hy,  hz), ( 1,  0,  0)),  # +X
            ((-hx, -hy, -hz), (-hx, -hy,  hz), (-hx,  hy,  hz), (-hx,  hy, -hz), (-1,  0,  0)),  # -X
            ((-hx,  hy,  hz), ( hx,  hy,  hz), ( hx,  hy, -hz), (-hx,  hy, -hz), ( 0,  1,  0)),  # +Y
            ((-hx, -hy, -hz), ( hx, -hy, -hz), ( hx, -hy,  hz), (-hx, -hy,  hz), ( 0, -1,  0)),  # -Y
        ]
        for p0, p1, p2, p3, n in faces:
            self._add_quad(xf(*p0), xf(*p1), xf(*p2), xf(*p3), rn(*n))

    def add_cylinder(self, cx, cy, cz, r, h, segs=12, axis="y"):
        hy = h * 0.5
        for i in range(segs):
            a0 = 2.0 * math.pi * i / segs
            a1 = 2.0 * math.pi * (i + 1) / segs
            c0, s0 = math.cos(a0), math.sin(a0)
            c1, s1 = math.cos(a1), math.sin(a1)
            am = 0.5 * (a0 + a1)
            cm, sm = math.cos(am), math.sin(am)
            if axis == "y":
                p0 = (round(cx + r * c0, 4), round(cy - hy, 4), round(cz + r * s0, 4))
                p1 = (round(cx + r * c1, 4), round(cy - hy, 4), round(cz + r * s1, 4))
                p2 = (round(cx + r * c1, 4), round(cy + hy, 4), round(cz + r * s1, 4))
                p3 = (round(cx + r * c0, 4), round(cy + hy, 4), round(cz + r * s0, 4))
                self._add_quad(p0, p1, p2, p3, (round(cm, 4), 0.0, round(sm, 4)))
                # Top & bottom caps
                base_v = len(self.verts) + 1
                base_n = len(self.norms) + 1
                base_t = len(self.uvs) + 1
                self.verts.extend([(cx, cy + hy, cz), p2, p3])
                self.norms.append((0.0, 1.0, 0.0))
                self.uvs.extend([(0.5, 0.5), (c1 * 0.5 + 0.5, s1 * 0.5 + 0.5), (c0 * 0.5 + 0.5, s0 * 0.5 + 0.5)])
                self._cur_faces.append(((base_v, base_t, base_n), (base_v + 1, base_t + 1, base_n), (base_v + 2, base_t + 2, base_n)))
            else:
                # axis == "x"
                p0 = (round(cx - hy, 4), round(cy + r * c0, 4), round(cz + r * s0, 4))
                p1 = (round(cx - hy, 4), round(cy + r * c1, 4), round(cz + r * s1, 4))
                p2 = (round(cx + hy, 4), round(cy + r * c1, 4), round(cz + r * s1, 4))
                p3 = (round(cx + hy, 4), round(cy + r * c0, 4), round(cz + r * s0, 4))
                self._add_quad(p0, p1, p2, p3, (0.0, round(cm, 4), round(sm, 4)))

    def write(self, obj_path, mtl_path):
        mtl_name = os.path.basename(mtl_path)
        with open(mtl_path, "w", encoding="utf-8") as mf:
            mf.write("# PortTrip Cloud ERP - Original Maritime Reefer Terminal Hub MTL\n")
            for name, (r, g, b) in MATERIALS.items():
                mf.write(f"\nnewmtl {name}\n")
                mf.write(f"Ka {r*0.35:.4f} {g*0.35:.4f} {b*0.35:.4f}\n")
                mf.write(f"Kd {r:.4f} {g:.4f} {b:.4f}\n")
                mf.write("Ks 0.2200 0.2200 0.2200\n")
                mf.write("Ns 36.0\n")
                mf.write("d 1.0\n")
                mf.write("illum 2\n")

        tri_count = 0
        with open(obj_path, "w", encoding="utf-8") as of:
            of.write("# PortTrip Cloud ERP - Original 3D Model: Reefer Terminal Crane Hub\n")
            of.write("# Created procedurally for PortTrip r7 Cloud (license: CC0 / project original)\n")
            of.write(f"mtllib {mtl_name}\n\n")
            for x, y, z in self.verts:
                of.write(f"v {x:.4f} {y:.4f} {z:.4f}\n")
            for u, v in self.uvs:
                of.write(f"vt {u:.4f} {v:.4f}\n")
            for nx, ny, nz in self.norms:
                of.write(f"vn {nx:.4f} {ny:.4f} {nz:.4f}\n")
            for gname, mat, faces in self.groups:
                of.write(f"\ng {gname}\nusemtl {mat}\n")
                for f in faces:
                    tri_count += 1
                    of.write(
                        f"f {f[0][0]}/{f[0][1]}/{f[0][2]} "
                        f"{f[1][0]}/{f[1][1]}/{f[1][2]} "
                        f"{f[2][0]}/{f[2][1]}/{f[2][2]}\n"
                    )
        return len(self.verts), tri_count


def build_model():
    b = ObjBuilder()

    # 1. Quay plinth & bumper deck
    b.start_group("QuayBase", "DockSlate")
    b.add_box(0.0, 0.4, 0.0, 14.0, 0.8, 9.6)
    b.add_box(0.0, 0.9, -4.3, 14.0, 0.25, 0.6)
    b.add_box(0.0, 0.9, 4.3, 14.0, 0.25, 0.6)

    # Safety striping bollards
    b.start_group("SafetyTrim", "GoldSafety")
    b.add_box(-6.6, 0.95, 0.0, 0.45, 0.3, 9.4)
    b.add_box(6.6, 0.95, 0.0, 0.45, 0.3, 9.4)
    for x in (-4.8, -2.4, 2.4, 4.8):
        b.add_cylinder(x, 1.15, 4.2, 0.24, 0.7, segs=10, axis="y")

    # 2. Iconic Maritime Blue Mini Gantry Portal Frame
    b.start_group("PortalCraneFrame", "MaritimeBlue")
    for x in (-4.2, 4.2):
        for z in (-3.2, 3.2):
            b.add_box(x, 5.2, z, 0.72, 8.8, 0.72)
        b.add_box(x, 1.1, 0.0, 0.9, 0.55, 7.6)       # Rail bogie beam
        b.add_box(x, 9.5, 0.0, 0.95, 0.85, 8.2)      # Cross tie beam
    # Top main bridge girders + cantilevered harbor boom
    b.add_box(0.0, 9.9, -1.7, 10.6, 0.95, 0.72)
    b.add_box(0.0, 9.9, 1.7, 10.6, 0.95, 0.72)
    b.add_box(0.0, 10.55, 0.0, 1.8, 0.65, 4.6)       # Trolley carriage
    # Angled harbor boom arm extending toward sea (+Z)
    b.add_box(0.0, 11.4, 5.6, 1.4, 0.58, 7.2)
    b.add_box(-0.9, 11.4, 5.6, 0.28, 0.72, 7.0)
    b.add_box(0.9, 11.4, 5.6, 0.28, 0.72, 7.0)
    # Apex A-frame mast + diagonal tension tie bars
    b.add_box(-1.6, 12.2, 0.0, 0.45, 4.2, 0.45, rot_z=0.12)
    b.add_box(1.6, 12.2, 0.0, 0.45, 4.2, 0.45, rot_z=-0.12)
    b.add_box(0.0, 14.1, 0.0, 3.4, 0.5, 0.7)

    # 3. Operator Cab & Glass Window
    b.start_group("OperatorCabBody", "ReeferWhite")
    b.add_box(2.0, 8.6, 2.9, 2.2, 1.7, 1.9)
    b.start_group("OperatorCabGlass", "CabGlass")
    b.add_box(2.0, 8.6, 3.88, 1.8, 1.15, 0.14)
    b.add_box(3.12, 8.6, 2.9, 0.14, 1.15, 1.4)

    # 4. Stacked Cold-Chain Reefer Containers + Cooling Units
    b.start_group("ReeferContainers", "ReeferWhite")
    b.add_box(-1.8, 2.1, -1.5, 6.2, 2.6, 2.45)  # Bottom left white reefer
    b.add_box(-1.8, 4.8, -1.5, 6.2, 2.6, 2.45)  # Top left white reefer
    b.start_group("ReeferCoolingUnits", "TealAccent")
    b.add_box(-4.95, 2.1, -1.5, 0.35, 2.2, 2.0)
    b.add_box(-4.95, 4.8, -1.5, 0.35, 2.2, 2.0)
    b.add_box(0.0, 1.35, 2.6, 5.2, 1.1, 2.2)    # Reefer power-pack shed base
    b.start_group("CargoOrangeBox", "CargoOrange")
    b.add_box(2.6, 2.1, 1.1, 5.0, 2.55, 2.4)    # Delivery orange foreground container
    b.add_box(0.0, 7.6, 4.6, 4.8, 2.1, 2.2)     # Suspended container under boom!
    # Vertical lifting cables
    b.start_group("SpreaderGear", "GoldSafety")
    b.add_box(0.0, 8.75, 4.6, 4.9, 0.25, 2.3)
    for cx in (-1.9, 1.9):
        for cz in (3.7, 5.5):
            b.add_box(cx, 10.05, cz, 0.12, 2.6, 0.12)

    # 5. Radar / Telemetry Dish & Beacon Mast on top
    b.start_group("CloudTelemetryMast", "TealAccent")
    b.add_cylinder(0.0, 15.1, 0.0, 0.18, 1.8, segs=10, axis="y")
    b.start_group("CloudBeaconOrb", "CargoOrange")
    b.add_cylinder(0.0, 16.2, 0.0, 0.45, 0.5, segs=12, axis="y")

    return b


def main():
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    targets = [
        os.path.join(root, "Assets", "_Project", "Models", "PortTrip"),
        os.path.join(root, "cloud", "public", "assets", "models"),
    ]
    model = build_model()
    for d in targets:
        os.makedirs(d, exist_ok=True)
        obj_p = os.path.join(d, "porttrip_reefer_crane_hub.obj")
        mtl_p = os.path.join(d, "porttrip_reefer_crane_hub.mtl")
        verts, tris = model.write(obj_p, mtl_p)
        obj_bytes = os.path.getsize(obj_p)
        mtl_bytes = os.path.getsize(mtl_p)
        with open(obj_p, "rb") as f:
            sha = hashlib.sha256(f.read()).hexdigest()
        print(f"WROTE {obj_p}: verts={verts} tris={tris} obj={obj_bytes}B mtl={mtl_bytes}B sha256={sha[:16]}...")

        if "public" in d:
            manifest = {
                "name": "PortTrip Reefer Terminal Crane Hub",
                "format": "OBJ + MTL",
                "license": "CC0 / Original Procedural Asset",
                "objUrl": "/assets/models/porttrip_reefer_crane_hub.obj",
                "mtlUrl": "/assets/models/porttrip_reefer_crane_hub.mtl",
                "vertices": verts,
                "triangles": tris,
                "objBytes": obj_bytes,
                "mtlBytes": mtl_bytes,
                "sha256": sha,
            }
            with open(os.path.join(d, "model-manifest.json"), "w", encoding="utf-8") as mf:
                json.dump(manifest, mf, indent=2)


if __name__ == "__main__":
    main()
