"""Rebuild the 1.1 update badge from the original tracked artwork (Pillow)."""
import io
import subprocess
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
FONT = Path('/System/Library/Fonts/Supplemental')
def font(name, size):
    return ImageFont.truetype(str(FONT / name), size)
def original(name):
    return Image.open(io.BytesIO(subprocess.check_output(['git', 'show', 'HEAD:' + name], cwd=ROOT))).convert('RGB')
cream = (236, 231, 220)
gold = (226, 178, 80)
bg = (20, 19, 16)
im = original('About/Preview.png')
d = ImageDraw.Draw(im)
# Keep the portrait, lasers, title and chart. The badge sits in the unused corner.
d.rounded_rectangle((22, 20, 479, 113), radius=12, fill=gold, outline=cream, width=2)
d.text((42, 25), 'UPDATED!', font=font('Arial Black.ttf', 34), fill=bg)
d.text((42, 72), 'NOW WITH MORE RANDY!', font=font('Arial Bold.ttf', 28), fill=bg)
d.rectangle((552, 212, 1262, 250), fill=bg)
d.text((560, 215), 'Random threats. Random rewards. Random timing.', font=font('Arial Bold.ttf', 25), fill=cream)
d.rectangle((547, 651, 1270, 711), fill=bg)
d.text((556, 652), 'Your ranges. Your odds. Your level of chaos.', font=font('Arial.ttf', 22), fill=cream)
d.text((556, 683), 'Configure sizes, rewards, timing and individual events.', font=font('Arial.ttf', 21), fill=gold)
im.save(ROOT / 'About/Preview.png', optimize=True)
icon = original('About/ModIcon.png')
d = ImageDraw.Draw(icon)
d.rectangle((0, 222, 255, 255), fill=gold)
d.text((14, 225), 'MORE RANDY!', font=font('Arial Black.ttf', 25), fill=bg)
icon.save(ROOT / 'About/ModIcon.png', optimize=True)
