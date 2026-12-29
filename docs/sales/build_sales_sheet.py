"""Build the six-page VideoTrimmer sales sheet, in the style of the WBFonts, WBMail, WBTunes and WBDAW sales sheets.

The screenshots are docs/images/*.png (the README's), showing frames from Tears of Steel,
(CC) Blender Foundation | mango.blender.org, CC BY 3.0. Rebuild with: python docs/sales/build_sales_sheet.py
"""
from pathlib import Path
import io
import math
from PIL import Image, ImageOps
from reportlab.pdfgen import canvas
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.lib.colors import HexColor
from reportlab.lib.utils import ImageReader
import pymupdf

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(__file__).resolve().parent
QA = OUT / 'preview'
QA.mkdir(exist_ok=True)
for name, file in [('Regular', 'segoeui.ttf'), ('Bold', 'segoeuib.ttf'), ('Light', 'segoeuil.ttf')]:
    pdfmetrics.registerFont(TTFont(name, str(Path('C:/Windows/Fonts') / file)))
W, H = 1000, 700
# Warm Butter suite palette.
DARK = '#0D0F13'; WHITE = '#F2F4F8'; INK = '#14161A'; MUTED = '#A6AEBD'
BUTTER = '#F5C451'; PANEL = '#1A1C21'; GROUP = '#15171C'; RULE = '#2A2E36'; FRAME = '#4C525D'
ICON = ROOT / 'assets/VideoTrimmer.png'
SHOTS = {k: ROOT / 'docs/images' / f'{k}.png'
         for k in ['hero', 'timeline', 'exact-export', 'themes', 'settings', 'shortcuts']}
NAMES = ['Cut', 'Export', 'Keys', 'Look']
REPO_URL = 'https://github.com/dgoldwas/VideoTrimmer'
DOWNLOAD_URL = REPO_URL + '/releases/latest'
CREDIT = 'Footage: Tears of Steel, (CC) Blender Foundation | mango.blender.org, CC BY 3.0.'
PAGE_COUNT = 6
PDF_PATH = OUT / 'VideoTrimmer-Sales-Sheet.pdf'
pdf = canvas.Canvas(str(PDF_PATH), pagesize=(W, H), pageCompression=1)
pdf.setTitle('VideoTrimmer | Cut the parts you don\u2019t want')
pdf.setAuthor('Warm Butter Design')
pdf.setSubject('Six-page product sales sheet: overview, four features and feature summary')


def rect(x, y, w, h, color, r=0):
    pdf.setFillColor(HexColor(color))
    if r: pdf.roundRect(x, H - y - h, w, h, r, fill=1, stroke=0)
    else: pdf.rect(x, H - y - h, w, h, fill=1, stroke=0)


def line(x, y, x2, y2, color, width=.7):
    pdf.setStrokeColor(HexColor(color)); pdf.setLineWidth(width)
    pdf.line(x, H - y, x2, H - y2)


def text(s, x, y, size=12, color=WHITE, font='Regular'):
    pdf.setFont(font, size); pdf.setFillColor(HexColor(color)); pdf.drawString(x, H - y - size, s)


def badge(label, x, y, diameter, accent):
    rect(x, y, diameter, diameter, accent, diameter / 2)
    pdf.setFont('Bold', 9); pdf.setFillColor(HexColor(INK))
    # Digits sit on the baseline with a cap height of about 0.7 em: center that box in the circle.
    pdf.drawCentredString(x + diameter / 2, H - y - diameter / 2 - 9 * .35, label)


def para(s, x, y, w, size=12, color=WHITE, font='Regular', leading=None):
    leading = leading or size * 1.5
    rows = []; row = ''
    for word in s.split():
        test = (row + ' ' + word).strip()
        if pdfmetrics.stringWidth(test, font, size) > w and row: rows.append(row); row = word
        else: row = test
    if row: rows.append(row)
    for i, row in enumerate(rows): text(row, x, y + i * leading, size, color, font)
    return y + len(rows) * leading


