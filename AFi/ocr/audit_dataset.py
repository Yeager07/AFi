# ============================================================
# audit_dataset.py — Аудит датасета чеков AFi
# ============================================================
# Версия 3.0. Использует новый extract_items v3.
# ============================================================

import os
os.environ["PADDLE_PDX_CACHE_HOME"] = r"C:\paddlex_cache"
os.environ["PADDLE_OCR_BASE_DIR"] = r"C:\paddlex_cache\paddleocr"

import argparse
import json
import re
import sys
import tempfile
import time
import traceback
from datetime import datetime
from pathlib import Path

from PIL import Image, ImageOps
from paddleocr import PaddleOCR

from extract_items import (
    group_into_rows,
    parse_structured_items,
    find_total,
    detect_receipt_type,
)


MAX_SIDE = 2500
IMAGE_EXTS = {".jpg", ".jpeg", ".png", ".webp"}
MATCH_TOLERANCE_RUB = 2.0
MATCH_TOLERANCE_PCT = 0.01


# ============================================================
# Файлы
# ============================================================

def find_images(root: Path) -> list[Path]:
    result = []
    for path in sorted(root.rglob("*")):
        if path.is_file() and path.suffix.lower() in IMAGE_EXTS:
            result.append(path)
    return result


def infer_store_name(image_path: Path, root: Path) -> str:
    try:
        rel = image_path.relative_to(root)
    except ValueError:
        return "unknown"
    parts = rel.parts
    if len(parts) >= 2:
        return parts[0]
    stem = image_path.stem
    if "_" in stem:
        return stem.split("_", 1)[0]
    return "unknown"


def _save_json(path: Path, data) -> None:
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)


def _save_rows(path: Path, rows: list) -> None:
    with open(path, "w", encoding="utf-8") as f:
        for i, row in enumerate(rows, 1):
            texts = [item["text"] for item in row]
            f.write(f"{i:03d}: {texts}\n")


# ============================================================
# Прогон
# ============================================================

def process_receipt(image_path: Path, ocr: PaddleOCR, out_dir: Path) -> dict:
    result = {
        "file": str(image_path),
        "blocks_count": 0,
        "rows_count": 0,
        "receipt_type": None,
        "items_count": 0,
        "items_sum": 0.0,
        "total_found": None,
        "total_source_row": None,
        "total_inferred": False,
        "sum_matches": None,
        "error": None,
        "elapsed_sec": 0.0,
        "rows_sample": [],
    }

    tmp_path = None
    t0 = time.time()

    try:
        image = Image.open(image_path)
        image = ImageOps.exif_transpose(image)
        if image.mode != "RGB":
            image = image.convert("RGB")

        max_dim = max(image.size)
        if max_dim > MAX_SIDE:
            ratio = MAX_SIDE / max_dim
            new_size = (int(image.size[0] * ratio), int(image.size[1] * ratio))
            image = image.resize(new_size, Image.LANCZOS)

        with tempfile.NamedTemporaryFile(delete=False, suffix=".png") as tmp:
            image.save(tmp.name, format="PNG", optimize=False)
            tmp_path = tmp.name

        ocr_result = ocr.predict(tmp_path)

        blocks = []
        for res in ocr_result:
            texts = res["rec_texts"]
            scores = res["rec_scores"]
            polys = res["rec_polys"]
            for i in range(len(texts)):
                blocks.append({
                    "text": texts[i],
                    "confidence": float(scores[i]),
                    "bbox": polys[i].tolist(),
                })
        result["blocks_count"] = len(blocks)
        _save_json(out_dir / "blocks.json", blocks)

        rows = group_into_rows(blocks)
        result["rows_count"] = len(rows)
        _save_rows(out_dir / "rows.txt", rows)

        result["receipt_type"] = detect_receipt_type(rows)

        items = parse_structured_items(rows)
        result["items_count"] = len(items)
        result["items_sum"] = round(sum(i["total"] for i in items), 2)
        _save_json(out_dir / "items.json", items)

        total, total_row = find_total(rows)
        result["total_source_row"] = total_row

        if items and result["items_sum"] > 0:
            if total is None:
                total = result["items_sum"]
                result["total_inferred"] = True
        result["total_found"] = total

        if total is not None and result["items_sum"] > 0 and not result["total_inferred"]:
            diff = abs(result["items_sum"] - total)
            tolerance = max(MATCH_TOLERANCE_RUB, total * MATCH_TOLERANCE_PCT)
            result["sum_matches"] = diff <= tolerance

        sample = []
        for i, row in enumerate(rows):
            line = " ".join(item["text"] for item in row)
            if i < 3 or i >= len(rows) - 3:
                sample.append(line)
            elif i == 3 and len(rows) > 6:
                sample.append("...")
        result["rows_sample"] = sample

    except Exception as e:
        result["error"] = f"{type(e).__name__}: {e}"
        traceback.print_exc()
    finally:
        if tmp_path and os.path.exists(tmp_path):
            try:
                os.unlink(tmp_path)
            except Exception:
                pass
        result["elapsed_sec"] = round(time.time() - t0, 2)

    return result


