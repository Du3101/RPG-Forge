"""
Generates reproducible low-poly PSX-modernized multi-setting scene assets & ready creatures
for RPG Forge Marco M2 (core-m2-scenes v1.0.0, CC0-1.0).

Run headless with Blender 5.3.1:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --python-exit-code 1 --python tools/blender/generate_m2_scene_assets.py

Outputs:
  src/RpgForge.Presentation/assets/packs/core-m2-scenes/pack.json (104 assets: 96 scene + 8 creatures)
  src/RpgForge.Presentation/assets/packs/core-m2-scenes/models/*.glb (104 normalized models, min_y=0)
  src/RpgForge.Presentation/assets/packs/core-m2-scenes/thumbnails/*.png (104 128x128 isometric PNGs)
"""

import json
import math
import os
import struct
import zlib

import bmesh
import bpy
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
PACK_DIR = os.path.join(REPO_ROOT, "src", "RpgForge.Presentation", "assets", "packs", "core-m2-scenes")
MODELS_DIR = os.path.join(PACK_DIR, "models")
THUMBS_DIR = os.path.join(PACK_DIR, "thumbnails")
TEX_CACHE_DIR = os.path.join(PACK_DIR, ".tex_build")

AUTHOR = "RPG Forge Team - tools/blender/generate_m2_scene_assets.py"
LICENSE = "CC0-1.0"

AXIS_TAGS = {
    "urban": ["urban", "horror", "paranormal"],
    "medieval": ["medieval", "fantasy"],
    "scifi": ["sci_fi", "cyberpunk"],
}

AXIS_PALETTES = {
    "urban": {
        "floor": (92, 96, 102),
        "floor_alt": (74, 62, 54),
        "floor_tile": (118, 122, 128),
        "wall": (122, 118, 114),
        "wall_alt": (108, 72, 62),
        "wall_dark": (68, 72, 80),
        "wood": (96, 66, 46),
        "metal": (88, 96, 106),
        "trim": (58, 60, 68),
        "roof": (64, 66, 72),
        "fabric": (78, 86, 104),
        "accent": (168, 64, 58),
        "leaf": (58, 86, 54),
        "glass": (112, 152, 178),
        "glow": (255, 224, 152),
        "creature": (96, 112, 92),
    },
    "medieval": {
        "floor": (116, 112, 104),
        "floor_alt": (112, 82, 54),
        "floor_tile": (102, 100, 96),
        "wall": (126, 118, 106),
        "wall_alt": (144, 134, 114),
        "wall_dark": (92, 86, 78),
        "wood": (114, 74, 42),
        "metal": (104, 108, 116),
        "trim": (78, 56, 38),
        "roof": (132, 64, 48),
        "fabric": (128, 54, 48),
        "accent": (184, 146, 68),
        "leaf": (62, 104, 48),
        "glass": (132, 168, 196),
        "glow": (255, 192, 104),
        "creature": (86, 122, 66),
    },
    "scifi": {
        "floor": (78, 86, 98),
        "floor_alt": (64, 70, 82),
        "floor_tile": (94, 106, 122),
        "wall": (104, 116, 132),
        "wall_alt": (72, 82, 96),
        "wall_dark": (50, 56, 68),
        "wood": (86, 96, 112),
        "metal": (122, 136, 154),
        "trim": (42, 48, 60),
        "roof": (60, 68, 82),
        "fabric": (54, 96, 132),
        "accent": (68, 212, 232),
        "leaf": (48, 142, 132),
        "glass": (86, 204, 236),
        "glow": (120, 236, 255),
        "creature": (112, 124, 144),
    },
}


