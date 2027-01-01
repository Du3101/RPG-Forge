"""
Generates reproducible low-poly PSX-modernized modular humanoid assets for RPG Forge Gate M0.

Run headless with Blender 5.3.1:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --python tools/blender/generate_m0_rig_assets.py

Outputs:
  src/RpgForge.Presentation/assets/packs/core-m0/textures/*.png
  src/RpgForge.Presentation/assets/packs/core-m0/models/*.glb

Follows specs/001-m0-foundation-modular-rig/contracts/modular-rig-contract.md (v1.0.0):
  - 18 canonical bones, shared armature rest pose, scale 1u = 1m, pivot at ground (0,0,0), front -Y (Blender) -> -Z (glTF/Godot)
  - Slotted Actions (Blender 5.x) for 60-frame 30 fps looping Idle animation
  - Deformable segments exported with matching armature and seams:
      neck/upper seam Z = 1.49m (base collar reaches 1.47m)
      waist seam Z = 0.96m (lower reaches 0.99m, upper overlaps down to 0.95m)
      wrist seam |X| = 0.66m (upper sleeve overlaps down to 0.65m)
  - Rigid accessories exported without armature, pivot calibrated to attach bone origin (Head / Chest)
"""

import math
import os
import struct
import zlib

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
PACK_DIR = os.path.join(REPO_ROOT, "src", "RpgForge.Presentation", "assets", "packs", "core-m0")
MODELS_DIR = os.path.join(PACK_DIR, "models")
TEXTURES_DIR = os.path.join(PACK_DIR, "textures")

# Canonical 18 bones: (name, parent, head, tail) in Blender coords (+Z up, -Y front).
CANONICAL_BONES = [
    ("Root", None, (0.0, 0.0, 0.0), (0.0, 0.0, 0.10)),
    ("Hips", "Root", (0.0, 0.0, 0.92), (0.0, 0.0, 1.04)),
    ("Spine", "Hips", (0.0, 0.0, 1.04), (0.0, 0.0, 1.24)),
    ("Chest", "Spine", (0.0, 0.0, 1.24), (0.0, 0.0, 1.46)),
    ("Neck", "Chest", (0.0, 0.0, 1.46), (0.0, 0.0, 1.54)),
    ("Head", "Neck", (0.0, 0.0, 1.54), (0.0, 0.0, 1.75)),
    ("UpperArm.L", "Chest", (0.19, 0.0, 1.42), (0.43, 0.0, 1.42)),
    ("LowerArm.L", "UpperArm.L", (0.43, 0.0, 1.42), (0.66, 0.0, 1.42)),
    ("Hand.L", "LowerArm.L", (0.66, 0.0, 1.42), (0.76, 0.0, 1.42)),
    ("UpperArm.R", "Chest", (-0.19, 0.0, 1.42), (-0.43, 0.0, 1.42)),
    ("LowerArm.R", "UpperArm.R", (-0.43, 0.0, 1.42), (-0.66, 0.0, 1.42)),
    ("Hand.R", "LowerArm.R", (-0.66, 0.0, 1.42), (-0.76, 0.0, 1.42)),
    ("UpperLeg.L", "Hips", (0.10, 0.0, 0.90), (0.10, 0.0, 0.48)),
    ("LowerLeg.L", "UpperLeg.L", (0.10, 0.0, 0.48), (0.10, 0.0, 0.08)),
    ("Foot.L", "LowerLeg.L", (0.10, 0.0, 0.08), (0.10, -0.18, 0.02)),
    ("UpperLeg.R", "Hips", (-0.10, 0.0, 0.90), (-0.10, 0.0, 0.48)),
    ("LowerLeg.R", "UpperLeg.R", (-0.10, 0.0, 0.48), (-0.10, 0.0, 0.08)),
    ("Foot.R", "LowerLeg.R", (-0.10, 0.0, 0.08), (-0.10, -0.18, 0.02)),
]

BONE_HEADS = {name: Vector(head) for name, _, head, _ in CANONICAL_BONES}

