import sys
import numpy as np
from PIL import Image, ImageFilter, ImageEnhance, ImageDraw, ImageOps

L = 'itch-assets/layers/'
D = 'itch-assets/tools/'


def lay(name):
    im = Image.open(L + name).convert('RGBA')
    return im.crop(im.getbbox())


def fit_h(im, h):
    return im.resize((int(im.width * h / im.height), int(h)), Image.LANCZOS)


def place(canvas, im, cx, bottom, shadow=True, blur=0, glow=0):
    x, y = int(cx - im.width / 2), int(bottom - im.height)
    if shadow:
        sw, sh = int(im.width * 0.75), int(im.width * 0.16)
        s = Image.new('L', (sw * 2, sh * 2), 0)
        ImageDraw.Draw(s).ellipse((sw // 2, sh // 2, sw * 3 // 2, sh * 3 // 2), fill=150)
        s = s.filter(ImageFilter.GaussianBlur(sh * 0.35))
        sl = Image.new('RGBA', s.size, (40, 30, 10, 0))
        sl.putalpha(s)
        canvas.alpha_composite(sl, (int(cx - sw), int(bottom - sh * 1.05)))
    if blur:
        a = np.asarray(im).astype(np.float32)
        pm = a.copy(); pm[..., :3] *= a[..., 3:4] / 255
        pim = Image.fromarray(pm.astype(np.uint8), 'RGBA')
        pim = pim.filter(ImageFilter.GaussianBlur(blur))
        b = np.asarray(pim).astype(np.float32)
        al = np.maximum(b[..., 3:4], 1)
        b[..., :3] = np.clip(b[..., :3] * 255 / al, 0, 255)
        im = Image.fromarray(b.astype(np.uint8), 'RGBA')
    if glow:
        p = 40
        big = Image.new('RGBA', (im.width + 2 * p, im.height + 2 * p), (0, 0, 0, 0))
        big.paste(im, (p, p))
        im, x, y = big, x - p, y - p
        g = im.getchannel('A').filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(14))
        gl = Image.new('RGBA', im.size, (255, 244, 210, 0))
        gl.putalpha(g.point(lambda v: int(v * glow)))
        canvas.alpha_composite(gl, (x, y))
    canvas.alpha_composite(im, (x, y))


def grade(im):
    a = np.asarray(im.convert('RGB')).astype(np.float32) / 255
    # warm lift + gentle contrast curve
    a[..., 0] = a[..., 0] * 1.04 + 0.015
    a[..., 2] = a[..., 2] * 0.95
    a = np.clip(a, 0, 1)
    a = a + 0.12 * (a - a ** 2) * (2 * a - 1) * -1  # soft S
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))


def vignette(im, strength=0.35):
    W, H = im.size
    y, x = np.mgrid[0:H, 0:W]
    d = np.sqrt(((x - W / 2) / (W / 2)) ** 2 + ((y - H * 0.55) / (H / 2)) ** 2)
    v = 1 - strength * np.clip(d - 0.55, 0, 1) ** 1.5
    a = np.asarray(im).astype(np.float32) * v[..., None]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def sun_glow(im, cx, cy, r, col=(255, 236, 180), amt=0.45):
    W, H = im.size
    y, x = np.mgrid[0:H, 0:W]
    d = np.sqrt((x - cx) ** 2 + (y - cy) ** 2) / r
    g = np.clip(1 - d, 0, 1) ** 2 * amt
    a = np.asarray(im).astype(np.float32)
    c = np.array(col, np.float32)
    a = a + (255 - a) * g[..., None] * (c / 255)
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def cover(W=1260, H=1000, variant='b'):
    bg = Image.open(L + 'bg_farm.png').convert('RGB')
    # crop: keep path centre, shift so horizon sits ~45% down
    s = W * 1.3 / bg.width
    bg = bg.resize((int(bg.width * s), int(bg.height * s)), Image.LANCZOS)
    left = (bg.width - W) // 2
    top = int(bg.height * 0.10)
    bg = bg.crop((left, top, left + W, top + H))
    bg = bg.filter(ImageFilter.GaussianBlur(5))
    bg = ImageEnhance.Color(bg).enhance(1.15)
    bg = sun_glow(bg, W * 0.22, H * 0.05, W * 0.9, amt=0.55)
    canvas = bg.convert('RGBA')

    # side characters, mid-ground
    c1 = fit_h(lay('mouse_cust_2.png'), H * 0.30)
    c2 = ImageOps.mirror(fit_h(lay('mouse_helper.png'), H * 0.30))
    c3 = fit_h(lay('mouse_cust_1.png'), H * 0.20)
    place(canvas, c3, W * 0.70, H * 0.70, blur=2.0)
    place(canvas, c1, W * 0.17, H * 0.90, blur=0.6)
    place(canvas, c2, W * 0.84, H * 0.88, blur=0.6)

    hero_name = {'a': 'hero_a_run_stack9.png', 'b': 'hero_b_run_stack5.png', 'd': 'hero_d_run_nostack.png'}[variant]
    hero = fit_h(lay(hero_name), H * (0.78 if variant == 'a' else 0.62))
    hero = ImageEnhance.Brightness(hero).enhance(1.08)
    place(canvas, hero, W * 0.50, H * 1.0, glow=0.55)

    # foreground props, slightly soft (close to lens)
    cash = fit_h(lay('props_cash.png'), H * 0.15).rotate(-14, expand=True, resample=Image.BICUBIC)
    place(canvas, cash, W * 0.07, H * 1.03, shadow=False, blur=1.2)
    tom = fit_h(lay('props_tomato.png'), H * 0.16).rotate(12, expand=True, resample=Image.BICUBIC)
    car = fit_h(lay('props_carrot.png'), H * 0.22).rotate(-25, expand=True, resample=Image.BICUBIC)
    place(canvas, car, W * 0.86, H * 1.07, shadow=False, blur=1.5)
    place(canvas, tom, W * 0.95, H * 1.04, shadow=False, blur=1.5)

    img = grade(canvas)
    img = vignette(img, 0.45)
    out = img.convert('RGBA')

    logo = Image.open(D + 'logo.png')
    lw = int(W * 0.84)
    logo = logo.resize((lw, int(logo.height * lw / logo.width)), Image.LANCZOS)
    out.alpha_composite(logo, ((W - lw) // 2, int(H * 0.025)))
    return out.convert('RGB')


if __name__ == '__main__':
    for v in sys.argv[1:] or ['b']:
        c = cover(variant=v)
        c.save(D + f'thumb_{v}.png')
        c.resize((630, 500), Image.LANCZOS).save(D + f'thumb_{v}_630.png')
