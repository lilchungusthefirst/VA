"""Read-only terrain interpolation: no Unity scene or project writes.

Uses the current scene's Arctic world prefab transform and actual world.bytes.
This checks terrain geometry only, not other scene physics obstacles.
"""
import hashlib
import json
import math
import re
import struct
from pathlib import Path

PROJECT = Path(r"C:\Users\Efeak\Documents\VA_GIt\VA")
DATA = PROJECT / "Assets/VA_ArcticWorld30/Data/world.bytes"
SCENE = PROJECT / "Assets/_Recovery/0 (1).unity"
WORLD_GUID = "641f16464fa5b514fad24eb313fc7e0c"
ROOT_TRANSFORM = "3657826816615665029"
TOWER = (342.0948, 67.52, -17173.814)

text = SCENE.read_text(encoding="utf-8")
pattern = (r"- target: \{fileID: " + ROOT_TRANSFORM + r", guid: " + WORLD_GUID +
           r", type: 3\}\s+propertyPath: (\S+)\s+value: ([^\r\n]+)")
props = {name: float(value) for name, value in re.findall(pattern, text)}
position = tuple(props["m_LocalPosition." + axis] for axis in "xyz")
scale = tuple(props["m_LocalScale." + axis] for axis in "xyz")
rotation = tuple(props["m_LocalRotation." + axis] for axis in "xyzw")
assert rotation == (0, 0, 0, 1), "Inspection expects the verified identity root rotation."
assert max(scale) - min(scale) < 1e-6, "Inspection expects uniform world scale."

raw = DATA.read_bytes()
assert raw[:8] == b"VAWRLD01"
n, width, walk_angle, water = struct.unpack_from("<ifff", raw, 8)
heights = struct.unpack_from("<" + str((n + 1) ** 2) + "f", raw, 24)
materials = raw[24 + len(heights) * 4 : 24 + len(heights) * 4 + n * n * 2]
step = width / n


def ground(x, z):
    gx = ((x - position[0]) / scale[0] + width / 2) / step
    gz = ((z - position[2]) / scale[2] + width / 2) / step
    i, j = math.floor(gx), math.floor(gz)
    if not (0 <= i < n and 0 <= j < n):
        return None
    u, v = gx - i, gz - j
    a = heights[j * (n + 1) + i]
    c = heights[j * (n + 1) + i + 1]
    b = heights[(j + 1) * (n + 1) + i]
    d = heights[(j + 1) * (n + 1) + i + 1]
    if u + v <= 1:
        y = a + (c - a) * u + (b - a) * v
        dx, dz, side = (c - a) / step, (b - a) / step, 0
    else:
        y = d + (b - d) * (1 - u) + (c - d) * (1 - v)
        dx, dz, side = (d - b) / step, (d - c) / step, 1
    material = materials[(j * n + i) * 2 + side]
    return position[1] + scale[1] * y, 1 / math.sqrt(1 + dx * dx + dz * dz), material


def footprint(x, z, count, half_x, half_z):
    samples = [ground(x + (2 * ix / (count - 1) - 1) * half_x,
                      z + (2 * iz / (count - 1) - 1) * half_z)
               for ix in range(count) for iz in range(count)]
    if any(point is None for point in samples):
        return {"valid_ground": False}
    ys = [p[0] for p in samples]
    return {"valid_ground": all(p[2] != 2 for p in samples),
            "minimum_y": min(ys), "maximum_y": max(ys),
            "spread": max(ys) - min(ys), "minimum_normal_y": min(p[1] for p in samples)}


old = []
for dx, dz in [(0, -7), (7, 0), (-7, 0), (0, 7), (6, -6), (-6, -6)]:
    old.append({"offset": [dx, dz], **footprint(TOWER[0] + dx, TOWER[2] + dz, 3, 1.8, 1.5)})

candidates = []
rings = [6, 8, 10, 12, 16, 20, 24, 30, 32, 36, 40, 48]
for radius in rings:
    for angle_index in range(32):
        angle = angle_index * 2 * math.pi / 32
        x, z = TOWER[0] + math.sin(angle) * radius, TOWER[2] - math.cos(angle) * radius
        result = footprint(x, z, 5, 1.85, 1.6)
        if result["valid_ground"] and result["spread"] <= .15 and result["minimum_normal_y"] >= .94:
            candidates.append({"radius": radius, "angle_index": angle_index,
                               "position": [x, result["maximum_y"] + .025, z], **result})

report = {"source": str(DATA), "source_sha256": hashlib.sha256(raw).hexdigest(),
          "scene": str(SCENE), "root_position": position, "root_scale": scale,
          "tower_position": TOWER, "old_candidates": old,
          "new_grid": {"rings": rings, "angles_per_ring": 32, "samples_per_footprint": 25,
                       "half_extents": [1.85, 1.6], "max_spread": .15, "min_normal_y": .94},
          "terrain_valid_candidates": candidates,
          "limitation": "Terrain interpolation only. Other scene colliders, visibility, and actual Unity raycasts were not tested."}
destination = Path(__file__).with_name("GroundCandidateResults.json")
destination.write_text(json.dumps(report, indent=2), encoding="utf-8")
print(json.dumps({"report": str(destination), "candidate_count": len(candidates),
                  "first_candidates": candidates[:4]}, indent=2))