SILHOUETTE_PARAMS = {
    "body_a": {
        "shoulder_hw": 0.215,
        "chest_hw": 0.175,
        "chest_hd": 0.115,
        "waist_hw": 0.145,
        "waist_hd": 0.098,
        "hips_hw": 0.155,
        "hips_hd": 0.105,
        "arm_r": 0.056,
        "thigh_r": 0.078,
        "calf_r": 0.058,
        "head_scale": (1.00, 1.00, 1.00),
        "head_top_z": 1.75,
    },
    "body_b": {
        "shoulder_hw": 0.185,
        "chest_hw": 0.152,
        "chest_hd": 0.102,
        "waist_hw": 0.118,
        "waist_hd": 0.084,
        "hips_hw": 0.162,
        "hips_hd": 0.110,
        "arm_r": 0.047,
        "thigh_r": 0.073,
        "calf_r": 0.052,
        "head_scale": (0.94, 0.95, 0.92),
        "head_top_z": 1.71,
    },
}


# ---------- Tiny pure-Python PNG writer (nearest-neighbor low-res textures) ----------
def write_png(path, width, height, pixel_fn):
    raw = bytearray()
    for y in range(height):
        raw.append(0)  # filter type 0
        for x in range(width):
            r, g, b = pixel_fn(x, y, width, height)
            raw.extend((max(0, min(255, int(r))), max(0, min(255, int(g))), max(0, min(255, int(b)))))

    def chunk(chunk_type, data):
        crc = zlib.crc32(chunk_type + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + chunk_type + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)
    idat = zlib.compress(bytes(raw), level=6)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", ihdr))
        f.write(chunk(b"IDAT", idat))
        f.write(chunk(b"IEND", b""))


def hash_noise(x, y, seed=1):
    n = (x * 374761393 + y * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFF) / 255.0 - 0.5


