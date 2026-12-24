"""One open Blender scene for the whole apartment, worked on a step at a time.

blender/apartment.blend is the source. Each step changes the open scene, saves it and comes
straight back as a picture beside the scan photo taken from the same spot, under the same
lamps. Nothing is generated from a recipe and nothing is assembled at the end.

    python blender/live.py open                         start Blender in the background with the scene
    python blender/live.py do step.py L231 [L623 ...]   run a step, then look from those scan frames
    python blender/live.py do - ex,ey,ez,tx,ty,tz,fov   just look, from a free eye (plan inches)
    python blender/live.py put couch                    send that one piece to the open Unity scene
    python blender/live.py world L231 [L623 ...]        the same look, but the Unity scene
    python blender/live.py find L x0 x1 y0 y1 z0 z1     the scan's best close-ups of a box (plan inches)
    python blender/live.py colours L231 [L623 ...]       every material's colour, photo against model
    python blender/live.py unity file.cs                run C# in the open editor
    python blender/live.py close                        save and stop

Pictures land in Reference/live/look.jpg: scan above, model below. In a step, `D` is
bpy.data, `P(x, y, z)` turns plan inches (x east, y north, z up) into scene metres, and
`piece("couch")` is that object's collection, made if new.
"""
import json
import math
import os
import socket
import subprocess
import sys
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LIVE = os.path.join(ROOT, "Reference", "live")               # local only: scan photos, looks, lamp passes
BLEND = os.path.join(HERE, "apartment.blend")
MODELS = os.path.join(ROOT, "Assets", "Apartment", "Models")
TEXTURES = os.path.join(ROOT, "Assets", "Apartment", "Textures")
PORT, IN = 9877, 0.0254
SCANS = {"L": "003335_763", "A": "005649_127", "B": "011425_918"}

try:
    import bpy
except ImportError:
    bpy = None


# --- inside Blender -----------------------------------------------------------------------

def P(x, y, z):
    from mathutils import Vector
    return Vector((x, y, z)) * IN


