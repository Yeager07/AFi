# ============================================================
# app.py — FastAPI-микросервис для OCR чеков AFi
# ============================================================
# Версия 2.4 (декабрь 2026).
# Изменение: локальное повторное OCR повреждённой даты.
# Изменение: дата и время покупки в ответе OCR.
# Изменение: локальная диагностика OCR через AFi_OCR_DUMP=1.
# Параметр ?debug=1 по-прежнему возвращает строки (rows) в JSON.
# ============================================================

import io
import os
import tempfile
import json
from copy import deepcopy
from datetime import datetime
from pathlib import Path
from uuid import uuid4
from fastapi import FastAPI, File, UploadFile, HTTPException, Query
from fastapi.responses import JSONResponse
from PIL import Image, ImageOps

os.environ["PADDLE_PDX_CACHE_HOME"] = r"C:\paddlex_cache"
os.environ["PADDLE_OCR_BASE_DIR"] = r"C:\paddlex_cache\paddleocr"

from paddleocr import PaddleOCR

from extract_items import (
    group_into_rows,
    parse_structured_items,
    find_total,
    detect_receipt_type,
    extract_receipt_datetime,
)

from receipt_date_retry import retry_receipt_datetime

app = FastAPI(title="AFi OCR Service")

MAX_SIDE = 2500
DUMP_ENABLED = os.environ.get("AFi_OCR_DUMP", "0") == "1"
DUMP_DIR = Path(__file__).resolve().parent / "debug_ocr"


def recognize_date_crop(image):
    """Повторное OCR локального фрагмента, временный файл удаляется всегда."""
    path = None
    try:
        with tempfile.NamedTemporaryFile(delete=False, suffix=".png") as tmp:
            path = tmp.name
            image.save(tmp, format="PNG")
        blocks = []
        for res in ocr.predict(path):
            for text, score in zip(res['rec_texts'], res['rec_scores']):
                blocks.append({"text": text, "confidence": float(score)})
        return blocks
    finally:
        if path is not None:
            Path(path).unlink(missing_ok=True)


def save_ocr_dump(data):
    """Сохраняет диагностику локально; ошибка записи не ломает OCR."""
    path = None
    try:
        DUMP_DIR.mkdir(parents=True, exist_ok=True)
        stamp = datetime.now().strftime("%Y%m%d_%H%M%S_%f")
        path = DUMP_DIR / f"receipt_{stamp}_{uuid4().hex[:8]}.json"
        with path.open("x", encoding="utf-8") as out:
            json.dump(data, out, ensure_ascii=False, indent=2, allow_nan=False)
        print(f"[OCR DEBUG] Диагностика: {path}")
    except Exception as exc:
        if path is not None:
            try:
                path.unlink(missing_ok=True)
            except OSError:
                pass
        print(f"[OCR DEBUG] Не удалось сохранить диагностику: {exc}")


print("Инициализация PaddleOCR...")
ocr = PaddleOCR(
    lang="ru",
    use_doc_orientation_classify=False,
    use_doc_unwarping=False,
    use_textline_orientation=False
)
print("PaddleOCR готов к работе.")


