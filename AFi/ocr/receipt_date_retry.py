"""Conservative local re-recognition of a damaged fiscal date."""
import math
import re
from datetime import datetime, date
from copy import deepcopy
from PIL import Image, ImageOps
from extract_items import extract_receipt_datetime, detect_receipt_type, _RECEIPT_DATE

_DATE_LINE = re.compile(r'(\d{2})\.(\d{2})\.(\d{2}|20\d{2})\s+(\d{2}:\d{2}(?::\d{2})?)')
_REGISTER = re.compile(r'^[РP][НH]\s*[КK][КK][ТT]\s*\d{8,}$', re.I)


def _parse(text):
    m = _DATE_LINE.fullmatch(text.strip())
    if not m:
        return None, None
    day, month, year, clock = m.groups()
    year = '20' + year if len(year) == 2 else year
    digits = day + month + year
    try:
        value = datetime.fromisoformat(f'{year}-{month}-{day}T{clock}')
    except ValueError:
        value = None
    return (digits, clock), value


def find_damaged_date(rows):
    """Only a single standalone impossible date immediately after RN KKT."""
    if detect_receipt_type(rows) != 'products':
        return None
    texts = [' '.join(b['text'] for b in row).strip() for row in rows]
    found = []
    for i, row in enumerate(rows):
        if i == 0 or len(row) != 1 or not _REGISTER.fullmatch(texts[i-1]):
            continue
        parts, value = _parse(texts[i])
        if parts and value is None:
            # Time must itself be valid; only calendar errors are retried.
            try:
                datetime.fromisoformat('2000-01-01T' + parts[1])
            except ValueError:
                continue
            found.append(i)
    if len(found) != 1:
        return None
    i = found[0]
    if any(_RECEIPT_DATE.search(t) for j,t in enumerate(texts) if j != i):
        return None
    return i


def _crop(image, ocr_size, bbox):
    """Map OCR coordinates to EXIF-oriented original; rectify quadrilateral."""
    w,h = image.size
    ow,oh = ocr_size
    if ow <= 0 or oh <= 0 or len(bbox) != 4:
        raise ValueError('invalid crop geometry')
    pts = [(x*w/ow,y*h/oh) for x,y in bbox]
    if any(not math.isfinite(v) for p in pts for v in p) or any(not (0 <= x <= w and 0 <= y <= h) for x,y in pts):
        raise ValueError('crop outside image')
    a,b,c,d = pts
    width = max(math.dist(a,b),math.dist(d,c))
    height = max(math.dist(a,d),math.dist(b,c))
    if width < 10 or height < 5 or width/height < 2 or width/height > 30:
        raise ValueError('unexpected date crop size')
    scale = min(3, max(1, 96/height), 1800/width)
    size = (max(1,round(width*scale)),max(1,round(height*scale)))
    quad = tuple(v for p in (a,d,c,b) for v in p)
    crop = image.transform(size, Image.Transform.QUAD, quad, Image.Resampling.BICUBIC)
    return ImageOps.expand(crop.convert('RGB'), border=12, fill='white')


def retry_receipt_datetime(rows, original_image, ocr_size, recognize, *, today=None):
    """recognize(PIL image) -> list of {text, confidence}; never mutates rows.

    Return (ISO date/time or None, diagnostic dict). Two matching passes are
    required, with exactly one changed date digit and unchanged clock.
    """
    info = {'status': 'not_eligible', 'attempts': []}
    today = today or date.today()
    if extract_receipt_datetime(rows, today=today) is not None:
        return None, info
    i = find_damaged_date(rows)
    if i is None:
        return None, info
    raw = rows[i][0]['text']
    info.update(status='rejected', raw=raw, row_index=i, bbox=rows[i][0]['bbox'])
    old,_ = _parse(raw)
    try:
        crop = _crop(original_image, ocr_size, rows[i][0]['bbox'])
        variants = (crop, ImageOps.autocontrast(ImageOps.grayscale(crop)).convert('RGB'))
        accepted = []
        for variant in variants:
            blocks = recognize(variant)
            if not blocks or any(not isinstance(b['text'],str) or not math.isfinite(b['confidence']) or not 0.8 <= b['confidence'] <= 1 for b in blocks):
                info['attempts'].append({'status':'low_confidence_or_empty'})
                continue
            text = ' '.join(b['text'].strip() for b in blocks)
            parts,value = _parse(text)
            info['attempts'].append({'text':text, 'confidence':min(b['confidence'] for b in blocks)})
            if not value or value.date() > today or parts[1] != old[1] or sum(a!=b for a,b in zip(parts[0],old[0])) != 1:
                continue
            # Reuse full-document contextual checks on a private copy.
            trial = deepcopy(rows)
            trial[i][0]['text'] = text
            result = extract_receipt_datetime(trial, today=today)
            if result:
                accepted.append(result)
        if len(accepted) == 2 and accepted[0] == accepted[1]:
            info['status'] = 'accepted'
            return accepted[0], info
    except Exception as exc:
        info['status'] = 'error'
        info['error_type'] = type(exc).__name__
    return None, info