# ============================================================
# Markdown-отчёт
# ============================================================

def write_markdown_report(results: list, output_dir: Path) -> None:
    lines = []
    lines.append("# Аудит датасета чеков AFi\n")
    lines.append(f"Сгенерировано: {datetime.now().strftime('%Y-%m-%d %H:%M')}\n")
    lines.append(f"Всего чеков: {len(results)}\n")
    lines.append("")

    by_store: dict[str, list] = {}
    for r in results:
        by_store.setdefault(r["store"], []).append(r)

    lines.append("## Сводка по магазинам\n")
    lines.append("| Магазин | Чеков | С позициями | 0 позиций | Сходится | Не сходится | Расчёт | Тип |")
    lines.append("|---|---|---|---|---|---|---|---|")

    for store, rs in sorted(by_store.items()):
        n = len(rs)
        with_items = sum(1 for r in rs if r["items_count"] > 0 and not r["error"])
        zero = sum(1 for r in rs if r["items_count"] == 0 and not r["error"])
        match = sum(1 for r in rs if r["sum_matches"] is True)
        mismatch = sum(1 for r in rs if r["sum_matches"] is False)
        inferred = sum(1 for r in rs if r["total_inferred"])
        types = set(r["receipt_type"] for r in rs if r["receipt_type"])
        types_str = ", ".join(sorted(types)) if types else "—"
        lines.append(
            f"| {store} | {n} | {with_items} | {zero} | {match} | {mismatch} | {inferred} | {types_str} |"
        )
    lines.append("")

    lines.append("## Проблемные чеки\n")
    lines.append("| # | Файл | Магазин | Тип | Позиций | Сумма | ИТОГО | Сходится |")
    lines.append("|---|---|---|---|---|---|---|---|")

    problems = [
        r for r in results
        if r["error"] or r["items_count"] == 0 or r["sum_matches"] is False
    ]
    for r in problems:
        if r["sum_matches"] is True:
            match_str = "✓"
        elif r["sum_matches"] is False:
            match_str = "✗"
        elif r["total_inferred"]:
            match_str = "~ (расчёт)"
        else:
            match_str = "—"
        total_str = "—"
        if r["total_found"] is not None:
            total_str = f"{r['total_found']}"
            if r["total_inferred"]:
                total_str += " (расчёт)"
        lines.append(
            f"| {r['slug']} | {Path(r['file']).name} | {r['store']} | "
            f"{r['receipt_type']} | {r['items_count']} | {r['items_sum']:.2f} | "
            f"{total_str} | {match_str} |"
        )
    lines.append("")

    lines.append("## Детально по каждому чеку\n")
    for r in results:
        lines.append(f"### {r['slug']} — {r['store']}")
        lines.append(f"- Файл: `{r['file']}`")
        lines.append(f"- Тип: **{r['receipt_type']}**")
        lines.append(f"- Блоков: {r['blocks_count']}, строк: {r['rows_count']}")
        lines.append(f"- Позиций: {r['items_count']}, сумма: {r['items_sum']:.2f}")
        total_str = "—"
        if r["total_found"] is not None:
            total_str = f"{r['total_found']}"
            if r["total_inferred"]:
                total_str += " *(расчёт по позициям)*"
            elif r["total_source_row"]:
                total_str += f"  (`{r['total_source_row']}`)"
        lines.append(f"- ИТОГО: {total_str}")
        if r["total_inferred"]:
            lines.append(f"- Сходится: ~ (по расчёту)")
        else:
            lines.append(f"- Сходится: {r['sum_matches']}")
        lines.append(f"- Время: {r['elapsed_sec']} сек")
        if r["error"]:
            lines.append(f"- ОШИБКА: `{r['error']}`")
        lines.append("")

    with open(output_dir / "audit_report.md", "w", encoding="utf-8") as f:
        f.write("\n".join(lines))


