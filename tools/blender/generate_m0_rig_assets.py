"""
Generates reproducible low-poly PSX-modernized modular humanoid assets for RPG Forge Marco M1 (rigContractVersion 2.0.0).

Run headless with Blender 5.3.1:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --python-exit-code 1 --python tools/blender/generate_m0_rig_assets.py

Outputs:
  src/RpgForge.Presentation/assets/packs/core-m0/pack.json (v2.0.0, 57 options + 3 presets)
  src/RpgForge.Presentation/assets/packs/core-m0/textures/*.png (RGBA alpha tint mask)
  src/RpgForge.Presentation/assets/packs/core-m0/textures/face/*.png (16 layers 64x64 RGBA)
  src/RpgForge.Presentation/assets/packs/core-m0/models/*.glb
"""

import json
import math
import os
import struct
import zlib

import bmesh
import bpy
from mathutils import Euler, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
PACK_DIR = os.path.join(REPO_ROOT, "src", "RpgForge.Presentation", "assets", "packs", "core-m0")
MODELS_DIR = os.path.join(PACK_DIR, "models")
TEXTURES_DIR = os.path.join(PACK_DIR, "textures")
FACE_TEXTURES_DIR = os.path.join(TEXTURES_DIR, "face")

AUTHOR = "RPG Forge Team - tools/blender/generate_m0_rig_assets.py"
LICENSE = "Proprietary-Original"

# Canonical 18 bones: (name, parent, head, tail) in Blender coords (+Z up, -Y front -> +Z Godot).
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
        "neck_r": 0.056,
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
        "neck_r": 0.048,
        "head_scale": (0.94, 0.95, 0.92),
        "head_top_z": 1.71,
    },
}