def piece(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c


# The room lamps, where LampBake.cs has them: name, plan inches, watts, radius, cone (0 = all round), aim
LAMPS = [("dining_door", (38, 155, 101), 60, .12, 178, (0, 0, -1)), ("hall", (229, 183.5, 101), 30, .12, 178, (0, 0, -1)),
         ("bath_flood_0", (219.2, 248.8, 106.2), 15, .06, 150, (0, 0, -1)), ("bath_flood_1", (225.6, 248.8, 106.2), 15, .06, 150, (0, 0, -1)), ("bedroom", (261.5, 40.1, 73), 74, .12, 150, (0, 0, 1))]
LAMPS += [(f"vanity_{i}", (179.0, 214.1 + 8.56 * i, 79.6), 3.5, .045, 0, (0, 0, -1)) for i in range(4)]
for _i, (_x, _t, _w) in enumerate(((-22.3, 28, 115), (-13.2, 58, 185), (-3.6, 60, 175), (5.6, 14, 160), (14.6, 48, 150), (22.6, 24, 60))):
    _t, _w = math.radians(_t), math.radians(_w)
    _a = (math.sin(_w) * math.sin(_t), math.cos(_w) * math.sin(_t), -math.cos(_t))
    LAMPS.append((f"bar_{_i}", (68 + _x + _a[0] * 5, 235 + 2.3 * math.sin(math.pi * _x / 24) + _a[1] * 5, 103.8 + _a[2] * 5), 17 if _i == 0 else 34, .035, 104, _a))


def stage():
    """Lamps, sky and renderer, once per scene."""
    from mathutils import Vector
    s = bpy.context.scene
    col = piece("_stage")
    for name, p, w, r, cone, aim in LAMPS:
        if "lamp_" + name in bpy.data.objects:
            continue
        l = bpy.data.lights.new("lamp_" + name, "SPOT" if cone else "POINT")
        l.energy, l.shadow_soft_size, l.color = w, r, (.955, .99, 1.03)
        if cone:
            l.spot_size, l.spot_blend = math.radians(cone), (.75 if cone < 120 else .6)
        o = bpy.data.objects.new("lamp_" + name, l)
        o.location, o.rotation_euler = P(*p), Vector(aim).to_track_quat("-Z", "Y").to_euler()
        col.objects.link(o)
    if "look" not in bpy.data.objects:
        col.objects.link(bpy.data.objects.new("look", bpy.data.cameras.new("look")))
    s.world = s.world or bpy.data.worlds.new("night")
    s.world.use_nodes = True
    next(n for n in s.world.node_tree.nodes if n.type == "BACKGROUND").inputs[1].default_value = .02
    s.camera = bpy.data.objects["look"]
    s.render.engine = "CYCLES"
    pr = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA"):
        try:
            pr.compute_device_type = kind
            pr.get_devices()
            s.cycles.device = "GPU"
            break
        except TypeError:
            pass
    for d in pr.devices:
        d.use = d.type != "CPU"
    s.cycles.samples, s.cycles.use_denoising, s.cycles.max_bounces = 96, True, 6
    s.render.use_persistent_data = False      # it holds on to old textures
    s.view_settings.view_transform = "Standard"


def look(views):
    from mathutils import Matrix, Vector
    s, cam = bpy.context.scene, bpy.data.objects["look"]
    poses = json.load(open(os.path.join(LIVE, "poses.json"))) if any(v[0] in SCANS for v in views) else {}
    out = []
    for k, v in enumerate(views):
        if v[0] in SCANS:
            f = poses[SCANS[v[0]]][int(v[1:])]
            fwd, up = Vector(f["f"]), Vector(f["u"])
            right = fwd.cross(up)
            cam.matrix_world = Matrix.Translation(f["p"]) @ Matrix((right, up, -fwd)).transposed().to_4x4()
            cam.data.sensor_fit, cam.data.angle = "HORIZONTAL", 2 * math.atan(f["W"] / 2 / f["fy"])
            res, photo, turn = (1200, 900), f["img"], -90 * f["rot"] + 180
        else:
            a = [float(q) for q in v.split(",")]
            e, t = P(*a[:3]), P(*a[3:6])
            cam.location, cam.rotation_euler = e, (t - e).to_track_quat("-Z", "Y").to_euler()
            cam.data.sensor_fit, cam.data.angle = "HORIZONTAL", math.radians(a[6] if len(a) > 6 else 50)
            res, photo, turn = (1000, 1000), None, 0
        cam.data.clip_start = .02
        s.render.resolution_x, s.render.resolution_y = res
        s.render.filepath = os.path.join(LIVE, f"view{k}.png")
        bpy.ops.render.render(write_still=True)
        out.append({"img": s.render.filepath, "photo": photo, "turn": turn})
    return out


def under(views, nx=72, ny=54):
    """Which material each point of a grid over the frame lands on (first hit from that camera)."""
    from mathutils import Vector
    s, out = bpy.context.scene, []
    deps = bpy.context.evaluated_depsgraph_get()
    P_ = json.load(open(os.path.join(LIVE, "poses.json")))
    for v in views:
        f = P_[SCANS[v[0]]][int(v[1:])]
        e, fwd, up = Vector(f["p"]), Vector(f["f"]), Vector(f["u"])
        right, g = fwd.cross(up), []
        for j in range(ny):
            for i in range(nx):
                x, y = (i + .5) / nx - .5, .5 - (j + .5) / ny
                d = (fwd + right * (x * f["W"] / f["fy"]) + up * (y * f["H"] / f["fy"])).normalized()
                hit, p, n, k, o, _ = s.ray_cast(deps, e, d)
                m = o.evaluated_get(deps).data.materials if hit and o.type == "MESH" else None
                g.append([m[o.evaluated_get(deps).data.polygons[k].material_index].name, round(n.z, 2)] if m else None)
        out.append(g)
    return out


def export(name):
    """That one piece as FBX, about its own origin object (or the plan origin)."""
    from mathutils import Matrix
    obs = [o for o in piece(name).all_objects if o.type == "MESH"]
    root = bpy.data.objects.get(name + "_origin")
    inv = root.matrix_world.inverted() if root else Matrix()
    bpy.ops.object.select_all(action="DESELECT")
    temp, names = [], [(o, o.name) for o in obs]
    deps = bpy.context.evaluated_depsgraph_get()
    for o, n in names:                                   # flat copies: turn and size in the mesh, only the pivot on the object
        m = inv @ o.matrix_world
        at = m.to_translation()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(deps), preserve_all_data_layers=True, depsgraph=deps)
        me.transform(Matrix.Translation(-at) @ m)
        o.name = n + "~"
        c = bpy.data.objects.new(n, me)
        c.location = at
        bpy.context.scene.collection.objects.link(c)
        c.select_set(True)
        temp.append(c)
    bpy.context.view_layer.objects.active = temp[0]
    bpy.context.view_layer.update()
    try:
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(MODELS, name + ".fbx"), use_selection=True, object_types={"MESH"},
            apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
            mesh_smooth_type="FACE", bake_anim=False, path_mode="STRIP")
    finally:
        for c in temp:
            bpy.data.meshes.remove(c.data)
        for o, n in names:
            o.name = n
    p = root.location / IN if root else (0, 0, 0)
    return {"at": [*p, math.degrees(root.rotation_euler.z) if root else 0]}


