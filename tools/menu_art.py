"""Bake the Vita shell. Original game artwork is streamed from the user's files at runtime."""
import gzip
import sys
import struct
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

# The row order matches Menu.cs. A row's detail is shown while it has focus.
TITLE, SINGLE, LOAD, OPTIONS, HELP, EXIT, MAP, CLASSIC, LEADERBOARDS, CURSOR, DIFFICULTY = range(11)
UNAVAILABLE = "This build supports standard Classic campaigns."
PAGES = [
    ("Main menu", [
        ("Single Player", "Choose a game mode.", True),
        ("Load Game", "View campaign save status.", True),
        ("Multiplayer", "Online play requires Steam networking.", False),
        ("Leaderboards", "Check the status of online rankings.", True),
        ("Options", "Open gameplay, audio, video, controls, and accessibility settings.", True),
        ("Help & Info", "See the Vita controls.", True),
        ("Exit Game", "Close ChocolateCake.", True),
    ]),
    ("Single Player", [
        ("Classic", "Choose one of the seven standard plague types.", True),
        ("Outbreak", UNAVAILABLE, False),
        ("The Cure", UNAVAILABLE, False),
        ("Speed Run", UNAVAILABLE, False),
        ("Official Scenarios", UNAVAILABLE, False),
        ("Custom Scenarios", UNAVAILABLE, False),
        ("Tutorial", UNAVAILABLE, False),
    ]),
    ("Load Game", [("Resume saved campaign", "Open the latest Classic campaign saved from the pause menu.", True),
                   ("Back", "Return to the main menu.", True)]),
    ("Options", [
        ("Gameplay", "Choose your difficulty when starting a campaign.", False),
        ("Audio", "The game uses a fixed stereo mix.", False),
        ("Video", "The Vita renderer uses the native 960 × 544 resolution.", False),
        ("Controls", "Change the world map cursor speed.", True),
        ("Accessibility", "The Vita menu currently uses a fixed text size and UI language.", False),
    ]),
    ("Help & Info", [
        ("Back", """D-pad / left stick   Move
Cross   Select
Circle   Back
L / R shoulders   L2 / R2
Rear lower left / right   L3 / R3""", True),
    ]),
    ("Exit Game", [
        ("No", "Return to the title menu.", True),
        ("Yes", "Close ChocolateCake and return to the Vita home screen.", True),
    ]),
    ("World map", []),
    ("Classic", [
        (name, "Choose a difficulty for this campaign.", True)
        for name in ("Bacteria","Virus","Fungus","Parasite","Prion","Nano-Virus","Bio-Weapon")
    ]),
    ("Leaderboards", [("Back", "Online rankings require Steam services.", True)]),
    ("Cursor speed", [
        ("Standard", "Use the standard speed for map exploration.", True),
        ("Fast", "Move the map cursor 75% faster.", True),
        ("Back", "Return to Options.", True),
    ]),
    ("Difficulty", [
        ("Casual", "Start a Classic campaign on Casual.", True),
        ("Normal", "Start a Classic campaign on Normal.", True),
        ("Brutal", "Start a Classic campaign on Brutal.", True),
        ("Mega Brutal", "Start a Classic campaign on Mega Brutal.", True),
    ]),
]
BG = "#101b23"
PANEL = "#192a35"
EDGE = "#365365"
TEXT = "#f0f4f1"
MUTED = "#a8bdc5"
ACCENT = "#8ce4d0"
CARD = (446, 134, 466, 330)


def font(size, bold=False):
    return ImageFont.truetype("DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf", size)


def wrap(draw, text, width, body_font):
    result = []
    for paragraph in text.splitlines():
        line = ""
        for word in paragraph.split():
            candidate = f"{line} {word}" if line else word
            if line and draw.textlength(candidate, font=body_font) > width:
                result.append(line)
                line = word
            else:
                line = candidate
        result.append(line)
    return "\n".join(result)


