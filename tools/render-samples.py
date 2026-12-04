import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

SCALE = 4
DOT = 3
MARGIN = 24
ON = (121, 255, 19)
OFF = (18, 26, 14)
BACKGROUND = (7, 10, 6)
GLOW = 0.45


def read_pbm(path):
    data = path.read_bytes()
    parts = data.split(b"\n", 2)
    if parts[0] != b"P4":
        raise ValueError(f"{path} is not a binary PBM")
    width, height = (int(v) for v in parts[1].split())
    bits = parts[2]
    stride = (width + 7) // 8
    return width, height, [[bool(bits[y * stride + x // 8] & (0x80 >> (x % 8))) for x in range(width)] for y in range(height)]


def render(path, target):
    width, height, pixels = read_pbm(path)
    size = (width * SCALE + 2 * MARGIN, height * SCALE + 2 * MARGIN)
    image = Image.new("RGB", size, BACKGROUND)
    dots = Image.new("L", size, 0)
    draw = ImageDraw.Draw(image)
    mask = ImageDraw.Draw(dots)
    for y, row in enumerate(pixels):
        for x, lit in enumerate(row):
            left, top = MARGIN + x * SCALE, MARGIN + y * SCALE
            box = [left, top, left + DOT - 1, top + DOT - 1]
            if lit:
                mask.rectangle(box, fill=255)
            else:
                draw.rectangle(box, fill=OFF)
    glow = dots.filter(ImageFilter.GaussianBlur(SCALE)).point(lambda v: int(v * GLOW))
    color = Image.new("RGB", size, ON)
    image.paste(color, (0, 0), glow)
    image.paste(color, (0, 0), dots)
    image.save(target, optimize=True)


def main():
    if len(sys.argv) != 3:
        print("usage: render-samples.py <folder with .pbm frames> <folder for the .png images>")
        return 1
    source, target = Path(sys.argv[1]), Path(sys.argv[2])
    target.mkdir(parents=True, exist_ok=True)
    for path in sorted(source.glob("*.pbm")):
        render(path, target / f"{path.stem}.png")
        print(f"{path.stem}.png")
    return 0


if __name__ == "__main__":
    sys.exit(main())