def serve():
    env = {"bpy": bpy, "D": bpy.data, "P": P, "piece": piece, "IN": IN, "math": math, "TEXTURES": TEXTURES, "MODELS": MODELS}
    stage()
    srv = socket.socket()
    srv.bind(("127.0.0.1", PORT))
    srv.listen(1)
    print("live", flush=True)
    while True:
        con, _ = srv.accept()
        with con, con.makefile("rwb") as f:
            m = json.loads(f.readline())
            r = {}
            try:
                if m.get("code"):
                    exec(compile(m["code"], m.get("name", "step"), "exec"), env)
                    r["said"] = str(env.pop("said", ""))
                if m.get("put"):
                    r.update(export(m["put"]))
                if m.get("views"):
                    r["looks"] = look(m["views"])
                if m.get("under"):
                    r["under"] = under(m["under"])
                if m.get("code") or m.get("close"):
                    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
            except Exception:
                r["error"] = traceback.format_exc()
            f.write((json.dumps(r) + "\n").encode())
        if m.get("close"):
            return


# --- outside: the command line -------------------------------------------------------------

def ask(**m):
    with socket.create_connection(("127.0.0.1", PORT), timeout=900) as c, c.makefile("rwb") as f:
        f.write((json.dumps(m) + "\n").encode())
        f.flush()
        r = json.loads(f.readline())
    if r.get("error"):
        sys.exit(r["error"])
    return r


def sheet(looks):
    from PIL import Image
    w = 1000 if len(looks) == 1 else 760
    cols = []
    for q in looks:
        ims = [Image.open(p).convert("RGB") for p in (q["photo"], q["img"]) if p]
        ims = [i.resize((1200, 900)) if q["photo"] else i for i in ims]
        ims = [i.rotate(q["turn"], expand=True) for i in ims]
        cols.append([i.resize((w, round(i.height * w / i.width))) for i in ims])
    out = Image.new("RGB", (w * len(cols), max(sum(i.height for i in c) for c in cols)))
    for k, c in enumerate(cols):
        y = 0
        for i in c:
            out.paste(i, (k * w, y))
            y += i.height
    out.save(os.path.join(LIVE, "look.jpg"), quality=92)


