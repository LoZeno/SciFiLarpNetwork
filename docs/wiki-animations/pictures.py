"""The pictures of the sample products, and the cards that are held in front of the camera."""

import io

import segno
from PIL import Image, ImageDraw


def as_png(image):
    data = io.BytesIO()
    image.save(data, "PNG")
    return data.getvalue()


def blueprint():
    image = Image.new("RGB", (720, 400), "#0b1a2b")
    draw = ImageDraw.Draw(image)
    for x in range(0, image.width, 40):
        draw.line([(x, 0), (x, image.height)], fill="#12293f")
    for y in range(0, image.height, 40):
        draw.line([(0, y), (image.width, y)], fill="#12293f")
    return image, draw


def vial(dark, light):
    image, draw = blueprint()
    draw.rounded_rectangle((305, 95, 415, 350), 34, fill="#d9e2ea", outline="#7e93a5", width=6)
    draw.rounded_rectangle((317, 230, 403, 338), 26, fill=dark)
    draw.rectangle((317, 230, 403, 255), fill=light)
    draw.rounded_rectangle((295, 50, 425, 105), 10, fill="#9fb4c6", outline="#7e93a5", width=5)
    return as_png(image)


def pistol():
    image, draw = blueprint()
    draw.polygon([(270, 190), (350, 190), (315, 340), (235, 340)], fill="#5b6b7a", outline="#9fb4c6")
    draw.rounded_rectangle((190, 110, 500, 200), 18, fill="#8fa3b5", outline="#d9e2ea", width=5)
    draw.rounded_rectangle((490, 130, 570, 175), 8, fill="#6d8091", outline="#d9e2ea", width=4)
    for x in range(330, 480, 35):
        draw.rounded_rectangle((x, 125, x + 18, 185), 6, fill="#4ad0ff")
    return as_png(image)


def card(qr_text):
    """A printed card with only its QR code, so that it stands for a card of any kind."""
    image = Image.new("RGB", (460, 320), "#f4f1e8")
    draw = ImageDraw.Draw(image)
    draw.rectangle((0, 0, image.width - 1, image.height - 1), outline="#1b2a38", width=6)
    draw.rectangle((0, 0, 60, image.height), fill="#1b2a38")
    qr_code = segno.make(qr_text, error="m", micro=False)
    data = io.BytesIO()
    qr_code.save(data, kind="png", scale=280 // qr_code.symbol_size(border=2)[0], border=2)
    code = Image.open(data).convert("RGB")
    image.paste(code, (60 + (400 - code.width) // 2, (image.height - code.height) // 2))
    return as_png(image)