def shot(key, x, y, w, shadow=True, maxh=None):
    # The PNGs have rounded, transparent corners; flatten them onto the page color.
    src = Image.open(SHOTS[key]).convert('RGBA')
    im = Image.new('RGB', src.size, DARK); im.paste(src, mask=src.getchannel('A'))
    h = w * im.height / im.width
    if maxh and h > maxh:
        neww = w * maxh / h
        x += (w - neww) / 2
        w, h = neww, maxh
    if shadow: rect(x + 5, y + 7, w, h, '#050608', 5)
    rect(x - 1, y - 1, w + 2, h + 2, FRAME, 3)
    # JPEG keeps the PDF small; at this size the screenshots stay sharp.
    data = io.BytesIO(); im.save(data, 'JPEG', quality=92, subsampling=0); data.seek(0)
    pdf.drawImage(ImageReader(data), x, H - y - h, width=w, height=h)
    return x, h


def header(label):
    pdf.drawImage(str(ICON), 40, H - 62, width=30, height=30, mask='auto')
    text('VideoTrimmer', 75, 30, 22, WHITE, 'Bold')
    text('THE FAST VIDEO TRIMMER FOR WINDOWS', 75 + pdfmetrics.stringWidth('VideoTrimmer', 'Bold', 22) + 26, 40, 8.6, MUTED, 'Bold')
    tw = pdfmetrics.stringWidth(label, 'Bold', 9)
    text(label, W - 44 - tw, 40, 9, MUTED, 'Bold')
    line(44, 75, 956, 75, RULE)


def footer(page, label):
    line(44, 662, 956, 662, RULE)
    text('VIDEOTRIMMER  /  PRODUCT OVERVIEW', 44, 676, 8, MUTED, 'Bold')
    text(label, 391, 676, 8, MUTED)
    text(f'{page:02d} / {PAGE_COUNT:02d}', 914, 675, 9, MUTED, 'Bold')


def backdrop():
    rect(0, 0, W, H, DARK)
    pdf.saveState()
    pdf.radialGradient(120, H + 40, 620, [HexColor('#2A2418'), HexColor(DARK)], extend=False)
    pdf.restoreState()
    pdf.saveState()
    pdf.radialGradient(W - 60, -60, 560, [HexColor('#171B24'), HexColor(DARK)], extend=False)
    pdf.restoreState()


def filmstrip(x, y, w, h):
    """A faint strip of film behind the cover shots: the video counterpart of WBMail's envelopes."""
    rect(x, y, w, h, GROUP)
    pdf.saveState()
    p = pdf.beginPath(); p.rect(x, H - y - h, w, h); pdf.clipPath(p, stroke=0, fill=0)
    pdf.setStrokeColor(HexColor('#22252C')); pdf.setFillColor(HexColor('#1D2026')); pdf.setLineWidth(5)
    fx, fw = x + 34, 128
    pdf.rect(fx, H - y - h - 10, fw, h + 20, stroke=1, fill=0)
    for i in range(16):
        hy = y + 6 + i * 30
        pdf.roundRect(fx + 8, H - hy - 14, 12, 14, 2, stroke=0, fill=1)
        pdf.roundRect(fx + fw - 20, H - hy - 14, 12, 14, 2, stroke=0, fill=1)
    for i in range(5):
        pdf.rect(fx + 30, H - y - 14 - i * 96 - 80, fw - 60, 80, stroke=1, fill=0)
    pdf.restoreState()


# ---- 1. Cover --------------------------------------------------------------------------------------------------
backdrop()
filmstrip(810, 76, 190, 474)
header('CUT IT. KEEP IT. DONE.')
text('CUT  /  EXPORT  /  KEYS  /  LOOK', 44, 104, 9, BUTTER, 'Bold')
text('Cut the parts', 44, 143, 49, WHITE, 'Light')
text('you don\u2019t want.', 44, 199, 49, WHITE, 'Bold')
text('Keep the rest.', 44, 266, 49, WHITE, 'Light')
text('In seconds.', 44, 322, 49, BUTTER, 'Bold')
para('A fast, free video trimmer for Windows that never makes you wait on a re-encode you didn\u2019t ask for.',
     44, 406, 345, 16, WHITE, leading=24)
para('For long recordings, game captures, TV episodes and phone videos. A two-hour 4K file trims about as fast as copying it.',
     44, 497, 340, 11.5, MUTED)