# ---------- Pure-Python RGBA PNG writer (nearest-neighbor low-res textures) ----------
def write_png_rgba(path, width, height, pixel_fn):
    raw = bytearray()
    for y in range(height):
        raw.append(0)
        for x in range(width):
            r, g, b, a = pixel_fn(x, y, width, height)
            raw.extend((
                max(0, min(255, int(r))),
                max(0, min(255, int(g))),
                max(0, min(255, int(b))),
                max(0, min(255, int(a))),
            ))

    def chunk(chunk_type, data):
        crc = zlib.crc32(chunk_type + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + chunk_type + data + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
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
    os.makedirs(FACE_TEXTURES_DIR, exist_ok=True)
    paths = {}

    def make(folder, key, filename, fn):
        p = os.path.join(folder, filename)
        write_png_rgba(p, 64, 64, fn)
        paths[key] = p

    # Base neutral skin (alpha=255 -> tinted by SkinHex in shader for neck and bare hands)
    make(TEXTURES_DIR, "skin_neutral", "skin_neutral.png", lambda x, y, w, h: (
        236 + hash_noise(x // 2, y // 2, 7) * 14,
        236 + hash_noise(x // 2, y // 2, 7) * 14,
        236 + hash_noise(x // 2, y // 2, 7) * 14,
        255,
    ))

    # Neutral bright hair texture (alpha=255 -> tinted by HairHex)
    make(TEXTURES_DIR, "hair_tint", "hair_tint.png", lambda x, y, w, h: (
        215 + hash_noise(x, y // 2, 13) * 30 - (18 if x % 6 == 0 else 0),
        215 + hash_noise(x, y // 2, 13) * 30 - (18 if x % 6 == 0 else 0),
        215 + hash_noise(x, y // 2, 13) * 30 - (18 if x % 6 == 0 else 0),
        255,
    ))

    # Head placeholder (replaced at runtime by FaceTextureCompositor)
    make(TEXTURES_DIR, "head_blank", "head_blank.png", lambda x, y, w, h: (212, 173, 144, 0))

    # --- Upper garments (alpha=255 tintable fabric, alpha=0 fixed details) ---
    def upper_jacket(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 19) * 18
        if y >= 58:
            return (54 + n * 0.4, 38 + n * 0.3, 28 + n * 0.3, 0)  # fixed leather hem
        if 26 <= x <= 38:
            if y < 18 and abs(x - 32) <= max(0, (18 - y) // 2 + 1):
                return (214 + n * 0.4, 218 + n * 0.4, 224 + n * 0.4, 0)  # fixed tee
            return (42 + n * 0.4, 46 + n * 0.4, 56 + n * 0.4, 0)  # fixed dark vest
        if x in (25, 39) or (y == 16 and (x < 22 or x > 42)):
            return (72 + n * 0.3, 52 + n * 0.3, 38 + n * 0.3, 0)  # zipper/seam
        return (220 + n, 220 + n, 220 + n, 255)

    def upper_tactical(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 31) * 16
        if 22 <= x <= 42:
            if y % 12 in (0, 1):
                return (34, 40, 48, 0)
            if 28 <= x <= 36 and 18 <= y <= 44:
                return (210 + n, 215 + n, 220 + n, 255)
            return (180 + n, 186 + n, 192 + n, 255)
        if (x in (4, 5, 6, 57, 58, 59) and y < 54) or (26 <= y <= 30 and (x < 12 or x > 52)):
            return (36, 40, 46, 0)  # harness
        return (126 + n * 0.7, 130 + n * 0.7, 136 + n * 0.7, 255)

    def upper_tunic(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 37) * 16
        if 50 <= y <= 55:
            if 29 <= x <= 35:
                return (196, 168, 92, 0)  # brass buckle
            return (76 + n * 0.5, 52 + n * 0.4, 34 + n * 0.3, 0)  # belt
        if 30 <= x <= 34 and y < 22:
            return (160, 136, 98, 0)  # lacing
        return (222 + n, 220 + n, 216 + n, 255)

    def upper_gambeson(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 41) * 14
        stitch = -28 if (x % 8 == 0 or y % 10 == 0) else 0
        if 50 <= y <= 55:
            return (64, 48, 36, 0)  # belt
        if x in (27, 37) and y < 50:
            return (184, 178, 166, 0)  # metal clasps
        return (218 + n + stitch, 214 + n + stitch, 206 + n + stitch, 255)

    def upper_cyber_coat(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 47) * 14
        if y <= 6 or (28 <= x <= 36 and y <= 24):
            return (62, 224, 232, 0)  # fixed neon collar trim
        if x in (24, 40) and y > 16:
            return (48, 52, 62, 0)  # seam
        return (206 + n, 210 + n, 218 + n, 255)

    def upper_hoodie(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 53) * 16
        if y < 10:
            return (225 + n, 225 + n, 225 + n, 255)
        if 29 <= x <= 30 and 10 <= y <= 26 or (34 <= x <= 35 and 10 <= y <= 26):
            return (230, 230, 232, 0)  # drawstrings
        if 40 <= y <= 52 and 24 <= x <= 40:
            return (190 + n, 190 + n, 190 + n, 255)  # kangaroo pocket
        return (214 + n, 214 + n, 214 + n, 255)

    # --- Lower garments ---
    def lower_jeans(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 61) * 18
        if y < 7:
            return (48, 38, 30, 0)  # belt
        if x % 16 == 0:
            return (170 + n, 174 + n, 180 + n, 255)
        return (216 + n, 218 + n, 224 + n, 255)

    def lower_tactical(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 67) * 14
        if y < 7:
            return (34, 38, 46, 0)
        if 28 <= y <= 39 and ((10 <= x <= 24) or (40 <= x <= 54)):
            return (156 + n, 164 + n, 168 + n, 0)  # fixed kneepads
        return (196 + n, 200 + n, 206 + n, 255)

    def lower_medieval(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 71) * 16
        if y < 7:
            return (72, 50, 32, 0)
        return (218 + n, 214 + n, 206 + n, 255)

    def lower_greaves(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 73) * 14
        if y < 7:
            return (64, 44, 28, 0)
        if 26 <= y <= 58:
            return (188 + n, 194 + n, 202 + n, 0)  # fixed steel greaves
        return (210 + n, 206 + n, 198 + n, 255)

    def lower_cyber(x, y, w, h):
        n = hash_noise(x // 2, y // 2, 79) * 14
        if y < 7:
            return (38, 42, 52, 0)
        if y in (32, 33) and (x % 32 < 14 or x % 32 > 18):
            return (64, 220, 230, 0)  # neon leg strip
        return (198 + n, 202 + n, 210 + n, 255)

    # --- Hands & Feet ---
    def gloves_leather(x, y, w, h):
        n = hash_noise(x, y, 83) * 14
        if y < 12:
            return (68, 52, 38, 0)
        return (206 + n, 200 + n, 194 + n, 255)

    def gauntlets(x, y, w, h):
        n = hash_noise(x, y, 89) * 14
        if y % 16 == 0:
            return (92, 96, 104, 0)
        return (218 + n, 222 + n, 228 + n, 255)

    def gloves_cyber(x, y, w, h):
        n = hash_noise(x, y, 97) * 12
        if 26 <= y <= 32:
            return (62, 226, 234, 0)
        return (182 + n, 186 + n, 196 + n, 255)

    def boots_generic(seed, sole_rgb=(38, 34, 32), accent_rgb=None, accent_y=None):
        def fn(x, y, w, h):
            n = hash_noise(x // 2, y // 2, seed) * 14
            if y >= 50:
                return (sole_rgb[0], sole_rgb[1], sole_rgb[2], 0)
            if accent_rgb and accent_y and accent_y[0] <= y <= accent_y[1]:
                return (accent_rgb[0], accent_rgb[1], accent_rgb[2], 0)
            return (212 + n, 210 + n, 208 + n, 255)
        return fn

    # --- Accessories ---
    def acc_tint(seed, fixed_band=None):
        def fn(x, y, w, h):
            n = hash_noise(x // 2, y // 2, seed) * 14
            if fixed_band and fixed_band[0] <= y <= fixed_band[1]:
                return (fixed_band[2][0], fixed_band[2][1], fixed_band[2][2], 0)
            return (206 + n, 208 + n, 212 + n, 255)
        return fn

    def acc_fixed(rgb, accent=None, seed=101):
        def fn(x, y, w, h):
            n = hash_noise(x // 2, y // 2, seed) * 12
            if accent and accent(x, y):
                return (accent(x, y)[0], accent(x, y)[1], accent(x, y)[2], 0)
            return (rgb[0] + n, rgb[1] + n, rgb[2] + n, 0)
        return fn

    make(TEXTURES_DIR, "upper_jacket", "upper_jacket.png", upper_jacket)
    make(TEXTURES_DIR, "upper_tactical", "upper_tactical.png", upper_tactical)
    make(TEXTURES_DIR, "upper_tunic", "upper_tunic.png", upper_tunic)
    make(TEXTURES_DIR, "upper_gambeson", "upper_gambeson.png", upper_gambeson)
    make(TEXTURES_DIR, "upper_cyber_coat", "upper_cyber_coat.png", upper_cyber_coat)
    make(TEXTURES_DIR, "upper_hoodie", "upper_hoodie.png", upper_hoodie)

    make(TEXTURES_DIR, "lower_jeans", "lower_jeans.png", lower_jeans)
    make(TEXTURES_DIR, "lower_tactical", "lower_tactical.png", lower_tactical)
    make(TEXTURES_DIR, "lower_medieval", "lower_medieval.png", lower_medieval)
    make(TEXTURES_DIR, "lower_greaves", "lower_greaves.png", lower_greaves)
    make(TEXTURES_DIR, "lower_cyber", "lower_cyber.png", lower_cyber)

    make(TEXTURES_DIR, "hands_leather", "hands_leather.png", gloves_leather)
    make(TEXTURES_DIR, "hands_gauntlets", "hands_gauntlets.png", gauntlets)
    make(TEXTURES_DIR, "hands_cyber", "hands_cyber.png", gloves_cyber)

    make(TEXTURES_DIR, "feet_urban", "feet_urban.png", boots_generic(111, (38, 32, 30)))
    make(TEXTURES_DIR, "feet_tactical", "feet_tactical.png", boots_generic(113, (28, 30, 36), (112, 120, 128), (18, 22)))
    make(TEXTURES_DIR, "feet_medieval", "feet_medieval.png", boots_generic(117, (56, 40, 28), (168, 138, 72), (14, 18)))
    make(TEXTURES_DIR, "feet_cyber", "feet_cyber.png", boots_generic(121, (26, 28, 36), (62, 226, 234), (24, 27)))

    make(TEXTURES_DIR, "acc_cap", "acc_cap.png", acc_tint(131, (44, 52, (46, 52, 62))))
    make(TEXTURES_DIR, "acc_fedora", "acc_fedora.png", acc_tint(137, (36, 42, (36, 30, 26))))
    make(TEXTURES_DIR, "acc_helmet", "acc_helmet.png", acc_fixed((166, 174, 186), lambda x, y: (32, 36, 44) if 26 <= y <= 34 and 20 <= x <= 44 else None, 139))
    make(TEXTURES_DIR, "acc_visor_cyber", "acc_visor_cyber.png", acc_fixed((44, 50, 62), lambda x, y: (62, 228, 238) if 24 <= y <= 38 else None, 143))
    make(TEXTURES_DIR, "acc_glasses", "acc_glasses.png", acc_fixed((38, 40, 48), lambda x, y: (158, 210, 228) if 20 <= y <= 44 else None, 149))
    make(TEXTURES_DIR, "acc_mask", "acc_mask.png", acc_tint(151, (38, 46, (34, 38, 44))))
    make(TEXTURES_DIR, "acc_visor_mono", "acc_visor_mono.png", acc_fixed((40, 44, 52), lambda x, y: (242, 74, 68) if 24 <= y <= 38 else None, 157))
    make(TEXTURES_DIR, "acc_backpack", "acc_backpack.png", acc_tint(163, (42, 48, (48, 44, 38))))
    make(TEXTURES_DIR, "acc_cape", "acc_cape.png", acc_tint(167, (0, 6, (186, 156, 82))))
    make(TEXTURES_DIR, "acc_cyber_pack", "acc_cyber_pack.png", acc_tint(173, (26, 32, (62, 226, 234))))
    make(TEXTURES_DIR, "acc_flashlight", "acc_flashlight.png", acc_fixed((52, 56, 66), lambda x, y: (246, 238, 178) if y < 12 else None, 179))
    make(TEXTURES_DIR, "acc_sword", "acc_sword.png", acc_fixed((188, 198, 210), lambda x, y: (92, 62, 38) if y > 44 else (192, 162, 84) if 38 <= y <= 44 else None, 181))
    make(TEXTURES_DIR, "acc_datapad", "acc_datapad.png", acc_fixed((44, 50, 60), lambda x, y: (72, 216, 224) if 12 <= y <= 46 and 12 <= x <= 52 else None, 191))

    # --- 16 Face Layers 64x64 RGBA (alpha=240 = tintable by EyesHex / HairHex, alpha=255 = fixed) ---
    # Eyes (y=25..29, x=25..39)
    def make_eyes(style):
        def fn(x, y, w, h):
            in_l = 25 <= x <= 29
            in_r = 35 <= x <= 39
            if not (in_l or in_r):
                return (0, 0, 0, 0)
            lx = x - 25 if in_l else x - 35
            if style == "determined" and 25 <= y <= 28:
                if y == 25:
                    return (32, 26, 22, 255)
                if 2 <= lx <= 3:
                    return (220, 220, 220, 240)
                return (236, 238, 240, 255)
            if style == "sharp" and 26 <= y <= 28:
                if y == 26 and ((in_l and lx <= 2) or (in_r and lx >= 2)):
                    return (28, 24, 22, 255)
                if 1 <= lx <= 3:
                    return (225, 225, 225, 240)
                return (236, 238, 240, 255)
            if style == "wide" and 24 <= y <= 29:
                if y == 24:
                    return (32, 26, 22, 255)
                if 1 <= lx <= 3 and 25 <= y <= 28:
                    return (225, 225, 225, 240)
                return (242, 244, 246, 255)
            if style == "tired" and 26 <= y <= 29:
                if y == 29:
                    return (126, 102, 98, 255)
                if y == 26:
                    return (38, 30, 26, 255)
                if 2 <= lx <= 3:
                    return (210, 210, 210, 240)
                return (226, 224, 224, 255)
            return (0, 0, 0, 0)
        return fn

    # Eyebrows (y=20..24, x=24..40) - tinted by HairHex (alpha=240)
    def make_brows(style):
        def fn(x, y, w, h):
            in_l = 24 <= x <= 30
            in_r = 34 <= x <= 40
            if not (in_l or in_r):
                return (0, 0, 0, 0)
            lx = (x - 24) if in_l else (40 - x)
            if style == "neutral" and 22 <= y <= 23 and 1 <= lx <= 5:
                return (210, 210, 210, 240)
            if style == "serious" and ((y == 21 and lx <= 2) or (y == 22 and 2 <= lx <= 4) or (y == 23 and lx >= 4)):
                return (195, 195, 195, 240)
            if style == "arched" and ((y == 23 and lx in (0, 6)) or (y == 21 and 2 <= lx <= 4) or (y == 22 and lx in (1, 5))):
                return (215, 215, 215, 240)
            if style == "thick" and 21 <= y <= 23:
                return (190, 190, 190, 240)
            return (0, 0, 0, 0)
        return fn

    # Mouths (y=37..42, x=28..36) - fixed RGB (alpha=255)
    def make_mouth(style):
        def fn(x, y, w, h):
            if not (28 <= x <= 36):
                return (0, 0, 0, 0)
            if style == "neutral" and 38 <= y <= 39 and 29 <= x <= 35:
                return (138, 86, 74, 255)
            if style == "smile":
                if (y == 39 and 30 <= x <= 34) or (y == 38 and x in (29, 35)):
                    return (148, 86, 76, 255)
            if style == "stern":
                if (y == 38 and 30 <= x <= 34) or (y == 39 and x in (29, 35)):
                    return (122, 74, 66, 255)
            if style == "open" and 38 <= y <= 41 and 30 <= x <= 34:
                return (214, 206, 200, 255) if y == 38 else (66, 30, 32, 255)
            return (0, 0, 0, 0)
        return fn

    # Details (beard tinted by HairHex alpha=240; scar/makeup/freckles fixed alpha=255)
    def make_detail(style):
        def fn(x, y, w, h):
            if style == "beard":
                if 23 <= x <= 41 and 40 <= y <= 50:
                    if not (30 <= x <= 34 and 40 <= y <= 42):
                        return (195 + hash_noise(x, y, 5) * 20, 195 + hash_noise(x, y, 5) * 20, 195 + hash_noise(x, y, 5) * 20, 240)
            elif style == "scar":
                if 22 <= y <= 36 and x == 37 + (y - 29) // 3:
                    return (168, 92, 86, 255)
            elif style == "makeup":
                if (24 <= y <= 25 and ((25 <= x <= 29) or (35 <= x <= 39))):
                    return (78, 42, 92, 255)
                if 32 <= y <= 34 and ((23 <= x <= 25) or (39 <= x <= 41)):
                    return (196, 108, 118, 255)
            elif style == "freckles":
                if (y, x) in ((31, 25), (32, 27), (31, 28), (33, 26), (31, 36), (32, 37), (31, 39), (33, 38)):
                    return (132, 84, 58, 255)
            return (0, 0, 0, 0)
        return fn

    for s in ("determined", "sharp", "wide", "tired"):
        make(FACE_TEXTURES_DIR, f"eyes_{s}", f"eyes_{s}.png", make_eyes(s))
    for s in ("neutral", "serious", "arched", "thick"):
        make(FACE_TEXTURES_DIR, f"brows_{s}", f"brows_{s}.png", make_brows(s))
    for s in ("neutral", "smile", "stern", "open"):
        make(FACE_TEXTURES_DIR, f"mouth_{s}", f"mouth_{s}.png", make_mouth(s))
    for s in ("beard", "scar", "makeup", "freckles"):
        make(FACE_TEXTURES_DIR, f"detail_{s}", f"detail_{s}.png", make_detail(s))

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
    # Preserve RGBA alpha tint mask through glTF export (Godot shader keeps pixels opaque via depth_draw_opaque).
    mat.node_tree.links.new(tex_node.outputs["Alpha"], bsdf.inputs["Alpha"])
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


def add_pose_track(arm_obj, action_name, end_frame, keyframe_fn):
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    action = bpy.data.actions.new(name=action_name)
    arm_obj.animation_data.action = action
    slot = None
    if hasattr(action, "slots"):
        slot = action.slots[0] if len(action.slots) > 0 else action.slots.new(id_type="OBJECT", name=arm_obj.name)
        arm_obj.animation_data.action_slot = slot

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")

    keyframe_fn(arm_obj, end_frame)

    bpy.ops.object.mode_set(mode="OBJECT")

    track = arm_obj.animation_data.nla_tracks.new()
    track.name = action_name
    strip = track.strips.new(action_name, 1, action)
    if slot is not None and hasattr(strip, "action_slot"):
        strip.action_slot = slot
    track.mute = False
    arm_obj.animation_data.action = None
    return action


def assign_all_pose_tracks(arm_obj):
    def kf_idle(arm, _end):
        for frame, spine_x, chest_x, head_x in ((1, 0.0, 0.0, 0.0), (16, 0.025, 0.015, -0.02), (31, 0.0, 0.0, 0.0), (46, -0.018, -0.012, 0.018), (60, 0.0, 0.0, 0.0)):
            hips = arm.pose.bones["Hips"]
            hips.location = (0.0, 0.0, 0.0)
            hips.keyframe_insert("location", frame=frame)
            hips.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            hips.keyframe_insert("rotation_euler", frame=frame)

            arm.pose.bones["Spine"].rotation_euler = Euler((spine_x, 0.0, 0.0), "XYZ")
            arm.pose.bones["Spine"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Chest"].rotation_euler = Euler((chest_x, 0.0, 0.0), "XYZ")
            arm.pose.bones["Chest"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Head"].rotation_euler = Euler((head_x, 0.0, 0.0), "XYZ")
            arm.pose.bones["Head"].keyframe_insert("rotation_euler", frame=frame)

            sway = spine_x * 0.65
            for side, sign in (("L", -1.0), ("R", 1.0)):
                arm.pose.bones[f"UpperArm.{side}"].rotation_euler = Euler((-1.08 - sway, 0.0, 0.0), "XYZ")
                arm.pose.bones[f"UpperArm.{side}"].keyframe_insert("rotation_euler", frame=frame)
                arm.pose.bones[f"LowerArm.{side}"].rotation_euler = Euler((0.0, 0.0, sign * 0.16), "XYZ")
                arm.pose.bones[f"LowerArm.{side}"].keyframe_insert("rotation_euler", frame=frame)
                arm.pose.bones[f"UpperLeg.{side}"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
                arm.pose.bones[f"UpperLeg.{side}"].keyframe_insert("rotation_euler", frame=frame)
                arm.pose.bones[f"LowerLeg.{side}"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
                arm.pose.bones[f"LowerLeg.{side}"].keyframe_insert("rotation_euler", frame=frame)

    def kf_walk(arm, _end):
        # 40-frame looping walk cycle (negative UpperLeg X = forward, positive LowerLeg X = natural knee bend).
        frames = [
            (
                1,
                (0.0, -0.025, 0.0), (0.04, 0.08, 0.0), (0.02, -0.10, 0.0),
                (-0.38, 0.0, 0.0), (0.10, 0.0, 0.0), (0.16, 0.0, 0.0),
                (0.34, 0.0, 0.0), (0.26, 0.0, 0.0), (-0.26, 0.0, 0.0),
                (-1.22, 0.34, 0.14), (0.0, 0.0, -0.18),
                (-1.22, 0.32, 0.18), (0.0, 0.0, 0.34),
            ),
            (
                11,
                (0.0, 0.015, 0.0), (0.04, 0.0, 0.0), (0.02, 0.0, 0.0),
                (-0.02, 0.0, 0.0), (0.04, 0.0, 0.0), (-0.02, 0.0, 0.0),
                (-0.34, 0.0, 0.0), (0.64, 0.0, 0.0), (-0.12, 0.0, 0.0),
                (-1.22, 0.0, 0.0), (0.0, 0.0, -0.20),
                (-1.22, 0.0, 0.0), (0.0, 0.0, 0.20),
            ),
            (
                21,
                (0.0, -0.025, 0.0), (0.04, -0.08, 0.0), (0.02, 0.10, 0.0),
                (0.34, 0.0, 0.0), (0.26, 0.0, 0.0), (-0.26, 0.0, 0.0),
                (-0.38, 0.0, 0.0), (0.10, 0.0, 0.0), (0.16, 0.0, 0.0),
                (-1.22, -0.32, -0.18), (0.0, 0.0, -0.34),
                (-1.22, -0.34, -0.14), (0.0, 0.0, 0.18),
            ),
            (
                31,
                (0.0, 0.015, 0.0), (0.04, 0.0, 0.0), (0.02, 0.0, 0.0),
                (-0.34, 0.0, 0.0), (0.64, 0.0, 0.0), (-0.12, 0.0, 0.0),
                (-0.02, 0.0, 0.0), (0.04, 0.0, 0.0), (-0.02, 0.0, 0.0),
                (-1.22, 0.0, 0.0), (0.0, 0.0, -0.20),
                (-1.22, 0.0, 0.0), (0.0, 0.0, 0.20),
            ),
            (
                40,
                (0.0, -0.025, 0.0), (0.04, 0.08, 0.0), (0.02, -0.10, 0.0),
                (-0.38, 0.0, 0.0), (0.10, 0.0, 0.0), (0.16, 0.0, 0.0),
                (0.34, 0.0, 0.0), (0.26, 0.0, 0.0), (-0.26, 0.0, 0.0),
                (-1.22, 0.34, 0.14), (0.0, 0.0, -0.18),
                (-1.22, 0.32, 0.18), (0.0, 0.0, 0.34),
            ),
        ]
        for frame, hips_loc, hips_rot, chest_rot, ul_l, ll_l, ft_l, ul_r, ll_r, ft_r, ua_l, la_l, ua_r, la_r in frames:
            hips = arm.pose.bones["Hips"]
            hips.location = hips_loc
            hips.keyframe_insert("location", frame=frame)
            hips.rotation_euler = Euler(hips_rot, "XYZ")
            hips.keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Chest"].rotation_euler = Euler(chest_rot, "XYZ")
            arm.pose.bones["Chest"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperLeg.L"].rotation_euler = Euler(ul_l, "XYZ")
            arm.pose.bones["UpperLeg.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerLeg.L"].rotation_euler = Euler(ll_l, "XYZ")
            arm.pose.bones["LowerLeg.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Foot.L"].rotation_euler = Euler(ft_l, "XYZ")
            arm.pose.bones["Foot.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperLeg.R"].rotation_euler = Euler(ul_r, "XYZ")
            arm.pose.bones["UpperLeg.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerLeg.R"].rotation_euler = Euler(ll_r, "XYZ")
            arm.pose.bones["LowerLeg.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Foot.R"].rotation_euler = Euler(ft_r, "XYZ")
            arm.pose.bones["Foot.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperArm.L"].rotation_euler = Euler(ua_l, "XYZ")
            arm.pose.bones["UpperArm.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerArm.L"].rotation_euler = Euler(la_l, "XYZ")
            arm.pose.bones["LowerArm.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperArm.R"].rotation_euler = Euler(ua_r, "XYZ")
            arm.pose.bones["UpperArm.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerArm.R"].rotation_euler = Euler(la_r, "XYZ")
            arm.pose.bones["LowerArm.R"].keyframe_insert("rotation_euler", frame=frame)

    def kf_neutral(arm, _end):
        for frame in (1, 2):
            arm.pose.bones["Hips"].location = (0.0, 0.0, 0.0)
            arm.pose.bones["Hips"].keyframe_insert("location", frame=frame)
            arm.pose.bones["Hips"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            arm.pose.bones["Hips"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Spine"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            arm.pose.bones["Spine"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Chest"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            arm.pose.bones["Chest"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Head"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            arm.pose.bones["Head"].keyframe_insert("rotation_euler", frame=frame)
            for side, sign in (("L", -1.0), ("R", 1.0)):
                arm.pose.bones[f"UpperArm.{side}"].rotation_euler = Euler((-1.20, 0.0, 0.0), "XYZ")
                arm.pose.bones[f"UpperArm.{side}"].keyframe_insert("rotation_euler", frame=frame)
                arm.pose.bones[f"LowerArm.{side}"].rotation_euler = Euler((0.0, 0.0, sign * 0.08), "XYZ")
                arm.pose.bones[f"LowerArm.{side}"].keyframe_insert("rotation_euler", frame=frame)

    def kf_combat(arm, _end):
        # Grounded forward-facing athletic guard with uncrossed legs and forearms raised in front of torso.
        for frame in (1, 2):
            hips = arm.pose.bones["Hips"]
            hips.location = (0.0, -0.04, 0.0)
            hips.keyframe_insert("location", frame=frame)
            hips.rotation_euler = Euler((0.08, -0.24, 0.0), "XYZ")
            hips.keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Spine"].rotation_euler = Euler((0.08, 0.14, 0.0), "XYZ")
            arm.pose.bones["Spine"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Chest"].rotation_euler = Euler((0.06, 0.12, 0.0), "XYZ")
            arm.pose.bones["Chest"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Head"].rotation_euler = Euler((-0.18, 0.0, 0.0), "XYZ")
            arm.pose.bones["Head"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperLeg.L"].rotation_euler = Euler((-0.44, 0.0, -0.12), "XYZ")
            arm.pose.bones["UpperLeg.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerLeg.L"].rotation_euler = Euler((0.52, 0.0, 0.0), "XYZ")
            arm.pose.bones["LowerLeg.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Foot.L"].rotation_euler = Euler((-0.16, 0.0, 0.0), "XYZ")
            arm.pose.bones["Foot.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperLeg.R"].rotation_euler = Euler((0.22, 0.0, 0.14), "XYZ")
            arm.pose.bones["UpperLeg.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerLeg.R"].rotation_euler = Euler((0.24, 0.0, 0.0), "XYZ")
            arm.pose.bones["LowerLeg.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Foot.R"].rotation_euler = Euler((-0.34, 0.0, 0.0), "XYZ")
            arm.pose.bones["Foot.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperArm.L"].rotation_euler = Euler((-0.82, -0.45, -0.68), "XYZ")
            arm.pose.bones["UpperArm.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerArm.L"].rotation_euler = Euler((0.38, 0.0, -1.25), "XYZ")
            arm.pose.bones["LowerArm.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperArm.R"].rotation_euler = Euler((-0.98, 0.42, 0.55), "XYZ")
            arm.pose.bones["UpperArm.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerArm.R"].rotation_euler = Euler((0.28, 0.0, 1.15), "XYZ")
            arm.pose.bones["LowerArm.R"].keyframe_insert("rotation_euler", frame=frame)

    def kf_seated(arm, _end):
        # Upright seated pose: thighs strictly forward (-1.50), shins straight down (+1.46), soles near Y=0.
        for frame in (1, 2):
            hips = arm.pose.bones["Hips"]
            hips.location = (0.0, -0.39, 0.0)
            hips.keyframe_insert("location", frame=frame)
            hips.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            hips.keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Spine"].rotation_euler = Euler((0.05, 0.0, 0.0), "XYZ")
            arm.pose.bones["Spine"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Chest"].rotation_euler = Euler((0.04, 0.0, 0.0), "XYZ")
            arm.pose.bones["Chest"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Head"].rotation_euler = Euler((-0.06, 0.0, 0.0), "XYZ")
            arm.pose.bones["Head"].keyframe_insert("rotation_euler", frame=frame)
            for side, sign in (("L", -1.0), ("R", 1.0)):
                arm.pose.bones[f"UpperLeg.{side}"].rotation_euler = Euler((-1.50, 0.0, sign * 0.07), "XYZ")
                arm.pose.bones[f"UpperLeg.{side}"].keyframe_insert("rotation_euler", frame=frame)
                arm.pose.bones[f"LowerLeg.{side}"].rotation_euler = Euler((1.46, 0.0, 0.0), "XYZ")
                arm.pose.bones[f"LowerLeg.{side}"].keyframe_insert("rotation_euler", frame=frame)
                arm.pose.bones[f"Foot.{side}"].rotation_euler = Euler((0.04, 0.0, 0.0), "XYZ")
                arm.pose.bones[f"Foot.{side}"].keyframe_insert("rotation_euler", frame=frame)
                arm.pose.bones[f"UpperArm.{side}"].rotation_euler = Euler((-1.22, sign * 0.26, sign * 0.10), "XYZ")
                arm.pose.bones[f"UpperArm.{side}"].keyframe_insert("rotation_euler", frame=frame)
                arm.pose.bones[f"LowerArm.{side}"].rotation_euler = Euler((-0.18, 0.0, sign * 0.88), "XYZ")
                arm.pose.bones[f"LowerArm.{side}"].keyframe_insert("rotation_euler", frame=frame)

    def kf_prone(arm, _end):
        # Relaxed unconscious pose resting close to the floor with flattened feet and Hand.R blade horizontal.
        for frame in (1, 2):
            hips = arm.pose.bones["Hips"]
            hips.location = (0.0, -0.76, 0.0)
            hips.keyframe_insert("location", frame=frame)
            hips.rotation_euler = Euler((1.58, 0.0, 0.0), "XYZ")
            hips.keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Spine"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            arm.pose.bones["Spine"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Chest"].rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            arm.pose.bones["Chest"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Neck"].rotation_euler = Euler((0.0, 0.30, 0.0), "XYZ")
            arm.pose.bones["Neck"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Head"].rotation_euler = Euler((0.0, 0.55, 0.0), "XYZ")
            arm.pose.bones["Head"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperLeg.L"].rotation_euler = Euler((0.02, 0.0, -0.10), "XYZ")
            arm.pose.bones["UpperLeg.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerLeg.L"].rotation_euler = Euler((0.08, 0.0, 0.0), "XYZ")
            arm.pose.bones["LowerLeg.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Foot.L"].rotation_euler = Euler((1.18, 0.0, 0.0), "XYZ")
            arm.pose.bones["Foot.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperLeg.R"].rotation_euler = Euler((-0.06, 0.0, 0.18), "XYZ")
            arm.pose.bones["UpperLeg.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerLeg.R"].rotation_euler = Euler((0.24, 0.0, 0.0), "XYZ")
            arm.pose.bones["LowerLeg.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Foot.R"].rotation_euler = Euler((1.18, 0.0, 0.0), "XYZ")
            arm.pose.bones["Foot.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperArm.L"].rotation_euler = Euler((0.35, 0.0, 0.06), "XYZ")
            arm.pose.bones["UpperArm.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerArm.L"].rotation_euler = Euler((0.55, 0.0, -0.02), "XYZ")
            arm.pose.bones["LowerArm.L"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["UpperArm.R"].rotation_euler = Euler((-1.05, 0.0, -0.06), "XYZ")
            arm.pose.bones["UpperArm.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["LowerArm.R"].rotation_euler = Euler((0.22, 0.0, -0.02), "XYZ")
            arm.pose.bones["LowerArm.R"].keyframe_insert("rotation_euler", frame=frame)
            arm.pose.bones["Hand.R"].rotation_euler = Euler((0.0, 1.57, 0.0), "XYZ")
            arm.pose.bones["Hand.R"].keyframe_insert("rotation_euler", frame=frame)

    add_pose_track(arm_obj, "Idle", 60, kf_idle)
    add_pose_track(arm_obj, "Walk", 40, kf_walk)
    add_pose_track(arm_obj, "Neutral", 2, kf_neutral)
    add_pose_track(arm_obj, "Combat", 2, kf_combat)
    add_pose_track(arm_obj, "Seated", 2, kf_seated)
    add_pose_track(arm_obj, "Prone", 2, kf_prone)


# ---------- Mesh helpers ----------
def build_mesh_from_parts(name, parts, material, smooth_shading=True):
    all_verts, all_faces, all_uvs, all_weights = [], [], [], []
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

    uv_layer = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        for loop_idx in poly.loop_indices:
            uv_layer.data[loop_idx].uv = all_uvs[mesh.loops[loop_idx].vertex_index]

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
        (cx - hx, cy - hy, cz - hz), (cx + hx, cy - hy, cz - hz),
        (cx + hx, cy + hy, cz - hz), (cx - hx, cy + hy, cz - hz),
        (cx - hx, cy - hy, cz + hz), (cx + hx, cy - hy, cz + hz),
        (cx + hx, cy + hy, cz + hz), (cx - hx, cy + hy, cz + hz),
    ]
    faces = [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7), (3, 2, 1, 0)]
    u0, v0, u1, v1 = uv_rect
    uvs = [(u0, v0), (u1, v0), (u1, v0), (u0, v0), (u0, v1), (u1, v1), (u1, v1), (u0, v1)]
    return (verts, faces, uvs, [weights] * len(verts))


def make_tube_z_part(rings, weights_per_ring, sides=8, close_bottom=False, close_top=False, u_min=0.0, u_max=1.0):
    verts, uvs, weights, faces = [], [], [], []
    stride = sides + 1
    for r_idx, (z, rx, ry, cx, cy, v_coord) in enumerate(rings):
        w = weights_per_ring[r_idx]
        for s in range(stride):
            ang = (math.pi / 2.0) + (2.0 * math.pi * s) / sides
            verts.append((cx + math.cos(ang) * rx, cy + math.sin(ang) * ry, z))
            uvs.append((u_min + (u_max - u_min) * (s / sides), v_coord))
            weights.append(w)
    for r_idx in range(len(rings) - 1):
        b0, b1 = r_idx * stride, (r_idx + 1) * stride
        for s in range(sides):
            faces.append((b0 + s, b0 + s + 1, b1 + s + 1, b1 + s))
    if close_bottom:
        faces.append(tuple(reversed(range(sides))))
    if close_top:
        tb = (len(rings) - 1) * stride
        faces.append(tuple(tb + s for s in range(sides)))
    return (verts, faces, uvs, weights)


def make_tube_x_part(rings, weights_per_ring, sides=8, close_start=False, close_end=False, u_range=(0.04, 0.22)):
    verts, uvs, weights, faces = [], [], [], []
    stride = sides + 1
    u0, u1 = u_range
    x_inc = rings[-1][0] > rings[0][0]
    for r_idx, (x, ry, rz, cy, cz, v_coord) in enumerate(rings):
        w = weights_per_ring[r_idx]
        for s in range(stride):
            ang = (2.0 * math.pi * s) / sides
            verts.append((x, cy + math.cos(ang) * ry, cz + math.sin(ang) * rz))
            uvs.append((u0 + (u1 - u0) * (s / sides), v_coord))
            weights.append(w)
    for r_idx in range(len(rings) - 1):
        b0, b1 = r_idx * stride, (r_idx + 1) * stride
        for s in range(sides):
            faces.append((b0 + s, b1 + s, b1 + s + 1, b0 + s + 1) if x_inc else (b0 + s, b0 + s + 1, b1 + s + 1, b1 + s))
    if close_start:
        cap = list(range(sides))
        faces.append(tuple(cap if x_inc else reversed(cap)))
    if close_end:
        eb = (len(rings) - 1) * stride
        cap = [eb + s for s in range(sides)]
        faces.append(tuple(reversed(cap) if x_inc else cap))
    return (verts, faces, uvs, weights)


# ---------- Segment builders ----------
def build_silhouette_neck_parts(sil):
    p = SILHOUETTE_PARAMS[sil]
    nr = p["neck_r"]
    return [make_tube_z_part(
        rings=[
            (1.47, nr, nr * 0.92, 0.0, 0.0, 0.15),
            (1.545, nr * 0.96, nr * 0.90, 0.0, 0.0, 0.85),
        ],
        weights_per_ring=[{"Neck": 0.65, "Chest": 0.35}, {"Neck": 1.0}],
        sides=8,
        close_bottom=True,
        close_top=True,
    )]


def build_head_parts(sil, style):
    p = SILHOUETTE_PARAMS[sil]
    sx, sy, sz = p["head_scale"]
    top_z = p["head_top_z"]
    if style == "angular":
        sides = 6
        jaw_mul, cheek_mul = 0.86, 1.04
    elif style == "round":
        sides = 10
        jaw_mul, cheek_mul = 1.08, 1.08
    else:
        sides = 8
        jaw_mul, cheek_mul = 1.00, 1.00

    # UV maps vertically so face layers align with v=0.36..0.68 (y=20..42 on 64x64 PNG).
    return [make_tube_z_part(
        rings=[
            (1.535, 0.070 * sx * jaw_mul, 0.076 * sy * jaw_mul, 0.0, -0.01, 0.06),
            (1.585, 0.098 * sx * cheek_mul, 0.106 * sy * cheek_mul, 0.0, -0.015, 0.36),
            (1.640, 0.103 * sx * cheek_mul, 0.109 * sy * cheek_mul, 0.0, -0.012, 0.58),
            (1.680, 0.096 * sx, 0.102 * sy, 0.0, -0.006, 0.72),
            (top_z - 0.022 * sz, 0.076 * sx, 0.082 * sy, 0.0, 0.0, 0.88),
            (top_z, 0.036 * sx, 0.040 * sy, 0.0, 0.0, 0.96),
        ],
        weights_per_ring=[{"Head": 1.0}] * 6,
        sides=sides,
        close_bottom=True,
        close_top=True,
    )]


def build_upper_parts(sil, variant):
    p = SILHOUETTE_PARAMS[sil]
    bulge = {
        "jacket": 0.010, "tactical": 0.016, "tunic": 0.008,
        "gambeson": 0.018, "cyber_coat": 0.014, "hoodie": 0.014,
    }[variant]
    parts = [make_tube_z_part(
        rings=[
            (0.95, p["waist_hw"] + 0.022 + bulge * 0.5, p["waist_hd"] + 0.022 + bulge * 0.5, 0.0, 0.0, 0.05),
            (1.06, p["waist_hw"] + 0.012 + bulge * 0.6, p["waist_hd"] + 0.012 + bulge * 0.6, 0.0, 0.0, 0.22),
            (1.24, p["chest_hw"] + bulge, p["chest_hd"] + bulge, 0.0, 0.0, 0.55),
            (1.42, p["shoulder_hw"] + bulge * 0.8, p["chest_hd"] * 0.94 + bulge * 0.6, 0.0, 0.0, 0.85),
            (1.49, 0.072 if sil == "body_a" else 0.064, 0.068 if sil == "body_a" else 0.060, 0.0, 0.0, 0.97),
        ],
        weights_per_ring=[
            {"Hips": 0.75, "Spine": 0.25}, {"Hips": 0.25, "Spine": 0.75},
            {"Spine": 0.30, "Chest": 0.70}, {"Chest": 1.0}, {"Chest": 0.50, "Neck": 0.50},
        ],
        sides=8, close_bottom=True, close_top=True,
    )]

    ar = p["arm_r"] + bulge * 0.45
    sleeve_len = 0.66
    for side, sign in (("L", 1.0), ("R", -1.0)):
        parts.append(make_tube_x_part(
            rings=[
                (sign * 0.155, ar * 1.18, ar * 1.18, 0.0, 1.41, 0.82),
                (sign * 0.26, ar * 1.08, ar * 1.08, 0.0, 1.42, 0.66),
                (sign * 0.43, ar * 0.96, ar * 0.96, 0.0, 1.42, 0.42),
                (sign * sleeve_len, ar * 0.86, ar * 0.86, 0.0, 1.42, 0.08),
            ],
            weights_per_ring=[
                {"Chest": 0.90, f"UpperArm.{side}": 0.10},
                {f"UpperArm.{side}": 1.0},
                {f"UpperArm.{side}": 0.50, f"LowerArm.{side}": 0.50},
                {f"LowerArm.{side}": 1.0},
            ],
            sides=6, close_start=True, close_end=True, u_range=(0.04, 0.18),
        ))

    if variant in ("tactical", "gambeson"):
        for side, sign in (("L", 1.0), ("R", -1.0)):
            parts.append(make_box_part(
                center=(sign * (p["shoulder_hw"] + 0.025), 0.0, 1.445),
                half_size=(0.052, 0.068, 0.040),
                weights={"Chest": 0.65, f"UpperArm.{side}": 0.35},
                uv_rect=(0.04, 0.45, 0.20, 0.80),
            ))
    elif variant == "cyber_coat":
        parts.append(make_box_part(
            center=(0.0, 0.05, 1.505),
            half_size=(0.115, 0.055, 0.045),
            weights={"Chest": 0.60, "Neck": 0.40},
            uv_rect=(0.05, 0.90, 0.95, 0.98),
        ))
    elif variant == "hoodie":
        parts.append(make_box_part(
            center=(0.0, 0.095, 1.475),
            half_size=(0.105, 0.048, 0.052),
            weights={"Chest": 0.80, "Neck": 0.20},
            uv_rect=(0.05, 0.85, 0.95, 0.98),
        ))
    return parts


def build_lower_parts(sil, variant):
    p = SILHOUETTE_PARAMS[sil]
    bulge = 0.012 if variant in ("tactical", "cyber_cargo", "greaves_pants") else 0.005
    parts = [make_tube_z_part(
        rings=[
            (0.80, p["hips_hw"] * 0.62, p["hips_hd"] * 0.78, 0.0, 0.0, 0.68),
            (0.88, p["hips_hw"] + bulge * 0.5, p["hips_hd"] + bulge * 0.5, 0.0, 0.0, 0.80),
            (0.99, p["waist_hw"] + 0.004, p["waist_hd"] + 0.004, 0.0, 0.0, 0.96),
        ],
        weights_per_ring=[{"Hips": 1.0}] * 3,
        sides=8, close_bottom=True, close_top=True,
    )]

    for side, sign in (("L", 1.0), ("R", -1.0)):
        cx = sign * 0.10
        tr = p["thigh_r"] + bulge * 0.4
        cr = p["calf_r"] + bulge * 0.4
        # Stops cleanly at ankle Z = 0.14m (feet boots cover up to 0.16m).
        parts.append(make_tube_z_part(
            rings=[
                (0.14, cr * 0.98, cr * 1.04, cx, 0.0, 0.16),
                (0.46, cr * 1.06, cr * 1.08, cx, 0.0, 0.46),
                (0.50, tr * 0.96, tr * 0.98, cx, 0.0, 0.52),
                (0.90, tr * 1.06, tr * 1.08, cx, 0.0, 0.78),
            ],
            weights_per_ring=[
                {f"LowerLeg.{side}": 1.0},
                {f"LowerLeg.{side}": 0.80, f"UpperLeg.{side}": 0.20},
                {f"LowerLeg.{side}": 0.25, f"UpperLeg.{side}": 0.75},
                {f"UpperLeg.{side}": 0.72, "Hips": 0.28},
            ],
            sides=6, close_bottom=True, close_top=True,
        ))

        if variant in ("tactical", "greaves_pants"):
            parts.append(make_box_part(
                center=(cx, -(cr * 1.05), 0.48),
                half_size=(cr * 0.72, 0.025, 0.056),
                weights={f"LowerLeg.{side}": 0.55, f"UpperLeg.{side}": 0.45},
                uv_rect=(0.2, 0.38, 0.42, 0.56),
            ))
        elif variant == "cyber_cargo":
            parts.append(make_box_part(
                center=(cx + sign * (tr * 0.95), 0.0, 0.68),
                half_size=(0.024, 0.052, 0.068),
                weights={f"UpperLeg.{side}": 1.0},
                uv_rect=(0.15, 0.45, 0.45, 0.65),
            ))
    return parts


def build_hands_parts(sil, variant):
    p = SILHOUETTE_PARAMS[sil]
    hr = p["arm_r"] * (0.86 if variant == "bare" else 0.96 if variant != "gauntlets" else 1.08)
    parts = []
    for side, sign in (("L", 1.0), ("R", -1.0)):
        parts.append(make_box_part(
            center=(sign * 0.705, -0.005, 1.415),
            half_size=(0.055, hr * 0.96, hr * 0.80),
            weights={f"Hand.{side}": 0.85, f"LowerArm.{side}": 0.15},
            uv_rect=(0.15, 0.15, 0.85, 0.85),
        ))
        if variant in ("gauntlets", "cyber_gloves"):
            parts.append(make_box_part(
                center=(sign * 0.655, 0.0, 1.42),
                half_size=(0.025, hr * 1.12, hr * 1.05),
                weights={f"LowerArm.{side}": 0.75, f"Hand.{side}": 0.25},
                uv_rect=(0.1, 0.1, 0.9, 0.45),
            ))
    return parts


def build_feet_parts(sil, variant):
    p = SILHOUETTE_PARAMS[sil]
    cr = p["calf_r"] + (0.012 if variant in ("boots_medieval", "boots_cyber") else 0.006)
    parts = []
    for side, sign in (("L", 1.0), ("R", -1.0)):
        cx = sign * 0.10
        # Cuff covers ankle up to Z = 0.16m (lower legs stop at 0.14m).
        parts.append(make_tube_z_part(
            rings=[
                (0.06, cr * 1.02, cr * 1.06, cx, 0.0, 0.25),
                (0.16, cr * 1.08, cr * 1.12, cx, 0.0, 0.88),
            ],
            weights_per_ring=[{f"Foot.{side}": 0.7, f"LowerLeg.{side}": 0.3}, {f"LowerLeg.{side}": 1.0}],
            sides=6, close_bottom=True, close_top=True,
        ))
        # Flat sole rests strictly at Z = 0.00m.
        parts.append(make_box_part(
            center=(cx, -0.055, 0.045),
            half_size=(cr * 1.02, 0.118, 0.045),
            weights={f"Foot.{side}": 1.0},
            uv_rect=(0.1, 0.05, 0.9, 0.95),
        ))
    return parts


# ---------- Rigid accessory builders (relative to attach bone origin) ----------
def build_accessory_parts(acc_id):
    if acc_id == "hair_short":
        return [
            make_box_part((0.0, 0.01, 0.175), (0.108, 0.112, 0.055), {}),
            make_box_part((0.0, 0.065, 0.105), (0.104, 0.055, 0.072), {}),
            make_box_part((0.0, -0.095, 0.148), (0.098, 0.025, 0.032), {}),
        ]
    if acc_id == "hair_ponytail":
        return [
            make_box_part((0.0, 0.01, 0.175), (0.108, 0.112, 0.055), {}),
            make_box_part((0.0, 0.075, 0.115), (0.100, 0.048, 0.068), {}),
            make_box_part((0.0, 0.145, 0.055), (0.042, 0.042, 0.125), {}),
        ]
    if acc_id == "hair_bob":
        return [
            make_box_part((0.0, 0.01, 0.175), (0.112, 0.116, 0.055), {}),
            make_box_part((0.0, 0.070, 0.085), (0.112, 0.052, 0.095), {}),
            make_box_part((-0.102, 0.0, 0.085), (0.024, 0.092, 0.090), {}),
            make_box_part((0.102, 0.0, 0.085), (0.024, 0.092, 0.090), {}),
        ]
    if acc_id == "hair_mohawk":
        return [
            make_box_part((0.0, 0.01, 0.215), (0.032, 0.118, 0.072), {}),
            make_box_part((0.0, 0.095, 0.135), (0.028, 0.042, 0.068), {}),
        ]
    if acc_id == "cap":
        return [
            make_box_part((0.0, 0.005, 0.205), (0.114, 0.118, 0.048), {}),
            make_box_part((0.0, -0.145, 0.168), (0.098, 0.075, 0.014), {}, (0.1, 0.15, 0.9, 0.3)),
        ]
    if acc_id == "fedora":
        return [
            make_box_part((0.0, 0.0, 0.195), (0.162, 0.168, 0.014), {}, (0.1, 0.1, 0.9, 0.25)),
            make_box_part((0.0, 0.0, 0.245), (0.106, 0.114, 0.052), {}),
        ]
    if acc_id == "helmet_medieval":
        return [
            make_box_part((0.0, 0.0, 0.125), (0.124, 0.130, 0.122), {}),
            make_box_part((0.0, 0.01, 0.255), (0.022, 0.118, 0.032), {}),
        ]
    if acc_id == "visor_cyber":
        return [
            make_box_part((0.0, 0.0, 0.185), (0.118, 0.122, 0.026), {}),
            make_box_part((0.0, -0.118, 0.175), (0.108, 0.022, 0.034), {}, (0.1, 0.45, 0.9, 0.65)),
        ]
    if acc_id == "glasses":
        return [
            make_box_part((-0.048, -0.118, 0.102), (0.034, 0.010, 0.022), {}, (0.2, 0.35, 0.8, 0.65)),
            make_box_part((0.048, -0.118, 0.102), (0.034, 0.010, 0.022), {}, (0.2, 0.35, 0.8, 0.65)),
            make_box_part((0.0, -0.118, 0.104), (0.018, 0.008, 0.008), {}, (0.05, 0.05, 0.2, 0.2)),
        ]
    if acc_id == "mask_tactical":
        return [
            make_box_part((0.0, -0.106, 0.048), (0.088, 0.034, 0.046), {}),
            make_box_part((-0.055, -0.128, 0.042), (0.022, 0.018, 0.024), {}, (0.1, 0.2, 0.4, 0.4)),
            make_box_part((0.055, -0.128, 0.042), (0.022, 0.018, 0.024), {}, (0.1, 0.2, 0.4, 0.4)),
        ]
    if acc_id == "visor_mono":
        return [
            make_box_part((-0.044, -0.118, 0.102), (0.044, 0.016, 0.024), {}, (0.2, 0.4, 0.8, 0.6)),
            make_box_part((-0.098, -0.055, 0.102), (0.014, 0.068, 0.016), {}, (0.05, 0.05, 0.2, 0.2)),
        ]
    if acc_id == "backpack":
        return [
            make_box_part((0.0, 0.185, 0.08), (0.132, 0.072, 0.165), {}),
            make_box_part((0.0, 0.258, 0.02), (0.092, 0.024, 0.076), {}, (0.2, 0.2, 0.8, 0.6)),
        ]
    if acc_id == "cape":
        return [
            make_box_part((0.0, 0.04, 0.21), (0.215, 0.125, 0.028), {}, (0.1, 0.88, 0.9, 0.98)),
            make_box_part((0.0, 0.165, -0.22), (0.215, 0.018, 0.44), {}, (0.1, 0.05, 0.9, 0.82)),
        ]
    if acc_id == "cyber_pack":
        return [
            make_box_part((0.0, 0.175, 0.09), (0.128, 0.064, 0.155), {}),
            make_box_part((-0.085, 0.195, 0.265), (0.014, 0.014, 0.085), {}, (0.1, 0.5, 0.9, 0.6)),
            make_box_part((0.085, 0.195, 0.265), (0.014, 0.014, 0.085), {}, (0.1, 0.5, 0.9, 0.6)),
        ]
    if acc_id == "flashlight":
        return [
            make_box_part((-0.055, -0.065, -0.01), (0.022, 0.105, 0.022), {}, (0.2, 0.35, 0.8, 0.85)),
            make_box_part((-0.055, -0.172, -0.01), (0.032, 0.026, 0.032), {}, (0.2, 0.82, 0.8, 0.98)),
        ]
    if acc_id == "sword":
        return [
            make_box_part((-0.055, -0.04, 0.0), (0.016, 0.085, 0.016), {}, (0.3, 0.1, 0.7, 0.3)),
            make_box_part((-0.055, -0.125, 0.0), (0.082, 0.016, 0.020), {}, (0.3, 0.32, 0.7, 0.4)),
            make_box_part((-0.055, -0.44, 0.0), (0.026, 0.31, 0.009), {}, (0.2, 0.55, 0.8, 0.95)),
        ]
    if acc_id == "data_pad":
        return [
            make_box_part((-0.065, -0.085, -0.01), (0.072, 0.095, 0.014), {}, (0.15, 0.15, 0.85, 0.85)),
        ]
    raise ValueError(f"Unknown accessory: {acc_id}")


def parent_mesh_to_armature(mesh_obj, arm_obj):
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj


def export_selected_glb(filepath, objs, export_animations=False):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]

    kwargs = dict(
        filepath=filepath,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=False,
        export_animations=export_animations,
        export_force_sampling=export_animations,
        export_all_influences=True,
        export_def_bones=False,
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
    )
    if export_animations:
        kwargs["export_animation_mode"] = "NLA_TRACKS"
        kwargs["export_nla_strips"] = True
    bpy.ops.export_scene.gltf(**kwargs)


def export_rig_base(tex_path):
    clear_scene()
    arm_obj = create_canonical_armature()
    assign_all_pose_tracks(arm_obj)

    mat = create_material("RigAnchorMat", tex_path)
    anchor_obj = build_mesh_from_parts("RigAnchor", [make_box_part((0.0, 0.0, 0.002), (0.001, 0.001, 0.001), {"Root": 1.0})], mat, smooth_shading=False)
    parent_mesh_to_armature(anchor_obj, arm_obj)

    out_path = os.path.join(MODELS_DIR, "humanoid_rig_base.glb")
    export_selected_glb(out_path, [arm_obj, anchor_obj], export_animations=True)
    print("[EXPORT] humanoid_rig_base.glb: 18 bones + 6 NLA tracks")


def export_deformable(filename, parts, tex_path, smooth=True):
    clear_scene()
    mat = create_material(os.path.splitext(filename)[0] + "_mat", tex_path)
    arm_obj = create_canonical_armature()
    mesh_obj = build_mesh_from_parts(os.path.splitext(filename)[0], parts, mat, smooth_shading=smooth)
    parent_mesh_to_armature(mesh_obj, arm_obj)
    tris = sum(len(poly.vertices) - 2 for poly in mesh_obj.data.polygons)
    export_selected_glb(os.path.join(MODELS_DIR, filename), [arm_obj, mesh_obj], export_animations=False)
    return tris


def export_rigid(filename, parts, tex_path):
    clear_scene()
    mat = create_material(os.path.splitext(filename)[0] + "_mat", tex_path)
    obj = build_mesh_from_parts(os.path.splitext(filename)[0], parts, mat, smooth_shading=False)
    tris = sum(len(poly.vertices) - 2 for poly in obj.data.polygons)
    export_selected_glb(os.path.join(MODELS_DIR, filename), [obj], export_animations=False)
    return tris


def write_pack_manifest_v2():
    both = ["body_a", "body_b"]
    assets = [
        {"id": "core.m0.silhouette.body_a", "displayNameKey": "asset.silhouette.body_a", "category": "CharacterSilhouette", "settingTags": ["urban", "contemporary", "horror", "paranormal", "medieval", "sci_fi"], "compatibleSilhouettes": ["body_a"], "modelRelativePath": "models/body_a_base.glb", "license": LICENSE, "author": AUTHOR},
        {"id": "core.m0.silhouette.body_b", "displayNameKey": "asset.silhouette.body_b", "category": "CharacterSilhouette", "settingTags": ["urban", "contemporary", "horror", "paranormal", "medieval", "sci_fi"], "compatibleSilhouettes": ["body_b"], "modelRelativePath": "models/body_b_base.glb", "license": LICENSE, "author": AUTHOR},
    ]

    for style, tags in (
        ("classic", ["urban", "medieval", "sci_fi"]),
        ("angular", ["sci_fi", "cyberpunk", "tactical"]),
        ("round", ["urban", "medieval", "fantasy"]),
    ):
        assets.append({
            "id": f"core.m1.head.{style}", "displayNameKey": f"asset.head.{style}", "category": "CharacterHead",
            "settingTags": tags, "compatibleSilhouettes": both,
            "modelPathsBySilhouette": {"body_a": f"models/head_{style}_body_a.glb", "body_b": f"models/head_{style}_body_b.glb"},
            "license": LICENSE, "author": AUTHOR,
        })

    for slot, names in (
        ("eyes", ("determined", "sharp", "wide", "tired")),
        ("eyebrows", ("neutral", "serious", "arched", "thick")),
        ("mouth", ("neutral", "smile", "stern", "open")),
        ("detail", ("beard", "scar", "makeup", "freckles")),
    ):
        prefix = "brows" if slot == "eyebrows" else slot
        for name in names:
            assets.append({
                "id": f"core.m1.face.{prefix}.{name}", "displayNameKey": f"asset.face.{prefix}.{name}",
                "category": "FaceLayer", "slot": slot, "settingTags": ["urban", "medieval", "sci_fi"],
                "textureRelativePath": f"textures/face/{prefix}_{name}.png", "license": LICENSE, "author": AUTHOR,
            })

    upper_defs = [
        ("core.m0.upper.jacket", "asset.upper.jacket", "jacket", ["urban", "contemporary", "horror", "paranormal"]),
        ("core.m0.upper.tactical", "asset.upper.tactical", "tactical", ["sci_fi", "tactical", "paranormal", "cyberpunk"]),
        ("core.m1.upper.tunic", "asset.upper.tunic", "tunic", ["medieval", "fantasy"]),
        ("core.m1.upper.gambeson", "asset.upper.gambeson", "gambeson", ["medieval", "fantasy"]),
        ("core.m1.upper.cyber_coat", "asset.upper.cyber_coat", "cyber_coat", ["sci_fi", "cyberpunk"]),
        ("core.m1.upper.hoodie", "asset.upper.hoodie", "hoodie", ["urban", "contemporary", "horror"]),
    ]
    for aid, key, fn, tags in upper_defs:
        assets.append({
            "id": aid, "displayNameKey": key, "category": "CharacterSegment", "slot": "upper",
            "settingTags": tags, "compatibleSilhouettes": both,
            "modelPathsBySilhouette": {"body_a": f"models/upper_{fn}_body_a.glb", "body_b": f"models/upper_{fn}_body_b.glb"},
            "license": LICENSE, "author": AUTHOR,
        })

    lower_defs = [
        ("core.m0.lower.jeans", "asset.lower.jeans", "jeans", ["urban", "contemporary", "horror", "paranormal"]),
        ("core.m0.lower.tactical", "asset.lower.tactical", "tactical", ["sci_fi", "tactical", "paranormal", "cyberpunk"]),
        ("core.m1.lower.medieval_trousers", "asset.lower.medieval_trousers", "medieval_trousers", ["medieval", "fantasy"]),
        ("core.m1.lower.greaves_pants", "asset.lower.greaves_pants", "greaves_pants", ["medieval", "fantasy"]),
        ("core.m1.lower.cyber_cargo", "asset.lower.cyber_cargo", "cyber_cargo", ["sci_fi", "cyberpunk"]),
    ]
    for aid, key, fn, tags in lower_defs:
        assets.append({
            "id": aid, "displayNameKey": key, "category": "CharacterSegment", "slot": "lower",
            "settingTags": tags, "compatibleSilhouettes": both,
            "modelPathsBySilhouette": {"body_a": f"models/lower_{fn}_body_a.glb", "body_b": f"models/lower_{fn}_body_b.glb"},
            "license": LICENSE, "author": AUTHOR,
        })

    hands_defs = [
        ("core.m1.hands.bare", "asset.hands.bare", "bare", ["urban", "medieval", "sci_fi", "fantasy", "contemporary", "cyberpunk"]),
        ("core.m1.hands.leather_gloves", "asset.hands.leather_gloves", "leather_gloves", ["urban", "medieval", "horror", "fantasy"]),
        ("core.m1.hands.gauntlets", "asset.hands.gauntlets", "gauntlets", ["medieval", "fantasy"]),
        ("core.m1.hands.cyber_gloves", "asset.hands.cyber_gloves", "cyber_gloves", ["sci_fi", "cyberpunk", "tactical"]),
    ]
    for aid, key, fn, tags in hands_defs:
        assets.append({
            "id": aid, "displayNameKey": key, "category": "CharacterSegment", "slot": "hands",
            "settingTags": tags, "compatibleSilhouettes": both,
            "modelPathsBySilhouette": {"body_a": f"models/hands_{fn}_body_a.glb", "body_b": f"models/hands_{fn}_body_b.glb"},
            "license": LICENSE, "author": AUTHOR,
        })

    feet_defs = [
        ("core.m1.feet.boots_urban", "asset.feet.boots_urban", "boots_urban", ["urban", "contemporary", "horror", "paranormal"]),
        ("core.m1.feet.boots_tactical", "asset.feet.boots_tactical", "boots_tactical", ["sci_fi", "tactical", "paranormal"]),
        ("core.m1.feet.boots_medieval", "asset.feet.boots_medieval", "boots_medieval", ["medieval", "fantasy"]),
        ("core.m1.feet.boots_cyber", "asset.feet.boots_cyber", "boots_cyber", ["sci_fi", "cyberpunk"]),
    ]
    for aid, key, fn, tags in feet_defs:
        assets.append({
            "id": aid, "displayNameKey": key, "category": "CharacterSegment", "slot": "feet",
            "settingTags": tags, "compatibleSilhouettes": both,
            "modelPathsBySilhouette": {"body_a": f"models/feet_{fn}_body_a.glb", "body_b": f"models/feet_{fn}_body_b.glb"},
            "license": LICENSE, "author": AUTHOR,
        })

    acc_defs = [
        ("core.m1.hair.short", "asset.hair.short", "hair", "Head", False, "acc_hair_short.glb", ["urban", "medieval", "sci_fi"]),
        ("core.m1.hair.ponytail", "asset.hair.ponytail", "hair", "Head", False, "acc_hair_ponytail.glb", ["urban", "medieval", "fantasy"]),
        ("core.m1.hair.bob", "asset.hair.bob", "hair", "Head", False, "acc_hair_bob.glb", ["urban", "contemporary", "cyberpunk"]),
        ("core.m1.hair.mohawk", "asset.hair.mohawk", "hair", "Head", False, "acc_hair_mohawk.glb", ["sci_fi", "cyberpunk", "horror"]),
        ("core.m0.acc.cap", "asset.acc.cap", "headwear", "Head", False, "acc_cap.glb", ["urban", "contemporary", "horror", "tactical"]),
        ("core.m1.headwear.fedora", "asset.headwear.fedora", "headwear", "Head", False, "acc_fedora.glb", ["urban", "horror", "paranormal"]),
        ("core.m1.headwear.helmet_medieval", "asset.headwear.helmet_medieval", "headwear", "Head", True, "acc_helmet_medieval.glb", ["medieval", "fantasy"]),
        ("core.m1.headwear.visor_cyber", "asset.headwear.visor_cyber", "headwear", "Head", False, "acc_visor_cyber.glb", ["sci_fi", "cyberpunk"]),
        ("core.m1.facewear.glasses", "asset.facewear.glasses", "facewear", "Head", False, "acc_glasses.glb", ["urban", "contemporary", "paranormal"]),
        ("core.m1.facewear.mask_tactical", "asset.facewear.mask_tactical", "facewear", "Head", False, "acc_mask_tactical.glb", ["sci_fi", "tactical", "horror"]),
        ("core.m1.facewear.visor_mono", "asset.facewear.visor_mono", "facewear", "Head", False, "acc_visor_mono.glb", ["sci_fi", "cyberpunk"]),
        ("core.m0.acc.backpack", "asset.acc.backpack", "back", "Chest", False, "acc_backpack.glb", ["urban", "contemporary", "horror", "paranormal", "tactical", "sci_fi"]),
        ("core.m1.back.cape", "asset.back.cape", "back", "Chest", False, "acc_cape.glb", ["medieval", "fantasy"]),
        ("core.m1.back.cyber_pack", "asset.back.cyber_pack", "back", "Chest", False, "acc_cyber_pack.glb", ["sci_fi", "cyberpunk"]),
        ("core.m1.hand.flashlight", "asset.hand.flashlight", "right_hand", "Hand.R", False, "acc_flashlight.glb", ["urban", "horror", "paranormal"]),
        ("core.m1.hand.sword", "asset.hand.sword", "right_hand", "Hand.R", False, "acc_sword.glb", ["medieval", "fantasy"]),
        ("core.m1.hand.data_pad", "asset.hand.data_pad", "right_hand", "Hand.R", False, "acc_data_pad.glb", ["sci_fi", "cyberpunk", "tactical"]),
    ]
    for aid, key, slot, bone, hides, glb, tags in acc_defs:
        assets.append({
            "id": aid, "displayNameKey": key, "category": "CharacterAccessory", "slot": slot,
            "attachBone": bone, "hidesHair": hides, "settingTags": tags, "compatibleSilhouettes": both,
            "modelRelativePath": f"models/{glb}", "license": LICENSE, "author": AUTHOR,
        })

    presets = [
        {
            "id": "preset.urban_investigator",
            "displayNameKey": "preset.urban_investigator",
            "settingTags": ["urban", "horror", "paranormal"],
            "templateAppearance": {
                "silhouetteId": "body_a", "heightScale": 1.0,
                "face": {"headId": "core.m1.head.classic", "eyesId": "core.m1.face.eyes.determined", "eyebrowsId": "core.m1.face.brows.serious", "mouthId": "core.m1.face.mouth.neutral", "detailId": "core.m1.face.detail.beard"},
                "upperPartId": "core.m0.upper.jacket", "lowerPartId": "core.m0.lower.jeans", "handsPartId": "core.m1.hands.bare", "feetPartId": "core.m1.feet.boots_urban",
                "activeAccessoryIds": ["core.m0.acc.backpack", "core.m1.facewear.glasses", "core.m1.hair.short", "core.m1.hand.flashlight", "core.m1.headwear.fedora"],
                "colors": {"skinHex": "#D4AD90", "eyesHex": "#3A2E26", "hairHex": "#3B281E", "upperHex": "#7A5236", "lowerHex": "#4A6588", "handsHex": "#5C4A3C", "feetHex": "#3C3028", "accessoryHex": "#5C5442"},
            },
        },
        {
            "id": "preset.medieval_adventurer",
            "displayNameKey": "preset.medieval_adventurer",
            "settingTags": ["medieval", "fantasy"],
            "templateAppearance": {
                "silhouetteId": "body_a", "heightScale": 1.03,
                "face": {"headId": "core.m1.head.classic", "eyesId": "core.m1.face.eyes.sharp", "eyebrowsId": "core.m1.face.brows.thick", "mouthId": "core.m1.face.mouth.stern", "detailId": "core.m1.face.detail.scar"},
                "upperPartId": "core.m1.upper.gambeson", "lowerPartId": "core.m1.lower.greaves_pants", "handsPartId": "core.m1.hands.gauntlets", "feetPartId": "core.m1.feet.boots_medieval",
                "activeAccessoryIds": ["core.m1.back.cape", "core.m1.hair.ponytail", "core.m1.hand.sword", "core.m1.headwear.helmet_medieval"],
                "colors": {"skinHex": "#C89B7B", "eyesHex": "#4B6E52", "hairHex": "#52321E", "upperHex": "#7E322C", "lowerHex": "#4E463C", "handsHex": "#8C949E", "feetHex": "#4A3426", "accessoryHex": "#6E2824"},
            },
        },
        {
            "id": "preset.cyber_agent",
            "displayNameKey": "preset.cyber_agent",
            "settingTags": ["sci_fi", "cyberpunk", "tactical"],
            "templateAppearance": {
                "silhouetteId": "body_b", "heightScale": 0.99,
                "face": {"headId": "core.m1.head.angular", "eyesId": "core.m1.face.eyes.sharp", "eyebrowsId": "core.m1.face.brows.arched", "mouthId": "core.m1.face.mouth.neutral", "detailId": "core.m1.face.detail.makeup"},
                "upperPartId": "core.m1.upper.cyber_coat", "lowerPartId": "core.m1.lower.cyber_cargo", "handsPartId": "core.m1.hands.cyber_gloves", "feetPartId": "core.m1.feet.boots_cyber",
                "activeAccessoryIds": ["core.m1.back.cyber_pack", "core.m1.facewear.visor_mono", "core.m1.hair.bob", "core.m1.hand.data_pad", "core.m1.headwear.visor_cyber"],
                "colors": {"skinHex": "#E0BEA4", "eyesHex": "#3ED6E0", "hairHex": "#2A2438", "upperHex": "#323A4E", "lowerHex": "#2B3140", "handsHex": "#3B4254", "feetHex": "#252936", "accessoryHex": "#3D4459"},
            },
        },
    ]

    manifest = {
        "schemaVersion": 1,
        "packId": "core-m0",
        "packVersion": "2.0.0",
        "displayNameKey": "asset.pack.core_m0",
        "license": LICENSE,
        "rigContractVersion": "2.0.0",
        "assets": assets,
        "presets": presets,
    }
    with open(os.path.join(PACK_DIR, "pack.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    print(f"[MANIFEST] pack.json v2.0.0 written: {len(assets)} assets, {len(presets)} presets")


def main():
    os.makedirs(MODELS_DIR, exist_ok=True)
    tex = generate_textures()

    export_rig_base(tex["skin_neutral"])

    max_tris = {}
    for sil in ("body_a", "body_b"):
        max_tris[f"sil_{sil}"] = export_deformable(f"{sil}_base.glb", build_silhouette_neck_parts(sil), tex["skin_neutral"])

    for style in ("classic", "angular", "round"):
        for sil in ("body_a", "body_b"):
            t = export_deformable(f"head_{style}_{sil}.glb", build_head_parts(sil, style), tex["head_blank"])
            max_tris["head"] = max(max_tris.get("head", 0), t)

    for variant, tkey in (
        ("jacket", "upper_jacket"), ("tactical", "upper_tactical"), ("tunic", "upper_tunic"),
        ("gambeson", "upper_gambeson"), ("cyber_coat", "upper_cyber_coat"), ("hoodie", "upper_hoodie"),
    ):
        for sil in ("body_a", "body_b"):
            t = export_deformable(f"upper_{variant}_{sil}.glb", build_upper_parts(sil, variant), tex[tkey])
            max_tris["upper"] = max(max_tris.get("upper", 0), t)

    for variant, tkey in (
        ("jeans", "lower_jeans"), ("tactical", "lower_tactical"), ("medieval_trousers", "lower_medieval"),
        ("greaves_pants", "lower_greaves"), ("cyber_cargo", "lower_cyber"),
    ):
        for sil in ("body_a", "body_b"):
            t = export_deformable(f"lower_{variant}_{sil}.glb", build_lower_parts(sil, variant), tex[tkey])
            max_tris["lower"] = max(max_tris.get("lower", 0), t)

    for variant, tkey in (
        ("bare", "skin_neutral"), ("leather_gloves", "hands_leather"), ("gauntlets", "hands_gauntlets"), ("cyber_gloves", "hands_cyber"),
    ):
        for sil in ("body_a", "body_b"):
            t = export_deformable(f"hands_{variant}_{sil}.glb", build_hands_parts(sil, variant), tex[tkey], smooth=False)
            max_tris["hands"] = max(max_tris.get("hands", 0), t)

    for variant, tkey in (
        ("boots_urban", "feet_urban"), ("boots_tactical", "feet_tactical"), ("boots_medieval", "feet_medieval"), ("boots_cyber", "feet_cyber"),
    ):
        for sil in ("body_a", "body_b"):
            t = export_deformable(f"feet_{variant}_{sil}.glb", build_feet_parts(sil, variant), tex[tkey], smooth=False)
            max_tris["feet"] = max(max_tris.get("feet", 0), t)

    rigid_defs = [
        ("hair_short", "acc_hair_short.glb", "hair_tint", "hair"),
        ("hair_ponytail", "acc_hair_ponytail.glb", "hair_tint", "hair"),
        ("hair_bob", "acc_hair_bob.glb", "hair_tint", "hair"),
        ("hair_mohawk", "acc_hair_mohawk.glb", "hair_tint", "hair"),
        ("cap", "acc_cap.glb", "acc_cap", "headwear"),
        ("fedora", "acc_fedora.glb", "acc_fedora", "headwear"),
        ("helmet_medieval", "acc_helmet_medieval.glb", "acc_helmet", "headwear"),
        ("visor_cyber", "acc_visor_cyber.glb", "acc_visor_cyber", "headwear"),
        ("glasses", "acc_glasses.glb", "acc_glasses", "facewear"),
        ("mask_tactical", "acc_mask_tactical.glb", "acc_mask", "facewear"),
        ("visor_mono", "acc_visor_mono.glb", "acc_visor_mono", "facewear"),
        ("backpack", "acc_backpack.glb", "acc_backpack", "back"),
        ("cape", "acc_cape.glb", "acc_cape", "back"),
        ("cyber_pack", "acc_cyber_pack.glb", "acc_cyber_pack", "back"),
        ("flashlight", "acc_flashlight.glb", "acc_flashlight", "right_hand"),
        ("sword", "acc_sword.glb", "acc_sword", "right_hand"),
        ("data_pad", "acc_data_pad.glb", "acc_datapad", "right_hand"),
    ]
    for acc_id, fname, tkey, slot in rigid_defs:
        t = export_rigid(fname, build_accessory_parts(acc_id), tex[tkey])
        max_tris[slot] = max(max_tris.get(slot, 0), t)

    worst_case = max(max_tris["sil_body_a"], max_tris["sil_body_b"]) + sum(
        max_tris[k] for k in ("head", "upper", "lower", "hands", "feet", "hair", "headwear", "facewear", "back", "right_hand")
    )
    print(f"[BUDGET] max_tris_per_slot={max_tris} worst_case_assembled={worst_case} (limit=1900)")
    if worst_case > 1900:
        raise RuntimeError(f"Triangle budget exceeded: {worst_case} > 1900")

    write_pack_manifest_v2()


if __name__ == "__main__":
    main()
