from pathlib import Path

from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "src" / "TriangulumSpeech.App" / "Assets" / "app.ico"
SCALE = 4
SIZE = 256


def rounded(draw, box, radius, fill, outline=None, width=1):
    draw.rounded_rectangle(
        tuple(int(value * SCALE) for value in box),
        radius=int(radius * SCALE),
        fill=fill,
        outline=outline,
        width=width * SCALE,
    )


def render():
    dimension = SIZE * SCALE
    image = Image.new("RGBA", (dimension, dimension), (16, 24, 39, 255))
    draw = ImageDraw.Draw(image)
    rounded(draw, (13, 13, 243, 243), 58, (31, 41, 63, 255), (73, 88, 122, 255), 2)

    # A page with readable lines and a folded corner.
    rounded(draw, (54, 43, 162, 211), 13, (239, 242, 255, 255), (181, 188, 217, 255), 2)
    draw.polygon(
        [(132 * SCALE, 44 * SCALE), (160 * SCALE, 72 * SCALE), (132 * SCALE, 72 * SCALE)],
        fill=(190, 196, 226, 255),
    )
    for y, end in ((99, 126), (119, 129), (139, 116)):
        draw.rounded_rectangle(
            (76 * SCALE, y * SCALE, end * SCALE, (y + 5) * SCALE),
            radius=2 * SCALE,
            fill=(94, 103, 163, 255),
        )

    # Three clear sound arcs, kept separate from the page silhouette.
    accent = (157, 148, 255, 255)
    for bounds in ((175, 83, 219, 173), (185, 98, 219, 158)):
        left, top, right, bottom = bounds
        draw.arc(
            (left * SCALE, top * SCALE, right * SCALE, bottom * SCALE),
            start=285,
            end=75,
            fill=accent,
            width=4 * SCALE,
        )
    draw.rounded_rectangle(
        (184 * SCALE, 115 * SCALE, 191 * SCALE, 141 * SCALE),
        radius=3 * SCALE,
        fill=accent,
    )

    return image.resize((SIZE, SIZE), Image.Resampling.LANCZOS)


if __name__ == "__main__":
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    render().save(OUTPUT, format="ICO", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    print(f"Generated {OUTPUT}")
