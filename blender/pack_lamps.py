"""Pack LampBake.cs's one-lamp-at-a-time lightmaps into two textures:

lamp_light.exr   every lamp together (linear HDR)
lamp_share.png   how much of that each of the first four lamps gives (RGBA); the fifth has the rest
lamp_dir.png     where it mostly comes from, as Unity's directional lightmaps, for all lamps together

Run: blender -b --factory-startup -P blender/pack_lamps.py
"""
import os

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
SRC, OUT = os.path.join(ROOT, "Reference", "live", "lamps"), os.path.join(ROOT, "Assets", "Apartment", "Lightmaps")



def load(path, n=3):
    im = bpy.data.images.load(path)
    im.colorspace_settings.name = "Non-Color"
    a = np.empty(im.size[0] * im.size[1] * im.channels, np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], im.channels)[..., :n]


def passes(i):
    """Unity's own bake leaves exr and png, Bakery's hdr and tga."""
    b = os.path.join(SRC, f"{i}_0")
    return (b + ".hdr", b + "_dir.tga") if os.path.exists(b + ".hdr") else (b + ".exr", b + "_dir.png")


def store(path, a, fmt):
    if fmt == "OPEN_EXR":                       # half floats, packed: a plain save is 268 MB at 4096
        im = bpy.data.images.new("out", a.shape[1], a.shape[0], alpha=True, float_buffer=True, is_data=True)
        im.pixels.foreach_set(a.astype(np.float32).ravel())
        im.update()
        o = bpy.context.scene.render.image_settings
        o.file_format, o.color_mode, o.color_depth, o.exr_codec = "OPEN_EXR", "RGB", "16", "ZIP"
        bpy.context.scene.view_settings.view_transform = "Raw"
        im.save_render(path, scene=bpy.context.scene)
        return
    im = bpy.data.images.new("out", a.shape[1], a.shape[0], alpha=True, float_buffer=fmt == "OPEN_EXR", is_data=True)
    im.alpha_mode = "CHANNEL_PACKED"
    im.pixels.foreach_set(a.astype(np.float32).ravel())
    im.filepath_raw, im.file_format = path, fmt
    im.save()


lay = [open(os.path.join(SRC, f"{i}_layout.txt")).read() for i in range(5)]
assert len(set(lay)) == 1, "the passes were packed differently"
assert not os.path.exists(os.path.join(SRC, "0_1.exr")), "more than one lightmap; raise the size"
a = np.stack([load(passes(i)[0]) for i in range(5)])
a = np.maximum(np.nan_to_num(a), 0)
# The denoiser tints narrow strips of the map pink and green, so that axis is pulled most of the way
# back to the lamp's own middle. The warm to cool one, which real bounce light moves along, is left alone.
for i in range(5):
    q = np.log(np.maximum(a[i], 1e-6))
    gm = q[..., 1] - .5 * (q[..., 0] + q[..., 2])
    off = (gm - np.median(gm[a[i].max(-1) > .05])) * .8
    a[i] *= np.exp(np.clip(np.stack([off, -off, off], -1) * .5, -.4, .4))
# Colour and strength judged against the photos: the living room and kitchen lamps are warmer than the
# others, hall and bath are small rooms and burnt out, and the bedroom lamp burnt its wall white.
a *= np.array([(1.06, .99, .88), (1.06, .99, .88), (.5, .5, .5), (.29, .29, .29), (.72, .72, .72)], np.float32)[:, None, None]
total = a.sum(0)
lum = a @ np.array([.2126, .7152, .0722], np.float32)
share = lum / np.maximum(lum.sum(0), 1e-6)
# Roll the brightest spots off the way the phone's camera does: above .55 on screen the wall nears white slowly
# instead of clipping to a flat patch around each lamp. SHOW is the strength the scene shows the map at.
SHOW, KNEE, TOP = 1.6, .55, 1.25
x = np.maximum(total @ np.array([.2126, .7152, .0722], np.float32), 1e-6) * SHOW
total *= (np.where(x > KNEE, KNEE + (TOP - KNEE) * (1 - np.exp(-(x - KNEE) / (TOP - KNEE))), x) / x)[..., None]
os.makedirs(OUT, exist_ok=True)
one = np.ones(total.shape[:2] + (1,), np.float32)
store(os.path.join(OUT, "lamp_light.exr"), np.concatenate([total, one], -1), "OPEN_EXR")
store(os.path.join(OUT, "lamp_share.png"), np.clip(np.moveaxis(share[:4], 0, -1), 0, 1), "PNG")
# each lamp lights a surface by c * (n.(d - .5) + .5) / w; add those up as one d and w
D = np.stack([load(passes(i)[1], 4) for i in range(5)])
k = lum / np.maximum(D[..., 3], .05)
A = np.maximum(k.sum(0), 1e-6)
d = (k[..., None] * D[..., :3]).sum(0) / A[..., None]
w = np.where(lum.sum(0) > 1e-5, lum.sum(0) / A, 1)
d = np.where(lum.sum(0)[..., None] > 1e-5, d, .5)
store(os.path.join(OUT, "lamp_dir.png"), np.clip(np.dstack([d, w]), 0, 1), "PNG")
print("direction strength", (2 * np.linalg.norm(d - .5, axis=-1)).mean().round(3), "level", w.mean().round(3))
print(total.shape, "mean", total.mean(), "99%", np.percentile(total, 99), "share", share.mean((1, 2)).round(3))