@app.post("/api/ocr")
async def recognize_receipt(
    file: UploadFile = File(...),
    debug: bool = Query(False, description="Вернуть строки OCR для отладки"),
):
    if not file.content_type or not file.content_type.startswith("image/"):
        raise HTTPException(status_code=400, detail="Файл должен быть изображением")

    tmp_path = None
    dump = None
    try:
        contents = await file.read()
        print(f"[OCR] Получен файл: {file.filename}, размер: {len(contents)} байт")

        if len(contents) == 0:
            raise HTTPException(status_code=400, detail="Файл пустой")

        image = Image.open(io.BytesIO(contents))
        exif_orientation = image.getexif().get(274, None)
        print(f"[OCR] Размер: {image.size[0]}x{image.size[1]}, "
              f"режим: {image.mode}, EXIF orientation: {exif_orientation}")
        if DUMP_ENABLED:
            dump = {
                "schema_version": 1,
                "service_version": "2.4",
                "filename": file.filename,
                "image_size_original": list(image.size),
                "exif_orientation": exif_orientation,
            }

        image = ImageOps.exif_transpose(image)
        if image.mode != "RGB":
            image = image.convert("RGB")
        print(f"[OCR] После exif_transpose: {image.size[0]}x{image.size[1]}")

        original_image = image
        max_dim = max(image.size)
        if max_dim > MAX_SIDE:
            ratio = MAX_SIDE / max_dim
            new_size = (int(image.size[0] * ratio), int(image.size[1] * ratio))
            image = image.resize(new_size, Image.LANCZOS)
            print(f"[OCR] После даунскейла: {image.size[0]}x{image.size[1]}")

        with tempfile.NamedTemporaryFile(delete=False, suffix=".png") as tmp:
            image.save(tmp.name, format="PNG", optimize=False)
            tmp_path = tmp.name
        print(f"[OCR] Временный PNG: {os.path.getsize(tmp_path)} байт")

        result = ocr.predict(tmp_path)

        blocks = []
        for res in result:
            texts = res['rec_texts']
            scores = res['rec_scores']
            polys = res['rec_polys']
            for i in range(len(texts)):
                blocks.append({
                    "text": texts[i],
                    "confidence": float(scores[i]),
                    "bbox": polys[i].tolist()
                })
        print(f"[OCR] Распознано блоков: {len(blocks)}")

        if dump is not None:
            dump["image_size_ocr"] = list(image.size)
            dump["blocks"] = deepcopy(blocks)

        rows = group_into_rows(blocks)
        if dump is not None:
            dump["rows"] = deepcopy(rows)

        # Временная диагностика OCR
        print("\n========== OCR ROWS ==========")
        for i, row in enumerate(rows):
            print(f"{i:03d}: {[item['text'] for item in row]}")
        print("==============================\n")

        receipt_type = detect_receipt_type(rows)
        items = parse_structured_items(rows)
        receipt_datetime = None
        if items:
            try:
                receipt_datetime = extract_receipt_datetime(rows)
                if receipt_datetime is None:
                    receipt_datetime, retry_info = retry_receipt_datetime(
                        rows, original_image, image.size, recognize_date_crop)
                    if dump is not None:
                        dump["date_retry"] = retry_info
                    print(f"[OCR] Повторное OCR даты: {retry_info['status']}")
            except Exception as exc:
                # Не прерываем успешное распознавание позиций из-за даты.
                print(f"[OCR] Ошибка извлечения даты: {type(exc).__name__}")

        # Временная диагностика позиций
        print("\n========== OCR ITEMS ==========")
        for i, item in enumerate(items):
            print(f"{i + 1:03d}: {item}")
        print("===============================\n")
        print(
            f"[OCR] Сумма quantity * price: "
            f"{sum(i['quantity'] * i['price'] for i in items):.2f}"
        )

        total, _ = find_total(rows)

        items_sum = round(sum(i["total"] for i in items), 2)
        print(f"[OCR] Тип: {receipt_type}, строк: {len(rows)}, "
              f"позиций: {len(items)}, сумма позиций: {items_sum}, "
              f"ИТОГО чека: {total}")

        response = {
            "items": items,
            "total": items_sum,
            "receipt_type": receipt_type,
            "receipt_total": total,
            "receipt_datetime": receipt_datetime,
        }

        if dump is not None:
            dump.update(response)
            dump["quantity_price_sum"] = round(
                sum(i['quantity'] * i['price'] for i in items), 2
            )

        if debug:
            response["rows"] = [
                " ".join(t['text'] for t in row) for row in rows
            ]

        return JSONResponse(content=response)

    except HTTPException:
        raise
    except Exception as e:
        if dump is not None:
            dump["error"] = str(e)
        import traceback
        traceback.print_exc()
        raise HTTPException(status_code=500, detail=f"Ошибка OCR: {str(e)}")
    finally:
        if dump is not None:
            save_ocr_dump(dump)
        if tmp_path and os.path.exists(tmp_path):
            try: os.unlink(tmp_path)
            except: pass


if __name__ == "__main__":
    import uvicorn
    uvicorn.run(app, host="0.0.0.0", port=8000)