def render(page, heading, rows):
    im = Image.new("RGBA", (960, 544), BG)
    draw = ImageDraw.Draw(im)
    draw.rectangle((0, 0, 960, 6), fill=ACCENT)
    draw.text((48, 26), "CHOCOLATECAKE", fill=ACCENT, font=font(17, True))
    draw.text((48, 53), heading, fill=TEXT, font=font(35, True))
    draw.line((48, 105, 912, 105), fill=EDGE)
    if page == MAP:
        draw.text((48, 110), "Left stick  Move     R or tap  Inspect     Circle  Back", fill=MUTED, font=font(17))
        return im, []
    draw.text((48, 499), "×  Select     ○  Back", fill=TEXT, font=font(18))
    if page == OPTIONS:
        draw.text((680, 499), "L / R   Change tab", fill=MUTED, font=font(18))
    cards = []
    for label, detail, _ in rows:
        card = Image.new("RGBA", CARD[2:], PANEL)
        d = ImageDraw.Draw(card)
        d.rectangle((0, 0, card.width-1, card.height-1), outline=EDGE, width=1)
        if page == TITLE or (page == SINGLE and label == "Classic"):
            # The native loader can paint the cover area's logo and background from the original files.
            d.rectangle((16, 16, card.width-17, 197), fill=BG)
            if page == TITLE:
                d.text((40, 80), "Plague Inc. Evolved", fill=TEXT, font=font(27, True))
            y = 214
        else:
            y = 30
        d.text((26, y), label if page not in (LOAD, HELP, LEADERBOARDS) else heading,
               fill=TEXT, font=font(27, True))
        body = font(18)
        d.multiline_text((26, y+48), wrap(d, detail, card.width-52, body), fill=MUTED, font=body, spacing=10)
        cards.append(card)
    return im, cards


def make_ngui(path):
    """Pack a bitmap font and two sliced frame sprites for the Vita menu."""
    width, height, size = 512, 256, 21
    texture = Image.new("RGBA", (width, height))
    draw = ImageDraw.Draw(texture)
    for x, color in [(0, EDGE), (10, ACCENT)]:
        draw.rectangle((x, 0, x+7, 7), fill=color)
        draw.rectangle((x+2, 2, x+5, 5), fill=PANEL)
    face = font(size)
    ascent, _ = face.getmetrics()
    glyphs = []
    characters = "".join(chr(code) for code in range(32, 127)) + "›"
    for i, char in enumerate(characters):
        left, top, right, bottom = face.getbbox(char, anchor="ls")
        x, y = 2+(i%16)*32, 12+(i//16)*38
        advance = round(face.getlength(char))
        if right>left and bottom>top:
            draw.text((x-left, y-top), char, fill="white", font=face, anchor="ls")
        glyphs.append((ord(char), x, y, right-left, bottom-top, left, ascent+top, advance))
    with path.open("wb") as f:
        f.write(struct.pack("<4s5i", b"NG01", width, height, size, ascent, len(glyphs)))
        for glyph in glyphs:
            f.write(struct.pack("<8i", *glyph))
        f.write(texture.tobytes())
        f.write(bytes([len(PAGES)]))
        for _, rows in PAGES:
            f.write(bytes([len(rows)]))
            for label, _, active in rows:
                text=label.encode("utf-8")
                assert len(text)<128
                f.write(bytes([active,len(text)])+text)


def build(out):
    out.mkdir(exist_ok=True, parents=True)
    make_ngui(out / "ngui.bin")
    for page, (heading, rows) in enumerate(PAGES):
        surface, cards = render(page, heading, rows)
        with (out / f"{page}.gz").open("wb") as output, gzip.GzipFile(fileobj=output, mode="wb", mtime=0) as raw:
            raw.write(bytes([len(rows)]))
            raw.write(surface.tobytes())
            for card in cards:
                raw.write(card.tobytes())


if __name__ == "__main__":
    build(Path(sys.argv[1]))
