#!/usr/bin/env python
"""Port vg13 splashworks title screens -> SS14 _vg lobby backgrounds.

vg13 title screens are 480x480 (animated GIFs, DMI sprite-grid animations,
PNG/JPG stills). SS14's lobby renders a single static image in a 16:9
TextureRect (Stretch=KeepAspectCovered). We:
  * extract a representative still (longest-dwell frame; DMIs are grids),
  * pillarbox it onto a 16:9 canvas with edge-matched side bars so the full
    square art stays visible (nothing cropped),
  * save lossless webp.
Run from repo root.  python Tools/_vg/port_lobby_screens.py
"""
import os, collections, statistics
from PIL import Image, ImageSequence

SRC13 = os.path.join(os.environ.get("VG13_PATH", os.path.join(os.pardir, "vgstation13")), "icons")
OUT = "Resources/Textures/_vg/LobbyScreens"
TILE = 480
CW, CH = 854, 480           # 16:9 canvas (matches existing screens' 1.778 ratio)

# DMI animations: per-frame BYOND delays (from list_dmi_states). We pick the
# longest-dwell frame -- the image the title visibly "rests" on.
DMI_DELAYS = {
    "title1.dmi":  [1]*23,
    "title3.dmi":  [20,1,1,10,2,1,1,1],
    "title17.dmi": [1]*65,
    "title18.dmi": [35,1,10,1,4,2,4,1,10,1,10,1],
}
# Manual frame overrides after visual review (source filename -> frame index).
# title17 is a dark-room scene; pin a clean blue-glow frame (frame 16 is a
# transient red title flash, so avoid landing next to it).
FRAME_OVERRIDE = {"title17.dmi": 24}

WIRED_DIR = os.path.join(SRC13, "splashworks")
EVENT_DIR = os.path.join(SRC13, "splashworks_alt")


def out_name(fn):
    base = os.path.splitext(fn)[0].replace("_", "-")
    return base + ".webp"


def _detail(frame):
    """Spatial luminance variance -> proxy for 'how much is on screen'."""
    return statistics.pstdev(list(frame.convert("L").get_flattened_data()))


def choose(name, frames, delays):
    """Pick the representative still. Honour a manual override; otherwise use
    the longest-dwell frame when BYOND timing varies (the image the title rests
    on), and the most-detailed frame when timing is uniform (avoids landing on
    a blank intro/outro frame)."""
    ov = FRAME_OVERRIDE.get(name)
    if ov is not None:
        return ov
    if delays and len(set(delays)) > 1:
        return max(range(len(delays)), key=lambda i: delays[i])
    return max(range(len(frames)), key=lambda i: _detail(frames[i]))


def dmi_frame(path):
    full = Image.open(path).convert("RGBA")
    cols = full.width // TILE
    delays = DMI_DELAYS[os.path.basename(path)]
    frames = [full.crop(((i % cols)*TILE, (i//cols)*TILE, (i % cols)*TILE+TILE, (i//cols)*TILE+TILE))
              for i in range(len(delays))]
    return frames[choose(os.path.basename(path), frames, delays)]


def anim_frame(path):
    im = Image.open(path)
    if getattr(im, "n_frames", 1) <= 1:
        return im.convert("RGBA")
    frames = [fr.convert("RGBA") for fr in ImageSequence.Iterator(im)]
    delays = [fr.info.get("duration", 0) for fr in ImageSequence.Iterator(im)]
    return frames[choose(os.path.basename(path), frames, delays)]


def get_frame(path):
    return dmi_frame(path) if path.endswith(".dmi") else anim_frame(path)


def bar_color(frame):
    px = frame.load(); w, h = frame.size
    cnt = collections.Counter()
    for x in range(w):
        for y in (0, h-1):
            r, g, b, a = px[x, y]
            if a > 16: cnt[(r, g, b)] += 1
    for y in range(h):
        for x in (0, w-1):
            r, g, b, a = px[x, y]
            if a > 16: cnt[(r, g, b)] += 1
    return cnt.most_common(1)[0][0] if cnt else (0, 0, 0)


def pillarbox(frame):
    if frame.height != CH:
        w = max(1, round(frame.width * CH / frame.height))
        frame = frame.resize((w, CH), Image.NEAREST)
    canvas = Image.new("RGB", (CW, CH), bar_color(frame))
    canvas.paste(frame.convert("RGB"), ((CW-frame.width)//2, (CH-frame.height)//2), frame)
    return canvas


def convert_dir(d):
    res = {}
    for fn in sorted(os.listdir(d)):
        p = os.path.join(d, fn)
        if not os.path.isfile(p): continue
        res[out_name(fn)] = pillarbox(get_frame(p))
    return res


def main():
    os.makedirs(OUT, exist_ok=True)
    imgs = {}
    imgs.update(convert_dir(WIRED_DIR))
    imgs.update(convert_dir(EVENT_DIR))
    for name, img in imgs.items():
        img.save(os.path.join(OUT, name), format="WEBP", lossless=True, method=6)
    print(f"wrote {len(imgs)} webp to {OUT}")


if __name__ == "__main__":
    main()