# ---------- Pure-Python PNG writer & pixel-art texture generator ----------
def write_png_rgba(path, width, height, rows_bytes):
    raw = bytearray()
    for y in range(height):
        raw.append(0)
        raw.extend(rows_bytes[y])

    def chunk(ctype, data):
        crc = zlib.crc32(ctype + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + ctype + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    idat = zlib.compress(bytes(raw), level=6)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", ihdr))
        f.write(chunk(b"IDAT", idat))
        f.write(chunk(b"IEND", b""))


def hash_noise(x, y, seed):
    n = (x * 374761393 + y * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFF) / 255.0 - 0.5


def make_texture_png(name, base_rgb, pattern="stone", seed=1, size=64):
    os.makedirs(TEX_CACHE_DIR, exist_ok=True)
    path = os.path.join(TEX_CACHE_DIR, f"{name}.png")
    r0, g0, b0 = base_rgb
    rows = []
    for y in range(size):
        row = bytearray()
        for x in range(size):
            n = hash_noise(x, y, seed) * 26.0
            delta = 0.0
            if pattern == "brick":
                mortar = (y % 16 == 0) or (((x + ((y // 16) * 16)) % 32) == 0)
                delta = -26.0 if mortar else 0.0
            elif pattern == "wood":
                plank = (y % 12 == 0)
                grain = math.sin(x * 0.25 + hash_noise(x // 4, y // 2, seed) * 3.0) * 10.0
                delta = -24.0 if plank else grain
            elif pattern == "tile":
                seam = (x % 16 == 0) or (y % 16 == 0)
                checker = 8.0 if (((x // 16) + (y // 16)) % 2 == 0) else -6.0
                delta = -22.0 if seam else checker
            elif pattern == "metal":
                panel = (x % 32 == 0) or (y % 32 == 0)
                rivet = (x % 32 in (3, 28)) and (y % 32 in (3, 28))
                delta = -24.0 if panel else (24.0 if rivet else 0.0)
            elif pattern == "glow":
                edge = min(x, y, size - 1 - x, size - 1 - y)
                delta = 24.0 if edge > 6 else -8.0
            elif pattern == "foliage":
                delta = hash_noise(x // 3, y // 3, seed) * 44.0
            else:  # stone / concrete
                delta = hash_noise(x // 4, y // 4, seed) * 24.0
            r = max(0, min(255, int(r0 + n + delta)))
            g = max(0, min(255, int(g0 + n + delta)))
            b = max(0, min(255, int(b0 + n + delta)))
            row.extend((r, g, b, 255))
        rows.append(row)
    write_png_rgba(path, size, size, rows)
    return path


# ---------- Software isometric thumbnail rasterizer (128x128 RGBA) ----------
def render_isometric_thumbnail(tris, bg_rgb, out_path, size=128):
    # tris: list of ((x0,y0,z0), (x1,y1,z1), (x2,y2,z2), (r,g,b)) in Blender coords (Z up)
    if not tris:
        rows = [bytearray([bg_rgb[0], bg_rgb[1], bg_rgb[2], 255] * size) for _ in range(size)]
        write_png_rgba(out_path, size, size, rows)
        return

    xs, ys, zs = [], [], []
    for p0, p1, p2, _ in tris:
        for p in (p0, p1, p2):
            xs.append(p[0]); ys.append(p[1]); zs.append(p[2])
    cx = (min(xs) + max(xs)) * 0.5
    cy = (min(ys) + max(ys)) * 0.5
    cz = (min(zs) + max(zs)) * 0.5

    # Rotate 40 deg around Z, 30 deg tilt (standard isometric view)
    yaw = math.radians(40.0)
    pitch = math.radians(30.0)
    cyaw, syaw = math.cos(yaw), math.sin(yaw)
    cpit, spit = math.cos(pitch), math.sin(pitch)

    def project_pt(p):
        dx, dy, dz = p[0] - cx, p[1] - cy, p[2] - cz
        rx = dx * cyaw - dy * syaw
        ry = dx * syaw + dy * cyaw
        sx = rx
        sy = dz * cpit - ry * spit
        sz = dz * spit + ry * cpit  # depth toward viewer (larger = closer? check sign)
        return (sx, sy, -ry * cpit - dz * spit)

    proj_tris = []
    min_x, max_x = 1e9, -1e9
    min_y, max_y = 1e9, -1e9
    for p0, p1, p2, col in tris:
        q0, q1, q2 = project_pt(p0), project_pt(p1), project_pt(p2)
        proj_tris.append((q0, q1, q2, p0, p1, p2, col))
        for q in (q0, q1, q2):
            if q[0] < min_x: min_x = q[0]
            if q[0] > max_x: max_x = q[0]
            if q[1] < min_y: min_y = q[1]
            if q[1] > max_y: max_y = q[1]

    span = max(max_x - min_x, max_y - min_y, 0.2)
    scale = (size * 0.78) / span
    mid_x = (min_x + max_x) * 0.5
    mid_y = (min_y + max_y) * 0.5

    # Subtle vertical gradient background
    buf = [bytearray(size * 4) for _ in range(size)]
    zbuf = [-1e9] * (size * size)
    for y in range(size):
        t = y / float(size - 1)
        br = max(0, min(255, int(bg_rgb[0] * (1.10 - 0.30 * t))))
        bg = max(0, min(255, int(bg_rgb[1] * (1.10 - 0.30 * t))))
        bb = max(0, min(255, int(bg_rgb[2] * (1.10 - 0.30 * t))))
        row = buf[y]
        for x in range(size):
            o = x * 4
            row[o] = br; row[o + 1] = bg; row[o + 2] = bb; row[o + 3] = 255

    light_dir = Vector((-0.45, -0.60, 0.72)).normalized()

    for q0, q1, q2, p0, p1, p2, col in proj_tris:
        v0, v1, v2 = Vector(p0), Vector(p1), Vector(p2)
        n = (v1 - v0).cross(v2 - v0)
        ln = n.length
        if ln > 1e-6:
            n /= ln
        else:
            continue
        ndotl = max(0.0, abs(n.dot(light_dir)))
        shade = 0.42 + 0.58 * ndotl
        sr = max(0, min(255, int(col[0] * shade)))
        sg = max(0, min(255, int(col[1] * shade)))
        sb = max(0, min(255, int(col[2] * shade)))

        ax = (q0[0] - mid_x) * scale + size * 0.5
        ay = size * 0.5 - (q0[1] - mid_y) * scale
        bx = (q1[0] - mid_x) * scale + size * 0.5
        by = size * 0.5 - (q1[1] - mid_y) * scale
        cx2 = (q2[0] - mid_x) * scale + size * 0.5
        cy2 = size * 0.5 - (q2[1] - mid_y) * scale
        az, bz, cz2 = q0[2], q1[2], q2[2]

        denom = (by - cy2) * (ax - cx2) + (cx2 - bx) * (ay - cy2)
        if abs(denom) < 1e-5:
            continue
        inv_d = 1.0 / denom

        ix0 = max(0, int(math.floor(min(ax, bx, cx2))))
        ix1 = min(size - 1, int(math.ceil(max(ax, bx, cx2))))
        iy0 = max(0, int(math.floor(min(ay, by, cy2))))
        iy1 = min(size - 1, int(math.ceil(max(ay, by, cy2))))

        for py in range(iy0, iy1 + 1):
            row = buf[py]
            row_idx = py * size
            for px in range(ix0, ix1 + 1):
                w0 = ((by - cy2) * (px - cx2) + (cx2 - bx) * (py - cy2)) * inv_d
                w1 = ((cy2 - ay) * (px - cx2) + (ax - cx2) * (py - cy2)) * inv_d
                w2 = 1.0 - w0 - w1
                if w0 >= -0.001 and w1 >= -0.001 and w2 >= -0.001:
                    pz = w0 * az + w1 * bz + w2 * cz2
                    idx = row_idx + px
                    if pz > zbuf[idx]:
                        zbuf[idx] = pz
                        o = px * 4
                        row[o] = sr; row[o + 1] = sg; row[o + 2] = sb; row[o + 3] = 255

    write_png_rgba(out_path, size, size, buf)


# ---------- Blender helpers ----------
MATERIAL_CACHE = {}


def get_material(mat_name, rgb, pattern="stone", seed=1, roughness=0.88, metallic=0.0):
    if mat_name in MATERIAL_CACHE and MATERIAL_CACHE[mat_name].name in bpy.data.materials:
        return MATERIAL_CACHE[mat_name]
    tex_path = make_texture_png(mat_name, rgb, pattern, seed)
    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    tex = nt.nodes.new("ShaderNodeTexImage")
    img = bpy.data.images.load(tex_path, check_existing=True)
    img.pack()
    tex.image = img
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    mat["preview_rgb"] = list(rgb)
    MATERIAL_CACHE[mat_name] = mat
    return mat


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATERIAL_CACHE.clear()


def add_box(name, size, loc, mat, rot=(0.0, 0.0, 0.0), parent=None):
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        n = f.normal
        for loop in f.loops:
            v = loop.vert.co
            if abs(n.z) > 0.7:
                loop[uv_layer].uv = (v.x * 0.5 + 0.5, v.y * 0.5 + 0.5)
            elif abs(n.x) > 0.7:
                loop[uv_layer].uv = (v.y * 0.5 + 0.5, v.z * 0.5 + 0.5)
            else:
                loop[uv_layer].uv = (v.x * 0.5 + 0.5, v.z * 0.5 + 0.5)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = Vector(loc)
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    return obj


def add_cyl(name, r1, r2, height, segs, loc, mat, rot=(0.0, 0.0, 0.0), parent=None):
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=True, segments=segs, radius1=r1, radius2=r2, depth=height)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for loop in f.loops:
            v = loop.vert.co
            ang = math.atan2(v.y, v.x) / (2.0 * math.pi) + 0.5
            loop[uv_layer].uv = (ang, v.z / max(0.01, height) + 0.5)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = Vector(loc)
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    return obj


def add_wedge(name, w, d, h, loc, mat, parent=None):
    mesh = bpy.data.meshes.new(name)
    hw, hd = w * 0.5, d * 0.5
    verts = [
        (-hw, -hd, 0), (hw, -hd, 0), (hw, hd, 0), (-hw, hd, 0),
        (-hw, hd, h), (hw, hd, h),
    ]
    faces = [
        (0, 3, 2, 1),
        (0, 1, 5, 4),
        (3, 4, 5, 2),
        (0, 4, 3),
        (1, 2, 5),
    ]
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for loop in f.loops:
            v = loop.vert.co
            loop[uv_layer].uv = (v.x * 0.5 + 0.5, (v.y + v.z) * 0.5 + 0.5)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = Vector(loc)
    obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    return obj


def add_gable_roof(name, w, d, h, loc, mat, parent=None):
    mesh = bpy.data.meshes.new(name)
    hw, hd = w * 0.5, d * 0.5
    verts = [
        (-hw, -hd, 0), (hw, -hd, 0), (hw, hd, 0), (-hw, hd, 0),
        (-hw, 0, h), (hw, 0, h),
    ]
    faces = [
        (0, 3, 2, 1),
        (0, 1, 5, 4),
        (2, 3, 4, 5),
        (0, 4, 3),
        (1, 2, 5),
    ]
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv_layer = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for loop in f.loops:
            v = loop.vert.co
            loop[uv_layer].uv = (v.x * 0.5 + 0.5, (v.y + v.z) * 0.5 + 0.5)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = Vector(loc)
    obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    return obj


def collect_world_tris_and_bounds(objects):
    bpy.context.view_layer.update()
    tris = []
    min_x, max_x = 1e9, -1e9
    min_y, max_y = 1e9, -1e9
    min_z, max_z = 1e9, -1e9
    for obj in objects:
        if obj.type != "MESH":
            continue
        mw = obj.matrix_world
        me = obj.data
        me.calc_loop_triangles()
        rgb = (160, 160, 160)
        if me.materials and me.materials[0] and "preview_rgb" in me.materials[0]:
            c = me.materials[0]["preview_rgb"]
            rgb = (int(c[0]), int(c[1]), int(c[2]))
        world_verts = [mw @ v.co for v in me.vertices]
        for v in world_verts:
            if v.x < min_x: min_x = v.x
            if v.x > max_x: max_x = v.x
            if v.y < min_y: min_y = v.y
            if v.y > max_y: max_y = v.y
            if v.z < min_z: min_z = v.z
            if v.z > max_z: max_z = v.z
        for lt in me.loop_triangles:
            i0, i1, i2 = lt.vertices
            p0, p1, p2 = world_verts[i0], world_verts[i1], world_verts[i2]
            tris.append(((p0.x, p0.y, p0.z), (p1.x, p1.y, p1.z), (p2.x, p2.y, p2.z), rgb))
    return tris, (min_x, min_y, min_z), (max_x, max_y, max_z)


def normalize_and_export(asset_id, slug, root_objects, bg_rgb):
    # Ensure exact min_z = 0 (maps to min_y = 0 in glTF/Godot) and center X/Y at origin
    tris, bmin, bmax = collect_world_tris_and_bounds(root_objects)
    dx = -((bmin[0] + bmax[0]) * 0.5)
    dy = -((bmin[1] + bmax[1]) * 0.5)
    dz = -bmin[2]
    top_level = [o for o in root_objects if o.parent is None]
    for o in top_level:
        o.location.x += dx
        o.location.y += dy
        o.location.z += dz

    tris, bmin, bmax = collect_world_tris_and_bounds(root_objects)
    tri_count = len(tris)
    width_x = round(max(0.1, bmax[0] - bmin[0]), 3)
    depth_z = round(max(0.1, bmax[1] - bmin[1]), 3)
    height_y = round(max(0.05, bmax[2] - bmin[2]), 3)

    # Render isometric 128x128 thumbnail from exact normalized mesh geometry
    thumb_path = os.path.join(THUMBS_DIR, f"{slug}.png")
    render_isometric_thumbnail(tris, bg_rgb, thumb_path, size=128)

    # Select all objects belonging to this asset and export GLB
    bpy.ops.object.select_all(action="DESELECT")
    for o in root_objects:
        o.select_set(True)
    glb_path = os.path.join(MODELS_DIR, f"{slug}.glb")
    bpy.ops.export_scene.gltf(
        filepath=glb_path,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=False,
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
    )
    return width_x, height_y, depth_z, tri_count


# ---------- Parametric shape builders ----------
def build_asset(axis, slot, variant_idx, slug, seed):
    p = AXIS_PALETTES[axis]
    objs = []
    mats = {
        "floor": get_material(f"{axis}_floor", p["floor"], "tile" if axis == "scifi" else "stone", seed + 1),
        "floor_alt": get_material(f"{axis}_floor_alt", p["floor_alt"], "wood" if axis != "scifi" else "metal", seed + 2),
        "floor_tile": get_material(f"{axis}_floor_tile", p["floor_tile"], "tile", seed + 3),
        "wall": get_material(f"{axis}_wall", p["wall"], "brick" if axis == "medieval" else ("metal" if axis == "scifi" else "stone"), seed + 4),
        "wall_alt": get_material(f"{axis}_wall_alt", p["wall_alt"], "brick" if axis == "urban" else "stone", seed + 5),
        "wall_dark": get_material(f"{axis}_wall_dark", p["wall_dark"], "metal" if axis == "scifi" else "stone", seed + 6),
        "wood": get_material(f"{axis}_wood", p["wood"], "wood" if axis != "scifi" else "metal", seed + 7),
        "metal": get_material(f"{axis}_metal", p["metal"], "metal", seed + 8, roughness=0.45, metallic=0.5),
        "trim": get_material(f"{axis}_trim", p["trim"], "metal" if axis == "scifi" else "stone", seed + 9),
        "roof": get_material(f"{axis}_roof", p["roof"], "tile" if axis == "medieval" else "metal", seed + 10),
        "fabric": get_material(f"{axis}_fabric", p["fabric"], "stone", seed + 11),
        "accent": get_material(f"{axis}_accent", p["accent"], "glow" if axis == "scifi" else "wood", seed + 12),
        "leaf": get_material(f"{axis}_leaf", p["leaf"], "foliage", seed + 13),
        "glass": get_material(f"{axis}_glass", p["glass"], "glow", seed + 14, roughness=0.25),
        "glow": get_material(f"{axis}_glow", p["glow"], "glow", seed + 15, roughness=0.2),
        "creature": get_material(f"{axis}_creature", p["creature"], "stone", seed + 16),
    }

    if slot == "floor":
        m = [mats["floor"], mats["floor_alt"], mats["floor_tile"]][variant_idx]
        objs.append(add_box("Base", (2.0, 2.0, 0.14), (0, 0, 0.07), m))
        if variant_idx == 2:
            objs.append(add_box("Border", (2.0, 0.14, 0.16), (0, -0.93, 0.08), mats["trim"]))
    elif slot == "wall":
        m = [mats["wall"], mats["wall_alt"], mats["wall_dark"]][variant_idx]
        objs.append(add_box("Wall", (2.0, 0.24, 3.0), (0, 0, 1.5), m))
        objs.append(add_box("Baseboard", (2.0, 0.28, 0.22), (0, 0, 0.11), mats["trim"]))
        if variant_idx == 1:
            objs.append(add_box("Cornice", (2.0, 0.30, 0.18), (0, 0, 2.91), mats["trim"]))
        elif variant_idx == 2:
            objs.append(add_box("TrimBand", (2.0, 0.29, 0.16), (0, 0, 1.45), mats["accent"]))
    elif slot == "door_wall":
        objs.append(add_box("LeftJamb", (0.50, 0.26, 3.0), (-0.75, 0, 1.5), mats["wall"]))
        objs.append(add_box("RightJamb", (0.50, 0.26, 3.0), (0.75, 0, 1.5), mats["wall"]))
        objs.append(add_box("Header", (1.00, 0.26, 0.85), (0.0, 0, 2.575), mats["wall_dark"]))
        # Child DoorPivot empty node at left hinge so SceneAssetLoader rotates it ~85 deg when open.
        pivot = bpy.data.objects.new("DoorPivot", None)
        pivot.location = Vector((-0.50, 0.0, 0.0))
        bpy.context.scene.collection.objects.link(pivot)
        objs.append(pivot)
        door_mat = mats["wood"] if variant_idx == 0 else mats["metal"]
        leaf = add_box("DoorLeaf", (0.96, 0.10, 2.12), (0.48, 0.0, 1.06), door_mat, parent=pivot)
        knob = add_box("DoorKnob", (0.10, 0.16, 0.10), (0.82, -0.05, 1.00), mats["accent"], parent=pivot)
        objs.extend([leaf, knob])
    elif slot == "window_wall":
        objs.append(add_box("LeftSide", (0.52, 0.26, 3.0), (-0.74, 0, 1.5), mats["wall"]))
        objs.append(add_box("RightSide", (0.52, 0.26, 3.0), (0.74, 0, 1.5), mats["wall"]))
        objs.append(add_box("SillWall", (0.96, 0.26, 0.95), (0, 0, 0.475), mats["wall_dark"]))
        objs.append(add_box("Header", (0.96, 0.26, 0.70), (0, 0, 2.65), mats["wall_dark"]))
        objs.append(add_box("SillLedge", (1.10, 0.36, 0.10), (0, 0, 0.97), mats["trim"]))
        objs.append(add_box("GlassPane", (0.92, 0.04, 1.32), (0, 0, 1.65), mats["glass"]))
        if variant_idx == 1:
            objs.append(add_box("MullionV", (0.08, 0.12, 1.36), (0, 0, 1.65), mats["trim"]))
    elif slot == "pillar":
        if variant_idx == 0:
            objs.append(add_box("Base", (0.62, 0.62, 0.24), (0, 0, 0.12), mats["trim"]))
            objs.append(add_box("Shaft", (0.44, 0.44, 2.52), (0, 0, 1.50), mats["wall_dark"]))
            objs.append(add_box("Cap", (0.64, 0.64, 0.24), (0, 0, 2.88), mats["trim"]))
        else:
            objs.append(add_box("Base", (0.66, 0.66, 0.22), (0, 0, 0.11), mats["trim"]))
            objs.append(add_cyl("Shaft", 0.24, 0.22, 2.56, 8, (0, 0, 1.50), mats["wall"]))
            objs.append(add_box("Cap", (0.66, 0.66, 0.22), (0, 0, 2.89), mats["trim"]))
    elif slot == "stairs":
        steps = 6
        for s in range(steps):
            h = (s + 1) * (3.0 / steps)
            y = -1.25 + s * (2.5 / steps)
            objs.append(add_box(f"Step_{s}", (1.6, 2.5 / steps + 0.02, h), (0, y, h * 0.5), mats["floor_alt"]))
        objs.append(add_box("RailL", (0.10, 2.7, 0.85), (-0.82, 0, 1.9), mats["trim"], rot=(0.82, 0, 0)))
        objs.append(add_box("RailR", (0.10, 2.7, 0.85), (0.82, 0, 1.9), mats["trim"], rot=(0.82, 0, 0)))
    elif slot == "roof":
        if variant_idx == 0:
            objs.append(add_box("Slab", (2.2, 2.2, 0.20), (0, 0, 0.10), mats["roof"]))
            objs.append(add_box("ParapetN", (2.2, 0.16, 0.24), (0, 1.02, 0.30), mats["trim"]))
        else:
            objs.append(add_gable_roof("Gable", 2.2, 2.2, 1.15, (0, 0, 0), mats["roof"]))
    elif slot == "ramp":
        objs.append(add_wedge("Ramp", 1.8, 2.4, 1.2, (0, 0, 0), mats["floor_alt"]))
    elif slot == "elevation":
        h = 0.6 if variant_idx == 0 else 1.2
        objs.append(add_box("Block", (2.0, 2.0, h), (0, 0, h * 0.5), mats["wall_dark"]))
        objs.append(add_box("Cap", (2.04, 2.04, 0.10), (0, 0, h + 0.05), mats["floor"]))
    elif slot == "furniture":
        if variant_idx == 0:  # table / console
            objs.append(add_box("Top", (1.6, 0.9, 0.10), (0, 0, 0.78), mats["wood"]))
            for sx in (-0.65, 0.65):
                for sy in (-0.32, 0.32):
                    objs.append(add_box(f"Leg_{sx}_{sy}", (0.10, 0.10, 0.74), (sx, sy, 0.37), mats["trim"]))
        elif variant_idx == 1:  # chair / stool
            objs.append(add_box("Seat", (0.50, 0.50, 0.08), (0, 0, 0.46), mats["wood"]))
            objs.append(add_box("Back", (0.50, 0.08, 0.52), (0, 0.21, 0.76), mats["wood"]))
            for sx in (-0.20, 0.20):
                for sy in (-0.20, 0.20):
                    objs.append(add_box(f"Leg_{sx}_{sy}", (0.07, 0.07, 0.44), (sx, sy, 0.22), mats["trim"]))
        elif variant_idx == 2:  # shelf / rack
            objs.append(add_box("FrameL", (0.10, 0.45, 2.0), (-0.55, 0, 1.0), mats["wood"]))
            objs.append(add_box("FrameR", (0.10, 0.45, 2.0), (0.55, 0, 1.0), mats["wood"]))
            objs.append(add_box("Back", (1.2, 0.06, 2.0), (0, 0.20, 1.0), mats["trim"]))
            for sz in (0.12, 0.72, 1.32, 1.94):
                objs.append(add_box(f"Shelf_{sz}", (1.16, 0.42, 0.07), (0, 0, sz), mats["wood"]))
        elif variant_idx == 3:  # bed / bench / cryo pod
            objs.append(add_box("Base", (1.0, 1.9, 0.35), (0, 0, 0.175), mats["trim"]))
            objs.append(add_box("Mattress", (0.94, 1.82, 0.22), (0, 0, 0.46), mats["fabric"]))
            objs.append(add_box("Pillow", (0.76, 0.34, 0.14), (0, 0.68, 0.62), mats["wall_alt"]))
            if axis == "scifi":
                objs.append(add_box("Canopy", (0.96, 1.6, 0.16), (0, 0, 0.72), mats["glass"]))
        else:  # counter / terminal / bar
            objs.append(add_box("Body", (1.8, 0.75, 1.0), (0, 0, 0.50), mats["wood"]))
            objs.append(add_box("Top", (1.92, 0.85, 0.08), (0, 0, 1.04), mats["trim"]))
            if axis == "scifi":
                objs.append(add_box("Screen", (1.0, 0.08, 0.52), (0, -0.05, 1.35), mats["accent"], rot=(-0.3, 0, 0)))
    elif slot == "outdoor":
        if variant_idx == 0:  # tree / pole
            objs.append(add_cyl("Trunk", 0.20, 0.13, 1.8, 6, (0, 0, 0.90), mats["wood"]))
            objs.append(add_cyl("Crown1", 0.95, 0.25, 1.2, 7, (0, 0, 2.15), mats["leaf"]))
            objs.append(add_cyl("Crown2", 0.72, 0.12, 0.95, 7, (0, 0, 2.85), mats["leaf"]))
        elif variant_idx == 1:  # fence / barrier
            objs.append(add_box("PostL", (0.14, 0.14, 1.1), (-0.85, 0, 0.55), mats["trim"]))
            objs.append(add_box("PostR", (0.14, 0.14, 1.1), (0.85, 0, 0.55), mats["trim"]))
            objs.append(add_box("Rail1", (1.9, 0.10, 0.14), (0, 0, 0.42), mats["wood"]))
            objs.append(add_box("Rail2", (1.9, 0.10, 0.14), (0, 0, 0.86), mats["wood"]))
        else:  # rock / hedge / bollard
            objs.append(add_cyl("Boulder", 0.65, 0.42, 0.78, 6, (0, 0, 0.39), mats["wall_dark"]))
            objs.append(add_box("Detail", (0.45, 0.40, 0.32), (0.28, -0.18, 0.16), mats["wall"]))
    elif slot == "light_fixture":
        if variant_idx == 0:  # tall lamp post / torch stand
            objs.append(add_cyl("Base", 0.24, 0.14, 0.22, 6, (0, 0, 0.11), mats["trim"]))
            objs.append(add_cyl("Pole", 0.08, 0.06, 2.10, 6, (0, 0, 1.25), mats["metal"]))
            objs.append(add_box("Lantern", (0.34, 0.34, 0.38), (0, 0, 2.48), mats["glow"]))
            objs.append(add_cyl("Cap", 0.28, 0.04, 0.16, 4, (0, 0, 2.74), mats["trim"]))
        elif variant_idx == 1:  # wall sconce / neon beacon
            objs.append(add_box("Mount", (0.16, 0.18, 0.45), (0, 0, 1.60), mats["metal"]))
            objs.append(add_box("Emitter", (0.26, 0.22, 0.28), (0, -0.14, 1.68), mats["glow"]))
        else:  # brazier / floor lamp / spotlight pedestal
            objs.append(add_cyl("Stand", 0.28, 0.18, 0.85, 6, (0, 0, 0.425), mats["metal"]))
            objs.append(add_cyl("Bowl", 0.34, 0.24, 0.26, 6, (0, 0, 0.96), mats["glow"]))
    elif slot == "prop":
        if variant_idx == 0:  # crate
            objs.append(add_box("Crate", (0.85, 0.85, 0.85), (0, 0, 0.425), mats["wood"]))
            objs.append(add_box("Strap", (0.89, 0.89, 0.12), (0, 0, 0.425), mats["trim"]))
        elif variant_idx == 1:  # barrel / canister
            objs.append(add_cyl("Barrel", 0.32, 0.32, 0.96, 8, (0, 0, 0.48), mats["accent"] if axis == "scifi" else mats["wood"]))
            objs.append(add_cyl("Band1", 0.34, 0.34, 0.08, 8, (0, 0, 0.22), mats["metal"]))
            objs.append(add_cyl("Band2", 0.34, 0.34, 0.08, 8, (0, 0, 0.74), mats["metal"]))
        else:  # clutter / tomb / toolbox
            objs.append(add_box("Main", (0.68, 0.42, 0.36), (0, 0, 0.18), mats["accent"]))
            objs.append(add_box("Lid", (0.72, 0.46, 0.08), (0, 0, 0.40), mats["metal"]))
            objs.append(add_box("Handle", (0.24, 0.08, 0.10), (0, 0, 0.48), mats["trim"]))
    elif slot == "creature":
        if "spider" in slug or "drone" in slug:
            objs.append(add_box("Body", (0.72, 0.72, 0.42), (0, 0, 0.72), mats["creature"]))
            objs.append(add_box("Eye", (0.24, 0.10, 0.12), (0, -0.38, 0.76), mats["accent"]))
            for sx in (-0.42, 0.42):
                for sy in (-0.28, 0.28):
                    objs.append(add_box(f"Leg_{sx}_{sy}", (0.12, 0.12, 0.62), (sx, sy, 0.31), mats["metal"]))
        elif "wolf" in slug or "hound" in slug:
            objs.append(add_box("Torso", (0.44, 0.96, 0.40), (0, 0, 0.64), mats["creature"]))
            objs.append(add_box("Head", (0.34, 0.38, 0.30), (0, -0.58, 0.80), mats["creature"]))
            objs.append(add_box("Tail", (0.12, 0.44, 0.12), (0, 0.62, 0.70), mats["trim"]))
            for sx in (-0.15, 0.15):
                for sy in (-0.34, 0.34):
                    objs.append(add_box(f"Leg_{sx}_{sy}", (0.12, 0.12, 0.48), (sx, sy, 0.24), mats["creature"]))
        elif "golem" in slug or "mech" in slug:
            objs.append(add_box("Torso", (0.95, 0.66, 0.95), (0, 0, 1.48), mats["creature"]))
            objs.append(add_box("Head", (0.44, 0.42, 0.38), (0, -0.05, 2.12), mats["metal"]))
            objs.append(add_box("Visor", (0.34, 0.10, 0.10), (0, -0.26, 2.14), mats["glow"]))
            objs.append(add_box("ArmL", (0.32, 0.32, 0.98), (-0.68, 0, 1.32), mats["trim"]))
            objs.append(add_box("ArmR", (0.32, 0.32, 0.98), (0.68, 0, 1.32), mats["trim"]))
            objs.append(add_box("LegL", (0.34, 0.36, 0.96), (-0.28, 0, 0.48), mats["wall_dark"]))
            objs.append(add_box("LegR", (0.34, 0.36, 0.96), (0.28, 0, 0.48), mats["wall_dark"]))
        else:  # bipedal monster / zombie / cultist / goblin
            h_scale = 0.72 if "goblin" in slug else 1.0
            objs.append(add_box("Legs", (0.38, 0.26, 0.78 * h_scale), (0, 0, 0.39 * h_scale), mats["trim"]))
            objs.append(add_box("Torso", (0.50, 0.30, 0.62 * h_scale), (0, 0, 1.08 * h_scale), mats["creature"]))
            objs.append(add_box("Head", (0.34, 0.34, 0.36 * h_scale), (0, -0.02, 1.56 * h_scale), mats["creature"]))
            objs.append(add_box("Eyes", (0.22, 0.08, 0.08), (0, -0.18, 1.58 * h_scale), mats["accent"]))
            objs.append(add_box("ArmL", (0.16, 0.16, 0.60 * h_scale), (-0.34, -0.10, 1.12 * h_scale), mats["creature"], rot=(0.45, 0, 0)))
            objs.append(add_box("ArmR", (0.16, 0.16, 0.60 * h_scale), (0.34, -0.10, 1.12 * h_scale), mats["creature"], rot=(0.45, 0, 0)))

    return objs


# Exact 96 scene pieces (32 per axis) + 8 creatures = 104 assets
SLOT_SPEC_PER_AXIS = [
    ("floor", "SceneStructure", 3),
    ("wall", "SceneStructure", 3),
    ("door_wall", "SceneStructure", 2),
    ("window_wall", "SceneStructure", 2),
    ("pillar", "SceneStructure", 2),
    ("stairs", "SceneStructure", 1),
    ("roof", "SceneStructure", 2),
    ("ramp", "SceneStructure", 1),
    ("elevation", "SceneStructure", 2),
    ("furniture", "SceneProp", 5),
    ("outdoor", "SceneProp", 3),
    ("light_fixture", "SceneProp", 3),
    ("prop", "SceneProp", 3),
]

CREATURES_SPEC = [
    ("urban", "core.m2.creature.zombie", "creature_urban_zombie"),
    ("urban", "core.m2.creature.shadow_hound", "creature_urban_shadow_hound"),
    ("urban", "core.m2.creature.eldritch_stalker", "creature_urban_eldritch_stalker"),
    ("medieval", "core.m2.creature.goblin", "creature_medieval_goblin"),
    ("medieval", "core.m2.creature.dire_wolf", "creature_medieval_dire_wolf"),
    ("medieval", "core.m2.creature.stone_golem", "creature_medieval_stone_golem"),
    ("scifi", "core.m2.creature.security_drone", "creature_scifi_security_drone"),
    ("scifi", "core.m2.creature.combat_mech", "creature_scifi_combat_mech"),
]

BG_BY_AXIS = {
    "urban": (38, 42, 52),
    "medieval": (48, 44, 38),
    "scifi": (28, 38, 52),
}

LIGHT_COLORS = {
    "urban": "#FFE098",
    "medieval": "#FFC068",
    "scifi": "#78ECFF",
}

LIGHT_OFFSETS = [2.48, 1.68, 0.96]


def main():
    os.makedirs(MODELS_DIR, exist_ok=True)
    os.makedirs(THUMBS_DIR, exist_ok=True)
    os.makedirs(TEX_CACHE_DIR, exist_ok=True)

    assets = []
    seed = 100
    for axis in ("urban", "medieval", "scifi"):
        for slot, category, count in SLOT_SPEC_PER_AXIS:
            for idx in range(count):
                # Mandatory exact ID for CleanIndoorBase starter template
                if axis == "medieval" and slot == "floor" and idx == 0:
                    asset_id = "core.m2.floor.stone_slab"
                    slug = "medieval_floor_stone_slab"
                else:
                    asset_id = f"core.m2.{axis}.{slot}_{idx + 1}"
                    slug = f"{axis}_{slot}_{idx + 1}"

                reset_scene()
                objs = build_asset(axis, slot, idx, slug, seed)
                w, h, d, tris = normalize_and_export(asset_id, slug, objs, BG_BY_AXIS[axis])
                assert tris <= 800, f"{asset_id} exceeded 800 tris: {tris}"

                interactivity = "None"
                default_light = None
                if slot == "door_wall":
                    interactivity = "Door"
                elif slot == "light_fixture":
                    interactivity = "LightSource"
                    default_light = {
                        "kind": "Spot" if idx == 1 else "Point",
                        "colorHex": LIGHT_COLORS[axis],
                        "intensity": 2.2,
                        "rangeMeters": 10.0,
                        "spotAngleDeg": 50.0,
                        "castShadow": False,
                        "isDefaultOn": True,
                        "offsetY": LIGHT_OFFSETS[idx],
                    }

                entry = {
                    "id": asset_id,
                    "displayNameKey": f"asset.{asset_id}",
                    "category": category,
                    "settingTags": AXIS_TAGS[axis],
                    "slot": slot,
                    "compatibleSilhouettes": [],
                    "modelRelativePath": f"models/{slug}.glb",
                    "thumbnailRelativePath": f"thumbnails/{slug}.png",
                    "footprint": {"widthX": w, "heightY": h, "depthZ": d},
                    "interactivity": interactivity,
                    "license": LICENSE,
                    "author": AUTHOR,
                }
                if default_light is not None:
                    entry["defaultLight"] = default_light
                assets.append(entry)
                seed += 17

    for axis, asset_id, slug in CREATURES_SPEC:
        reset_scene()
        objs = build_asset(axis, "creature", 0, slug, seed)
        w, h, d, tris = normalize_and_export(asset_id, slug, objs, BG_BY_AXIS[axis])
        assert tris <= 1200, f"{asset_id} exceeded 1200 tris: {tris}"
        assets.append({
            "id": asset_id,
            "displayNameKey": f"asset.{asset_id}",
            "category": "Creature",
            "settingTags": AXIS_TAGS[axis],
            "slot": "creature",
            "compatibleSilhouettes": [],
            "modelRelativePath": f"models/{slug}.glb",
            "thumbnailRelativePath": f"thumbnails/{slug}.png",
            "footprint": {"widthX": w, "heightY": h, "depthZ": d},
            "interactivity": "None",
            "license": LICENSE,
            "author": AUTHOR,
        })
        seed += 23

    manifest = {
        "schemaVersion": 1,
        "packId": "core-m2-scenes",
        "packVersion": "1.0.0",
        "displayNameKey": "asset.pack.core_m2_scenes",
        "license": LICENSE,
        "rigContractVersion": None,
        "assets": assets,
    }

    pack_path = os.path.join(PACK_DIR, "pack.json")
    with open(pack_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)

    import shutil
    if os.path.isdir(TEX_CACHE_DIR):
        shutil.rmtree(TEX_CACHE_DIR, ignore_errors=True)

    print(f"Generated {len(assets)} assets in {PACK_DIR}")


if __name__ == "__main__":
    main()
