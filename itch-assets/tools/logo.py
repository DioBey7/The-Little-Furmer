import math, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops

D = 'itch-assets/tools/'
FONT = D + 'LilitaOne-Regular.ttf'
random.seed(7)

OUT = (74, 40, 18)        # dark wood brown outline
EXTR = (120, 66, 30)      # extrusion
TOP = (255, 236, 120)     # gradient top
BOT = (255, 160, 30)      # gradient bottom


def glyph_mask(ch, size):
    f = ImageFont.truetype(FONT, size)
    l, t, r, b = f.getbbox(ch)
    pad = size // 3
    w, h = r - l + pad * 2, size * 2
    m = Image.new('L', (w, h), 0)
    ImageDraw.Draw(m).text((pad - l, pad), ch, font=f, fill=255)
    adv = f.getlength(ch)
    return m, adv, pad


def dilate(mask, r):
    return mask.filter(ImageFilter.MaxFilter(r * 2 + 1)) if r > 0 else mask


def word_masks(text, size, arc=0.0, jitter=3.0, bounce=0.04, track=-0.02):
    """Return list of (mask, x, y) per letter laid on an arc."""
    items, x = [], 0
    for ch in text:
        if ch == ' ':
            x += size * 0.28
            continue
        m, adv, pad = glyph_mask(ch, size)
        ang = random.uniform(-jitter, jitter)
        m = m.rotate(ang, resample=Image.BICUBIC, expand=False)
        items.append([m, x - pad, random.uniform(-bounce, bounce) * size, adv])
        x += adv + track * size
    total = x
    for it in items:
        cx = it[1] + it[3] / 2 + 0 - total / 2
        # arc: lift letters toward centre
        it[2] += -arc * size * (1 - (2 * cx / total) ** 2)
    return items, total


def compose(lines, W, H):
    """lines: list of dict(text,size,y,arc,fill(top,bot),outline,extrude,rot)"""
    canvas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for L in lines:
        items, total = word_masks(L['text'], L['size'], L.get('arc', 0), L.get('jitter', 3), L.get('bounce', 0.03))
        layer_mask = Image.new('L', (W, H), 0)
        ox = W / 2 - total / 2
        for m, x, y, adv in items:
            layer_mask.paste(255, (int(ox + x), int(L['y'] + y - L['size'] * 0.35)), m)
        if L.get('rot'):
            layer_mask = layer_mask.rotate(L['rot'], resample=Image.BICUBIC, center=(W / 2, L['y'] + L['size'] / 2))
        s = L['size']
        ow = max(4, int(s * L.get('ow', 0.075)))
        outline = dilate(layer_mask, ow)
        # soft drop shadow
        sh = outline.filter(ImageFilter.GaussianBlur(s * 0.05))
        shadow = Image.new('RGBA', (W, H), (40, 20, 5, 0))
        shadow.putalpha(sh.point(lambda v: int(v * 0.55)))
        canvas.alpha_composite(shadow, (int(s * 0.02), int(s * 0.10)))
        # extrusion
        depth = int(s * L.get('ext', 0.09))
        ext = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        for d in range(depth, 0, -1):
            e = Image.new('RGBA', (W, H), OUT + (0,))
            e.putalpha(outline)
            ext.alpha_composite(e, (0, d))
        canvas.alpha_composite(ext)
        o = Image.new('RGBA', (W, H), OUT + (255,))
        o.putalpha(outline)
        canvas.alpha_composite(o)
        # inner extrude band (lighter brown just inside bottom edge)
        top, bot = L['fill']
        grad = np.zeros((H, W, 4), np.uint8)
        y0, y1 = L['y'] - s * 0.35, L['y'] + s * 0.85
        t = np.clip((np.arange(H) - y0) / (y1 - y0), 0, 1)[:, None]
        for c in range(3):
            grad[..., c] = (top[c] * (1 - t) + bot[c] * t).astype(np.uint8)
        grad[..., 3] = 255
        g = Image.fromarray(grad, 'RGBA')
        g.putalpha(layer_mask)
        canvas.alpha_composite(g)
        # glossy highlight on upper part of letters
        hl = layer_mask.filter(ImageFilter.MinFilter(max(3, (s // 22) | 1)))
        shifted = ImageChops.offset(layer_mask, 0, int(s * 0.07))
        band = ImageChops.subtract(hl, shifted)
        band = band.filter(ImageFilter.GaussianBlur(s * 0.02))
        hli = Image.new('RGBA', (W, H), (255, 255, 235, 0))
        hli.putalpha(band.point(lambda v: int(min(255, v * 1.2) * 0.45)))
        canvas.alpha_composite(hli)
    bbox = canvas.getbbox()
    return canvas.crop(bbox)


if __name__ == '__main__':
    logo = compose([
        dict(text='The Little', size=150, y=110, arc=0.10, jitter=4, fill=((255, 250, 232), (255, 226, 170)), rot=3, ow=0.09, ext=0.07),
        dict(text='FURMER', size=330, y=300, arc=0.16, jitter=3, fill=(TOP, BOT), ow=0.075, ext=0.10),
    ], 1600, 800)
    logo.save(D + 'logo.png')
    bg = Image.new('RGBA', logo.size, (120, 190, 90, 255))
    bg.alpha_composite(logo)
    bg.convert('RGB').save(D + 'logo_preview.jpg')
    print(logo.size)