# ============================================================
# main
# ============================================================

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--input", default="../dataset/raw")
    parser.add_argument("--output", default="../dataset/audit")
    parser.add_argument("--limit", type=int, default=None)
    parser.add_argument("--skip-existing", action="store_true")
    args = parser.parse_args()

    input_dir = Path(args.input).resolve()
    output_dir = Path(args.output).resolve()

    if not input_dir.exists():
        print(f"[ERROR] Папка не найдена: {input_dir}")
        sys.exit(1)

    output_dir.mkdir(parents=True, exist_ok=True)

    images = find_images(input_dir)
    if not images:
        print(f"[ERROR] В папке нет картинок: {input_dir}")
        sys.exit(1)

    if args.limit:
        images = images[: args.limit]

    print(f"Найдено чеков: {len(images)}")
    print(f"Вход:  {input_dir}")
    print(f"Выход: {output_dir}\n")

    print("Инициализация PaddleOCR...")
    ocr = PaddleOCR(
        lang="ru",
        use_doc_orientation_classify=False,
        use_doc_unwarping=False,
        use_textline_orientation=False,
    )
    print("PaddleOCR готов.\n")

    results = []
    t_start = time.time()

    for i, image_path in enumerate(images, 1):
        store = infer_store_name(image_path, input_dir)
        slug = f"{i:03d}_{image_path.stem}"
        slug = re.sub(r"[^\w.-]", "_", slug)
        receipt_out = output_dir / slug
        receipt_out.mkdir(parents=True, exist_ok=True)

        if args.skip_existing and (receipt_out / "result.json").exists():
            print(f"[{i}/{len(images)}] {image_path.name} — пропуск")
            with open(receipt_out / "result.json", encoding="utf-8") as f:
                cached = json.load(f)
            cached["store"] = store
            cached["slug"] = slug
            results.append(cached)
            continue

        print(f"[{i}/{len(images)}] {image_path.name} ({store})...",
              end=" ", flush=True)

        r = process_receipt(image_path, ocr, receipt_out)
        r["store"] = store
        r["slug"] = slug

        _save_json(receipt_out / "result.json", r)

        if r["error"]:
            print(f"ERROR: {r['error'][:60]}")
        elif r["items_count"] == 0:
            print(f"0 позиций (type={r['receipt_type']}, rows={r['rows_count']})")
        else:
            if r["sum_matches"] is True:
                match = "✓"
            elif r["sum_matches"] is False:
                match = "✗"
            elif r["total_inferred"]:
                match = "~"
            else:
                match = "?"
            total_str = "—"
            if r["total_found"] is not None:
                total_str = f"{r['total_found']:.2f}"
                if r["total_inferred"]:
                    total_str += "*"
            print(f"{r['items_count']} поз., сумма {r['items_sum']:.2f}, "
                  f"итог {total_str} {match} [{r['receipt_type']}]")

        results.append(r)

    total_time = time.time() - t_start
    print(f"\nГотово за {total_time:.1f} сек ({total_time / len(images):.1f} сек/чек)")

    write_markdown_report(results, output_dir)
    _save_json(output_dir / "results.json", results)

    print(f"\nОтчёт: {output_dir / 'audit_report.md'}")
    print(f"Сводка: {output_dir / 'results.json'}")
    print("\nЛегенда:")
    print("  ✓  сумма сходится с ИТОГО чека")
    print("  ✗  сумма не сходится")
    print("  ~  ИТОГО не найдено, показана расчётная сумма")
    print("  ?  ИТОГО есть, но проверить не удалось")


if __name__ == "__main__":
    main()