def generate_textures():
    os.makedirs(TEXTURES_DIR, exist_ok=True)
    paths = {}

    def make(name, w, h, fn):
        p = os.path.join(TEXTURES_DIR, name)
        write_png(p, w, h, fn)
        paths[name] = p

    # Skin + distinct front face & back hair cap (Ref1 style, zero mirroring)
    def skin_tex(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 7) * 12
        skin = (212 + n, 173 + n, 144 + n)
        hn = hash_noise(x, y, 13) * 14
        hair = (52 + hn, 37 + hn, 27 + hn)

        # Bottom pure-skin strip (y >= 48 -> v <= 0.25) used cleanly by neck & hands
        if y >= 48:
            return skin

        # Top hair cap across full head circumference
        if y < 16:
            return hair

        # Full back & upper sides of head covered by hair (tapering at nape y=40..44)
        if x < 21 or x > 43:
            if y < 40:
                return hair
            if y < 44 and (x < 17 or x > 47):
                return hair
            return skin

        # Front face ONLY (21 <= x <= 43, 16 <= y < 48)
        if 22 <= y <= 23 and ((25 <= x <= 29) or (35 <= x <= 39)):
            return (64, 46, 36)  # eyebrows
        if 25 <= y <= 28 and ((26 <= x <= 29) or (35 <= x <= 38)):
            return (36, 28, 24)  # eyes
        if 29 <= y <= 34 and 31 <= x <= 33:
            return (182 + n, 142 + n, 116 + n)  # subtle nose bridge shadow
        if 38 <= y <= 39 and 29 <= x <= 35:
            return (142, 92, 78)  # mouth
        return skin

    # Brown leather jacket (solid leather sides/back, open vest+V-tee FRONT ONLY, Ref1)
    def jacket_tex(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 19) * 13
        leather = (116 + n, 78 + n, 50 + n)
        seam = (68 + n * 0.5, 44 + n * 0.5, 28 + n * 0.5)

        # Hem stays warm brown leather around circumference
        if y >= 56:
            return (58 + n * 0.5, 38 + n * 0.5, 24 + n * 0.5) if y >= 60 else leather

        # Front opening ONLY (26 <= x <= 38, y < 56)
        if 26 <= x <= 38:
            # V-neck light grey undershirt near collar tapering down to y=18
            dist_center = abs(x - 32)
            if y < 18 and dist_center <= max(0, (18 - y) // 2 + 1):
                return (206 + n * 0.6, 212 + n * 0.6, 222 + n * 0.6)
            return (36 + n * 0.7, 40 + n * 0.7, 52 + n * 0.7)  # dark charcoal vest

        # Lapel / zipper seam framing front opening
        if x in (25, 39):
            return seam

        # Back & sides: solid brown leather with subtle shoulder yoke & center stitch
        if y == 16 and (x < 22 or x > 42):
            return seam
        if x in (0, 63) and 16 <= y < 56:
            return seam
        return leather

    # Tactical armor chest vest (distinct front plates vs dark back suit + harness, Ref2)
    def tactical_upper_tex(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 31) * 11
        suit = (44 + n * 0.7, 54 + n * 0.7, 66 + n * 0.7)
        plate = (68 + n, 82 + n, 96 + n)
        rib = (30 + n * 0.5, 38 + n * 0.5, 48 + n * 0.5)
        strap = (28 + n * 0.5, 34 + n * 0.5, 42 + n * 0.5)

        # Front armor plates ONLY (22 <= x <= 42)
        if 22 <= x <= 42:
            if y % 12 in (0, 1):
                return rib
            if 28 <= x <= 36 and 18 <= y <= 44:
                return (84 + n, 98 + n, 114 + n)  # steel-blue sternum armor
            return plate

        # Back harness straps on rear (near x=0/63)
        if (x in (4, 5, 6, 57, 58, 59) and y < 54) or (26 <= y <= 30 and (x < 12 or x > 52)):
            return strap
        return suit

    # Blue jeans + dark belt + boots (Ref1)
    def jeans_tex(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 43) * 15
        if y < 6:
            return (42 + n, 34 + n, 28 + n)  # belt
        if y > 48:
            return (46 + n, 38 + n, 34 + n)  # boots
        if x % 16 == 0:
            return (52, 76, 106)
        return (68 + n, 98 + n, 134 + n)

    # Tactical pants + lighter kneepads + dark boots (Ref2)
    def tactical_lower_tex(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 59) * 12
        if y < 7:
            return (30 + n, 36 + n, 44 + n)  # tactical belt
        if 28 <= y <= 38 and ((10 <= x <= 24) or (40 <= x <= 54)):
            return (148 + n, 158 + n, 160 + n)  # kneepads
        if y > 48:
            return (32 + n, 38 + n, 46 + n)  # boots
        return (72 + n, 86 + n, 98 + n)

    # Dark cap
    def cap_tex(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 71) * 12
        if y > 42:
            return (32 + n, 38 + n, 48 + n)
        if y % 16 == 0:
            return (46, 54, 68)
        return (56 + n, 64 + n, 78 + n)

    # Tactical backpack
    def backpack_tex(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 83) * 14
        if 10 <= y <= 14 or 42 <= y <= 46:
            return (42 + n, 40 + n, 36 + n)  # straps
        if 20 <= x <= 44 and 22 <= y <= 38:
            return (104 + n, 94 + n, 72 + n)  # pocket
        return (84 + n, 76 + n, 58 + n)

    make("skin_face.png", 64, 64, skin_tex)
    make("upper_jacket.png", 64, 64, jacket_tex)
    make("upper_tactical.png", 64, 64, tactical_upper_tex)
    make("lower_jeans.png", 64, 64, jeans_tex)
    make("lower_tactical.png", 64, 64, tactical_lower_tex)
    make("acc_cap.png", 64, 64, cap_tex)
    make("acc_backpack.png", 64, 64, backpack_tex)
    return paths


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = 60


def create_material(name, texture_path):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    tex_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    img = bpy.data.images.load(texture_path, check_existing=True)
    img.pack()
    tex_node.image = img
    tex_node.interpolation = "Closest"
    mat.node_tree.links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Specular IOR Level"].default_value = 0.15
    return mat


def create_canonical_armature(name="HumanoidArmature"):
    arm_data = bpy.data.armatures.new(name + "Data")
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    created = {}
    for bone_name, parent_name, head, tail in CANONICAL_BONES:
        eb = arm_data.edit_bones.new(bone_name)
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        if parent_name:
            eb.parent = created[parent_name]
            eb.use_connect = False
        created[bone_name] = eb

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def assign_idle_slotted_action(arm_obj):
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    action = bpy.data.actions.new(name="Idle")
    arm_obj.animation_data.action = action

    # Blender 5.x Slotted Action binding
    if hasattr(action, "slots"):
        slot = action.slots[0] if len(action.slots) > 0 else action.slots.new(id_type="OBJECT", name=arm_obj.name)
        arm_obj.animation_data.action_slot = slot

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")

    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"

    # Base relaxed arms down from T-pose + subtle breathing loop (60 frames @ 30fps, frame 60 == frame 1)
    keyframes = [
        (1, 0.0, 0.0, 0.0, 0.0),
        (16, 0.025, 0.015, -0.02, 0.012),
        (31, 0.0, 0.0, 0.0, 0.0),
        (46, -0.018, -0.012, 0.018, -0.010),
        (60, 0.0, 0.0, 0.0, 0.0),
    ]

    for frame, spine_x, chest_x, head_x, hip_z in keyframes:
        bpy.context.scene.frame_set(frame)

        hips = arm_obj.pose.bones["Hips"]
        hips.location = (0.0, 0.0, 0.0)
        hips.keyframe_insert(data_path="location", frame=frame)

        spine = arm_obj.pose.bones["Spine"]
        spine.rotation_euler = Euler((spine_x, 0.0, 0.0), "XYZ")
        spine.keyframe_insert(data_path="rotation_euler", frame=frame)

        chest = arm_obj.pose.bones["Chest"]
        chest.rotation_euler = Euler((chest_x, 0.0, 0.0), "XYZ")
        chest.keyframe_insert(data_path="rotation_euler", frame=frame)

        head = arm_obj.pose.bones["Head"]
        head.rotation_euler = Euler((head_x, 0.0, 0.0), "XYZ")
        head.keyframe_insert(data_path="rotation_euler", frame=frame)

        # Lower arms naturally into relaxed heroic stance (~62° down) with gentle breathing sway
        sway = spine_x * 0.65
        for side, sign in (("L", -1.0), ("R", 1.0)):
            upper_arm = arm_obj.pose.bones[f"UpperArm.{side}"]
            upper_arm.rotation_euler = Euler((-1.08 - sway, 0.0, 0.0), "XYZ")
            upper_arm.keyframe_insert(data_path="rotation_euler", frame=frame)

            lower_arm = arm_obj.pose.bones[f"LowerArm.{side}"]
            lower_arm.rotation_euler = Euler((0.0, 0.0, sign * 0.16), "XYZ")
            lower_arm.keyframe_insert(data_path="rotation_euler", frame=frame)

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.scene.frame_set(1)
    return action


# ---------- Mesh construction helpers ----------
def build_mesh_from_parts(name, parts, material, smooth_shading=True):
    """
    parts: list of (verts, faces, uvs_per_vert, weights_per_vert)
      weights_per_vert: list of dict {bone_name: weight}
    """
    all_verts = []
    all_faces = []
    all_uvs = []
    all_weights = []

    offset = 0
    for verts, faces, uvs, weights in parts:
        all_verts.extend(verts)
        all_uvs.extend(uvs)
        all_weights.extend(weights)
        for f in faces:
            all_faces.append(tuple(i + offset for i in f))
        offset += len(verts)

    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(all_verts, [], all_faces)
    mesh.update()

    # Assign wraparound/box UVs cleanly before normal recalc
    uv_layer = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            v_idx = mesh.loops[loop_idx].vertex_index
            uv_layer.data[loop_idx].uv = all_uvs[v_idx]

    # Guarantee outward normals on every closed manifold shell (fixes inside-out sleeves)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    if smooth_shading:
        for poly in mesh.polygons:
            poly.use_smooth = True
    mesh.update()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(material)

    # Create vertex groups for all weights present
    vgroups = {}
    for v_idx, wdict in enumerate(all_weights):
        for bone_name, weight in wdict.items():
            if weight <= 0.0:
                continue
            if bone_name not in vgroups:
                vgroups[bone_name] = obj.vertex_groups.new(name=bone_name)
            vgroups[bone_name].add([v_idx], weight, "REPLACE")

    return obj


def make_box_part(center, half_size, weights, uv_rect=(0.0, 0.0, 1.0, 1.0)):
    cx, cy, cz = center
    hx, hy, hz = half_size
    verts = [
        (cx - hx, cy - hy, cz - hz),
        (cx + hx, cy - hy, cz - hz),
        (cx + hx, cy + hy, cz - hz),
        (cx - hx, cy + hy, cz - hz),
        (cx - hx, cy - hy, cz + hz),
        (cx + hx, cy - hy, cz + hz),
        (cx + hx, cy + hy, cz + hz),
        (cx - hx, cy + hy, cz + hz),
    ]
    faces = [
        (0, 1, 5, 4),  # front (-Y)
        (1, 2, 6, 5),  # right (+X)
        (2, 3, 7, 6),  # back (+Y)
        (3, 0, 4, 7),  # left (-X)
        (4, 5, 6, 7),  # top (+Z)
        (3, 2, 1, 0),  # bottom (-Z)
    ]
    u0, v0, u1, v1 = uv_rect
    uvs = [
        (u0, v0), (u1, v0), (u1, v0), (u0, v0),
        (u0, v1), (u1, v1), (u1, v1), (u0, v1),
    ]
    return (verts, faces, uvs, [weights] * len(verts))


def make_tube_z_part(rings, weights_per_ring, sides=8, close_bottom=False, close_top=False, u_min=0.0, u_max=1.0):
    """
    rings: list of (z, rx, ry, cx, cy, v_coord)
    True 360-degree wraparound UV with seam at back (+Y):
      u=0.0 / 1.0 -> back (+Y), u=0.25 -> right (-X), u=0.50 -> front (-Y), u=0.75 -> left (+X).
    """
    verts = []
    uvs = []
    weights = []
    faces = []
    stride = sides + 1

    for r_idx, (z, rx, ry, cx, cy, v_coord) in enumerate(rings):
        w = weights_per_ring[r_idx]
        for s in range(stride):
            ang = (math.pi / 2.0) + (2.0 * math.pi * s) / sides
            x = cx + math.cos(ang) * rx
            y = cy + math.sin(ang) * ry
            verts.append((x, y, z))
            u = u_min + (u_max - u_min) * (s / sides)
            uvs.append((u, v_coord))
            weights.append(w)

    for r_idx in range(len(rings) - 1):
        base0 = r_idx * stride
        base1 = (r_idx + 1) * stride
        for s in range(sides):
            faces.append((base0 + s, base0 + s + 1, base1 + s + 1, base1 + s))

    # Caps exclude duplicate seam vertex at index `sides`
    if close_bottom:
        faces.append(tuple(reversed(range(sides))))
    if close_top:
        top_base = (len(rings) - 1) * stride
        faces.append(tuple(top_base + s for s in range(sides)))

    return (verts, faces, uvs, weights)


def make_tube_x_part(rings, weights_per_ring, sides=8, close_start=False, close_end=False, u_range=(0.04, 0.22)):
    """
    rings: list of (x, ry, rz, cy, cz, v_coord) for arms extending along +-X.
    Uses u_range to sample solid sleeve fabric (never crossing front vest/tee stripe).
    """
    verts = []
    uvs = []
    weights = []
    faces = []
    stride = sides + 1
    u0, u1 = u_range
    x_increasing = rings[-1][0] > rings[0][0]

    for r_idx, (x, ry, rz, cy, cz, v_coord) in enumerate(rings):
        w = weights_per_ring[r_idx]
        for s in range(stride):
            ang = (2.0 * math.pi * s) / sides
            y = cy + math.cos(ang) * ry
            z = cz + math.sin(ang) * rz
            verts.append((x, y, z))
            u = u0 + (u1 - u0) * (s / sides)
            uvs.append((u, v_coord))
            weights.append(w)

    for r_idx in range(len(rings) - 1):
        base0 = r_idx * stride
        base1 = (r_idx + 1) * stride
        for s in range(sides):
            if x_increasing:
                faces.append((base0 + s, base1 + s, base1 + s + 1, base0 + s + 1))
            else:
                faces.append((base0 + s, base0 + s + 1, base1 + s + 1, base1 + s))

    # Caps exclude duplicate seam vertex at index `sides`
    if close_start:
        cap = list(range(sides))
        faces.append(tuple(cap if x_increasing else reversed(cap)))
    if close_end:
        end_base = (len(rings) - 1) * stride
        cap = [end_base + s for s in range(sides)]
        faces.append(tuple(reversed(cap) if x_increasing else cap))

    return (verts, faces, uvs, weights)


def build_base_silhouette_parts(silhouette_id):
    p = SILHOUETTE_PARAMS[silhouette_id]
    sx, sy, sz = p["head_scale"]
    top_z = p["head_top_z"]
    neck_r = 0.056 if silhouette_id == "body_a" else 0.048
    parts = []

    # Neck overlaps down to Z = 1.47m (upper collar closes at Z = 1.49m), pure skin strip v<=0.25
    parts.append(make_tube_z_part(
        rings=[
            (1.47, neck_r, neck_r * 0.92, 0.0, 0.0, 0.06),
            (1.545, neck_r * 0.96, neck_r * 0.90, 0.0, 0.0, 0.18),
        ],
        weights_per_ring=[{"Neck": 0.65, "Chest": 0.35}, {"Neck": 1.0}],
        sides=8,
        close_bottom=True,
        close_top=True,
    ))

    # Stylized rounded low-poly head (10-sided, distinct front face vs back hair cap)
    parts.append(make_tube_z_part(
        rings=[
            (1.535, 0.068 * sx, 0.075 * sy, 0.0, -0.01, 0.27),
            (1.585, 0.098 * sx, 0.105 * sy, 0.0, -0.015, 0.42),
            (1.665, 0.102 * sx, 0.108 * sy, 0.0, -0.01, 0.62),
            (top_z - 0.025 * sz, 0.085 * sx, 0.090 * sy, 0.0, 0.0, 0.80),
            (top_z, 0.038 * sx, 0.042 * sy, 0.0, 0.0, 0.96),
        ],
        weights_per_ring=[{"Head": 1.0}] * 5,
        sides=10,
        close_bottom=True,
        close_top=True,
    ))

    # Exposed hands overlapping wrist seam at |X| = 0.65m (pure skin strip)
    hr = p["arm_r"] * 0.86
    for side, sign in (("L", 1.0), ("R", -1.0)):
        parts.append(make_box_part(
            center=(sign * 0.705, -0.005, 1.415),
            half_size=(0.055, hr * 0.95, hr * 0.78),
            weights={f"Hand.{side}": 0.85, f"LowerArm.{side}": 0.15},
            uv_rect=(0.05, 0.04, 0.20, 0.18),
        ))

    return parts


def build_upper_parts(silhouette_id, variant):
    p = SILHOUETTE_PARAMS[silhouette_id]
    bulge = 0.016 if variant == "tactical" else 0.010
    sleeve_u = (0.04, 0.20) if variant == "tactical" else (0.04, 0.22)
    parts = []

    # Torso: 10-sided rounded low-poly chest, overlaps lower waist down to Z = 0.95m, neck seam at Z = 1.49m
    parts.append(make_tube_z_part(
        rings=[
            (0.95, p["waist_hw"] + 0.022 + bulge * 0.5, p["waist_hd"] + 0.022 + bulge * 0.5, 0.0, 0.0, 0.05),
            (1.06, p["waist_hw"] + 0.012 + bulge * 0.6, p["waist_hd"] + 0.012 + bulge * 0.6, 0.0, 0.0, 0.22),
            (1.24, p["chest_hw"] + bulge, p["chest_hd"] + bulge, 0.0, 0.0, 0.55),
            (1.42, p["shoulder_hw"] + bulge * 0.8, p["chest_hd"] * 0.94 + bulge * 0.6, 0.0, 0.0, 0.85),
            (1.49, 0.072 if silhouette_id == "body_a" else 0.064, 0.068 if silhouette_id == "body_a" else 0.060, 0.0, 0.0, 0.97),
        ],
        weights_per_ring=[
            {"Hips": 0.75, "Spine": 0.25},
            {"Hips": 0.25, "Spine": 0.75},
            {"Spine": 0.30, "Chest": 0.70},
            {"Chest": 1.0},
            {"Chest": 0.50, "Neck": 0.50},
        ],
        sides=10,
        close_bottom=True,
        close_top=True,
    ))

    # Sleeves with rounded deltoid shoulder cap terminating cleanly at |X| = 0.66m
    ar = p["arm_r"] + bulge * 0.45
    for side, sign in (("L", 1.0), ("R", -1.0)):
        parts.append(make_tube_x_part(
            rings=[
                (sign * 0.155, ar * 1.18, ar * 1.18, 0.0, 1.41, 0.82),
                (sign * 0.215, ar * 1.16, ar * 1.16, 0.0, 1.42, 0.74),
                (sign * 0.31, ar * 1.02, ar * 1.02, 0.0, 1.42, 0.58),
                (sign * 0.43, ar * 0.96, ar * 0.96, 0.0, 1.42, 0.42),
                (sign * 0.55, ar * 0.88, ar * 0.88, 0.0, 1.42, 0.24),
                (sign * 0.66, ar * 0.84, ar * 0.84, 0.0, 1.42, 0.08),
            ],
            weights_per_ring=[
                {"Chest": 0.90, f"UpperArm.{side}": 0.10},
                {"Chest": 0.20, f"UpperArm.{side}": 0.80},
                {f"UpperArm.{side}": 1.0},
                {f"UpperArm.{side}": 0.50, f"LowerArm.{side}": 0.50},
                {f"LowerArm.{side}": 1.0},
                {f"LowerArm.{side}": 1.0},
            ],
            sides=8,
            close_start=True,
            close_end=True,
            u_range=sleeve_u,
        ))

    if variant == "tactical":
        # Distinct shoulder pads matching Ref2 silhouette (sampled from solid fabric/plate band)
        for side, sign in (("L", 1.0), ("R", -1.0)):
            parts.append(make_box_part(
                center=(sign * (p["shoulder_hw"] + 0.025), 0.0, 1.445),
                half_size=(0.055, 0.072, 0.042),
                weights={"Chest": 0.65, f"UpperArm.{side}": 0.35},
                uv_rect=(0.04, 0.45, 0.20, 0.80),
            ))

    return parts


def build_lower_parts(silhouette_id, variant):
    p = SILHOUETTE_PARAMS[silhouette_id]
    bulge = 0.012 if variant == "tactical" else 0.004
    parts = []

    # Pelvis tapers smoothly at groin (z=0.80) up into hips (z=0.88) and waist seam (z=0.99)
    parts.append(make_tube_z_part(
        rings=[
            (0.80, p["hips_hw"] * 0.62, p["hips_hd"] * 0.78, 0.0, 0.0, 0.68),
            (0.88, p["hips_hw"] + bulge * 0.5, p["hips_hd"] + bulge * 0.5, 0.0, 0.0, 0.80),
            (0.99, p["waist_hw"] + 0.004, p["waist_hd"] + 0.004, 0.0, 0.0, 0.96),
        ],
        weights_per_ring=[{"Hips": 1.0}, {"Hips": 1.0}, {"Hips": 1.0}],
        sides=10,
        close_bottom=True,
        close_top=True,
    ))

    # Legs + boots resting cleanly on ground plane Z = 0.0
    for side, sign in (("L", 1.0), ("R", -1.0)):
        cx = sign * 0.10
        tr = p["thigh_r"] + bulge * 0.4
        cr = p["calf_r"] + bulge * 0.4
        parts.append(make_tube_z_part(
            rings=[
                (0.08, cr * 0.98, cr * 1.05, cx, 0.0, 0.18),
                (0.46, cr * 1.06, cr * 1.08, cx, 0.0, 0.44),
                (0.50, tr * 0.96, tr * 0.98, cx, 0.0, 0.50),
                (0.90, tr * 1.06, tr * 1.08, cx, 0.0, 0.76),
            ],
            weights_per_ring=[
                {f"LowerLeg.{side}": 1.0},
                {f"LowerLeg.{side}": 0.80, f"UpperLeg.{side}": 0.20},
                {f"LowerLeg.{side}": 0.25, f"UpperLeg.{side}": 0.75},
                {f"UpperLeg.{side}": 0.72, "Hips": 0.28},
            ],
            sides=8,
            close_bottom=True,
            close_top=True,
        ))

        # Boot foot touching Z = 0.0 exactly
        parts.append(make_box_part(
            center=(cx, -0.055, 0.045),
            half_size=(cr * 0.98, 0.115, 0.045),
            weights={f"Foot.{side}": 1.0},
            uv_rect=(0.1, 0.02, 0.9, 0.18),
        ))

        if variant == "tactical":
            # Distinct kneepads (Ref2)
            parts.append(make_box_part(
                center=(cx, -(cr * 1.05), 0.48),
                half_size=(cr * 0.72, 0.025, 0.058),
                weights={f"LowerLeg.{side}": 0.55, f"UpperLeg.{side}": 0.45},
                uv_rect=(0.2, 0.38, 0.42, 0.56),
            ))

    return parts


def parent_mesh_to_armature(mesh_obj, arm_obj):
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj


def export_selected_glb(filepath, objs, export_animations=True):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]

    bpy.ops.export_scene.gltf(
        filepath=filepath,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=False,
        export_animations=export_animations,
        export_frame_range=export_animations,
        export_force_sampling=export_animations,
        export_all_influences=True,
        export_def_bones=False,
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
    )


