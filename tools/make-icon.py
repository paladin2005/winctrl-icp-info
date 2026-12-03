import sys
from PIL import Image, ImageDraw

SIZES = [16, 20, 24, 32, 40, 48, 64, 256]
GREEN = (150, 255, 80, 255)


def draw(s):
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=max(2, round(s * 0.18)), fill=(36, 40, 46, 255), outline=(78, 86, 96, 255) if s >= 24 else None)
    mx, my = max(1, round(s * 0.1)), max(2, round(s * 0.2))
    x0, y0, x1, y1 = mx, my, s - 1 - mx, s - 1 - my
    d.rectangle([x0, y0, x1, y1], fill=(6, 10, 4, 255))
    w, h = x1 - x0 + 1, y1 - y0 + 1
    pad = max(1, round(s / 32))
    line = max(1, s // 32)
    bar = max(2, round(w * 0.16))
    bx1 = x0 + pad + bar - 1
    d.rectangle([x0 + pad, y0 + pad + round((h - 2 * pad) * 0.4), bx1, y1 - pad], fill=GREEN)
    gx0, gx1, gy0, gy1 = bx1 + max(1, round(w * 0.1)), x1 - pad, y0 + pad, y1 - pad
    d.rectangle([gx0, gy0, gx1, gy1], outline=GREEN, width=line)
    cx = (gx0 + gx1) // 2 + round((gx1 - gx0) * 0.15)
    cy = (gy0 + gy1) // 2 - round((gy1 - gy0) * 0.15)
    arm = max(1, round(min(gx1 - gx0, gy1 - gy0) * 0.22))
    d.line([cx - arm, cy, cx + arm, cy], fill=GREEN, width=line)
    d.line([cx, cy - arm, cx, cy + arm], fill=GREEN, width=line)
    return img


images = [draw(s) for s in SIZES]
images[-1].save(sys.argv[1], format="ICO", sizes=[(s, s) for s in SIZES], append_images=images[:-1])
if len(sys.argv) > 2:
    sheet = Image.new("RGBA", (sum(SIZES) + 10 * len(SIZES), 256), (240, 240, 240, 255))
    x = 0
    for img in images:
        sheet.paste(img, (x, 0), img)
        x += img.width + 10
    sheet.save(sys.argv[2])
