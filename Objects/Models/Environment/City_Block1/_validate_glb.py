import json, struct, sys
from pathlib import Path

def glb_info(path):
    data = path.read_bytes()
    if data[:4] != b"glTF":
        return None
    length = struct.unpack("<I", data[8:12])[0]
    clen, ctype = struct.unpack("<II", data[12:20])
    js = json.loads(data[20:20+clen])
    tris = 0
    for m in js.get("meshes", []):
        for p in m.get("primitives", []):
            idx = p.get("indices")
            if idx is not None:
                tris += js["accessors"][idx]["count"] // 3
            else:
                tris += js["accessors"][p["attributes"]["POSITION"]]["count"] // 3
    # bounds across all POSITION accessors (approx, ignores node transforms)
    mn = [1e9]*3; mx = [-1e9]*3
    for a in js.get("accessors", []):
        if a.get("type") == "VEC3" and "min" in a and "max" in a:
            # heuristics: POSITION accessors usually referenced; just take all VEC3 with min/max
            pass
    # better: collect only POSITION accessors
    pos_idx = set()
    for m in js.get("meshes", []):
        for p in m.get("primitives", []):
            pos_idx.add(p["attributes"]["POSITION"])
    for i in pos_idx:
        a = js["accessors"][i]
        mn = [min(mn[j], a["min"][j]) for j in range(3)]
        mx = [max(mx[j], a["max"][j]) for j in range(3)]
    size = [round(mx[j]-mn[j], 2) for j in range(3)]
    return tris, size, round(mn[1], 2), js.get("asset", {}).get("generator", "?")

d = Path(__file__).parent
print(f"{'file':38} {'tris':>7} {'size XxYxZ (m?)':>22} {'minY':>7}")
for f in sorted(d.glob("*.glb")):
    r = glb_info(f)
    if r:
        tris, size, miny, gen = r
        print(f"{f.name:38} {tris:>7} {str(size):>22} {miny:>7}")