def export_deformable_piece(filename, parts, mat_name, tex_path, with_animation=False):
    clear_scene()
    mat = create_material(mat_name, tex_path)
    arm_obj = create_canonical_armature()
    if with_animation:
        assign_idle_slotted_action(arm_obj)
    mesh_obj = build_mesh_from_parts(os.path.splitext(filename)[0], parts, mat, smooth_shading=True)
    parent_mesh_to_armature(mesh_obj, arm_obj)

    tri_count = sum(len(p.vertices) - 2 for p in mesh_obj.data.polygons)
    out_path = os.path.join(MODELS_DIR, filename)
    export_selected_glb(out_path, [arm_obj, mesh_obj], export_animations=with_animation)
    print(f"[EXPORT] {filename}: {tri_count} tris (anim={with_animation})")


def export_rig_base(tex_path):
    """Exports humanoid_rig_base.glb carrying the canonical 18-bone Skeleton3D and Idle animation."""
    clear_scene()
    arm_obj = create_canonical_armature()
    assign_idle_slotted_action(arm_obj)

    # Include a tiny invisible helper anchor bound to Root so glTF importers always retain Skeleton3D + Skin.
    mat = create_material("RigAnchorMat", tex_path)
    anchor_part = make_box_part((0.0, 0.0, 0.002), (0.001, 0.001, 0.001), {"Root": 1.0})
    anchor_obj = build_mesh_from_parts("RigAnchor", [anchor_part], mat, smooth_shading=False)
    parent_mesh_to_armature(anchor_obj, arm_obj)

    out_path = os.path.join(MODELS_DIR, "humanoid_rig_base.glb")
    export_selected_glb(out_path, [arm_obj, anchor_obj], export_animations=True)
    print("[EXPORT] humanoid_rig_base.glb: 18 bones + Idle slotted action")


