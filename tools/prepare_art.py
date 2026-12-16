from collections import deque
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "art" / "source"
OUTPUT = ROOT / "Assets" / "Resources" / "Art"
OUTPUT.mkdir(parents=True, exist_ok=True)

# The image generator presents transparency as a checkerboard or white canvas.
# Remove only low-chroma pixels connected to the outside edge, preserving the
# bright highlights that are enclosed by each sprite's dark outline.
RULES = {
    "lantern-character.png": lambda r, g, b: max(r, g, b) - min(r, g, b) < 34 and min(r, g, b) > 45,
    "firefly.png": lambda r, g, b: max(r, g, b) - min(r, g, b) < 24 and min(r, g, b) > 218,
    "raindrop-hazard.png": lambda r, g, b: max(r, g, b) - min(r, g, b) < 30 and min(r, g, b) > 88,
    "ui-button.png": lambda r, g, b: max(r, g, b) - min(r, g, b) < 35 and min(r, g, b) > 145,
}


def remove_edge_background(image: Image.Image, is_background, remove_neutral_globally=False) -> Image.Image:
    image = image.convert("RGBA")
    pixels = image.load()
    width, height = image.size
    seen = bytearray(width * height)
    queue = deque()

    def add(x, y):
        index = y * width + x
        if seen[index]:
            return
        seen[index] = 1
        r, g, b, _ = pixels[x, y]
        if is_background(r, g, b):
            queue.append((x, y))

    for x in range(width):
        add(x, 0)
        add(x, height - 1)
    for y in range(height):
        add(0, y)
        add(width - 1, y)

    transparent = bytearray(width * height)
    while queue:
        x, y = queue.popleft()
        index = y * width + x
        transparent[index] = 1
        if x > 0:
            add(x - 1, y)
        if x + 1 < width:
            add(x + 1, y)
        if y > 0:
            add(x, y - 1)
        if y + 1 < height:
            add(x, y + 1)

    alpha = Image.new("L", image.size, 255)
    alpha_pixels = alpha.load()
    for y in range(height):
        row = y * width
        for x in range(width):
            r, g, b, _ = pixels[x, y]
            neutral = max(r, g, b) - min(r, g, b) < 13 and min(r, g, b) > 45
            if transparent[row + x] or (remove_neutral_globally and neutral):
                alpha_pixels[x, y] = 0
    image.putalpha(alpha)

    bbox = image.getchannel("A").getbbox()
    if bbox:
        pad = max(14, int(min(image.size) * 0.025))
        left = max(0, bbox[0] - pad)
        top = max(0, bbox[1] - pad)
        right = min(width, bbox[2] + pad)
        bottom = min(height, bbox[3] + pad)
        image = image.crop((left, top, right, bottom))
    return image


for filename, rule in RULES.items():
    src = SOURCE / filename
    if not src.exists():
        raise FileNotFoundError(src)
    # The checkerboard sometimes appears inside outlined glass areas too. Those
    # neutral checker pixels are safe to remove globally; the character artwork
    # itself uses saturated warm/cool colours and dark ink outlines.
    image = remove_edge_background(Image.open(src), rule, remove_neutral_globally=filename != "firefly.png")
    if filename == "lantern-character.png":
        image.thumbnail((700, 700), Image.Resampling.LANCZOS)
    elif filename in ("firefly.png", "raindrop-hazard.png"):
        image.thumbnail((420, 420), Image.Resampling.LANCZOS)
    else:
        image.thumbnail((1000, 420), Image.Resampling.LANCZOS)
    image.save(OUTPUT / filename, optimize=True)
    print(f"{filename}: {image.width}x{image.height}, {len((OUTPUT / filename).read_bytes()) // 1024} KB")

# Keep the full-bleed night scene vertical and optimized for mobile memory.
bg = Image.open(SOURCE / "night-garden-background.png").convert("RGB")
bg.thumbnail((720, 1280), Image.Resampling.LANCZOS)
bg.save(OUTPUT / "night-garden-background.jpg", quality=88, optimize=True, progressive=True)
print(f"night-garden-background.jpg: {bg.width}x{bg.height}, {len((OUTPUT / 'night-garden-background.jpg').read_bytes()) // 1024} KB")