def unity(code):
    """Runs C# in the open editor through its MCP bridge. Reference/live/unity.txt names the project."""
    import urllib.request
    url, head = os.environ.get("UNITY_MCP", "http://127.0.0.1:8081/mcp"), {"Content-Type": "application/json", "Accept": "application/json, text/event-stream"}

    def rpc(method, params=None, id=None):
        body = {"jsonrpc": "2.0", "method": method, "params": params or {}}
        if id:
            body["id"] = id
        r = urllib.request.urlopen(urllib.request.Request(url, json.dumps(body).encode(), head), timeout=600)
        head["Mcp-Session-Id"] = r.headers.get("Mcp-Session-Id") or head.get("Mcp-Session-Id", "")
        t = r.read().decode("utf-8", "replace")
        docs = [t] if t.lstrip().startswith("{") else [q[5:] for q in t.splitlines() if q.startswith("data:")]
        return next((d for d in map(json.loads, docs) if "id" in d), None)

    def call(tool, **args):
        return json.loads(rpc("tools/call", {"name": tool, "arguments": args}, 2)["result"]["content"][0]["text"])
    rpc("initialize", {"protocolVersion": "2025-03-26", "capabilities": {}, "clientInfo": {"name": "live", "version": "1"}}, 1)
    rpc("notifications/initialized")
    r = call("set_active_instance", instance=open(os.path.join(LIVE, "unity.txt")).read().strip())
    if not r.get("success"):
        sys.exit(f"wrong or missing editor: {r}")
    r = call("execute_code", action="execute", code=code)
    if not r.get("success"):
        sys.exit(json.dumps(r)[:1500])
    return r["data"]["result"]


def poses():
    return json.load(open(os.path.join(LIVE, "poses.json")))


def world(views):
    P_, cs, looks = poses(), "", []
    v = lambda a: "new Vector3(%ff,%ff,%ff)" % tuple(a)
    for k, w in enumerate(views):
        img = os.path.join(LIVE, f"world{k}.png").replace("\\", "/")
        if w[0] in SCANS:
            f = P_[SCANS[w[0]]][int(w[1:])]
            cs += f'Live.Shot("{img}",{v(f["p"])},{v(f["f"])},{v(f["u"])},{2 * math.degrees(math.atan(f["H"] / 2 / f["fy"]))}f,1200,900);'
            looks.append({"img": img, "photo": f["img"], "turn": -90 * f["rot"] + 180})
        else:
            a = [float(q) for q in w.split(",")]
            cs += f'Live.Shot("{img}",{v([q * IN for q in a[:3]])},{v([t - e for e, t in zip(a, a[3:6])])},new Vector3(0,0,1),{a[6] if len(a) > 6 else 50}f,1000,1000);'
            looks.append({"img": img, "photo": None, "turn": 0})
    unity('LampBake.Preview(true,1.25f);' + cs + 'return "";')
    sheet(looks)


def colours(views, nx=72, ny=54, unity_too=False):
    """Linear colour of each material in the photo and in the render from the same camera.
    With unity_too the Unity scene stands in for the photo."""
    import numpy as np
    from PIL import Image
    r, rows = ask(code="", views=views, under=views), {}
    sheet(r["looks"])
    lin = lambda im: (lambda a: np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4))(np.asarray(im.convert("RGB").resize((nx * 4, ny * 4), Image.BOX), float) / 255)
    if unity_too:
        world(views)
    for k_, (v, q, g) in enumerate(zip(views, r["looks"], r["under"])):
        if unity_too:
            f = poses()[SCANS[v[0]]][int(v[1:])]
            w = Image.open(os.path.join(LIVE, f"world{k_}.png")).rotate(-90 * f["rot"] + 180 - q["turn"], expand=True)
            q["photo"] = os.path.join(LIVE, f"world{k_}_t.png")
            w.save(q["photo"])
        a, b = lin(Image.open(q["photo"])), lin(Image.open(q["img"]))
        for k, m in enumerate(g):
            j, i = divmod(k, nx)
            around = [g[jj * nx + ii] for jj in (j - 1, j, j + 1) for ii in (i - 1, i, i + 1) if 0 <= jj < ny and 0 <= ii < nx]
            if m and all(n and n[0] == m[0] and abs(n[1] - m[1]) < .3 for n in around):         # clear of edges
                box = (slice(j * 4, j * 4 + 4), slice(i * 4, i * 4 + 4))
                rows.setdefault((v, m[0] + (" up" if m[1] > .8 else " down" if m[1] < -.8 else "")), []).append((a[box].mean((0, 1)), b[box].mean((0, 1))))
    print(f"{'frame':6}{'material':34}{'n':>5}  photo              model              photo/model")
    for (v, m), z in sorted(rows.items(), key=lambda kv: (kv[0][1], kv[0][0])):
        if len(z) >= 12:
            z = np.array(z)
            p, q = np.median(z[:, 0], 0), np.median(z[:, 1], 0)
            c = np.median(z[:, 0] / np.maximum(z[:, 1], 1e-3), 0)
            print(f"{v:6}{m:34}{len(z):5}  " + "  ".join(" ".join(f"{t:.3f}" for t in w) for w in (p, q)) + "  " + " ".join(f"{t:.2f}" for t in c))


