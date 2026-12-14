"""Rasterize the game's monospaced ASCII characters for the ASCII display shader."""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


resources = Path(__file__).resolve().parents[1] / "Assets/TheVent/Resources/Vent"
width, height, columns, rows = 12, 18, 8, 8
scale = 4
tones = " .`',:;^~_!-+*=><(){}[]?rctivxnzloas02359#$%@&MW"
contours = "-|/\\"
assert len(tones) == 48 and len(set(tones)) == 48
font = ImageFont.truetype(str(resources / "IBMPlexMono-Regular.ttf"), 17 * scale)


def glyph(char):
    tile = Image.new("L", (width * scale, height * scale))
    center = (tile.width // 2, tile.height // 2)
    ImageDraw.Draw(tile).text(center, char, font=font, fill=255, anchor="mm")
    return tile.resize((width, height), Image.Resampling.LANCZOS)


tiles = sorted(map(glyph, tones), key=lambda tile: sum(tile.tobytes()))
tiles.extend(map(glyph, contours))

atlas = Image.new("L", (width * columns, height * rows))
for index, tile in enumerate(tiles):
    x, y = index % columns, rows - 1 - index // columns
    atlas.paste(tile, (x * width, y * height))

# Unity's raw texture rows start at the bottom.
data = atlas.transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes()
(resources / "AsciiGlyphs.bytes").write_bytes(data)