def export_rigid_accessory(filename, parts, tex_path):
    """Exports rigid accessory without armature, pivot at exact attach bone origin."""
    clear_scene()
    mat = create_material(os.path.splitext(filename)[0] + "_mat", tex_path)
    obj = build_mesh_from_parts(os.path.splitext(filename)[0], parts, mat, smooth_shading=False)
    tri_count = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    out_path = os.path.join(MODELS_DIR, filename)
    export_selected_glb(out_path, [obj], export_animations=False)
    print(f"[EXPORT] {filename}: {tri_count} tris (rigid)")


def main():
    os.makedirs(MODELS_DIR, exist_ok=True)
    tex = generate_textures()

    # 1. Master rig base carrying canonical 18 bones + Idle animation
    export_rig_base(tex["skin_face.png"])

    # 2. Silhouettes (head + neck + hands only; body segments swap cleanly)
    for sil in ("body_a", "body_b"):
        export_deformable_piece(f"{sil}_base.glb", build_base_silhouette_parts(sil), f"{sil}_mat", tex["skin_face.png"], with_animation=False)

    # 3. Upper garments for both silhouettes
    for variant, tex_name in (("jacket", "upper_jacket.png"), ("tactical", "upper_tactical.png")):
        for sil in ("body_a", "body_b"):
            export_deformable_piece(
                f"upper_{variant}_{sil}.glb",
                build_upper_parts(sil, variant),
                f"upper_{variant}_{sil}_mat",
                tex[tex_name],
                with_animation=False,
            )

    # 4. Lower garments for both silhouettes
    for variant, tex_name in (("jeans", "lower_jeans.png"), ("tactical", "lower_tactical.png")):
        for sil in ("body_a", "body_b"):
            export_deformable_piece(
                f"lower_{variant}_{sil}.glb",
                build_lower_parts(sil, variant),
                f"lower_{variant}_{sil}_mat",
                tex[tex_name],
                with_animation=False,
            )

    # 5. Rigid accessories with pivot at bone origin (relative to Head / Chest bone heads)
    # Note: bone Head head=(0, 0, 1.54). Cap rests comfortably on top of both body_a (1.75) and body_b (1.71).
    cap_parts = [
        make_box_part((0.0, -0.005, 0.178), (0.106, 0.112, 0.052), {}, (0.05, 0.35, 0.95, 0.95)),  # crown
        make_box_part((0.0, -0.145, 0.145), (0.095, 0.068, 0.014), {}, (0.05, 0.05, 0.95, 0.32)),  # brim facing -Y
    ]
    export_rigid_accessory("acc_cap.glb", cap_parts, tex["acc_cap.png"])

    # Note: bone Chest head=(0, 0, 1.24). Backpack mounts behind torso (+Y Blender -> +Z Godot) clear of both jackets.
    backpack_parts = [
        make_box_part((0.0, 0.195, 0.02), (0.125, 0.065, 0.165), {}, (0.05, 0.05, 0.95, 0.95)),     # main pack
        make_box_part((0.0, 0.268, -0.045), (0.092, 0.026, 0.072), {}, (0.20, 0.25, 0.80, 0.65)),  # outer pouch
        make_box_part((-0.09, 0.115, 0.06), (0.018, 0.032, 0.115), {}, (0.10, 0.10, 0.30, 0.90)),  # left strap
        make_box_part((0.09, 0.115, 0.06), (0.018, 0.032, 0.115), {}, (0.10, 0.10, 0.30, 0.90)),   # right strap
    ]
    export_rigid_accessory("acc_backpack.glb", backpack_parts, tex["acc_backpack.png"])

    print("[DONE] Generated core-m0 assets successfully.")


if __name__ == "__main__":
    main()