shot('hero', 431, 130, 520, maxh=320)
shot('themes', 566, 329, 370, maxh=210)
text('THE REAL APP, DARK OR LIGHT. FOOTAGE: TEARS OF STEEL, CC BY 3.0 BLENDER FOUNDATION.', 435, 555, 8.5, MUTED, 'Bold')
for i, name in enumerate(NAMES):
    x = 44 + i * 231
    rect(x, 585, 219, 59, PANEL, 4)
    text(f'0{i + 1}', x + 12, 592, 9, BUTTER, 'Bold')
    text(name, x + 12, 611, 12, WHITE, 'Bold')
    line(x + 12, 639, x + 205, 639, BUTTER if i == 0 else FRAME, 1.5)
footer(1, 'Free and open source. FFmpeg included. Windows 10 and 11.')
pdf.showPage()


def section(page, key, index, title, headline, sub, features, caption, ribbon, verb, inset=None):
    backdrop()
    header(f'0{index + 1}  /  {title.upper()}')
    text(f'0{index + 1}', 874, 92, 71, '#24272E', 'Light')
    text(title.upper(), 44, 99, 10, BUTTER, 'Bold')
    text(headline, 44, 122, 39, WHITE, 'Bold')
    para(sub, 44, 179, 802, 13, MUTED, leading=19)
    sx, sh = shot(key, 44, 234, 666, maxh=366)
    if inset:
        ikey, iw = inset
        im = Image.open(SHOTS[ikey]); ih = iw * im.height / im.width
        shot(ikey, 44 + 666 - iw + 16, 234 + sh - ih + 12, iw)
    text(caption, 44, 613, 9, MUTED)
    x = 744; y = 234
    for n, (heading, body) in enumerate(features):
        badge(str(n + 1), x, y + 3, 21, BUTTER)
        text(heading, x + 32, y, 14.1, WHITE, 'Bold')
        end = para(body, x, y + 34, 210, 11.5, MUTED, leading=17)
        assert end <= 610, heading
        y = max(y + 117, end + 21)
    rect(44, 627, 912, 23, PANEL, 3)
    rect(44, 627, 3, 23, BUTTER)
    text(ribbon, 57, 631, 10.1, WHITE, 'Bold')
    footer(page, title + '  /  ' + verb)
    pdf.showPage()


section(2, 'hero', 0, 'Cut', 'Many cuts, one pass.',
        'Mark what to keep on a filmstrip that hatches out everything you\u2019ve removed. Each kept segment gets a numbered badge.',
        [('Split and delete', 'Press S where an ad break starts and again where it ends, then Delete. That\u2019s the whole edit.'),
         ('A list of every segment', 'Its in, out, length and place in the export. Click one to set it by timecode or frame.'),
         ('Undo and projects', 'Ctrl+Z steps back through every change. Save the segment list as a project and carry on later.')],
        'Cut / three kept segments of an eight-minute film, the third selected for editing.',
        'PLAY THE EDIT  /  Hear the joins with sound, back to back, exactly as the export will join them.', 'Mark')

section(3, 'exact-export', 1, 'Export', 'Fast copy or exact frames.',
        'Fast video copy finishes in seconds without touching the picture. Exact frames re-encodes only the parts you keep.',
        [('Fast video copy', 'The original video stream is copied as-is: no loss in quality, no waiting on an encoder.'),
         ('Exact frames', 'Cuts land on the frame you chose, with High, Balanced or Small quality and an optional 1080p size.'),
         ('Plays everywhere', 'Same container as the source, or MP4, MKV or MOV, with stereo AAC audio and burned-in subtitles.')],
        'Export / an Exact frames export partway, with its own progress strip and Cancel beside it.',
        'HDR THAT LOOKS RIGHT  /  HDR10, HLG and Dolby Vision are tone-mapped to SDR, in the preview and the export.', 'Save')

section(4, 'shortcuts', 2, 'Keys', 'Keyboard first, frame by frame.',
        'The actions you use most have a shortcut, and Help > Keyboard shortcuts lists them. Zoom in to work a frame at a time.',
        [('Step and nudge', 'Arrows step a frame, Shift+arrow a second. I and O set the in and out at the playhead.'),
         ('Jump between joins', 'Space plays the edit; comma and period jump to the previous and next cut.'),
         ('Zoom to the frame', 'Ctrl+wheel zooms around the pointer, and an overview bar keeps the whole clip in view.')],
        'Keys / the shortcuts sheet, from Help > Keyboard shortcuts.',
        'EXPORT JUST SOME  /  Ctrl+click segments in the list to export only those, stitched or as separate files.', 'Step')