def find(scan, box, n=6):
    import numpy as np
    from PIL import Image, ImageDraw
    C = np.array([[x, y, z] for x in box[:2] for y in box[2:4] for z in box[4:6]]) * IN
    found = []
    for i, f in enumerate(poses()[SCANS[scan]]):
        fw, up = np.array(f["f"]), np.array(f["u"])
        d = C - f["p"]
        z = d @ fw
        if z.min() < .15:
            continue
        x, y = f["W"] / 2 + f["fy"] * (d @ np.cross(fw, up)) / z, f["H"] / 2 - f["fy"] * (d @ up) / z
        size = np.ptp(x) * np.ptp(y)
        seen = np.ptp(np.clip(x, 0, f["W"])) * np.ptp(np.clip(y, 0, f["H"])) / (size + 1)
        if seen > .8:
            found.append((min(size / f["W"] / f["H"], .6) * seen, i, (x.min(), y.min(), x.max(), y.max())))
    out, used = Image.new("RGB", (2100, 700 * -(-n // 3))), []
    for _, i, (x0, y0, x1, y1) in sorted(found, reverse=True):
        if any(abs(i - j) < 12 for j in used):
            continue
        f, m = poses()[SCANS[scan]][i], .08 * max(x1 - x0, y1 - y0)
        im = Image.open(f["img"]).convert("RGB").crop((int(max(0, x0 - m)), int(max(0, y0 - m)), int(min(f["W"], x1 + m)), int(min(f["H"], y1 + m)))).rotate(-90 * f["rot"] + 180, expand=True)
        im.thumbnail((700, 700))
        ImageDraw.Draw(im).text((6, 6), f"{scan}{i}", fill="red")
        out.paste(im, (len(used) % 3 * 700, len(used) // 3 * 700))
        used.append(i)
        if len(used) == n:
            break
    out.save(os.path.join(LIVE, "find.jpg"), quality=92)
    print(" ".join(f"{scan}{i}" for i in used))


def main(a):
    if a[0] == "open":
        exe = os.environ.get("BLENDER", r"C:\Program Files\Blender Foundation\Blender 5.0\blender.exe")
        os.makedirs(LIVE, exist_ok=True)
        log = open(os.path.join(LIVE, "blender.log"), "w")
        p = subprocess.Popen([exe, "-b", *([BLEND] if os.path.exists(BLEND) else ["--factory-startup"]), "-P", os.path.abspath(__file__)], stdout=log, stderr=log)
        print("Blender", p.pid)
    elif a[0] == "do":
        r = ask(code="" if a[1] == "-" else open(a[1], encoding="utf-8").read(), name=a[1], views=a[2:])
        if r.get("looks"):
            sheet(r["looks"])
        print(r.get("said") or "ok")
    elif a[0] == "put":
        x, y, z, yaw = ask(put=a[1])["at"]
        print(unity(f'return Live.Put("{a[1]}",{x}f,{y}f,{z}f,{yaw}f);'))
    elif a[0] == "worldcolours":
        colours(a[1:], unity_too=True)
    elif a[0] == "world":
        world(a[1:])
    elif a[0] == "find":
        find(a[1], [float(q) for q in a[2:8]])
    elif a[0] == "colours":
        colours(a[1:])
    elif a[0] == "unity":
        print(unity(open(a[1], encoding="utf-8").read()))
    elif a[0] == "close":
        ask(close=True)


if __name__ == "__main__":
    serve() if bpy else main(sys.argv[1:] or ["help"])