section(5, 'themes', 3, 'Look', 'At home on your desktop.',
        'Dark or light, with seven accent colors. The backdrop picks up a soft tint from the frame you\u2019re looking at.',
        [('Theme and accent', 'Pick both in Settings (Ctrl+,). Changes show instantly; Cancel puts the saved look back.'),
         ('A real title bar', 'File, Edit and Help menus sit in the title bar beside the file\u2019s length, frame rate and frame count.'),
         ('Huge files welcome', 'FFmpeg works in the background, so even very large MKVs open quickly and never fill memory.')],
        'Look / the same window in the dark theme with Butter and the light theme with Sky.',
        'ALWAYS CURRENT  /  One installer, FFmpeg included, and updates from GitHub releases with a checksum check.', 'Style',
        inset=('settings', 250))

# ---- 6. Features and download ---------------------------------------------------------------------------------
backdrop()
header('AT A GLANCE  /  FEATURES & DOWNLOAD')
text('THE FAST VIDEO TRIMMER', 44, 99, 10, BUTTER, 'Bold')
text('Keep what matters. All the essentials.', 44, 122, 39, WHITE, 'Bold')
para('Drop a file in, mark what to keep, press Export. MKV, MP4, MOV, AVI, WebM, TS, M2TS, WMV and more.',
     44, 179, 880, 13, MUTED, leading=19)
summary = [
    ('Fast video copy', 'Copies the original video stream, so even huge files trim in about the time it takes to copy them.'),
    ('Exact frames', 'Frame-accurate cuts with High, Balanced or Small quality, at source resolution or up to 1080p.'),
    ('Multi-cut', 'Keep many segments; split, merge, delete and undo; export stitched or as numbered clips.'),
    ('Play the edit', 'Plays the kept segments back to back with sound, the way the export will join them.'),
    ('HDR to SDR', 'HDR10, HLG and Dolby Vision tone-mapped in previews, the filmstrip, playback and the export.'),
    ('Subtitles and audio', 'Burn in text or Blu-ray and DVD subtitles; every audio track becomes stereo AAC.'),
    ('Projects', 'Save the segment list with Ctrl+S and reopen it later, even if the video has moved.'),
    ('Free and open source', 'MIT licensed, with FFmpeg bundled and self-updates from GitHub releases.'),
]
for i, (heading, body) in enumerate(summary):
    x = 44 + (i % 2) * 466; y = 222 + (i // 2) * 89
    rect(x, y, 446, 78, PANEL, 5)
    rect(x, y + 13, 3, 51, BUTTER, 1)
    text(heading, x + 17, y + 10, 14, WHITE, 'Bold')
    bottom = para(body, x + 17, y + 34, 411, 11, MUTED, leading=15)
    assert bottom <= y + 76, heading
rect(44, 591, 912, 59, '#3E3829', 4)
text('DOWNLOAD FOR WINDOWS', 60, 600, 9, BUTTER, 'Bold')
text('github.com/dgoldwas/VideoTrimmer', 60, 617, 16, WHITE, 'Bold')
pdf.linkURL(DOWNLOAD_URL, (60, H - 641, 420, H - 615), relative=0, thickness=0)
para('Free. One installer for 64-bit Windows 10 and 11, with FFmpeg included. ' + CREDIT,
     555, 600, 385, 10, MUTED, leading=14)
footer(6, 'Features & download  /  VideoTrimmer')
pdf.showPage()
pdf.save()

# Render every page for a visual check; the PDF's text stays selectable.
doc = pymupdf.open(PDF_PATH)
assert len(doc) == PAGE_COUNT
thumbs = []
for i, p in enumerate(doc):
    assert len(p.get_text()) > 300
    pix = p.get_pixmap(matrix=pymupdf.Matrix(1.5, 1.5), alpha=False)
    pix.save(QA / f'page-{i + 1}.png')
    thumbs.append(ImageOps.contain(Image.open(QA / f'page-{i + 1}.png').convert('RGB'), (700, 490)))
montage = Image.new('RGB', (1420, 10 + math.ceil(len(thumbs) / 2) * 500), '#697274')
for i, im in enumerate(thumbs): montage.paste(im, (10 + (i % 2) * 710, 10 + (i // 2) * 500))
montage.save(QA / 'all-pages.jpg', quality=95)
print(f'Created {len(doc)} pages: {PDF_PATH}')
