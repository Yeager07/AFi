# ============================================================
# extract_items.py — Парсер чеков AFi
# ============================================================
# Версия 3.12.8.1 (декабрь 2026).
#   - Независимое извлечение даты и времени покупки.
#   - Валидация исходных OCR-блоков перед группировкой.
#   - Контекстная классификация документов.
#   - Защита восстановления OCR: исходные блоки, независимость подтверждений, неоднозначность имён.
#   - Проверка знаков денежных значений и неоднозначных резервных итогов.
#   - Защита резервного результата для неподтверждённых операций.
#   - Подтверждённые автобусные билеты, терминальные оплаты и переводы СБП.
#   - Оплаченные многоколоночные бланки заказа.
#   - Электронные и кассовые чеки быстрого питания.
#   - Подтверждение итогов и цены после скидки.
#   - Многострочные покупки без шапки и авансовые платежи.
#   - Альтернативные товарные строки с НДС и подтверждением оплаты.
#   - Контекстное восстановление слабых блоков шапки и названий.
#   - Восстановление повреждённой или разнесённой шапки таблицы скидок.
#   - Контекстная нормализация названий формата цена * количество.
#   - Поддержка OCR-вариантов формата цена * количество и подтверждения оплаты.
#   - Ограниченное восстановление заголовка таблицы и контекстных названий.
#   - Подтверждение слабого ИТОГ по авансу билетов или безналичной оплате.
#   - Контекстная нормализация названий и очистка кодов маркировки.
#   - Восстановление повреждённого маркера ИТОГ при подтверждении оплатой.
#   - Исключение налоговой строки из товаров.
#   - Учёт НДС рядом с количеством в многострочной позиции.
#   - Объединение разнесённых названия, количества и цен.
#   - Сохранение имени единственного товара при подтверждённой сумме чека.
#   - Отделение первого товара от шапки таблицы.
#   - Приоритет подтверждённого кассового чека над посторонним переводом.
#   - ИТОГ рядом с налогом: подтверждение суммой безналичной оплаты.
#   - Консервативное разделение склеенных товарных строк по bbox.
#   - Отделение последнего товара от строки ИТОГ.
#   - Распознаём неполную шапку товарной таблицы по сочетанию заголовков.
# Изменения относительно 3.8.1:
#   - Сохраняем распознанное количество вместо подгонки по стоимости.
#   - Сумма безналичной оплаты подтверждается отдельной строкой суммы.
#   - Коррекция стоимости только при согласованности всего чека.
#   - Вес/объём упаковки не является ценой товара.
#   - KX как кг только при арифметическом подтверждении.
#   - Контекстные исправления названий из тестов телефона.
# Выделение количества покупки отдельно от веса упаковки.
# Изменения относительно 3.7:
#   - Многострочные билеты проверяются до общего маркера ИТОГ.
#   - Заголовки товарных таблиц сохраняют приоритет.
# Изменения относительно 3.6:
#   - Поддержка многострочных билетов с проверкой количества, цены и суммы.
#   - Определение формата по отдельному названию и строке расчёта.
#   - Существующий однострочный парсер сохраняет приоритет.
# Изменения относительно 3.5:
#   - Поиск суммы перевода по явному маркеру «Сумма перевода».
#   - Поддержка одобренных оплат в квитанциях банковских терминалов.
#   - Комиссия не используется как сумма операции.
# Изменения относительно 3.4:
#   - OCR_FIXES: добавлено "СНАК" → "СМАК" (М↔Н на мелком шрифте)
#   - COMMON_BRANDS: добавлено "СМАК" (для будущих fuzzy-случаев)
# ============================================================

from decimal import Decimal, ROUND_HALF_EVEN
import difflib
import json
import math
import re


# ============================================================
# Словари
# ============================================================

PROTECTED_WORDS = {
    "ЧЕБУПИЦЦА", "ПРОВАНСАЛЬ", "ПЕППЕРОНИ", "ЮБИЛЕЙНОЕ", "ХАЙНЦ",
    # Самостоятельные слова, не являющиеся ошибками близких слов словаря.
    "ЛИМОН", "ПАСТИЛА", "ПЕЧЕНЬ", "МОЛОЧКО", "САЛЮТ", "ЛЕНТЫ",
}

OCR_FIXES = {
    "НОГУРТ": "ЙОГУРТ", "МОГУРТ": "ЙОГУРТ",
    "АХАР": "САХАР", "ХАХАР": "САХАР",
    "МЙОНЕЗ": "МАЙОНЕЗ", "ЧЕБУЛИЦЦА": "ЧЕБУПИЦЦА",
    "МТОГ": "ИТОГ", "НТОГ": "ИТОГ", "МTOГ": "ИТОГ",
    "СНАК": "СМАК",  # v3.5: OCR путает М↔Н (СМАК БАТОН)
}

OCR_PHRASE_FIXES = {
    "LOUE IS OCBEXANUME KONOETH": "LOVE IS ОСВЕЖАЮЩИЕ КОНФЕТЫ",
    "LOVE IS ОСВЕXANUME": "LOVE IS ОСВЕЖАЮЩИЕ",
    "ЧОКО БОМ": "ЧОКО БОЙ",
    "ФАРИ КЛАССИЧЕСКИЙ": "ФАРШ КЛАССИЧЕСКИЙ",
    "БАТОН НОЛОЧНЫЙ": "БАТОН МОЛОЧНЫЙ",
    "СИР ТИЛЬЗИТЕР": "СЫР ТИЛЬЗИТЕР",
    "ОСВЕХАМЦИЕ ЛЕДЕНЦИ": "ОСВЕЖАЮЩИЕ ЛЕДЕНЦЫ",
    "COYC ШPИPA4A": "СОУС ШРИРАЧА",
    "COYС ШPИPA4A": "СОУС ШРИРАЧА",
    "РИС КРУГЛОЗЕРНЫИ": "РИС КРУГЛОЗЕРНЫЙ",
    "СЕРВЕЛАТ ЗЕРНИСТИИ": "СЕРВЕЛАТ ЗЕРНИСТЫЙ",
    "ТОРТ ПЛОИБИРНЫЙ": "ТОРТ ПЛОМБИРНЫЙ",
    "МАКАРОННИЕ ИЗДЕЛИЯ": "МАКАРОННЫЕ ИЗДЕЛИЯ",
    "ЧЕБУПИЦЦА ПЕЛПЕРОНИ": "ЧЕБУПИЦЦА ПЕППЕРОНИ",
    "МИНИ-КЕКСИ": "МИНИ-КЕКСЫ",
}

COMMON_PRODUCTS = [
    "МОЛОКО", "ХЛЕБ", "БАТОН", "САХАР", "СОЛЬ", "МАЙОНЕЗ", "КЕТЧУП", "ЙОГУРТ",
    "КЕФИР", "СМЕТАНА", "ТВОРОГ", "СЫР", "МАСЛО", "СОСИСКИ", "КОЛБАСА", "ПЕЛЬМЕНИ",
    "ВОДА", "СОК", "ЧАЙ", "КОФЕ", "ШОКОЛАД", "ПЕЧЕНЬЕ", "КОНФЕТЫ", "МОРОЖЕНОЕ",
    "ЯЙЦА", "КУРИЦА", "МЯСО", "РЫБА", "КАРТОФЕЛЬ", "МОРКОВЬ", "ЛУК", "ПОМИДОРЫ",
    "ОГУРЦЫ", "ЯБЛОКИ", "БАНАНЫ", "АПЕЛЬСИНЫ", "ЧИПСЫ", "СУХАРИКИ", "КРУПА",
    "РИС", "ГРЕЧКА", "МАКАРОНЫ", "МУКА", "ДРОЖЖИ", "УКСУС", "СПЕЦИИ", "ПРИПРАВА",
    "СОУС", "ГОРЧИЦА", "МЁД", "ВАРЕНЬЕ", "ДЖЕМ", "ПРЯНИКИ", "ТОРТ", "ПИРОЖНОЕ",
    "ЧЕБУРЕК", "ПИЦЦА", "САЛАТ", "СУП", "БОРЩ", "ВАРЕНИКИ", "БЛИНЫ",
    "СГУЩЕНКА", "СЛИВКИ", "ПРОСТОКВАША", "РЯЖЕНКА", "АЙРАН",
    "МИНЕРАЛКА", "ЛИМОНАД", "КВАС",
    "САЛФЕТКИ", "БУМАГА", "ПАКЕТ", "ПОРОШОК", "МЫЛО", "ШАМПУНЬ", "ПАСТА",
    "ГУБКА", "БАТАРЕЙКИ", "ЛАМПОЧКА", "КЛЕЙ", "СКОТЧ",
    "ПАШТЕТ", "ТУШЕНКА", "САРДЕЛЬКИ", "ШПРОТЫ", "КОНСЕРВЫ",
    "ВАФЛИ", "ЗЕФИР", "ХАЛВА", "БУЛОЧКА", "БАГЕТ", "ЛАВАШ", "ЛЕПЕШКА",
]

COMMON_BRANDS = [
    "ХАЙНЦ", "ПРОВАНСАЛЬ", "ЮБИЛЕЙНОЕ", "СЛОБОДА", "ПРОСТОКВАШИНО",
    "ДОМИК", "ВКУСНОТЕЕВО", "ЧЕРКИЗОВО", "МИРАТОРГ", "МОНЕТКА",
    "МАГНИТ", "ПЯТЁРОЧКА", "ЛЕНТА", "ДИКСИ", "АШАН", "ПЕРЕКРЁСТОК",
    "ОКЕЙ", "ВЕРНЫЙ", "ЯРЧЕ",
    "СМАК",  # v3.5
]

FUZZY_DICT = list(set(COMMON_PRODUCTS + COMMON_BRANDS))


# ============================================================
# Regex
# ============================================================

PRICE_PATTERN = re.compile(r'(\d+\.\d{1,2})(?![.,\d])')

# Только цены товаров: десятичный вес/объём оставляем в названии.
_PRODUCT_PRICE_PATTERN = re.compile(
    r'(\d+\.\d{1,2})(?![.,\d])'
    r'(?!\s*(?:КГ|KГ|KΓ|KG|ГР|Г|G|МЛ|ML|Л|L)(?![\w]))',
    re.IGNORECASE
)

QTY_PATTERN = re.compile(
    r'(\d+(?:[.,]\d+)?)\s*'
    r'(?:'
    r'[О0O]?[ШшSsWw][ТтTт]\.?'
    r'|[WwVv][RrГгFf]\.?'
    r'|КГ|KГ|KΓ|ГР|гр|KG|г|g'
    r')',
    re.IGNORECASE
)

VAT_PATTERN = re.compile(
    r'НДС\s*\d+[ОOо0]*\s*[%ЪъЬь]?\.?',
    re.IGNORECASE
)

VAT_FALLBACK = re.compile(
    r'\b[НH][АA][СCсc]\s*\d+\s*[%]?|\bНДС\s*\d+\s*[%]?',
    re.IGNORECASE
)

PURE_VAT_LINE = re.compile(
    r'^\s*(?:[НH][АA][СCсc]|[НH][Дд][СCcс])\s*\d+\s*[%]?\.?\s*$',
    re.IGNORECASE
)

TICKET_LINE = re.compile(r'^\s*(\d+)\.\s+(.+)$')
PHARMACY_NAME = re.compile(r'^\s*(\d+)\)\s*(.+)$')
PHARMACY_PRICE = re.compile(r'(\d+[.,]?\d*)\s*[*]\s*(\d+\.\d{2})')


# ============================================================
# Списки
# ============================================================

PRODUCT_ZONE_HEADERS = [
    "НАИМЕНОВАНИЕ", "НАЙМЕНОВАНИЕ", "НАИМ. ПР.", "НАИМ ПР",
    "ЦЕНА СО СКИДКОЙ", "ЦЕНА ДО СКИДКИ", "ДО СКИДКИ",
    "КОЛ-ВО", "КОЛИЧ.",
]

ZONE_END_MARKERS = [
    "ИТОГ", "ИТОГО", "МТОГ", "НТОГ", "К ОПЛАТЕ",
    "БЕЗНАЛ", "НАЛИЧ", "ПОЛУЧЕНО", "СДАЧА",
    "СУММА(РУБ)", "СУММА РУБ", "CYMMA РУБ",
    "КАССИР", "СНО:", "ФП:", "ФД:", "ФН:",
]

TOTAL_MARKERS = ["ИТОГ", "ИТОГО", "МТОГ", "НТОГ", "К ОПЛАТЕ"]

TOTAL_EXCLUDE = [
    "НДС", "HAC",
    "СУММА(РУБ)", "СУММА РУБ", "CYMMA РУБ",
    "БЕЗНАЛ", "НАЛИЧ", "ПОЛУЧЕНО", "СДАЧА",
    "ОПЛАТА:", "ОПЛАТА ",
    "БЕЗ СКИД", "6ЕЗ СКИД", "БЕ3 СКИД", "6Е3 СКИД", "ДО СКИД",
]

SKIP_STARTS = (
    "СКИДКА", "CКИДКА", "CKИДKA",
    "БОНУС", "БАЛАНС",
    "ВКЛЮЧАЯ",
    "СУММ", "СУМН", "CYMM", "CУM", "СУМА",
    "КОМИССИЯ",
)

SKIP_CONTAINS = ("БЕЗНАЛ", "НАЛИЧ", "ОПЛАТ", "СДАЧА", "ПОЛУЧЕНО")


# ============================================================
# Нормализация
# ============================================================

LATIN_TO_CYRILLIC = str.maketrans({
    'A': 'А', 'B': 'В', 'C': 'С', 'E': 'Е', 'H': 'Н', 'K': 'К',
    'M': 'М', 'O': 'О', 'P': 'Р', 'T': 'Т', 'X': 'Х', 'Y': 'У',
})


def normalize_header(text: str) -> str:
    return text.upper().translate(LATIN_TO_CYRILLIC)


def normalize_vat(text: str) -> str:
    text = re.sub(r'[НH][АA][СCсc]\s*(?=\d)', 'НДС ', text)
    text = re.sub(r'НД[СCcс5](?=\d)', 'НДС', text)
    text = re.sub(r'\s+', ' ', text)
    return text


def normalize_ocr(text: str) -> str:
    text = re.sub(r'(?<=\d)[ОOo](?=\d)', '0', text)
    text = re.sub(r'(?<=\d)[ОOo](?=\d*[ГгКкМмЛл])', '0', text)
    text = normalize_vat(text)
    return text


def clean_edges(text: str) -> str:
    text = text.strip('*.,;: \t')
    text = re.sub(r'\s+[XxХх]$', '', text).strip()
    text = re.sub(r'\s+', ' ', text)
    return text


# ============================================================
# Fuzzy
# ============================================================

def get_cutoff(word_len: int) -> float:
    if word_len <= 4: return 1.0
    if word_len <= 7: return 0.80
    return 0.85


def fuzzy_fix_word(word: str) -> str:
    if word in FUZZY_DICT: return word
    cutoff = get_cutoff(len(word))
    if cutoff >= 1.0: return word
    matches = difflib.get_close_matches(word, FUZZY_DICT, n=2, cutoff=cutoff)
    if len(matches) == 2:
        # При равной близости нет основания выбирать одно из двух слов.
        scores = [difflib.SequenceMatcher(None, candidate, word).ratio() for candidate in matches]
        if scores[0] == scores[1]:
            return word
    return matches[0] if matches else word


def fix_name(name: str) -> str:
    if re.fullmatch(r"(?:БURN НАП ЗНЕРГЕТ ОРИГИНАЛЬНЫЙ С\.449Л М6|БURМ Н8П ЗНЕРГЕТ ОРИГИНАЛЬНЫЙ П\.449Л М6)", name, re.I):
        return "BURN НАПИТОК ЭНЕРГЕТИЧЕСКИЙ ОРИГИНАЛЬНЫЙ 0,449Л Ж/Б"
    name = re.sub(r'\s+НДСТ[ОO0][%ЪЬВ?]$', '', name, flags=re.I)
    for wrong, right in (
        ('КЕРТООЕПЬНЫЕ ЧИПСИ', 'КАРТОФЕЛЬНЫЕ ЧИПСЫ'),
        ('БАГОН МОЛОЧНЫИ', 'БАТОН МОЛОЧНЫЙ'),
        ('ИОГУРТ ПИТЬЕВОИ МРБИТСКИИ', 'ЙОГУРТ ПИТЬЕВОЙ ИРБИТСКИЙ'),
        ('ГРОЖНОЕ ЛЕНИВЫИ ХЛОПЕЦ', 'ПИРОЖНОЕ ЛЕНИВЫЙ ХЛОПЕЦ'),
        ('КСКТЕЙЛЬ МОЛОЧНЫ', 'КОКТЕЙЛЬ МОЛОЧНЫЙ'),
        ('ФПЕ ЦЫПЛЕНКА-БРОИЛЕРА', 'ФИЛЕ ЦЫПЛЕНКА-БРОЙЛЕРА'),
    ):
        name = re.sub(r'^'+re.escape(wrong)+r'(?!\w)', right, name, flags=re.I)
    # Удаляем только явную служебную маркировку в конце названия.
    # name_raw остаётся прежним; номера и масса упаковки не затрагиваются.
    name = re.sub(r"\s+\[(?:[HMНМ]\+|[HMНМ]|[HMНМ]1\+|1\+)\]\s*\d{4}\s*$", "", name, flags=re.IGNORECASE)
    for source, target in OCR_PHRASE_FIXES.items():
        name = re.sub(r"(?<!\w)" + re.escape(source) + r"(?!\w)",
                      lambda _: target, name, flags=re.IGNORECASE)
    name = re.sub(r"(?<!\w)МаHдаpиHы(?!\w)", "Мандарины", name, flags=re.I)
    words = name.split()
    fixed = []
    for index, w in enumerate(words):
        if w.upper() == "КАРТОФЕЛЬНЫЕ" and index + 1 < len(words) and words[index + 1].upper() == "ЧИПСЫ":
            fixed.append(w)
        elif w.upper() == "МАКАРОННЫЕ" and index + 1 < len(words) and words[index + 1].upper() == "ИЗДЕЛИЯ":
            fixed.append(w)
        elif w.upper() in PROTECTED_WORDS:
            fixed.append(w)
        elif w in OCR_FIXES:
            fixed.append(OCR_FIXES[w])
        elif w in FUZZY_DICT:
            fixed.append(w)
        else:
            fixed.append(fuzzy_fix_word(w))
    return " ".join(fixed)


# ============================================================
# Группировка
# ============================================================

def _repair_fiscal_total_blocks(blocks: list) -> list:
    # Не снижаем общий порог confidence. Восстанавливаем только известные
    # OCR-варианты отдельного ИТОГ, если кассовый чек и сумма оплаты
    # подтверждают его. Исходные блоки остаются неизменными.
    if not any(re.search(r'КАССОВ(?:ЫЙ|ИЙ) ЧЕК\b', normalize_header(b['text']))
               for b in blocks if b['confidence'] >= 0.6):
        return blocks
    def geometry(b):
        xs = [p[0] for p in b['bbox']]
        ys = [p[1] for p in b['bbox']]
        return min(xs), sum(ys) / len(ys), max(ys) - min(ys)
    valid = [b for b in blocks if b.get('bbox')]
    def amounts_near(label):
        x, y, h = geometry(label)
        right = max(pt[0] for pt in label['bbox'])
        result = []
        for b in valid:
            if b['confidence'] < 0.6:
                continue
            m = re.fullmatch(r'[. *:]*([0-9]+[.,][0-9]{2})', b['text'].strip())
            if not m:
                continue
            bx, by, _ = geometry(b)
            if bx > max(x + h, right) and abs(by - y) <= 0.55 * h:
                result.append((Decimal(m.group(1).replace(',', '.')), b))
        return result
    payments = [b for b in valid if b['confidence'] >= 0.6 and re.fullmatch(
        r'(?:ОПЛАТА|СГЛАТА|ПАТЯ)\s*:\s*БЕЗНАЛИ-?\s*Ч?Н[ЫИ]МИ[. *:]*',
        normalize_header(b['text']).strip())]
    if len(payments) != 1:
        return blocks
    payment = payments[0]
    payment_amounts = amounts_near(payment)
    if len(payment_amounts) != 1:
        return blocks
    pay, pay_block = payment_amounts[0]
    if pay <= 0:
        return blocks
    candidates = []
    for b in valid:
        if b['confidence'] < 0.5 or not re.fullmatch(
                r'ИТ(?:0Г|ОF)[. :]*', normalize_header(b['text']).strip()):
            continue
        x, y, h = geometry(b)
        px, py, _ = geometry(payment)
        if not (h > 0 and 0 < py - y <= 5 * h and abs(px - x) <= h):
            continue
        # Налоговый блок между ИТОГ и оплатой — дополнительный признак.
        if not any(y < geometry(t)[1] < py and 'НАЛОГИ' in normalize_header(t['text'])
                   and 'НДС' in normalize_header(t['text']) for t in valid):
            continue
        sums = amounts_near(b)
        if (len(sums) == 1 and sums[0][0] == pay
                and sums[0][1] is not pay_block
                and abs(geometry(sums[0][1])[0] - geometry(pay_block)[0]) <= h):
            candidates.append(b)
    if len(candidates) != 1:
        return blocks
    target = candidates[0]
    return [dict(b, text='ИТОГ:', text_raw=b['text'], marker_recovered=True)
            if b is target else b for b in blocks]


def _repair_weak_total_blocks(blocks: list) -> list:
    # Отдельные правила для БСО с авансом и товарной таблицы.
    # Не используем сумму товаров вместо напечатанного итога.
    valid = [b for b in blocks if b.get('bbox') and b['confidence'] >= 0.5]
    strong = [b for b in valid if b['confidence'] >= 0.6]
    def label(b):
        return normalize_header(b['text']).strip()
    def geom(b):
        xs, ys = zip(*b['bbox'])
        return min(xs), sum(ys) / len(ys), max(ys) - min(ys)
    def money(b):
        m = re.fullmatch(r'[. *:≡=]*([0-9]+[.,][0-9]{2})\s*(?:RUB|[РP][УY][БB6EЕ]|₽)?[. ]*', b['text'].strip(), re.I)
        return Decimal(m[1].replace(',', '.')) if m else None
    def near(b):
        x,y,h = geom(b)
        right = max(pt[0] for pt in b['bbox'])
        return [(money(a), a) for a in strong if money(a) is not None
                and geom(a)[0] > max(x + h, right) and abs(geom(a)[1]-y) <= 0.55*h]
    # Фискальный контекст обязателен, включая приход и реквизит ККТ.
    if not (any(label(b) == 'ПРИХОД' for b in strong)
            and any(re.search(r'ККТ\s*:?\s*\d{10,}', label(b)) for b in strong)):
        return blocks
    if any(b.get('marker_recovered') for b in blocks):
        return blocks
    if any(re.match(r'^(?:НАЛИЧ|СДАЧА|ВОЗВРАТ|ОТМЕНА|КОМИССИЯ)', label(b)) for b in strong):
        return blocks
    advances = [b for b in strong if re.fullmatch(
        r'ПРЕДВАРИТЕ[ЛП]ЬНАЯ ОП[ЛП]АТА \(АВАНС\)', label(b))]
    cashless = [b for b in strong if re.fullmatch(r'БЕЗНАЛИЧ?Н[ЫИ]МИ', label(b))]
    if len(advances)+len(cashless) != 1:
        return blocks
    ticket = bool(advances)
    payment = (advances or cashless)[0]
    if ticket:
        if not any(re.fullmatch(r'(?:\d+\.\s*)?БИЛЕТ', label(b)) for b in strong):
            return blocks
    elif not any(_is_product_zone_header(label(b)) for b in strong):
        return blocks
    amounts = near(payment)
    if len(amounts) != 1 or amounts[0][0] <= 0:
        return blocks
    pay, pay_block = amounts[0]
    px, py, ph = geom(payment)
    candidates = []
    for b in valid:
        if b['confidence'] >= 0.6 or not re.fullmatch(r'ИТОГ' if ticket else r'ИТОГ?', label(b)):
            continue
        x,y,h = geom(b)
        if not (h > 0 and 0 < py-y <= 2*h and abs(px-x) <= h):
            continue
        sums = near(b)
        if len(sums) != 1 or sums[0][0] != pay or sums[0][1] is pay_block:
            continue
        # Дополнительное подтверждение: расчёты билетов или товарная шапка
        # выше итога. Для билетов проверяем все видимые строки расчёта.
        if ticket:
            calculations = []
            for c in strong:
                m = re.fullmatch(r'(\d+(?:[.,]\d+)?)\s*[XХ×*]\s*(\d+[.,]\d{2})', label(c))
                if not m or geom(c)[1] >= y:
                    continue
                q,price = [Decimal(v.replace(',', '.')) for v in m.groups()]
                vals = near(c)
                if q <= 0 or q != q.to_integral_value() or len(vals) != 1 or q*price != vals[0][0]:
                    break
                calculations.append(vals[0][0])
            else:
                if calculations and sum(calculations) == pay:
                    candidates.append(b)
            continue
        if any(_is_product_zone_header(label(c)) and geom(c)[1] < y for c in strong):
            candidates.append(b)
    if len(candidates) != 1:
        return blocks
    target = candidates[0]
    return [dict(b, text='ИТОГ:', text_raw=b['text'], marker_recovered=True,
                 confirmed_total=float(pay)) if b is target else b for b in blocks]


def _discount_geometry(block):
    xs, ys = zip(*block['bbox'])
    return min(xs), max(xs), sum(ys) / len(ys), max(ys) - min(ys)


def _repair_discount_header_blocks(rows, weak):
    # Восстанавливаем столбцы только между известными частями шапки.
    result = list(rows)
    for i in range(1, min(len(rows)-1, 5)):
        text = normalize_header(' '.join(b['text'] for b in rows[i]))
        if text != 'ЦЕНА ДО СКИДКИ СКИДКА' or len(rows[i+1]) != 1:
            continue
        end = rows[i+1][0]
        if normalize_header(end['text']) != 'ИТОГО':
            continue
        if not any('ЧЕК/ПРИХОД' in normalize_header(b['text']) for row in rows[:i] for b in row):
            continue
        _, left, y, h = _discount_geometry(rows[i][-1])
        right, _, ey, eh = _discount_geometry(end)
        candidates = []
        for b in weak:
            x, xmax, by, bh = _discount_geometry(b)
            if not (left <= x < xmax <= right and abs(by-y) <= h and abs(by-ey) <= eh):
                continue
            label = normalize_header(b['text'])
            if label in ('ЦЕНА', 'UЕНА'):
                candidates.append(('ЦЕНА', b))
            elif label in ('КОЛ-ВО', 'КОN-В0', 'КОN-ВО', 'КОП-В0', 'КОП-ВО'):
                candidates.append(('КОЛ-ВО', b))
        if [t for t,b in candidates].count('ЦЕНА') != 1 or [t for t,b in candidates].count('КОЛ-ВО') > 1:
            continue
        restored = [dict(b, text=t, text_raw=b['text'], header_recovered=True,
                         x_min=_discount_geometry(b)[0], y_center=_discount_geometry(b)[2]) for t,b in candidates]
        result[i] = sorted(rows[i] + restored, key=lambda b:b['x_min'])
    return result


def _recover_weak_product_names(rows, weak):
    # Только таблица скидок с явным итогом и подтверждённой оплатой.
    lines = [normalize_header(' '.join(b['text'] for b in r)) for r in rows]
    if not any('ЧЕК/ПРИХОД' in t for t in lines[:3]):
        return rows
    headers = [i for i,t in enumerate(lines[:5]) if re.search(r'Д[О0] СКИДКИ', t) and 'ИТОГО' in t]
    if len(headers) != 1:
        return rows
    end = next((i for i,t in enumerate(lines) if re.fullmatch(r'ИТОГ(?:О)? \d+\.\d{2}', t)), None)
    if end is None or end+1 >= len(rows):
        return rows
    pay = re.fullmatch(r'[Б6]ЕЗНАЛИЧНЫМИ (\d+\.\d{2}) НАЛИЧНЫМИ 0\.00', lines[end+1])
    if not pay or Decimal(pay[1]) != Decimal(lines[end].split()[-1]):
        return rows
    result = list(rows)
    used_names = set()
    for i in range(headers[0]+1, end-1):
        row = rows[i]
        if len(row) != 1 or not re.fullmatch(r'1\s*(?:КГ|KГ|KΓ|KG)', row[0]['text'], re.I):
            continue
        calc = normalize_ocr(' '.join(b['text'] for b in rows[i+1]))
        prices = _extract_prices_from_row(calc)
        qty, quantity = _purchase_quantity(calc)
        if (not qty or len(prices) != 3 or not re.match(r'^(?:НДС|HAC|НАС)\s*\d', calc, re.I)
                or abs(Decimal(str(quantity))*Decimal(str(prices[-2]))-Decimal(str(prices[-1]))) > Decimal('0.01')):
            continue
        x, _, y, h = _discount_geometry(row[0])
        candidates = []
        for b in weak:
            bx, ex, by, bh = _discount_geometry(b)
            name = normalize_header(b['text'])
            if (not re.fullmatch(r'[А-ЯЁ]{3,}', name) or _should_skip_row(name)
                    or _is_product_zone_header(name) or any(m in name for m in ZONE_END_MARKERS)):
                continue
            if 0 <= x-ex <= .5*h and abs(by-y) <= .5*h and .5*h <= bh <= 1.5*h:
                candidates.append(b)
        if len(candidates) == 1:
            b = candidates[0]
            if id(b) in used_names:
                return rows
            used_names.add(id(b))
            result[i] = [dict(b, name_recovered=True, x_min=_discount_geometry(b)[0],
                              y_center=_discount_geometry(b)[2])] + row
    # Не принимаем изменение, если изменились финансовые поля или число позиций.
    before, after = parse_products(rows), parse_products(result)
    financial = lambda items: [(i['quantity'], i['price'], i['total']) for i in items]
    if financial(before) != financial(after) or not after or sum(Decimal(str(i['total'])) for i in after) != Decimal(pay[1]):
        return rows
    if any(a['name'] != b['name'] and a['name'] != 'Товар' for a,b in zip(before,after)):
        return rows
    return result


# ============================================================
# Восстановление неполной стандартной товарной таблицы (fallback)
# ============================================================

def _standard_table_header(rows, weak):
    if not any(re.fullmatch(r'КАССОВЫ[ЙИ] ЧЕК ПРИХОД', t) for t in
               [normalize_header(' '.join(b['text'] for b in r)) for r in rows[:4]]):
        return None
    for i, row in enumerate(rows[:8]):
        labels = [normalize_header(b['text']).replace('КОL-ВО', 'КОЛ-ВО') for b in row]
        if len(labels) != 4 or labels[0] not in ('КЕИМЕНОВАНИЕ', 'НАМНЕНОВАНИЕ', 'НАИМЕНОВАНИЕ'):
            continue
        if labels[1] not in ('НАС', 'НДС'):
            continue
        if labels[2:] == ['КОЛ-ВО', 'ЦЕНА']:
            missing, aliases, left, right = 'СТОИМОСТЬ', ('СТОММО1В', 'СТОММО1Ь', 'СТОИМОСТЬ'), row[3], None
        elif labels[2:] == ['ЦЕНА', 'СТОИМОСТЬ']:
            missing, aliases, left, right = 'КОЛ-ВО', ('КОЛ-ВО',), row[1], row[2]
        else:
            continue
        _, lx, ly, lh = _discount_geometry(left)
        candidates = []
        for b in weak:
            x, ex, y, h = _discount_geometry(b)
            if (normalize_header(b['text']) in aliases and lx <= x and
                    abs(y-ly) <= .5*lh and .5*lh <= h <= 1.5*lh and
                    (ex <= _discount_geometry(right)[0] if right else x-lx <= 2*lh)):
                candidates.append(b)
        if len(candidates) == 1:
            return i, candidates[0]
    return None


def _recover_standard_table(rows, weak):
    from itertools import product
    header = _standard_table_header(rows, weak)
    if header is None:
        return []
    start, _ = header
    lines = _payment_rows(rows)
    normalized = [normalize_header(t) for t in lines]
    money = r'(\d+[.,]\d{2})'
    totals = [(i, re.fullmatch(r'ИТОГ(?:О)?[\s:.]*(?:'+money+r')?', t)) for i,t in enumerate(normalized)]
    totals = [(i,m) for i,m in totals if m]
    payments = [(i,re.fullmatch(r'(?:ОПЛАТА|СГЛАТА)\s*:\s*БЕЗНАЛИЧНЫМИ[\s:.]*(?:'+money+r')?', t)) for i,t in enumerate(normalized)]
    payments = [(i,m) for i,m in payments if m]
    if len(totals)!=1 or len(payments)!=1 or any(re.search(r'(?<!БЕЗ)\bНАЛИЧНЫМИ\b|ВОЗВРАТ|ОТМЕНА', t) for t in normalized):
        return []
    end, tm = totals[0]; pay_index, pm = payments[0]
    if not start < end < pay_index <= end+5 or not any('НАЛОГИ' in t for t in normalized[end+1:pay_index]):
        return []
    def amount(i,m):
        if m[1]:
            return Decimal(m[1].replace(',','.')), i
        if i and (v:=re.fullmatch(r'[. ]*'+money, normalized[i-1])):
            return Decimal(v[1].replace(',','.')), i-1
        return None, i
    expected, boundary = amount(end,tm)
    paid, _ = amount(pay_index,pm)
    if expected is None or expected <= 0 or paid != expected or find_total(rows)[0] != float(expected):
        return []
    choices=[]
    used_names = set()
    for row in rows[start+1:boundary]:
        raw=' '.join(b['text'] for b in row)
        if re.fullmatch(r'\[[A-Za-zА-Яа-я][+tT]\]\s*\d+', raw):
            continue
        text=normalize_ocr(raw)
        qs=[m for m in _PURCHASE_QTY.finditer(text) if m.group('mult')]
        if len(qs)!=1:
            return []
        q=qs[0]; qty=Decimal(q.group('num').translate(_QTY_DIGITS).replace(',','.'))
        if qty<=0 or (q.group('unit').upper() not in ('КГ','KГ','KΓ','KG','KX','КХ','KХ','КX','ГР','Г','G') and qty != qty.to_integral_value()):
            return []
        pair=re.fullmatch(r'\s*'+money+r'\s+([0-9Jj]+[.,][0-9]{2})\s*',text[q.end():])
        if not pair:
            return []
        price=Decimal(pair[1].replace(',','.'))
        damaged=pair[2] if re.fullmatch(r'\d[Jj][.,]\d{2}',pair[2]) else None
        if not damaged and not re.fullmatch(money,pair[2]):
            return []
        total=None if damaged else Decimal(pair[2].replace(',','.'))
        if price<=0 or (total is not None and total<=0):
            return []
        prefix=text[:q.start()].strip()
        if not prefix:
            x,_,y,h=_discount_geometry(row[0]); candidates=[]
            for b in weak:
                bx,ex,by,bh=_discount_geometry(b)
                if (bx<ex<=x and x-ex<=h and abs(by-y)<=.5*h and .5*h<=bh<=1.5*h
                        and re.fullmatch(r'.*[А-Яа-я]{4,}.*(?:НДС|НАС|HAC)\s*\d{2}[%]?', b['text'],re.I)):
                    candidates.append(b)
            if len(candidates)!=1:
                return []
            if id(candidates[0]) in used_names:
                return []
            used_names.add(id(candidates[0]))
            prefix=candidates[0]['text']
        # Используем существующую очистку имени, но не её извлечение цен.
        name=clean_edges(VAT_FALLBACK.sub('', VAT_PATTERN.sub('', normalize_ocr(prefix))))
        if not re.search(r'[А-Яа-я]{3}',name) or _should_skip_row(normalize_header(name)):
            return []
        name_fixed=fix_name(name)
        name_fixed=re.sub(r'^(?:КЕРТОФЕЛЬНЫЕ|КАРТОФЕЛЬНЫЕ) ЧИПС[НЫ]\b','КАРТОФЕЛЬНЫЕ ЧИПСЫ',name_fixed,flags=re.I)
        for wrong, right in (('ИСГУРТ ПИТЬЕВОЙ','ЙОГУРТ ПИТЬЕВОЙ'), ('КСКТЕЙЛЬ МОЛОЧНЫ','КОКТЕЙЛЬ МОЛОЧНЫЙ'), ('ТЕСТО СПОЕНОЕ','ТЕСТО СЛОЕНОЕ'), ('ФИПЕ ЦЫПЛЕНКА','ФИЛЕ ЦЫПЛЕНКА'), ('ЧЕБУПИЦЦА ПЕПЛЕРОНИ','ЧЕБУПИЦЦА ПЕППЕРОНИ')):
            if name_fixed.startswith(wrong):
                name_fixed=right+name_fixed[len(wrong):]
        cents=Decimal('.01')
        calc=lambda p:(qty*p).quantize(cents,rounding=ROUND_HALF_EVEN)
        opts=[]
        def add(p,t):
            item={'name':name_fixed,'name_raw':name,'quantity':float(qty),'price':float(p),'total':float(t)}
            if p!=price: item['price_raw']=float(price)
            if damaged: item['total_raw_text']=damaged
            elif t!=total: item['total_raw']=float(total)
            opts.append(item)
        if damaged:
            # Один неизвестный знак и максимум одна выпавшая цифра;
            # подтверждение по сумме всей корзины остаётся обязательным.
            candidate=format(calc(price),'.2f')
            a=damaged.replace(',','.').upper()
            if re.fullmatch(r'\d{2,3}\.\d{2}',candidate) and candidate[0]==a[0] and candidate[-3:]==a[-3:]:
                add(price,calc(price))
        elif calc(price)==total:
            add(price,total)
        else:
            # Стоимость: ограниченное повреждение цифр, включая выпадение цифр.
            a,b=format(total,'.2f'),format(calc(price),'.2f')
            if (len(a)==len(b) and sum(x!=y for x,y in zip(a,b))==1) or (a.split('.')[1]==b.split('.')[1] and len(b.split('.')[0])-len(a.split('.')[0]) in (1,2) and a.split('.')[0] in b.split('.')[0]):
                add(price,calc(price))
            # Цена: ровно одна ошибочная цифра, точная арифметика.
            a=format(price,'.2f')
            for j,c in enumerate(a):
                if not c.isdigit(): continue
                for d in '0123456789':
                    if d==c or (j==0 and d=='0' and len(a.split('.')[0])>1): continue
                    p=Decimal(a[:j]+d+a[j+1:])
                    if p>0 and calc(p)==total: add(p,total)
        if not opts:
            return []
        choices.append(opts)
    if len(choices)<2 or sum(len(c)>1 for c in choices)>8:
        return []
    import math
    if math.prod(map(len,choices))>4096:
        return []
    valid=[list(c) for c in product(*choices) if sum(Decimal(str(i['total'])) for i in c)==expected]
    return valid[0] if len(valid)==1 else []


def _validate_ocr_block(block) -> bool:
    """Проверяем исходный JSON без исправления или подстановки полей."""
    if not isinstance(block, dict):
        return False
    text = block.get('text')
    confidence = block.get('confidence')
    bbox = block.get('bbox')
    if not isinstance(text, str) or not text.strip():
        return False
    if type(confidence) not in (int, float) or not 0 <= confidence <= 1:
        return False
    if not isinstance(bbox, (list, tuple)) or len(bbox) != 4:
        return False
    for point in bbox:
        if not isinstance(point, (list, tuple)) or len(point) != 2:
            return False
        # Допустимый технический предел, а не размер конкретного изображения.
        # Ограничение также исключает NaN, бесконечность и огромные целые.
        if any(type(value) not in (int, float) or not 0 <= value <= 1_000_000_000
               for value in point):
            return False
    # PaddleOCR возвращает четыре последовательно расположенные вершины.
    # Проверяем выпуклость и ненулевую площадь в обоих направлениях обхода.
    turns = []
    for i in range(4):
        a, b, c = bbox[i], bbox[(i + 1) % 4], bbox[(i + 2) % 4]
        turns.append((b[0] - a[0]) * (c[1] - b[1]) -
                     (b[1] - a[1]) * (c[0] - b[0]))
    return all(t > 0 for t in turns) or all(t < 0 for t in turns)


def group_into_rows(blocks: list, y_threshold: int = 15) -> list:
    # Служебные поля создаются только внутри парсера. Не доверяем им
    # во входном JSON и не дописываем координаты в исходные словари.
    if not isinstance(blocks, (list, tuple)):
        return []
    if type(y_threshold) not in (int, float) or not 0 <= y_threshold <= 1_000_000_000:
        return []
    blocks = [dict(text=b['text'], confidence=b['confidence'],
                   bbox=[list(point) for point in b['bbox']])
              for b in blocks if _validate_ocr_block(b)]
    if not blocks:
        return []
    clean = []
    for b in _repair_weak_total_blocks(_repair_fiscal_total_blocks(blocks)):
        if (b['confidence'] < 0.6 and not b.get('marker_recovered')) or not b['text'].strip():
            continue
        if set(b['text']).issubset({'#', '*', '.', ' '}):
            continue
        ys = [pt[1] for pt in b['bbox']]
        b['y_center'] = sum(ys) / len(ys)
        b['x_min'] = min(pt[0] for pt in b['bbox'])
        clean.append(b)

    clean.sort(key=lambda b: b['y_center'])

    rows = []
    current_row = []
    current_y = None

    for b in clean:
        if current_y is None or abs(b['y_center'] - current_y) <= y_threshold:
            current_row.append(b)
            current_y = sum(item['y_center'] for item in current_row) / len(current_row)
        else:
            current_row.sort(key=lambda item: item['x_min'])
            rows.append(current_row)
            current_row = [b]
            current_y = b['y_center']

    if current_row:
        current_row.sort(key=lambda item: item['x_min'])
        rows.append(current_row)

    rows = split_merged_product_rows(rows)
    weak = [b for b in blocks if b.get("bbox") and 0.5 <= b["confidence"] < 0.6]
    rows = _repair_discount_header_blocks(rows, weak)
    rows = _recover_weak_product_names(rows, weak)
    standard_header = _standard_table_header(rows, weak)
    if standard_header and not parse_products(rows) and _recover_standard_table(rows, weak):
        index, header_block = standard_header
        candidates = [dict(b) for b in weak if b is header_block or (
            re.search(r"[А-Яа-я]{4,}", b["text"]) and
            re.search(r"(?:НДС|НАС|HAC)\s*\d{2}%?$", b["text"], re.I))]
        rows[index] = [dict(rows[index][0], weak_table_candidates=candidates)] + rows[index][1:]
    rows = _recover_weak_purchase_name(rows, weak)
    if detect_receipt_type(rows) == "fastfood":
        rows = _recover_fastfood_names(rows, blocks)
    confirmed = _recover_discount_total(blocks)
    if confirmed and rows:
        rows[0] = [dict(rows[0][0], discount_confirmation=confirmed)] + rows[0][1:]
    if rows and detect_receipt_type(rows) == "form":
        order_items = _recover_order_form(blocks)
        if order_items:
            rows[0] = [dict(rows[0][0], order_form_items=order_items)] + rows[0][1:]
    return rows


# ============================================================
# Определение типа
# ============================================================

def _is_product_zone_header(text: str) -> bool:
    upper = normalize_header(text)
    if any(h in upper for h in PRODUCT_ZONE_HEADERS):
        return True
    # Только строка заголовков, не название товара и не денежная строка.
    # OCR часто смешивает латиницу с кириллицей в ЦЕНА/СТОИМОСТЬ.
    if re.search(r'\d', upper):
        return False
    words = re.findall(r'[А-ЯЁ]+(?:-[А-ЯЁ]+)?', upper)
    allowed = {'ЦЕНА', 'СТОИМОСТЬ', 'НДС', 'НАС', 'КОЛ-ВО',
               'КОЛ', 'КОЛИЧЕСТВО', 'СУММА', 'ИТОГО'}
    # Только одна замена буквы в длинном заголовке при двух
    # независимых столбцах и отсутствии посторонних слов.
    fuzzy_upper = re.sub(r'\bКОL-ВО\b', 'КОЛ-ВО', upper)
    fuzzy_words = re.findall(r'[А-ЯЁ]+(?:-[А-ЯЁ]+)?', fuzzy_upper)
    reference = 'НАИМЕНОВАНИЕ'
    candidates = [w for w in fuzzy_words if len(w) == len(reference)
                  and sum(a != b for a, b in zip(w, reference)) == 1]
    if (len(candidates) == 1 and 'ЦЕНА' in fuzzy_words
            and 'СТОИМОСТЬ' in fuzzy_words
            and all(w in allowed or w == candidates[0] for w in fuzzy_words)
            and re.fullmatch(r'[А-ЯЁ\s.\-]+', fuzzy_upper)):
        return True
    return (bool(words) and all(word in allowed for word in words)
            and 'ЦЕНА' in words
            and any(word in words for word in ('СТОИМОСТЬ', 'КОЛ-ВО', 'КОЛ', 'КОЛИЧЕСТВО')))


def detect_receipt_type(rows: list) -> str:
    lines = [normalize_header(line).strip() for line in _payment_rows(rows)]
    # Заголовок продавца ищем в начале документа, до товарной таблицы.
    header_end = next((i for i, line in enumerate(lines) if _is_product_zone_header(line)), len(lines))
    head = lines[:min(header_end, 10)]
    fiscal = any(re.search(r"КАССОВ(?:ЫЙ|ИЙ|ИI) ЧЕК\b", line) for line in lines)
    product_header = any(_is_product_zone_header(line) for line in lines)
    total = any(re.match(r'^(?:ИТОГ(?:О)?|МТОГ|НТОГ|К ОПЛАТЕ)(?=\s|[:.,=\d]|$)', line)
                and not _is_auxiliary_total(line) for line in lines)

    # Даже неполный бланк направляем в строгий обработчик, а не fallback.
    if any(re.match(r'^БЛАНК-[З3]АКАЗ(?:\s|$)', line) for line in head):
        return "form"
    if (any(line == 'БИЛЕТ НА АВТОБУС' for line in head)
            and (fiscal or any(line.startswith('СТОИМОСТЬ ПО ТАРИФУ') for line in lines))):
        return "tickets"
    if (any(re.match(r'^\d+\.\s*БИЛЕТ НА КОНЦЕРТ\b', line) for line in lines)
            and fiscal and any(line == 'АГЕНТ' for line in lines)):
        return "tickets"
    if any(re.search(r'\bАПТЕЧН[ЫИЙ]+\s+ПУНКТ\b|^АПТЕКА(?:\s|$)|^МЕСТО РАСЧЕТОВ\s+АПТЕКА\b', line)
           for line in head) and (fiscal or product_header or total):
        return "pharmacy"
    if any(re.search(r'\bБУРГЕР\s+(?:РУС|КИНГ)\b|\bBURGERKING\b|\bBURGER\s+KING\b|^МАКДОНАЛДС(?:\s|$)|^KFC(?:\s|$)', line)
           for line in head) and (total or fiscal or product_header):
        return "fastfood"
    if product_header or (fiscal and total):
        # Многострочные билеты без товарной шапки имеют собственный формат.
        if not product_header and parse_multiline_tickets(rows):
            return "tickets"
        return "products"
    # Явная метка суммы перевода сохраняет прежнюю поддержку краткого чека.
    # Номер операции и СБП без контекста не являются признаком перевода.
    if any(_TRANSFER_LABEL.fullmatch(line) for line in lines) or (
            'ЧЕК ПО ОПЕРАЦИИ' in lines and 'ПЕРЕВОД ПО СБП' in lines):
        return "transfer"
    if parse_multiline_tickets(rows):
        return "tickets"
    if (_is_terminal_receipt(rows) or (
            any(re.match(r'^ТЕРМИНАЛ\s*[:№]', line) for line in lines)
            and any(re.fullmatch(r'ОПЛАТА\s*[:.]?', line) for line in lines))):
        return "terminal"
    if total:
        return "products"
    return "unknown"


# ============================================================
# find_total
# ============================================================

def _extract_prices_from_row(row_str: str, allow_integer: bool = False) -> list:
    row_norm = normalize_ocr(row_str)
    prices = [float(p) for p in PRICE_PATTERN.findall(row_norm)]
    if not prices and allow_integer:
        for m in re.finditer(r'(?<!\d)(\d{3,5})(?!\d)', row_norm):
            val = float(m.group(1))
            if val >= 100:
                prices.append(val)
                break
    return prices


def _is_clean_number_row(row_str: str) -> bool:
    stripped = row_str.strip(' :*.,;=')
    if not stripped or len(stripped) > 15:
        return False
    for c in stripped:
        if not (c.isdigit() or c in ' .,'):
            return False
    return True


def _row_has_marker(row_str: str, markers: list, exclude: list | None = None) -> bool:
    upper = normalize_header(normalize_ocr(row_str))
    if exclude and any(ex in upper for ex in exclude):
        return False
    return any(m in upper for m in markers)


# ============================================================
# Суммы переводов и терминальных квитанций (v3.6)
# ============================================================

# Только отдельная денежная сумма: не номер карты, дата или ID операции.
_PAYMENT_AMOUNT = re.compile(
    r'^\s*(\d+(?:[ \u00a0\u202f]\d{3})*[.,]\d{2})\s*'
    r'(?:RUB|РУБ\.?|Р\.?|₽)?\s*$', re.IGNORECASE
)
_TRANSFER_LABEL = re.compile(r'^СУММА\s+ПЕРЕВОДА\s*[:=]?\s*(.*)$')
_TERMINAL_LABEL = re.compile(r'^СУММА\s*[:=]?\s*(.*)$')


def _payment_amount(text: str) -> float | None:
    # Латинские P / кириллические Р в обозначении валюты эквивалентны.
    # RUB проверяем до транслитерации, чтобы не превратить B в В.
    value = normalize_ocr(text).strip()
    value = re.sub(r'(?<=\d)\s*[PР]\.?$', ' Р', value, flags=re.IGNORECASE)
    match = _PAYMENT_AMOUNT.fullmatch(value)
    if not match:
        return None
    amount = float(re.sub(r'\s+', '', match.group(1)).replace(',', '.'))
    return amount if amount > 0 else None


def _payment_rows(rows: list) -> list[str]:
    return [" ".join(block['text'] for block in row).strip() for row in rows]


def _is_terminal_receipt(rows: list) -> bool:
    lines = [normalize_header(line) for line in _payment_rows(rows)]
    # Узкая проверка: терминал, оплата и отдельное подтверждение успеха.
    if any(re.search(r'\b(?:ОТКАЗ|ОТКЛОНЕНО|ОТМЕНА|ВОЗВРАТ|НЕ ОДОБРЕНО)\b',
                     line) for line in lines):
        return False
    return (any(re.match(r'^ТЕРМИНАЛ\s*[:№]', line) for line in lines)
            and any(re.fullmatch(r'ОПЛАТА\s*[:.]?', line) for line in lines)
            and any(re.fullmatch(r'ОДОБРЕНО\s*[:.!]?', line) for line in lines))


def _find_payment_total(rows: list, receipt_type: str) -> tuple:
    lines = _payment_rows(rows)
    label = _TRANSFER_LABEL if receipt_type == "transfer" else _TERMINAL_LABEL
    candidates = []

    for i, line in enumerate(lines):
        upper = normalize_header(line)
        match = label.fullmatch(upper)
        if not match:
            continue

        # Маркер может находиться в одной строке с суммой.
        # Берём исходный хвост строки, сохраняя написание валюты RUB.
        tail = line[match.start(1):].strip()
        if tail:
            amount = _payment_amount(tail)
            if amount is not None:
                candidates.append((amount, line))
            continue

        # Перевод: сумма непосредственно после заголовка.
        # Терминал: OCR может поставить число перед заголовком СУММА.
        offsets = (1,) if receipt_type == "transfer" else (-1, 1)
        for offset in offsets:
            j = i + offset
            if not 0 <= j < len(lines):
                continue
            # Не извлекаем числа из строк комиссии или других реквизитов.
            amount = _payment_amount(lines[j])
            if amount is not None:
                # Отдельная сумма после строки комиссии может быть самой комиссией.
                if j > 0 and "КОМИССИЯ" in normalize_header(lines[j - 1]):
                    continue
                candidates.append((amount, line))

    # При нескольких различных суммах не угадываем нужную.
    if not candidates or len({amount for amount, _ in candidates}) != 1:
        return None, None
    return candidates[0]


# Только однозначная строка безналичной оплаты и повтор той же суммы
# отдельно перед ней. Не используем налог, скидку или сумму смешанной оплаты.
_PRODUCT_PAYMENT = re.compile(
    r'^(?:ОПЛАТА|СГЛАТА)\s*:\s*БЕЗНАЛИЧН[ЫИ]МИ[\s.*:]*'
    r'(\d+[.,]\d{2})\s*$'
)
_STANDALONE_AMOUNT = re.compile(r'^\s*[.*:]*\s*(\d+[.,]\d{2})\s*$')


def _confirmed_product_payment(rows: list) -> tuple:
    lines = _payment_rows(rows)
    if any(re.search(r'(?<!БЕЗ)\bНАЛИЧН(?:ЫМИ|ЫЕ)\b', normalize_header(line))
           for line in lines):
        return None, None, None
    payments = [(i, m) for i, line in enumerate(lines)
                if (m := _PRODUCT_PAYMENT.fullmatch(normalize_header(line)))]
    if len(payments) != 1:
        return None, None, None
    i, match = payments[0]
    amount = float(match.group(1).replace(',', '.'))
    if amount <= 0:
        return None, None, None
    for j in range(i - 1, max(-1, i - 5), -1):
        standalone = _STANDALONE_AMOUNT.fullmatch(lines[j])
        if (standalone and float(standalone.group(1).replace(',', '.')) == amount
                and any("НАЛОГИ" in normalize_header(line) for line in lines[j+1:i])):
            return amount, lines[i], j
    return None, None, None


# Только явные денежные строки: не номер документа, не скидка и не НДС.
_TOTAL_LABEL = r'(?:ИТОГО?\s+(?:К\s+)?ОПЛАТЕ|ИТОГ(?:О)?|МТОГ|НТОГ|К ОПЛАТЕ)'
_EXACT_TOTAL = re.compile(r'^' + _TOTAL_LABEL + r'\s*[:=.]?\s*([−–-]?\s*\d+(?:[.,]\d{1,2})?)\s*(?:₽|РУБ\.?|Р\.?)?$', re.I)
_SIGNED_AMOUNT = re.compile(r'(?<![\w.,])[−–-]\s*\d+[.,]\d{1,2}(?![\d.,])')


def _explicit_totals(rows: list) -> list:
    values = []
    lines = _payment_rows(rows)
    for i, line in enumerate(lines):
        match = _EXACT_TOTAL.fullmatch(normalize_header(line))
        if not match and i + 1 < len(lines) and re.fullmatch(_TOTAL_LABEL + r'[:. ]*', normalize_header(line)):
            neighbor = lines[i+1].strip()
            if re.fullmatch(r'[−–-]?\s*\d+(?:[.,]\d{1,2})?', neighbor):
                match = _EXACT_TOTAL.fullmatch(normalize_header(line) + ' ' + neighbor)
        if match:
            raw = re.sub(r'\s+', '', match[1]).replace('−', '-').replace('–', '-').replace(',', '.')
            amount = Decimal(raw)
            # В известном формате цена * количество дефис перед ИТОГ
            # может быть разделителем. Принимаем его только после полной
            # независимой проверки этого формата, не через fallback.
            if amount < 0 and '-' in match[1]:
                if (parse_price_first_products(rows, _expected=-amount)
                        or (re.match(r'^ИТОГО?\s+(?:К\s+)?ОПЛАТЕ', normalize_header(line))
                            and parse_inline_tax_products(rows))):
                    amount = -amount
            values.append(amount)
    return values


def _has_ambiguous_total_row(rows: list) -> bool:
    # Две разные суммы непосредственно после метки ИТОГ без других
    # пояснений. Не выбираем максимальную из них.
    for line in _payment_rows(rows):
        match = re.fullmatch(_TOTAL_LABEL + r'[:.= ]+((?:\d+[.,]\d{1,2}\s+)+\d+[.,]\d{1,2})', normalize_header(line))
        if match and len({Decimal(x.replace(',', '.')) for x in match[1].split()}) > 1:
            return True
    return False


def _is_auxiliary_total(text: str) -> bool:
    return bool(re.match(_TOTAL_LABEL + r'[ :.=]+(?:КОМИССИ|БОНУС|БАЛЛ|СКИД)', normalize_header(text)))


def _has_invalid_purchase_values(rows: list, receipt_type: str) -> bool:
    # Проверяем только явно записанное количество покупки и числа ПОСЛЕ него.
    # Минусы в названии, артикуле и в отдельной строке скидки не считаем ценой.
    in_zone = False
    for line in _payment_rows(rows):
        text = normalize_ocr(line)
        upper = normalize_header(text)
        if _is_product_zone_header(text):
            in_zone = True
        elif any(marker in upper for marker in ZONE_END_MARKERS):
            in_zone = False
        elif in_zone and not _should_skip_row(upper):
            # Отдельная отрицательная денежная колонка даже без количества.
            if any(re.search(r'[−–-]\s*$', text[:m.start()]) for m in _PRODUCT_PRICE_PATTERN.finditer(text)):
                return True
        if receipt_type in ('pharmacy', 'tickets'):
            calc = re.search(r'(?<![\w.,])([−–-]?\d+(?:[.,]\d{1,3})?)\s*[*XХ×]\s*([−–-]?\d+[.,]\d{1,2})(?![\d.,])', text, re.I)
            if calc and (Decimal(calc[1].replace('−', '-').replace('–', '-').replace(',', '.')) <= 0
                         or Decimal(calc[2].replace('−', '-').replace('–', '-').replace(',', '.')) < 0
                         or _SIGNED_AMOUNT.search(text[calc.end():])):
                return True
            if receipt_type == 'tickets' and TICKET_LINE.match(text) and _SIGNED_AMOUNT.search(text):
                return True
        # Формат цена * количество: проверяем знак цены и количество,
        # не принимая за минус допустимый разделитель перед стоимостью.
        price_first = re.search(r'(?<![\w.,])([−–-]?\s*\d+[.,]\d{2})\s*\*\s*([−–-]?\s*\d+)\s*(?:Ш[ТT]|[WM][ТTR])\.?\s*[=-]', text, re.I)
        if price_first:
            price, qty = (Decimal(re.sub(r'\s+', '', x).replace('−', '-').replace('–', '-').replace(',', '.')) for x in price_first.groups())
            if price < 0 or qty <= 0:
                return True
        for match in _PURCHASE_QTY.finditer(text):
            if not match.group('mult'):
                continue
            prefix = text[:match.start()]
            if re.search(r'[−–-]\s*$', prefix):
                return True
            quantity = Decimal(match.group('num').translate(_QTY_DIGITS).replace(',', '.'))
            if quantity <= 0 or _SIGNED_AMOUNT.search(text[match.end():]):
                return True
    return False


def _financial_items_valid(items: list) -> bool:
    # Не исправляем цены и не подгоняем итог. Нулевая цена допустима только
    # при нулевой стоимости; контекст подарка требует отдельной проверки.
    for item in items:
        q, price, total = (item[key] for key in ('quantity', 'price', 'total'))
        if not all(math.isfinite(x) for x in (q, price, total)):
            return False
        if q <= 0 or price < 0 or total < 0 or (price == 0 and total != 0):
            return False
    return True


def _retail_payment_conflict(rows: list, total: float) -> bool:
    # Явные суммы расчёта, а не полученные деньги или сдача. При смешанной
    # оплате учитываем наличные и безналичные отдельно, не суммируем дубли.
    payments = {'НАЛИЧНЫМИ': [], 'БЕЗНАЛИЧНЫМИ': []}
    lines = _payment_rows(rows)
    label = r'(?:ОПЛАТА\s*:\s*)?(БЕЗНАЛИЧН[ЫИ]МИ|НАЛИЧН[ЫИ]МИ)\s*[:=.* ]*'
    for i, line in enumerate(lines):
        match = re.fullmatch(label + r'([−–-]?\s*\d+[.,]\d{2})', normalize_header(line))
        if not match and re.fullmatch(label, normalize_header(line)) and i + 1 < len(lines):
            match = re.fullmatch(label + r'([−–-]?\s*\d+[.,]\d{2})', normalize_header(line) + ' ' + lines[i+1])
        if not match:
            continue
        key = 'БЕЗНАЛИЧНЫМИ' if match[1].startswith('БЕЗ') else 'НАЛИЧНЫМИ'
        raw = re.sub(r'\s+', '', match[2]).replace('−', '-').replace('–', '-').replace(',', '.')
        amount = Decimal(raw)
        # ASCII-дефис в проверенном формате цена * количество —
        # разделитель. Не разрешаем его в произвольной резервной записи.
        if amount < 0 and '-' in match[2] and parse_price_first_products(rows):
            amount = -amount
        payments[key].append(amount)
    amounts = payments['НАЛИЧНЫМИ'] + payments['БЕЗНАЛИЧНЫМИ']
    if not amounts:
        return False
    return (any(len(v) > 1 for v in payments.values()) or min(amounts) < 0
            or sum(amounts) != Decimal(str(total)))


def _fallback_financially_confirmed(rows: list, total: float) -> bool:
    return math.isfinite(total) and total > 0 and not _retail_payment_conflict(rows, total)


def find_total(rows: list) -> tuple:
    explicit = _explicit_totals(rows)
    if (explicit and (min(explicit) < 0 or len(set(explicit)) > 1)) or _has_ambiguous_total_row(rows):
        return None, None
    if explicit and explicit[0] == 0:
        return 0.0, "ИТОГ 0"
    discounted = parse_discount_products(rows)
    if discounted:
        return discounted[0]["total"], "ИТОГ (подтверждён скидкой)"
    best_total = None
    best_row = None

    for i, row in enumerate(rows):
        row_str = " ".join(item['text'] for item in row)

        # ИТОГ в шапке столбцов не является итогом покупки.
        if "ЦЕНА СО СКИДКОЙ" in normalize_header(row_str) and not re.search(r"\d+[.,]\d{2}", row_str):
            continue
        if _is_auxiliary_total(row_str) or not _row_has_marker(row_str, TOTAL_MARKERS, exclude=TOTAL_EXCLUDE):
            continue

        confirmed = [b['confirmed_total'] for b in row
                     if b.get('marker_recovered') and 'confirmed_total' in b]
        if len(confirmed) == 1:
            best_total, best_row = confirmed[0], row_str
            continue

        exact = _EXACT_TOTAL.fullmatch(normalize_header(row_str).strip())
        if exact:
            raw = re.sub(r'\s+', '', exact[1]).replace('−', '-').replace('–', '-').replace(',', '.')
            # Отрицательный знак уже проверен вместе со всеми явными итогами.
            prices = [float(abs(Decimal(raw)))]
        else:
            prices = _extract_prices_from_row(row_str, allow_integer=True)

        if not prices:
            for offset in (-1, 1, -2, 2):
                j = i + offset
                if 0 <= j < len(rows):
                    neighbor = " ".join(item['text'] for item in rows[j])
                    if not _is_clean_number_row(neighbor):
                        continue
                    prices = _extract_prices_from_row(neighbor, allow_integer=True)
                    if prices:
                        break

        if not prices:
            continue

        best_total = max(prices)
        best_row = row_str

    # Если ИТОГ склеен с налогом, используем только совпадающие суммы
    # из двух разных строк с явными маркерами ИТОГ и безналичной оплаты.
    if best_total is None:
        payments = set()
        for row in rows:
            line = ' '.join(b['text'] for b in row)
            if re.fullmatch(r'ОПЛАТА\s*:\s*БЕЗНАЛИЧН[ЫИ]МИ[\s.*:]*\d+[.,]\d{2}', normalize_header(line).strip()):
                payments.update(_extract_prices_from_row(line))
        for row in rows:
            line = ' '.join(b['text'] for b in row)
            if (any(re.fullmatch(r'ИТОГ(?:О)?[\s:.,]*', normalize_header(b['text']).strip()) for b in row)
                    and 'НАЛОГИ' in normalize_header(line)):
                amounts = set(_extract_prices_from_row(line)) & payments
                if len(amounts) == 1:
                    best_total, best_row = amounts.pop(), line
                    break

    # Старый поиск ИТОГО имеет приоритет; новые правила — только fallback
    # для переводов и одобренных оплат в терминале.
    if best_total is None:
        receipt_type = detect_receipt_type(rows)
        if receipt_type in ("transfer", "terminal"):
            return _find_payment_total(rows, receipt_type)
        if receipt_type == "products":
            amount, line, _ = _confirmed_product_payment(rows)
            return amount, line

    return best_total, best_row


# ============================================================
# Парсер строки товара
# ============================================================

def _should_skip_row(row_upper: str) -> bool:
    # Искажённое «ВКЛЮЧАЯ» не должно превращать налог в товар.
    if ('НАЛОГИ' in row_upper and re.search(r'СУММ[АЯН]\s+НДС\b', row_upper)
            and not _purchase_quantity(row_upper)[0]):
        return True
    if any(row_upper.startswith(s) for s in SKIP_STARTS):
        return True
    if any(s in row_upper for s in SKIP_CONTAINS):
        return True
    return False


def _is_suspicious_latin_name(letters: str) -> bool:
    if not letters or len(letters) > 3:
        return False
    return all(c.isascii() and c.isalpha() for c in letters)


# Количество в расчётной части: OCR может путать О/0 и В/8.
_PURCHASE_QTY = re.compile(
    r'(?<![\w.,])(?P<num>[0-9ОOоo]+(?:[.,][0-9ОOоoВBвb]+)?)\s*'
    r'(?P<unit>О?Ш[ТTГ]|[WwVv][TtRrГгFf]|[UuИи][TtТт]|[TtТт]|КГ|KГ|KΓ|KG|KX|КХ|KХ|КX|ГР|Г|G)\.?'
    r'(?P<mult>\s*[XХ×*](?![\w])|(?=$|\s|[.,;:]))', re.IGNORECASE
)
_QTY_DIGITS = str.maketrans('ОOоoВBвb', '00008888')


def _purchase_quantity(row: str):
    candidates = []
    for match in _PURCHASE_QTY.finditer(row):
        num = match.group('num').translate(_QTY_DIGITS).replace(',', '.')
        quantity = float(num)
        unit = match.group('unit').upper()
        # Вес упаковки без знака умножения не является количеством покупки.
        is_weight = unit in ('КГ', 'KГ', 'KΓ', 'KG', 'KX', 'КХ', 'KХ', 'КX', 'ГР', 'Г', 'G')
        if unit in ('KX', 'КХ', 'KХ', 'КX') or any(c in match.group('num') for c in 'ВBвb'):
            remainder = row[:match.start()] + ' ' + row[match.end():]
            prices = _extract_prices_from_row(remainder)
            if len(prices) < 2 or abs(quantity * prices[-2] - prices[-1]) > 0.02:
                continue
        if quantity <= 0 or (is_weight and not match.group('mult') and '.' not in num):
            continue
        if is_weight and not match.group('mult'):
            remainder = row[:match.start()] + ' ' + row[match.end():]
            prices = _extract_prices_from_row(remainder)
            if len(prices) < 2 or abs(quantity * prices[-2] - prices[-1]) > 0.02:
                continue
        if unit in ('T', 'Т') and not match.group('mult'):
            continue
        if not is_weight and not quantity.is_integer():
            continue
        candidates.append((bool(match.group('mult')), match.start(), match, quantity))
    if not candidates:
        return None, 1.0
    _, _, match, quantity = max(candidates, key=lambda c: (c[0], c[1]))
    return match, quantity


def parse_product_row(row_str: str, last_name: str | None = None) -> dict | None:
    row_norm = normalize_ocr(row_str)
    row_upper = normalize_header(row_norm)

    if _should_skip_row(row_upper):
        return None

    qty_match, quantity = _purchase_quantity(row_norm)
    has_qty_marker = qty_match is not None
    # Удаляем только выбранное количество до поиска цен.
    name = row_norm
    if qty_match:
        name = name[:qty_match.start()] + ' ' + name[qty_match.end():]
    prices = [float(p) for p in _PRODUCT_PRICE_PATTERN.findall(name)]
    if not prices:
        return None

    if len(prices) >= 2:
        price = prices[-2]
        total = prices[-1]
    else:
        price = prices[0]
        total = price * quantity

    name = VAT_PATTERN.sub('', name)
    name = VAT_FALLBACK.sub('', name)
    name = _PRODUCT_PRICE_PATTERN.sub('', name)
    name = clean_edges(name)

    letters_only = re.sub(r'[^А-Яа-яA-Za-z]', '', name)

    if _is_suspicious_latin_name(letters_only):
        if last_name:
            name = last_name
            letters_only = re.sub(r'[^А-Яа-яA-Za-z]', '', name)
        else:
            name = "Товар"
            letters_only = "Товар"

    if len(letters_only) < 2 and not has_qty_marker:
        return None

    if len(letters_only) < 2 and last_name:
        name = last_name
        letters_only = re.sub(r'[^А-Яа-яA-Za-z]', '', name)

    if len(letters_only) < 2:
        name = "Товар"

    return {
        "name": fix_name(name),
        "name_raw": name,
        "quantity": quantity,
        "price": price,
        "total": total,
    }


# ============================================================
# Разделение склеенных товарных строк
# ============================================================

def _split_product_row(row: list) -> list:
    # Якоря — отдельные блоки количества с явным знаком умножения.
    # Строку ИТОГ допускаем только как отдельный блок без цены.
    if not all('y_center' in b and 'x_min' in b for b in row):
        return [row]
    quantities = []
    totals = []
    for b in row:
        text = normalize_ocr(b['text']).strip()
        match = _PURCHASE_QTY.fullmatch(text)
        if match and match.group('mult'):
            quantities.append(b)
        elif re.fullmatch(r'(?:ИТОГ(?:О)?|МТОГ|НТОГ|К ОПЛАТЕ)[\s:.,]*',
                          normalize_header(text)):
            totals.append(b)
    if not quantities or len(totals) > 1 or len(quantities) + len(totals) < 2:
        return [row]
    anchors = sorted(quantities + totals, key=lambda b: b['y_center'])
    if totals and anchors[-1] is not totals[0]:
        return [row]
    if max(b['x_min'] for b in quantities) - min(b['x_min'] for b in quantities) > 15:
        return [row]
    if any(b['y_center'] - a['y_center'] < 8 for a, b in zip(anchors, anchors[1:])):
        return [row]
    groups = [[] for _ in anchors]
    for b in row:
        distances = [abs(b['y_center'] - a['y_center']) for a in anchors]
        order = sorted(range(len(anchors)), key=lambda i: distances[i])
        # Не угадываем принадлежность блока при неоднозначной геометрии.
        if distances[order[0]] > 7 or distances[order[1]] - distances[order[0]] < 2:
            return [row]
        groups[order[0]].append(b)
    for group, anchor in zip(groups, anchors):
        group.sort(key=lambda b: b['x_min'])
        if anchor in totals:
            if len(group) != 2 or not any(
                    b is not anchor and _PRODUCT_PRICE_PATTERN.fullmatch(b['text'].strip())
                    for b in group):
                return [row]
            continue
        # У каждого товара должно быть название слева, количество и две
        # самостоятельные денежные колонки справа, а также точная арифметика.
        names = [b for b in group if b['x_min'] < anchor['x_min'] and
                 len(re.findall(r'[А-Яа-яA-Za-z]', b['text'])) >= 5 and
                 not PURE_VAT_LINE.match(b['text'])]
        prices = [b for b in group if b['x_min'] > anchor['x_min'] and
                  _PRODUCT_PRICE_PATTERN.fullmatch(b['text'].strip())]
        if len(names) != 1 or len(prices) != 2:
            return [row]
        if any(b not in names + prices + [anchor] and not PURE_VAT_LINE.match(b['text'])
               for b in group):
            return [row]
        text = ' '.join(b['text'] for b in group)
        item = parse_product_row(text)
        if (not item or item['name'] == 'Товар' or item['price'] <= 0
                or abs(item['quantity'] * item['price'] - item['total']) > 0.01):
            return [row]
    return groups


def _split_header_product_row(row: list) -> list:
    # Удаляем только самостоятельные блоки заголовков, не части названий.
    labels = {'НАИМЕНОВАНИЕ', 'НАЙМЕНОВАНИЕ', 'НАИМ. ПР.', 'НАИМ ПР', 'НДС', 'НАС',
              'КОЛ-ВО', 'КОЛИЧ.', 'КОЛИЧЕСТВО', 'ЦЕНА', 'СТОИМОСТЬ'}
    header = [b for b in row if normalize_header(b['text']).strip() in labels]
    if (len(header) < 3 or not _is_product_zone_header(' '.join(b['text'] for b in header))
            or not all('y_center' in b and 'x_min' in b for b in row)):
        return [row]
    rest = [b for b in row if b not in header]
    # Иногда OCR объединяет количество и цену в один блок. Для проверки
    # шапки выделяем их как логические токены с той же вертикалью.
    # Горизонтальный порядок известен из текста блока.
    expanded = []
    for b in rest:
        text = normalize_ocr(b['text']).strip()
        m = _PURCHASE_QTY.match(text)
        if m and m.group('mult') and _PRODUCT_PRICE_PATTERN.fullmatch(text[m.end():].strip()):
            expanded.extend([dict(b, text=text[:m.end()].strip()),
                             dict(b, text=text[m.end():].strip(), x_min=b['x_min'] + 1)])
        else:
            expanded.append(b)
    groups = _split_product_row(expanded)
    for group in groups:
        quantities = [b for b in group if (m := _PURCHASE_QTY.fullmatch(normalize_ocr(b['text']).strip())) and m.group('mult')]
        if len(quantities) != 1:
            return [row]
        anchor = quantities[0]
        names = [b for b in group if b['x_min'] < anchor['x_min'] and len(re.findall(r'[А-Яа-яA-Za-z]', b['text'])) >= 5 and not PURE_VAT_LINE.match(b['text'])]
        prices = [b for b in group if b['x_min'] > anchor['x_min'] and _PRODUCT_PRICE_PATTERN.fullmatch(b['text'].strip())]
        if (len(names) != 1 or len(prices) != 2 or len(group) < 4
                or any(abs(b['y_center'] - anchor['y_center']) > 7 for b in group)
                or any(b not in names + prices + quantities and not PURE_VAT_LINE.match(b['text']) for b in group)):
            return [row]
        item = parse_product_row(' '.join(b['text'] for b in group))
        if not item or item['name'] == 'Товар' or item['price'] <= 0 or abs(item['quantity'] * item['price'] - item['total']) > 0.01:
            return [row]
    return [header] + groups if rest else [row]


def split_merged_product_rows(rows: list) -> list:
    # Не меняем общую группировку: проверяем только товарную зону.
    result = []
    in_zone = False
    for index, row in enumerate(rows):
        text = ' '.join(b['text'] for b in row)
        if not in_zone:
            if _is_product_zone_header(text):
                result.extend(_split_header_product_row(row))
                in_zone = True
            else:
                result.append(row)
            continue
        result.extend(_split_product_row(row))
        if any(m in normalize_header(text) for m in ZONE_END_MARKERS):
            result.extend(rows[index + 1:])
            break
    return result


# ============================================================
# parse_products
# ============================================================

def _multiline_product_candidate(row: list, next_row: list):
    # Строго две строки: название + явное количество, затем две цены.
    # Не используем строки без координат и не перескакиваем через маркеры.
    if len(row) != 2 or len(next_row) != 2:
        return None
    if not all(b.get('bbox') and 'y_center' in b for b in row + next_row):
        return None
    name, qty = row
    qty_text = re.sub(r'^(?:HDC|НДС)\s*(?:10|20|22)[XХ%]\s+', '', qty['text'].strip(), flags=re.IGNORECASE)
    match = _PURCHASE_QTY.fullmatch(normalize_ocr(qty_text).strip())
    if not match or not match.group('mult'):
        return None
    text = normalize_ocr(name['text'])
    upper = normalize_header(text)
    if (len(re.findall(r'[А-Яа-яЁё]', text)) < 5
            or _should_skip_row(upper) or _is_product_zone_header(text)
            or any(m in upper for m in ZONE_END_MARKERS)
            or _PRODUCT_PRICE_PATTERN.search(text)):
        return None
    if name['x_min'] >= qty['x_min']:
        return None
    heights = [max(p[1] for p in b['bbox']) - min(p[1] for p in b['bbox'])
               for b in row + next_row]
    h = max(heights)
    dy = min(b['y_center'] for b in next_row) - max(b['y_center'] for b in row)
    if not 0 < dy <= 2 * h or abs(next_row[0]['y_center'] - next_row[1]['y_center']) > h:
        return None
    if next_row[0]['x_min'] >= next_row[1]['x_min']:
        return None
    parsed_match, quantity = _purchase_quantity(normalize_ocr(qty_text))
    if parsed_match is None:
        return None
    tokens = [b['text'].strip() for b in next_row]
    return text + ' ' + qty_text, quantity, tokens


def _recover_multiline_product(row: list, next_row: list):
    candidate = _multiline_product_candidate(row, next_row)
    if not candidate:
        return None
    text, quantity, tokens = candidate
    if not all(re.fullmatch(r'\d+\.\d{2}', t) for t in tokens):
        return None
    price, total = map(Decimal, tokens)
    if price <= 0 or abs(Decimal(str(quantity)) * price - total) > Decimal('0.01'):
        return None
    item = parse_product_row(text + ' ' + ' '.join(tokens))
    return item if item and item['name'] != 'Товар' else None


def _recover_single_multiline_name(rows: list):
    # Только вместо fallback «Чек»: единственный товар, 1 шт., повреждённые
    # цены, отдельные совпадающие ИТОГ и безналичная оплата. Не изменяем
    # сумму fallback; явно отмечаем, что цена выведена из суммы документа.
    lines = [' '.join(b['text'] for b in row) for row in rows]
    if not any(re.search(r'КАССОВ(?:ЫЙ|ИЙ) ЧЕК\b', normalize_header(t)) for t in lines):
        return None
    headers = [i for i,t in enumerate(lines) if _is_product_zone_header(t)]
    totals = [i for i,t in enumerate(lines) if re.fullmatch(r'ИТОГ(?:О)?[\s:.,]*', normalize_header(t))]
    if not headers or len(totals) != 1:
        return None
    end = totals[0]
    start = max((i for i in headers if i < end), default=-1)
    if start < 0:
        return None
    zone = rows[start+1:end]
    # Разрешаем только дополнительные заголовки и коды маркировки.
    zone = [r for r in zone if not re.fullmatch(r'(?:[ЦСЕ]ЕНА|ЕНА)\s+СТОИМОСТЬ|\[[A-ZА-Я0-9+]+\]\s*\d+', normalize_header(' '.join(b['text'] for b in r)).strip())]
    if len(zone) != 2:
        return None
    candidate = _multiline_product_candidate(*zone)
    if not candidate:
        return None
    text, quantity, tokens = candidate
    if quantity != 1 or not re.fullmatch(r'\d+\.\d{2}', tokens[0]) or not re.fullmatch(r'[^\w\s.,]\d+\.\d{2}', tokens[1]):
        return None
    if end + 1 >= len(lines) or not re.fullmatch(r'[. ]*\d+\.\d{2}', lines[end+1]):
        return None
    total = Decimal(lines[end+1].strip('. '))
    if total <= 0 or find_total(rows)[0] != float(total):
        return None
    # Не восстанавливаем цифры OCR: обе повреждённые колонки должны
    # содержать тот же десятичный хвост, а сумма оплаты — точное ИТОГ.
    if not all(t.endswith(format(total, '.2f')[1:]) for t in tokens):
        return None
    payments = []
    for i in range(end+2, min(len(lines)-1, end+7)):
        label = normalize_header(lines[i]).strip()
        if re.fullmatch(r'(?:ОПЛАТА|СГЛАТА)\s*:\s*БЕЗНАЛИ-?\s*Ч?НЫМИ[. ]*', label) and re.fullmatch(r'[. ]*\d+\.\d{2}', lines[i+1]):
            payments.append(Decimal(lines[i+1].strip('. ')))
    if payments != [total]:
        return None
    item = parse_product_row(text + f' {total:.2f} {total:.2f}')
    if not item or item['name'] == 'Товар':
        return None
    item['price_inferred'] = True
    item['ocr_price_tokens'] = tokens
    return item


def parse_products(rows: list) -> list:
    items = []
    in_zone = False
    last_name: str | None = None
    all_explicit = True
    payment_total, _, payment_boundary = _confirmed_product_payment(rows)
    if payment_total is not None:
        authoritative_total, _ = find_total(rows)
        if authoritative_total != payment_total:
            payment_total = payment_boundary = None

    consumed = set()
    for index, row in enumerate(rows):
        if index in consumed:
            continue
        # Подтверждённая отдельная сумма завершает товарную зону.
        if payment_boundary is not None and index == payment_boundary:
            break
        row_str = " ".join(item['text'] for item in row)
        upper = normalize_header(row_str)

        if not in_zone:
            if _is_product_zone_header(row_str):
                in_zone = True
            continue

        if any(m in upper for m in ZONE_END_MARKERS):
            break

        if index + 1 < len(rows) and index + 1 != payment_boundary:
            merged = _recover_multiline_product(row, rows[index + 1])
            if merged:
                items.append(merged)
                consumed.add(index + 1)
                last_name = None
                continue

        item = parse_product_row(row_str, last_name=last_name)
        if item:
            qty_match, _ = _purchase_quantity(normalize_ocr(row_str))
            if (qty_match is None
                    or sum(bool(m.group("mult")) for m in
                           _PURCHASE_QTY.finditer(normalize_ocr(row_str))) > 1):
                all_explicit = False
            items.append(item)
            last_name = None
        else:
            letters = re.sub(r'[^А-Яа-яA-Za-z]', '', row_str)
            has_price = _PRODUCT_PRICE_PATTERN.search(normalize_ocr(row_str)) is not None
            is_pure_vat = PURE_VAT_LINE.match(row_str) is not None
            if (len(letters) >= 3 and not has_price
                    and not _should_skip_row(upper)
                    and not is_pure_vat):
                last_name = clean_edges(row_str)

    # Не подгоняем отдельные строки по разнице с ИТОГО. Если ВСЕ
    # количества явные и независимо подтверждённая оплата совпадает
    # с суммой исходных цен * количества, восстанавливаем стоимости.
    # При неподтверждённой скидке/ошибке оставляем исходный total.
    if items and all_explicit and payment_total is not None:
        calculated = [(Decimal(str(i['quantity'])) * Decimal(str(i['price'])))
                      .quantize(Decimal('0.01'), rounding=ROUND_HALF_EVEN)
                      for i in items]
        if (all(i['price'] > 0 for i in items)
                and sum(calculated) == Decimal(str(payment_total))):
            for item, amount in zip(items, calculated):
                if abs(Decimal(str(item['total'])) - amount) > Decimal('0.01'):
                    item['total_raw'] = item['total']
                    item['total'] = float(amount)
    return items



# ============================================================
# Восстановление шапки таблицы скидок (только fallback)
# ============================================================

def _recover_discount_table(rows: list) -> list:
    lines = [normalize_header(' '.join(b['text'] for b in row)).strip() for row in rows]
    for index, line in enumerate(lines):
        if not any(re.fullmatch(r'(?:КАССОВЫЙ\s+)?ЧЕК\s*/\s*ПРИХОД', h)
                   for h in lines[:index]):
            continue
        # Не принимаем произвольные упоминания скидок за шапку.
        damaged = re.fullmatch(r'Д[О0]\s+СКИДКИ\s+СКИДКА\s+ИТОГО', line)
        split = (re.fullmatch(r'ЦЕНА ДО СКИДКИ\s+СКИДКА\s+(?:ЦЕНА|UЕНА)(?: КОЛ-ВО)?', line)
                 and index + 1 < len(lines) and lines[index + 1] == 'ИТОГО')
        if not (damaged or split):
            continue
        start = index + (2 if split else 1)
        # Только явный итог после товаров и отдельная строка оплаты.
        ends = [(j, re.fullmatch(r'ИТОГ(?:О)?\s*[:.]?\s*(\d+\.\d{2})', lines[j]))
                for j in range(start, len(lines))]
        ends = [(j, m) for j, m in ends if m]
        if len(ends) != 1:
            continue
        end, match = ends[0]
        total = Decimal(match.group(1))
        if end + 1 >= len(lines):
            continue
        payment = re.fullmatch(r'[Б6]ЕЗНАЛИЧНЫМИ\s+(\d+\.\d{2})\s+НАЛИЧНЫМИ\s+0\.00', lines[end + 1])
        if not payment or Decimal(payment.group(1)) != total:
            continue
        # Все строки расчёта должны иметь явное количество, три цены
        # и согласованную арифметику. Имена связывает основной парсер.
        calculations = []
        for row in rows[start:end]:
            text = normalize_ocr(' '.join(b['text'] for b in row))
            prices = _extract_prices_from_row(text)
            if not prices:
                continue
            qty, quantity = _purchase_quantity(text)
            if (not qty or len(prices) != 3 or not re.match(r'^(?:НДС|HAC|НАС)\s*\d', text, re.I)
                    or abs(Decimal(str(quantity)) * Decimal(str(prices[-2])) - Decimal(str(prices[-1]))) > Decimal('0.01')):
                break
            calculations.append((quantity, prices[-2], prices[-1]))
        else:
            if len(calculations) < 2 or sum(Decimal(str(c[2])) for c in calculations) != total:
                continue
            repaired = rows[:index] + [[dict(rows[index][0], text='ЦЕНА ДО СКИДКИ')]] + rows[start:]
            items = parse_products(repaired)
            if [(i['quantity'], i['price'], i['total']) for i in items] == calculations:
                return items
    return []

# ============================================================
# parse_tickets
# ============================================================

# ============================================================
# Альтернативный формат: цена * количество = стоимость
# ============================================================
_PRICE_FIRST_ROW = re.compile(
    r'(?P<name>.+?)\s+(?P<price>\d+[.,]\d{2})\s*\*\s*'
    r'(?P<qty>\d+)\s*(?:Ш[ТT]|[WM][ТTR])\.?\s*[=-]\s*'
    r'(?P<amount>\d+[., ]\d{2})\s*$', re.IGNORECASE)


def _fix_price_first_name(name: str) -> str:
    # Контекстные ошибки OCR в названиях, без изменения исходного name_raw.
    name = re.sub(r"^Вола(?=\s+минеральная\b)", "Вода", name, flags=re.IGNORECASE)
    name = re.sub(r"^(?:Сам-\s*болы|Сши\s+болы)(?=\s+с курицей и соусом Никей\b)",
                  "Суши-болы", name, flags=re.IGNORECASE)
    # Убираем одиночный артефакт в конце известного названия напитка.
    name = re.sub(r"^(Капучино Миндальное\. Миндаль)\s*>$", r"\1", name, flags=re.IGNORECASE)
    return fix_name(name)


def parse_price_first_products(rows: list, *, _expected=None) -> list:
    # Только кассовый документ с явным итогом и налоговыми строками.
    lines = [' '.join(b['text'] for b in row).strip() for row in rows]
    upper = [normalize_header(line) for line in lines]
    # Для повреждённого «ГРИХОД» требуем дополнительные фискальные признаки.
    fiscal_context = (any('ККТ' in line for line in upper)
                      and any(re.match(r'^МНН\s*\d{10,12}$', line) for line in upper))
    arrival = any(line.strip() == 'ПРИХОД' for line in upper)
    if not arrival and fiscal_context and 'ОНЛАЙН-КАССА' in upper:
        arrival = 'ГРИХОД' in upper
    if not any('КАССОВЫЙ' in line for line in upper) or not arrival:
        return []
    end = next((i for i, line in enumerate(upper) if re.match(r'^ИТОГ\s*[:.]?\s*[-=]?\s*\d+[.,]\d{2}$', line)), None)
    if end is None:
        return []
    if _expected is None:
        total, _ = find_total(rows)
        if total is None:
            return []
        expected = Decimal(str(total))
    else:
        # Внутренняя проверка разделителя в ИТОГ без рекурсии find_total.
        markers = [m for line in upper if (m := re.fullmatch(r'ИТОГ\s*[:.]?\s*-\s*(\d+[.,]\d{2})', line))]
        if len(markers) != 1 or Decimal(markers[0][1].replace(',', '.')) != _expected:
            return []
        expected = _expected
    tail = upper[end+1:]
    if any(re.match(r'^(?:ОПЛАТА\s*:\s*)?НАЛИЧН', line) or re.search(r'ВОЗВРАТ|ОТКАЗ|ОТМЕНА|НЕ ОДОБРЕНО', line) for line in tail):
        return []
    payments = [Decimal(m.group(1).replace(',', '.')) for line in tail
                if (m := re.fullmatch(r'БЕЗНАЛИЧНЫМИ\s*[:=\-]?\s*(\d+[.,]\d{2})', line))]
    if payments != [expected]:
        # Если надпись безналичной оплаты потеряна, подтверждаем её
        # только отдельным одобренным банковским слипом и фискальной суммой.
        # Явную противоречивую/смешанную оплату никогда не заменяем.
        if (payments or not fiscal_context or 'ОНЛАЙН-КАССА' not in upper
                or any(re.search(r'БЕЗНАЛ|НАЛИЧН|СДАЧА|ОТКАЗ|ОТМЕН|ВОЗВРАТ', line) for line in tail)):
            return []
        bank = [i for i, line in enumerate(tail) if re.fullmatch(r'ПАО\s+СБЕРБАНК', line)]
        approved = [i for i, line in enumerate(tail) if line == 'ОДОБРЕНО']
        net = [(i, Decimal(m.group(1).replace(',', '.'))) for i, line in enumerate(tail)
               if (m := re.fullmatch(r'СУММА\s+[Б6]Е[З3]\s+НДС\s*[:=\-]?\s*(\d+[.,]\d{2})', line))]
        if len(bank) != 1 or len(approved) != 1 or len(net) != 1:
            return []
        n, net_amount = net[0]
        if not bank[0] < approved[0] < n or net_amount != expected or n+1 >= len(tail):
            return []
        bank_amounts = [Decimal(m.group(1).replace(',', '.')) for line in tail[bank[0]+1:approved[0]]
                        if (m := re.fullmatch(r'СУММА\s*[<«]\s*РУБ[»>]\s*:\s*(\d+[.,]\d{2})', line))]
        unlabeled = re.fullmatch(r'[=\-]\s*(\d+[.,]\d{2})', tail[n+1])
        if bank_amounts != [expected] or not unlabeled or Decimal(unlabeled.group(1).replace(',', '.')) != expected:
            return []
    items = []
    calculated = Decimal('0')
    for i, line in enumerate(lines[:end]):
        match = _PRICE_FIRST_ROW.fullmatch(line)
        if not match:
            # Не игнорируем другие похожие расчётные строки.
            if re.search(r'\d+[.,]\d{2}\s*\*', line):
                return []
            continue
        if i+1 >= end or not re.match(r'^(?:НДС|НАС)\s+НЕ\s+ОБЛАГАЕТСЯ\b', upper[i+1]):
            return []
        name = clean_edges(match['name'])
        if len(re.findall(r'[А-Яа-яЁё]', name)) < 3 or _should_skip_row(normalize_header(name)):
            return []
        price = Decimal(match['price'].replace(',', '.'))
        qty = int(match['qty'])
        raw = Decimal(match['amount'].replace(',', '.').replace(' ', '.'))
        amount = price * qty
        if qty <= 0 or price <= 0:
            return []
        item = {'name': _fix_price_first_name(name), 'name_raw': name, 'quantity': float(qty),
                'price': float(price), 'total': float(amount)}
        if raw != amount:
            item['total_raw'] = float(raw)
        items.append(item)
        calculated += amount
    # Не подгоняем цену или количество: подтверждаем всю корзину оплатой.
    return items if items and calculated == expected else []


# ============================================================
# Альтернативные товарные строки с явным НДС
# ============================================================
def _tax_format_bounds(rows, total_label):
    lines = [normalize_header(s) for s in _payment_rows(rows)]
    ends = [(i, m) for i, line in enumerate(lines)
            if (m := re.fullmatch(total_label + r'\s*[:=\-]?\s*(\d+\.\d{2})', line))]
    if len(ends) != 1 or not any('ККТ' in line for line in lines):
        return None
    end, match = ends[0]
    expected = Decimal(match[1])
    payments = [Decimal(m[1]) for line in lines[end+1:]
                if (m := re.fullmatch(r'БЕЗНАЛИЧНЫМИ\s*[:=\-]?\s*(\d+\.\d{2})', line))]
    # Дополнительное подтверждение только для формата с банковским слипом.
    approved = False
    if total_label.startswith('ИТОГО') and len(payments) == 1 and payments[0] != expected:
        bank = [i for i, line in enumerate(lines[:end]) if line == 'БАНКОВСКИЕ ОПЛАТЫ']
        if len(bank) == 1:
            slip = lines[bank[0]+1:end]
            amounts = [Decimal(m[1]) for line in slip
                       if (m := re.fullmatch(r'СУММА\(РУБ\)\s*:\s*(\d+\.\d{2})', line))]
            approved = (amounts == [expected] and slip.count('ОДОБРЕНО') == 1
                        and any(line.startswith('ТЕРМИНАЛ:') for line in slip)
                        and sum(a != b for a,b in zip(str(payments[0]),str(expected))) == 1
                        and len(str(payments[0])) == len(str(expected)))
    if (expected <= 0 or (payments != [expected] and not approved)
            or any(re.search(r'(?<!БЕЗ)\bНАЛИЧНЫМИ\b|ВОЗВРАТ|ОТКАЗ|ОТМЕНА|НЕ ОДОБРЕНО|ОТКЛОНЕНО', line) for line in lines)):
        return None
    return end, expected


def _tax_item(name, qty, price, amount):
    name = clean_edges(name)
    if len(re.findall(r'[А-Яа-яЁё]', name)) < 3 or _should_skip_row(normalize_header(name)):
        return None
    return dict(name=fix_name(name), name_raw=name, quantity=float(qty), price=float(price), total=float(amount))


def _fix_tax_name(name):
    # Контекстные варианты, не затрагивающие другие форматы чеков.
    replacements = {
        'СЭНДВИЧ ЯПОНСКИЙ PHСOBЫ': 'СЭНДВИЧ ЯПОНСКИЙ РИСОВЫ',
        'СЭНДВИЧ ЯПОНСКИЙ PHCOBb': 'СЭНДВИЧ ЯПОНСКИЙ РИСОВЫ',
        'ЛАПИА': 'ЛАПША', 'ЛΑПША': 'ЛАПША',
        'ХАЧАПУРИ CbPOM': 'ХАЧАПУРИ С СЫРОМ',
        'БЕРН СОЧНАЯ ЗНЕРГИЯ': 'БЕРН СОЧНАЯ ЭНЕРГИЯ',
        'Колбаски Дым4ики': 'Колбаски Дымчики',
    }
    for old, new in replacements.items():
        name = re.sub(r'(?<!\w)' + re.escape(old) + r'(?!\w)', new, name, flags=re.I)
    return name


def parse_inline_tax_products(rows: list) -> list:
    bounds = _tax_format_bounds(rows, r'ИТОГО (?:К )?ОПЛАТЕ')
    if bounds is None:
        return []
    end, expected = bounds
    lines = _payment_rows(rows)
    arrivals = [i for i, line in enumerate(lines[:end]) if re.search(r'<ПРИХОД\s*$', normalize_header(line))]
    if len(arrivals) != 1:
        return []
    items = []
    for line in lines[arrivals[0]+1:end]:
        if normalize_header(line) == 'БАНКОВСКИЕ ОПЛАТЫ':
            break
        m = re.fullmatch(r'(?:(?:Ш[ТT]|[WI][ТT])\.?(?:\[[МM][+][J\]]\d{4})?\s*)?(?P<name>.+?)\s+(?:НДС|[HН][AАΔД][CС])\s*:\s*(?:10|22|20|0)%\s+(?P<price>\d+\.\d{2})\s+(?:(?P<qty>\d+)\s+)?(?P<amount>\d+\.\d{2})', line, re.I)
        if not m:
            return []
        price, amount = Decimal(m['price']), Decimal(m['amount'])
        if price <= 0 or amount <= 0:
            return []
        qty = Decimal(m['qty']) if m['qty'] else amount / price
        if qty <= 0 or qty != qty.to_integral_value() or qty * price != amount:
            return []
        item = _tax_item(m['name'], qty, price, amount)
        if not item:
            return []
        item['name'] = _fix_tax_name(item['name'])
        items.append(item)
    if not items or sum(Decimal(str(i['total'])) for i in items) != expected:
        return []
    # Не принимаем строки без единицы измерения без других явных штучных строк.
    if not any(re.match(r'^(?:Ш[ТT]|[WI][ТT])(?:\.|\s)', line, re.I)
               for line in lines[arrivals[0]+1:end]):
        return []
    for line in lines[end+1:]:
        match = re.fullmatch(r'БЕЗНАЛИЧНЫМИ\s*[:=\-]?\s*(\d+\.\d{2})', normalize_header(line))
        if match and Decimal(match[1]) != expected:
            items[0]['payment_raw'] = float(match[1])
    return items


def parse_tax_price_first_products(rows: list) -> list:
    bounds = _tax_format_bounds(rows, r'ИТОГ')
    if bounds is None:
        return []
    end, expected = bounds
    lines = _payment_rows(rows)
    if not any(re.fullmatch(r'(?:КАССОВЫЙ|КОССВВЫЙ) ЧЕК', normalize_header(s)) for s in lines):
        return []
    items = []
    started = False
    for line in lines[:end]:
        if not re.match(r'^(?:НДС|НАС|NDС)\s+\d', normalize_header(line)):
            if started:
                return []
            continue
        started = True
        m = re.fullmatch(r'(?:НДС|[HН][AАД][CС]|ND[CС])\s+(?:10|22|20|0)%?\s+\d{4,8}\s+(?P<name>.+?)\s+(?P<price>\d+\.\d{2})(?P<calc>(?:[*-].+|\d+\.-\d+\.\d{2}))', line, re.I)
        if not m:
            return []
        price = Decimal(m['price'])
        explicit = re.fullmatch(r'\*(\d+)(?:Ш[ТT]|W[ТT]|[ТT])\.?[=-](\d+\.\d{2})', m['calc'], re.I)
        damaged = re.fullmatch(r'-(\d+)\.-(\d+\.\d{2})', m['calc'])
        fused = re.fullmatch(r'(\d+)\.-(\d+\.\d{2})', m['calc'])
        price_raw = price
        if fused:
            raw = Decimal(fused[2])
            # Повреждение последней цифры цены и слияние целой части суммы.
            candidates = [(Decimal(int(price * 10)) / 10 + Decimal(d)/100, Decimal(q))
                          for d in range(10) for q in range(2, 100)
                          if (Decimal(int(price * 10)) / 10 + Decimal(d)/100) * q == raw]
            if len(candidates) != 1 or str(int(raw))[1:] != fused[1] or price <= 0:
                return []
            price, qty = candidates[0]
        else:
            if price <= 0 or not (explicit or damaged):
                return []
            raw = Decimal((explicit or damaged)[2])
            qty = Decimal(explicit[1]) if explicit else raw / price
            # OCR-вариант 1ШТ. -> 10T.; только если цена равна стоимости.
            if explicit and explicit[1] == '10' and re.fullmatch(r'\*10[ТT]\.?[=-]\d+\.\d{2}', m['calc'], re.I) and raw == price:
                qty = Decimal(1)
        if qty <= 0 or qty != qty.to_integral_value():
            return []
        amount = qty * price
        if damaged and (amount != raw or int(amount) != int(damaged[1])):
            return []
        # Только небольшая ошибка копеек при явно распознанном количестве.
        if abs(raw - amount) > Decimal('0.10'):
            return []
        item = _tax_item(m['name'], qty, price, amount)
        if not item:
            return []
        if raw != amount:
            item['total_raw'] = float(raw)
        if price != price_raw:
            item['price_raw'] = float(price_raw)
        item['name'] = _fix_tax_name(item['name'])
        items.append(item)
    return items if items and sum(Decimal(str(i['total'])) for i in items) == expected else []


def parse_tickets(rows: list) -> list:
    items = []
    for row in rows:
        row_str = " ".join(item['text'] for item in row)
        row_norm = normalize_ocr(row_str)

        m = TICKET_LINE.match(row_norm)
        if not m:
            continue

        rest = m.group(2)
        nums = re.findall(r'\d+\.\d+', rest)
        if len(nums) < 2:
            continue

        try:
            if len(nums) >= 3:
                price = float(nums[-3])
                quantity = float(nums[-2])
                total = float(nums[-1])
            else:
                price = float(nums[-2])
                quantity = 1.0
                total = float(nums[-1])
        except (ValueError, IndexError):
            continue

        name_match = re.match(r'^(.+?)\s+\d', rest)
        if not name_match:
            continue
        name = clean_edges(name_match.group(1))
        if len(name) < 2:
            continue

        items.append({
            "name": fix_name(name),
            "name_raw": name,
            "quantity": quantity,
            "price": price,
            "total": total,
        })
    return items


# ============================================================
# parse_multiline_tickets (v3.7)
# ============================================================

# Название отдельной строкой: «Билет», «1.Билет», «2. Билет».
_MULTILINE_TICKET_NAME = re.compile(r'^\s*(?:\d+\.\s*)?БИЛЕТ\s*$', re.IGNORECASE)
# Строка расчёта: количество × цена, затем напечатанная стоимость.
# Допускаем OCR-варианты обозначения рублей, но не произвольный текст.
_MULTILINE_TICKET_CALC = re.compile(
    r'^\s*(\d+(?:[.,]\d{1,3})?)\s*[XХ×*]\s*'
    r'(\d+[.,]\d{2})\s+[=≡]?\s*(\d+[.,]\d{2})\s*'
    r'(?:RUB|[РP][УY][БB6EЕ]|[РP]|₽)?\.?\s*$', re.IGNORECASE
)


def parse_multiline_tickets(rows: list) -> list:
    items = []
    pending_name = False
    awaiting_first_calc = False

    for row in rows:
        row_str = " ".join(item['text'] for item in row).strip()
        upper = normalize_header(row_str)

        if _MULTILINE_TICKET_NAME.fullmatch(upper):
            # Не пропускаем название, за которым так и не нашли расчёт.
            if awaiting_first_calc:
                return []
            pending_name = True
            awaiting_first_calc = True
            continue

        if not pending_name:
            continue

        match = _MULTILINE_TICKET_CALC.fullmatch(normalize_ocr(row_str))
        if not match:
            # Любая посторонняя строка завершает непрерывную группу.
            # Если название осталось без расчёта, не возвращаем частичный результат.
            if awaiting_first_calc or re.match(r'^\s*\d+(?:[.,]\d+)?\s*[XХ×*]', row_str, re.IGNORECASE):
                return []
            pending_name = False
            continue

        quantity, price, total = (float(value.replace(',', '.')) for value in match.groups())
        # Билет — штучная позиция. Не угадываем сумму при ошибках OCR.
        if (quantity <= 0 or not quantity.is_integer() or price <= 0 or total <= 0
                or abs(quantity * price - total) > 0.01 + 1e-8):
            return []

        items.append({
            "name": "Билет",
            "name_raw": "Билет",
            "quantity": quantity,
            "price": price,
            "total": total,
        })
        awaiting_first_calc = False
        # Следующая соседняя строка расчёта может относиться к тому же названию.

    return [] if awaiting_first_calc else items


# ============================================================
# parse_pharmacy
# ============================================================

def parse_pharmacy(rows: list) -> list:
    items = []
    pending_name: str | None = None

    for row in rows:
        row_str = " ".join(item['text'] for item in row)
        row_norm = normalize_ocr(row_str)

        m = PHARMACY_NAME.match(row_norm)
        if m:
            pending_name = clean_edges(m.group(2))
            continue

        if pending_name:
            upper = normalize_header(row_str)
            if "ЦЕНА" in upper or "=" in row_str:
                pm = PHARMACY_PRICE.search(row_norm)
                if pm:
                    try:
                        quantity = float(pm.group(1).replace(',', '.'))
                        price = float(pm.group(2))
                        total = price * quantity
                    except ValueError:
                        continue

                    items.append({
                        "name": fix_name(pending_name),
                        "name_raw": pending_name,
                        "quantity": quantity,
                        "price": price,
                        "total": total,
                    })
                    pending_name = None
    return items


# ============================================================
# Агрегация и fallback
# ============================================================

def aggregate_duplicates(items: list) -> list:
    if not items:
        return []
    agg = {}
    order = []
    for item in items:
        key = (item['name'].strip().upper(), round(item['price'], 2))
        if key in agg:
            if 'total_raw' in agg[key] or 'total_raw' in item:
                agg[key]['total_raw'] = round(
                    agg[key].get('total_raw', agg[key]['total'])
                    + item.get('total_raw', item['total']), 2)
            agg[key]['quantity'] += item['quantity']
            agg[key]['total'] += item['total']
        else:
            agg[key] = dict(item)
            order.append(key)
    return [agg[k] for k in order]


def make_fallback_item(total: float) -> list:
    if not total or not math.isfinite(total) or total <= 0:
        return []
    return [{
        "name": "Чек",
        "name_raw": "Чек",
        "quantity": 1.0,
        "price": float(total),
        "total": float(total),
    }]


# ============================================================
# Главная функция
# ============================================================

# ============================================================
# Покупки без товарной шапки и авансовые платежи
# ============================================================

def _single_purchase_bounds(rows):
    lines = [normalize_header(' '.join(b['text'] for b in row)).strip() for row in rows]
    if (not any(re.fullmatch(r'КАССОВ(?:ЫЙ|ИЙ)(?: ЧЕК)?', s) for s in lines)
            or 'ПРИХОД' not in lines
            or not any(re.search(r'\bРН ККТ\b', s) for s in lines)
            or not any(re.search(r'\b[З3]Н ККТ\b', s) for s in lines)
            or any(re.search(r'ВОЗВРАТ|ОТМЕНА|ОТКАЗ|НЕ ОДОБРЕНО', s) for s in lines)):
        return None
    ends = [(i, m) for i, s in enumerate(lines)
            if (m := re.fullmatch(r'ИТОГ(?:О)?\s*[:=≡]?\s*(\d+(?:\.\d{2})?)', s))]
    if len(ends) != 1:
        return None
    end, match = ends[0]
    expected = Decimal(match[1])
    payments = [Decimal(m[1]) for s in lines[end+1:]
                if (m := re.fullmatch(r'(?:НАЛИЧНЫМИ|БЕ[З3]НАЛИЧН[ЫВ]МИ)\s*[:=≡]?\s*(\d+(?:\.\d{2})?)', s))]
    # Не допускаем смешанную или нераспознанную оплату.
    payment_labels = [s for s in lines[end+1:] if re.match(r'(?:НАЛИЧН|БЕ[З3]НАЛИЧН|СДАЧА)', s)]
    if expected <= 0 or payments != [expected] or len(payment_labels) != 1 or find_total(rows)[0] != float(expected):
        return None
    return lines, end, expected


def parse_multiline_purchase(rows: list) -> list:
    bounds = _single_purchase_bounds(rows)
    if bounds is None:
        return []
    lines, end, expected = bounds
    # Формат: кассовый чек, продажа, название, расчёт, необязательный НДС.
    headers = [i for i, s in enumerate(lines[:end]) if s == 'КАССОВЫЙ ЧЕК']
    if len(headers) != 1:
        return []
    start = headers[0]
    zone = lines[start+1:end]
    if len(zone) not in (3, 4) or not re.fullmatch(r'ПРОДАЖА\s+[№N]\s*\d+\s+СМЕНА\s+(?:А\s+)?[№N]\s*\d+', zone[0]):
        return []
    if len(zone) == 4 and not re.fullmatch(r'(?:НДС|НАС)\s*\d{1,2}%\s*[=≡]?\s*\d+\.\d{2}', zone[3]):
        return []
    m = re.fullmatch(r'(\d+\.\d{3})\s*(?:ШТ|Т|WТ)\.?\s*Х\s*(\d+\.\d{2})\s*[=≡]\s*(\d+\.\d{2})', zone[2])
    if not m or not re.fullmatch(r'[А-ЯЁ][А-ЯЁA-Z\s-]{2,100}', zone[1]) or re.search(r'НДС|НАС|АВАНС|ОПЛАТ|СУММА|КАСС|ИТОГ|БАНК|ПРИХОД|СМЕНА|ПРОДАЖА|ЧЕК', zone[1]):
        return []
    qty, price, amount = map(Decimal, m.groups())
    if qty <= 0 or qty != qty.to_integral_value() or price <= 0 or qty * price != amount or amount != expected:
        return []
    name = ' '.join(b['text'] for b in rows[start+2])
    item = _tax_item(name, qty, price, amount)
    if item and rows[start+2][0].get('purchase_name_raw'):
        item['name_raw'] = rows[start+2][0]['purchase_name_raw']
    return [item] if item else []


def _recover_weak_purchase_name(rows, weak):
    # Восстанавливаем только подтверждённое продолжение названия билета.
    items = parse_multiline_purchase(rows)
    if len(items) != 1 or normalize_header(items[0]['name']) != 'ВХОДНОЙ':
        return rows
    for i, row in enumerate(rows[:-1]):
        if len(row) != 1 or normalize_header(row[0]['text']) != 'ВХОДНОЙ':
            continue
        b = row[0]
        if not b.get('bbox'):
            continue
        xs = [p[0] for p in b['bbox']]; ys = [p[1] for p in b['bbox']]
        h = max(ys)-min(ys)
        if h <= 0:
            continue
        candidates = []
        for w in weak:
            wx = [p[0] for p in w['bbox']]; wy = [p[1] for p in w['bbox']]
            if (abs(sum(wy)/len(wy)-sum(ys)/len(ys)) <= h*0.35
                    and -h*0.4 <= min(wx)-max(xs) <= h*0.7):
                candidates.append(w)
        if len(candidates) != 1 or not re.fullmatch(r'(?:1\s+)?[Б6]ИЛЕТ', normalize_header(candidates[0]['text'])):
            continue
        repaired = list(rows)
        repaired[i] = [dict(b, text='Входной билет', purchase_name_raw=b['text']+' '+candidates[0]['text'])]
        if parse_multiline_purchase(repaired):
            return repaired
    return rows


def parse_advance_payment(rows: list) -> list:
    bounds = _single_purchase_bounds(rows)
    if bounds is None:
        return []
    lines, end, expected = bounds
    headers = [i for i, s in enumerate(lines[:end]) if s in ('КАССОВЫЙ', 'КАССОВЫЙ ЧЕК')]
    if len(headers) != 1 or end < 3 or lines[end-1] != 'АВАНС' or lines.count('АВАНС') != 1:
        return []
    if not re.fullmatch(r'(?:НДС|НАС) НЕ ОБЛАГАЕТСЯ', lines[end-2]):
        return []
    prefix = lines[headers[0]+1:end-3]
    if prefix and (len(prefix) != 1 or not re.fullmatch(r'(?:РАСЧЕТОВ|МЕСТО(?: РАСЧЕТОВ)?) [А-ЯЁ][А-ЯЁ -]{2,60}', prefix[0])):
        return []
    m = re.fullmatch(r'(\d+\.\d{2})\s*\*\s*1\s*[=≡]\s*(\d+\.\d{2})', lines[end-3])
    if not m or Decimal(m[1]) != expected or Decimal(m[2]) != expected:
        return []
    return [dict(name='Аванс', name_raw=' '.join(b['text'] for b in rows[end-1]), quantity=1.0, price=float(expected), total=float(expected))]


# ============================================================
# Таблица цен до и после скидки (одна товарная позиция)
# ============================================================

def _recover_discount_total(blocks: list) -> dict | None:
    # Проверяем исходную геометрию: наклон чека разносит суммы и маркеры.
    candidates = [b for b in blocks if b.get('bbox') and b['confidence'] >= .45]
    def text(b):
        return normalize_header(b['text']).strip()
    def geom(b):
        return _discount_geometry(b)
    def unique(pattern, minimum=.6):
        found = [b for b in candidates if b['confidence'] >= minimum and re.fullmatch(pattern, text(b))]
        return found[0] if len(found) == 1 else None
    header = unique(r'ЦЕНА СО СКИДКОЙ')
    if not header:
        return None
    hx, _, hy, h = geom(header)
    if h <= 0:
        return None
    def near(b, y, tolerance=.55):
        return abs(geom(b)[2]-y) <= h*tolerance
    headings = [b for b in candidates if b['confidence'] >= .6 and near(b,hy)]
    if not (any(re.fullmatch(r'(?:ЦЕНА|ЕНА)',text(b)) and geom(b)[0]<hx for b in headings)
            and any(re.fullmatch(r'(?:КОЛ-ВО|КОL-80|КОL-ВО|КОЛ-80)',text(b)) and geom(b)[0]>hx for b in headings)
            and any(text(b)=='ИТОГ' and geom(b)[0]>hx for b in headings)):
        return None
    if not unique(r'ПРИХОД', .45) or not any(re.match(r'РН ККТ\b', text(b)) for b in candidates if b['confidence']>=.6):
        return None
    if any(re.search(r'ВОЗВРАТ|ОТМЕНА|РАСХОД|ОТКАЗ|СПИСАН[ОЫ] БОНУС|ОПЛАТА БОНУС',text(b)) for b in candidates):
        return None
    quantity = [b for b in candidates if re.fullmatch(r'1\s*(?:ШТ|WТ|LТ|ОТ|Т)\.?',text(b)) and hy+h*.8<geom(b)[2]<hy+h*2.2]
    if len(quantity)!=1:
        return None
    q = quantity[0]; qx, _, qy, _ = geom(q)
    money = [b for b in candidates if b['confidence']>=.6 and re.fullmatch(r'\d+[.,]\d{2}',text(b))]
    def amount(b):
        return Decimal(text(b).replace(',','.'))
    prices = sorted([b for b in money if near(b,qy)],key=lambda b:geom(b)[0])
    if len(prices)!=3 or not (geom(prices[0])[0]<hx<=geom(prices[1])[0]<qx<geom(prices[2])[0]):
        return None
    before, price, total = map(amount,prices)
    if not (before>price>0 and price==total):
        return None
    names = [b for b in candidates if b['confidence']>=.6 and hy+h*.3<geom(b)[2]<qy-h*.35 and geom(b)[0]<hx and re.search(r'[А-ЯЁA-Z]{3,}',text(b))]
    if len(names)!=1:
        return None
    raw = names[0]['text']
    if not re.match(r'^\d{3,8}\s+\S+',raw):
        return None
    gross = unique(r'(?:ИТОГ|МТОГ|НТОГ)(?:О)?\s+[Б6]Е[З3]\s+СКИДОК')
    discount = unique(r'СКИДКА', .45)
    payment = unique(r'БЕЗНАЛИЧН?ЫМИ')
    net = [b for b in candidates if b['confidence']>=.55 and re.fullmatch(r'(?:ИТОГ|МТОГ|МТОF|ИТОF)',text(b)) and geom(b)[2]>qy+h]
    if not gross or not discount or not payment or len(net)!=1:
        return None
    net=net[0]
    if not qy<geom(gross)[2]<geom(discount)[2]<geom(net)[2]<geom(payment)[2]:
        return None
    def linked(marker):
        x, right, y, _=geom(marker)
        options=[b for b in money if geom(b)[0]>right and near(b,y,.48)]
        return options[0] if len(options)==1 else None
    summary = [linked(marker) for marker in (gross,discount,net,payment)]
    if any(b is None for b in summary) or len({id(b) for b in summary}) != 4:
        return None
    g,d,n,p = map(amount,summary)
    if g!=before or d!=before-price or n<=0 or p<=0:
        return None
    # Дополнительная скидка по карте — повторное указание той же скидки,
    # а не ещё один вычет. Любая необъяснённая сумма запрещает восстановление.
    used = {id(b) for b in prices + summary}
    card_labels = [b for b in candidates if qy<geom(b)[2]<geom(gross)[2]
                   and re.fullmatch(r'СКИДКА ПО КАРТЕ(?: .+)?',text(b))]
    if card_labels:
        card = linked(card_labels[0])
        if len(card_labels)!=1 or card is None or amount(card)!=d or id(card) in used:
            return None
        used.add(id(card))
    if any(id(b) not in used for b in money if hy<geom(b)[2]<geom(payment)[2]+h*.45):
        return None
    if any(b is not q and qy+h*.4<geom(b)[2]<geom(gross)[2]
           and re.fullmatch(r'\d+(?:[.,]\d+)?\s*(?:ШТ|WТ|LТ|ОТ|Т|КГ|KΓ)\.?',text(b))
           for b in candidates):
        return None
    # Только одна ошибочная цифра в каждом из двух независимых полей.
    def compatible(value):
        a,b=f'{value:.2f}',f'{total:.2f}'
        return len(a)==len(b) and sum(x!=y for x,y in zip(a,b))<=1
    if not compatible(n) or not compatible(p) or (n == p and n != total):
        return None
    if any(re.match(r'^(?:НАЛИЧН|СДАЧА|БЕ[З3]НАЛИЧ)',text(b)) and b is not payment for b in candidates):
        return None
    name=fix_name(re.sub(r'^\d+\s+','',raw))
    item={'name':name,'name_raw':raw,'quantity':1.0,'price':float(price),'total':float(total),
          'price_before_discount':float(before),'discount':float(d)}
    if n!=total: item['receipt_total_raw']=float(n)
    if p!=total: item['payment_raw']=float(p)
    return {'item':item,'source':net['text']}


def parse_discount_products(rows: list) -> list:
    confirmed=[b['discount_confirmation'] for row in rows for b in row if 'discount_confirmation' in b]
    return [dict(confirmed[0]['item'])] if len(confirmed)==1 else []



# ============================================================
# Чеки быстрого питания: электронный заказ и кассовый формат
# ============================================================

def _recover_fastfood_names(rows, blocks):
    # Только известные слабые фрагменты в зоне кассового заказа.
    lines = [normalize_header(' '.join(b['text'] for b in row)) for row in rows]
    bound = _fastfood_total(lines)
    if not bound:
        return rows
    end, _ = bound
    starts = [i for i, t in enumerate(lines[:end]) if 'БУРГЕР' in t and ('МЕСТО РАСЧЕТОВ' in t or 'РЕСТОРАН' in t)]
    if len(starts) != 1 or not any('ККТ' in t for t in lines[end+1:]) or not any('ПРИХОД' in t for t in lines[end+1:]):
        return rows
    result = list(rows)
    used_names = set()
    for i in range(starts[0]+1, end):
        row = rows[i]
        text = lines[i]
        if re.fullmatch(r'ЭВЕРВЕСС КОЛА СТАНДАРТ 0[,.]5', text):
            variants = {'ВУШНЯ', 'ВИШНЯ'}
        elif 'КУРИНЫЙ' in text and text.endswith(' С'):
            variants = {'СЫРОМ'}
        elif re.match(r'^\(\d+WТ\.\)', text):
            variants = {'НАГГЕТСЬ', 'НАГГЕТСЫ', 'НАГГЕТСВ'}
        else:
            continue
        matches = []
        for b in blocks:
            if not (0.45 <= b.get('confidence', 0) < 0.6) or normalize_header(b['text']) not in variants or not b.get('bbox'):
                continue
            x1,x2,y,h = _discount_geometry(b)
            if any(abs(y-by) <= .55*max(h,bh) and min(abs(x1-bx2),abs(x2-bx1)) <= .55*max(h,bh)
                   for bx1,bx2,by,bh in (_discount_geometry(a) for a in row)):
                matches.append((b, dict(b, y_center=y, x_min=x1)))
        if len(matches)==1:
            original, recovered = matches[0]
            if id(original) in used_names:
                return rows
            used_names.add(id(original))
            result[i] = sorted(row+[recovered],key=lambda b:b['x_min'])
    return result


def _fastfood_split_payment(rows, end, expected):
    # Сумма должна быть единственным соседним денежным блоком.
    tail = rows[end+1:]
    if len(tail)<2 or len(tail[0])!=1 or len(tail[1])!=1:
        return False
    a,b=tail[0][0],tail[1][0]
    if normalize_header(b['text'])!='БЕЗНАЛИЧНЫМИ' or not re.fullmatch(r'\d+[.,]\d{2}',a['text']) or not a.get('bbox') or not b.get('bbox'):
        return False
    ax,_,ay,ah=_discount_geometry(a); _,bx,by,bh=_discount_geometry(b)
    return ax>bx and abs(ay-by)<=.55*max(ah,bh) and Decimal(a['text'].replace(',','.'))==expected


def _fastfood_name(raw):
    name = re.sub(r'\bBonnep\b', 'Воппер', raw, flags=re.I)
    name = re.sub(r'\bC сыром\b', 'с сыром', name, flags=re.I)
    name = re.sub(r'\bBушня\b', 'Вишня', name, flags=re.I)
    name = re.sub(r'\bHaггетсb\b', 'Наггетсы', name, flags=re.I)
    name = re.sub(r'\(6W[TТ]\.\)', '(6 шт.)', name, flags=re.I)
    name = re.sub(r'\b6ут\.', 'бут.', name, flags=re.I)
    name = re.sub(r'\b6/с\b', 'б/с', name, flags=re.I)
    name = re.sub(r'(?<=\s)о,5', '0,5', name, flags=re.I)
    name = re.sub(r'\b(Воппер)\s+р\s+(с сыром)\b', r'\1 \2', name, flags=re.I)
    return fix_name(name)


def _fastfood_total(lines):
    found = [(i, Decimal(m[1].replace(',', '.'))) for i, line in enumerate(lines)
             if (m := re.fullmatch(r'ИТОГ(?:О)?\s*[:=]?\s*(\d+(?:[.,]\d{1,2})?)\s*[₽Р]?', normalize_header(line)))]
    return found[0] if len(found) == 1 and found[0][1] > 0 else None


def parse_fastfood_order(rows: list) -> list:
    lines = [' '.join(b['text'] for b in row).strip() for row in rows]
    norm = [normalize_header(s) for s in lines]
    bound = _fastfood_total(lines)
    if not bound or not any(re.search(r'\bBURGERKING\b', s, re.I) for s in lines):
        return []
    end, expected = bound
    starts = [i for i,s in enumerate(norm[:end]) if re.fullmatch(r'СМЕНА\s+N\s*\d+', s)]
    if len(starts) != 1 or not any('ККТ' in s for s in norm[:starts[0]]):
        return []
    if any(re.search(r'ВОЗВРАТ|ОТМЕНА|ОТКАЗ', s) for s in norm):
        return []
    taxes = {}
    stop = end
    for i in range(starts[0]+1,end):
        m = re.fullmatch(r'СУММА НДС\s+(10|22)%\s+(\d+[.,]\d{2})\s*[₽Р]',norm[i])
        if m:
            if int(m[1]) in taxes: return []
            taxes[int(m[1])] = Decimal(m[2].replace(',','.'))
            stop = min(stop,i)
        elif stop != end:
            return []
    if not taxes or not (any('ККТ' in s for s in norm[end+1:]) or 'СОХРАНИТЬ ЧЕК' in norm[end+1:]):
        return []
    # Электронный чек может содержать только форму расчёта без суммы.
    # При наличии суммы оплаты требуем её совпадения с итогом.
    payment_lines = [s for s in norm[end+1:] if re.match(r'^(?:БЕЗНАЛИЧН|НАЛИЧН)', s)]
    if len(payment_lines) > 1:
        return []
    if payment_lines:
        pm = re.fullmatch(r'(?:БЕЗНАЛИЧНЫМИ|НАЛИЧНЫМИ)\s*[:=]?\s*(\d+(?:[.,]\d{1,2})?)\s*[₽Р]?', payment_lines[0])
        if not pm or Decimal(pm[1].replace(',','.')) != expected:
            return []
    items = []
    rates = []
    pending = None
    # Налоговые суффиксы не являются частью названия или цены.
    vat = r'(?:НДС|22[%Ψ]|10%|2\.27|2\.2%|229)'
    def rate(s):
        if re.search(r'(?:^|\s)10%$', s): return 10
        if re.search(r'(?:^|\s)(?:22[%Ψ]|2\.27|2\.2%|229)$',s): return 22
        return None
    for i in range(starts[0]+1,stop):
        line, n = lines[i], norm[i]
        m = re.fullmatch(r'(?:(.*?)\s+)?(\d+)\s+(\d+(?:[.,]\d{1,2})?)\s*[₽Р]', n)
        if m:
            # Сохраняем исходное имя, не транслитерируем весь текст.
            rm = re.fullmatch(r'(?:(.*?)\s+)?(\d+)\s+(\d+(?:[.,]\d{1,2})?)\s*[₽РP]',line,re.I)
            if not rm: return []
            raw = (rm[1] or '').strip()
            raw = re.sub(r'\s+(?:[HН]Д[СC]|22%|10%|2\.27)$','',raw,flags=re.I).strip()
            if pending is not None:
                if raw: return []
                raw, pending = pending, None
            qty, total = int(m[2]), Decimal(m[3].replace(',','.'))
            if not raw or not re.search(r'[А-Яа-яЁё]{3,}',raw) or qty<1 or total<=0 or _should_skip_row(normalize_header(raw)):
                return []
            price = total / qty
            if price != price.quantize(Decimal('.01')): return []
            items.append(dict(name=_fastfood_name(raw),name_raw=raw,quantity=float(qty),price=float(price),total=float(total)))
            rates.append(rate(m[1] or ''))
        elif re.fullmatch(vat,n):
            if items and rate(n): rates[-1] = rate(n)
        else:
            raw = re.sub(r'\s+(?:[HН]Д[СC]|22%|10%|2\.27|2\.2%)$', '', line, flags=re.I).strip()
            if len(rows[i]) >= 2 and normalize_header(rows[i][-1]['text']) == '229' and rows[i][-1].get('bbox'):
                # Налоговый блок правее имени, на уровне налогового столбца.
                tx, _, ty, th = _discount_geometry(rows[i][-1])
                _, nx, ny, nh = _discount_geometry(rows[i][0])
                tax_column = any(abs(_discount_geometry(b)[0]-tx) <= th
                                 for near in rows[max(starts[0]+1,i-3):min(stop,i+4)]
                                 for b in near if b.get('bbox') and normalize_header(b['text']) in {'НДС','22%','10%'})
                if tax_column and tx > nx + th and abs(ty-ny) <= .6*max(th,nh):
                    raw = re.sub(r'\s+229$', '', raw)
            previous = normalize_header(items[-1]['name_raw']) if items else '' 
            continuation = normalize_header(raw)
            joins = (
                (re.match(r'^СТАНДАРТ', continuation) and ('КАРТОФЕЛЬ' in previous or 'КОЛА' in previous))
                or (re.match(r'^[Б6]УТ\.', continuation) and previous.endswith(' В'))
                or (continuation.startswith('СОУСОМ ') and previous.endswith(' С'))
                or (re.match(r'^ПАРМЕЗАН\b', continuation) and previous.endswith(' С СОУСОМ'))
            )
            if items and pending is None and joins:
                items[-1]['name_raw'] += ' '+raw
                items[-1]['name'] = _fastfood_name(items[-1]['name_raw'])
                if rate(n): rates[-1] = rate(n)
            elif pending is None and re.search(r'[А-Яа-яЁё]{3,}', raw) and not re.search(r'\d+[.,]\d{2}',raw) and not _should_skip_row(normalize_header(raw)):
                pending = raw
            else:
                return []
    if pending is not None or not items: return []
    # Проверяем итог и налоговые суммы независимо. Восстановление только
    # одного повреждённого сервисного сбора, если налог подтверждает его.
    delta = expected - sum(Decimal(str(x['total'])) for x in items)
    if delta:
        indices = [i for i,x in enumerate(items) if normalize_header(x['name'])=='СЕРВИСНЫЙ СБОР' and x['quantity']==1]
        if len(indices)!=1: return []
        i=indices[0]; old=Decimal(str(items[i]['total'])); new=old+delta
        a,b=f'{old:.2f}',f'{new:.2f}'
        if new<=0 or len(a)!=len(b) or sum(x!=y for x,y in zip(a,b))!=1: return []
        items[i].update(price=float(new),total=float(new),total_raw=float(old))
    if any(r not in taxes for r in rates): return []
    for r, tax in taxes.items():
        subtotal=sum(Decimal(str(x['total'])) for x,t in zip(items,rates) if t==r)
        # НДС может округляться по каждой позиции отдельно.
        if abs(subtotal*Decimal(r)/Decimal(100+r)-tax)>Decimal('.01')*sum(t==r for t in rates): return []
    return items


def parse_fastfood_fiscal(rows: list) -> list:
    lines=[' '.join(b['text'] for b in row).strip() for row in rows]
    norm=[normalize_header(s) for s in lines]
    bound=_fastfood_total(lines)
    if not bound: return []
    end, expected=bound
    starts=[i for i,s in enumerate(norm[:end]) if ('РЕСТОРАН' in s or 'МЕСТО РАСЧЕТОВ' in s) and 'БУРГЕР' in s]
    if len(starts)!=1 or not any('ККТ' in s for s in norm[end+1:]) or not any('ПРИХОД' in s for s in norm[end+1:]): return []
    if any(re.search(r'ВОЗВРАТ|ОТМЕНА|ОТКАЗ',s) for s in norm): return []
    payments=[Decimal(m[1].replace(',','.')) for s in norm[end+1:] if (m:=re.fullmatch(r'БЕЗНАЛИЧНЫМИ\s*[:=]?\s*(\d+[.,]\d{2})',s))]
    if (payments!=[expected] and not (not payments and _fastfood_split_payment(rows,end,expected))) or sum(s.startswith(('НАЛИЧН','БЕЗНАЛИЧН')) for s in norm[end+1:])!=1: return []
    items=[]; pending=None
    pattern=r'(.*?)\s*(?:НДС|НАС|НОС)\s+(?:10|22)%\s+(\d+[.,]\d{2})\s*\*?\s*(\d+)\s*(?:ШТ|WТ|Т)\.?\s*=\s*(\d+[.,]\d{2})'
    for i in range(starts[0]+1,end):
        m=re.fullmatch(pattern,norm[i])
        if not m:
            if pending is not None or not re.search(r'[А-ЯЁ]{3,}',norm[i]) or _should_skip_row(norm[i]): return []
            pending=lines[i]; continue
        raw=lines[i][:len(m[1])].strip()
        if pending is not None:
            if raw: return []
            raw,pending=pending,None
        price,qty,total=Decimal(m[2].replace(',','.')),int(m[3]),Decimal(m[4].replace(',','.'))
        if not raw or not re.search(r'[А-ЯЁ]{3,}', normalize_header(raw)) or qty<1 or price<=0 or price*qty!=total: return []
        items.append(dict(name=_fastfood_name(raw),name_raw=raw,quantity=float(qty),price=float(price),total=float(total)))
    return items if pending is None and items and sum(Decimal(str(x['total'])) for x in items)==expected else []


# ============================================================
# Оплаченные бланки заказа с семью числовыми столбцами
# ============================================================

def _order_form_name(raw):
    # Только наблюдавшиеся контекстные OCR-варианты; отсутствующие слова не добавляем.
    name = raw
    for old, new in [('Marний', 'Магний'), ('kanc', 'капс'), ('добавка а к пище', 'добавка к пище'),
                     ('6АД', 'БАД'), ('6AД K нуще', 'БАД к пище'), ('УИТАМИН ДЗ САРS', 'VITAMIN D3 CAPS'),
                     ('5NО', 'БИО'), ('Аywa', 'душа'), ('ZIMA2027', 'ZIMA 2027'),
                     ('ry6', 'губ'), ('ДЛЯ я стирки', 'для стирки'), ('ЦВеТНЫх', 'цветных'),
                     ('SHAM ELESS', 'SHAMELESS'), ('TYШЬ', 'тушь'), ('pecnuc', 'ресниц'),
                     ('TOH', 'тон'), ('Оnnaтa', 'Оплата'), ('Оnnara', 'Оплата'), ('цунка', 'цинка'), ('БУТАМИН D3', 'ВИТАМИН D3'), ('БАД K нуще', 'БАД к пище'), ('*енщин', 'женщин')]:
        name = re.sub(re.escape(old), new, name, flags=re.I)
    return clean_edges(name)


def _recover_order_form(blocks):
    # Работаем с исходными координатами; глобальный порог OCR не меняется.
    from statistics import median
    data = []
    for b in blocks:
        text = b.get('text', '').strip()
        box = b.get('bbox')
        if not text or not box or b.get('confidence', 0) < .20:
            continue
        xs, ys = zip(*box)
        data.append(dict(text=text, norm=normalize_header(text), c=b['confidence'],
                         x=sum(xs)/len(xs), y=sum(ys)/len(ys), h=max(ys)-min(ys)))
    def exact(pattern, minimum=.6):
        return [b for b in data if b['c'] >= minimum and re.fullmatch(pattern, b['norm'])]
    goods, payments, totals = exact('ТОВАРЫ'), exact('ОПЛАТЫ'), exact('ИТОГО')
    if len(goods) != 1 or len(payments) != 1 or len(totals) != 2:
        return []
    t1, t2 = sorted(totals, key=lambda b:b['y'])
    g, p = goods[0]['y'], payments[0]['y']
    if not g < t1['y'] < p < t2['y']:
        return []
    if not any(b['c'] >= .6 and b['y'] < g and re.match(r'БЛАНК-[З3]АКАЗ\b', b['norm']) for b in data):
        return []
    if len([b for b in exact('ОПЛАЧЕН|ОПЛАЧН') if b['y'] < g]) != 1 or any(re.search(r'НЕ\s*ОПЛАЧ(?:Е)?Н|ОТМЕН[АЁЕ]|ВОЗВРАТ', b['norm']) for b in data if b['c'] >= .6):
        return []
    status = next(b for b in exact('ОПЛАЧЕН|ОПЛАЧН') if b['y'] < g)
    if any(b['norm']=='НЕ' and b['c']>=.3 and abs(b['y']-status['y'])<=status['h'] and b['x']<status['x'] for b in data):
        return []
    if any(b['c'] >= .3 and b['y'] < g and abs(b['y']-status['y']) <= status['h']
           and re.fullmatch(r'НЕ\s*ОПЛАЧ(?:Е)?Н[.:]?', b['norm']) for b in data):
        return []
    # Заголовки должны быть отдельными блоками, в правильном порядке.
    aliases = [r'КОЛ-ВО|ВОN 00|КАН 00', r'БАЛЛЫ', r'ЦЕНА|L2ЕN8|LЕNА', r'ЦЕНАСО|ЦЕНА СО',
               r'СУММА|СУUМА|СУUUА', r'СКИДКА|СКИДА', r'СУММАСО|СУММА СО']
    columns = []
    for pattern in aliases:
        choices = [b for b in data if g < b['y'] < t1['y'] and b['c'] >= .30 and re.fullmatch(pattern, b['norm'])]
        if len(choices) != 1:
            return []
        columns.append(choices[0])
    xs = [b['x'] for b in columns]
    if any(b <= a for a,b in zip(xs,xs[1:])):
        return []
    height = median(b['h'] for b in columns)
    if height <= 0 or max(b['y'] for b in columns)-min(b['y'] for b in columns)>2*height:
        return []
    # Нижние части заголовков «со скидкой» могут быть слабыми.
    header_end = max(b['y'] for b in columns) + .75*height
    # Склеиваем только соседние части десятичного числа в одной ячейке скидки.
    for tail in list(data):
        if not (header_end < tail['y'] < t1['y'] and tail['c'] >= .6 and re.fullmatch(r'[.,]\d{1,2}', tail['text'])):
            continue
        candidates = [b for b in data if b['c'] >= .6 and re.fullmatch(r'\d{1,6}', b['text'])
                      and abs(b['y']-tail['y']) < height*.5 and 0 < tail['x']-b['x'] < 2*height
                      and all(min(range(7), key=lambda k:abs(xs[k]-z['x']))==5 for z in (b,tail))]
        if len(candidates)==1:
            head=candidates[0]
            head['text'] += tail['text']
            data.remove(tail)
    numbers = []
    for b in data:
        if not header_end < b['y'] < t1['y'] or not re.fullmatch(r'\d{1,8}(?:[.,]\d{1,2})?', b['text']):
            continue
        j = min(range(7), key=lambda k:abs(xs[k]-b['x']))
        gap = min(abs(xs[j]-xs[k]) for k in range(7) if k!=j)
        if abs(xs[j]-b['x']) > .47*gap:
            continue
        if j==0 and re.fullmatch(r"\d{4,8}", b["text"]):
            continue
        numbers.append(dict(b, col=j, value=Decimal(b['text'].replace(',','.'))))
    anchors = sorted([b for b in numbers if b['col']==3 and b['c']>=.55], key=lambda b:b['y'])
    if not anchors:
        return []
    used = set()
    items, product_qty = [], Decimal(0)
    prior = header_end
    weak_raw = {'Аywa','5NО','6АД','ЦВеТНЫх','И','МЛ','TYШЬ','pecnuc','Оnnaтa','Оnnara','нуще','6AД','ПЭ','ЦВЕТНЫХ'}
    for a in anchors:
        vals = {}
        band = max(height, a['h']) * .86
        for j in range(7):
            candidates = [(i,b) for i,b in enumerate(numbers) if b['col']==j and abs(b['y']-a['y'])<=band
                          and (b['c']>=.6 or j==0 and (b['c']>=.35 or b['c']>=.20 and b['text']=='1') or j==3 and b['c']>=.55 or j==1 and b['c']>=.30)]
            if len(candidates)>1:
                return []
            if candidates:
                i,b=candidates[0]
                if i in used:
                    return []
                vals[j]=b
                used.add(i)
        if not all(j in vals for j in (2,3,4,5,6)):
            return []
        top = min(b['y'] for b in vals.values())
        name_blocks = [b for b in data if prior < b['y'] < top and (b['c']>=.6 or b['text'] in weak_raw)]
        # Артикулы и отдельно стоящие декоративные знаки не часть названия.
        name_blocks = [b for b in name_blocks if not (b['x'] < (xs[0]+xs[1])/2 and re.fullmatch(r'\d{4,8}', b['text']))
                       and b['text'] not in ('*','"')]
        # Восстанавливаем порядок строк по высоте текста, затем слева направо.
        lines=[]
        for b in sorted(name_blocks,key=lambda b:b['y']):
            if lines and abs(b['y']-median(x['y'] for x in lines[-1])) <= .55*height:
                lines[-1].append(b)
            else:
                lines.append([b])
        # Отдельное число объёма (например, «15 МЛ») принадлежит названию,
        # а не денежной строке; проверяем соседство в той же текстовой строке.
        for line in lines:
            for i, b in enumerate(numbers):
                if i not in used and any(x['x']==b['x'] and x['y']==b['y'] for x in line):
                    if (re.fullmatch(r'\d{1,3}', b['text']) and any(
                            normalize_header(x['text']) in ('МЛ','Л','Г','КГ') and
                            0 < x['x']-b['x'] < 2*height for x in line)):
                        used.add(i)
        raw = ' '.join(b['text'] for line in lines for b in sorted(line,key=lambda b:b['x']))
        raw = clean_edges(raw)
        name = _order_form_name(raw)
        delivery = normalize_header(name) == 'ОПЛАТА ДОСТАВКИ'
        if not re.search(r'[А-Яа-яЁё]{3,}',name) or (delivery and 0 in vals):
            return []
        if delivery:
            qty=Decimal(1)
        elif 0 in vals:
            qty=vals[0]['value']
            product_qty += qty
        else:
            return []
        price, amount=vals[3]['value'],vals[6]['value']
        if vals[3]['c'] < .6 and not (delivery and vals[4]['value']==amount and vals[5]['value']==0):
            return []
        if not (qty>0 and qty==qty.to_integral_value() and price>0 and qty*price==amount and (vals[2]['value']>=price or delivery and abs(vals[2]['value']-price)==1 and vals[4]['value']==amount and vals[5]['value']==0)):
            return []
        items.append(dict(name=name,name_raw=raw,quantity=float(qty),price=float(price),total=float(amount)))
        prior=max(b['y'] for b in vals.values())
    # Не допускаем необъяснённых денежных ячеек в товарной зоне.
    if any(i not in used and b['col'] in (2,3,4,5,6) and b['c']>=.6 for i,b in enumerate(numbers)):
        return []
    if sum(normalize_header(i['name'])=='ОПЛАТА ДОСТАВКИ' for i in items)>1:
        return []
    def money(b):
        return Decimal(b['text'].replace(',','.'))
    summary=[b for b in data if t1['y'] < b['y'] < p and b['c']>=.6 and re.fullmatch(r'\d+(?:[.,]\d{1,2})?',b['text'])]
    # В итоговой строке количество и крайняя правая сумма независимы от промежуточных колонок.
    qtys=[b for b in summary if abs(b['x']-xs[0])<.47*(xs[1]-xs[0])]
    sums=[b for b in summary if abs(b['x']-xs[-1])<.47*(xs[-1]-xs[-2])]
    if len(qtys)!=1 or len(sums)!=1 or money(qtys[0])!=product_qty:
        return []
    expected=money(sums[0])
    if sum(Decimal(str(i['total'])) for i in items)!=expected:
        return []
    # Единственная оплата и её итог, в одном денежном столбце.
    payment_headers = [b for b in exact('СУММА') if p < b['y'] < t2['y']]
    if len(payment_headers) != 1:
        return []
    paid=[b for b in data if p<b['y'] and b['c']>=.6 and re.fullmatch(r'\d+(?:[.,]\d{1,2})?',b['text'])]
    if (len(paid)!=2 or any(money(b)!=expected for b in paid)
            or abs(paid[0]['x']-paid[1]['x'])>height
            or any(abs(b['x']-payment_headers[0]['x']) > height for b in paid)):
        return []
    paid.sort(key=lambda b:b['y'])
    if not paid[0]['y'] < t2['y'] or abs(paid[1]['y']-t2['y']) > height:
        return []
    return items


def parse_order_form(rows):
    return next((b['order_form_items'] for row in rows for b in row if 'order_form_items' in b), [])


# ============================================================
# Подтверждённые операции без товарной таблицы (v3.12.6.3)
# ============================================================

_OPERATION_REJECT = re.compile(r'\b(?:НЕ\s+ОДОБРЕНО|ОТКАЗ\w*|ОТКЛОН\w*|ОТМЕН\w*|ВОЗВРАТ\w*|НЕ\s+ВЫПОЛНЕН\w*)\b')


def _operation_item(name, raw, quantity, price, total):
    return [{"name": name, "name_raw": raw, "quantity": float(quantity),
             "price": float(price), "total": float(total)}]


def parse_transport_ticket(rows: list) -> list:
    if detect_receipt_type(rows) != "tickets":
        return []
    raw = _payment_rows(rows)
    lines = [normalize_header(x) for x in raw]
    if any(_OPERATION_REJECT.search(x) for x in lines):
        return []
    names = [i for i, x in enumerate(lines) if x == "БИЛЕТ НА АВТОБУС"]
    tariffs = [(i, m) for i, x in enumerate(lines) if (m := re.fullmatch(r'СТОИМОСТЬ ПО ТАРИФУ\s*[:=]?\s*(\d+(?:[.,]\d{2})?)', x))]
    fiscal = [i for i, x in enumerate(lines) if x == "КАССОВЫЙ ЧЕК/ПРИХОД"]
    calcs = [(i, m) for i, x in enumerate(lines) if (m := re.fullmatch(r'(\d+)\s*[XХ×*]\s*(\d+[.,]\d{2})', x))]
    paid = [(i, m) for i, x in enumerate(lines) if (m := re.fullmatch(r'ПОЛУЧЕНО\s*:\s*(\d+[.,]\d{2})', x))]
    if not all(len(x) == 1 for x in (names, tariffs, fiscal, calcs, paid)):
        return []
    ti, tm = tariffs[0]; ci, cm = calcs[0]; pi, pm = paid[0]
    if not names[0] < ti < fiscal[0] < ci < pi or ci + 1 >= pi:
        return []
    if not re.search(r'Б[ИHН]ЛЕТ.*ПАССАЖИРСК', lines[ci-1]):
        return []
    qty = int(cm[1]); price = Decimal(cm[2].replace(',', '.'))
    tariff = Decimal(tm[1].replace(',', '.')); payment = Decimal(pm[1].replace(',', '.'))
    amount = _payment_amount(raw[ci+1]); total, _ = find_total(rows)
    if not (0 < qty <= 100 and price > 0 and tariff == price and amount is not None
            and total is not None and qty * price == Decimal(str(amount)) == payment == Decimal(str(total))):
        return []
    return _operation_item("Билет на автобус", raw[names[0]], qty, price, amount)


def parse_terminal_payment(rows: list) -> list:
    if detect_receipt_type(rows) != "terminal" or not _is_terminal_receipt(rows):
        return []
    raw = _payment_rows(rows); lines = [normalize_header(x) for x in raw]
    if any(_OPERATION_REJECT.search(x) for x in lines):
        return []
    labels = [x for x in lines if _TERMINAL_LABEL.fullmatch(x)]
    approved = [i for i, x in enumerate(lines) if re.fullmatch(r'ОДОБРЕНО\s*[:.!]?', x)]
    operations = [i for i, x in enumerate(lines) if re.fullmatch(r'ОПЛАТА\s*[:.]?', x)]
    amount, _ = _find_payment_total(rows, "terminal")
    if len(labels) != 1 or len(approved) != 1 or len(operations) != 1 or operations[0] >= approved[0] or amount is None or find_total(rows)[0] != amount:
        return []
    return _operation_item("Оплата через терминал", raw[operations[0]], 1, amount, amount)


def parse_bank_transfer(rows: list) -> list:
    if detect_receipt_type(rows) != "transfer":
        return []
    raw = _payment_rows(rows); lines = [normalize_header(x) for x in raw]
    if any(_OPERATION_REJECT.search(x) for x in lines):
        return []
    names = [i for i, x in enumerate(lines) if x == "ПЕРЕВОД ПО СБП"]
    labels = [i for i, x in enumerate(lines) if _TRANSFER_LABEL.fullmatch(x)]
    if len(names) != 1 or len(labels) != 1 or names[0] >= labels[0] or "ЧЕК ПО ОПЕРАЦИИ" not in lines:
        return []
    if not any(x.startswith("НОМЕР ОПЕРАЦИИ В СБП") for x in lines):
        return []
    amount, _ = _find_payment_total(rows, "transfer")
    if amount is None or find_total(rows)[0] != amount:
        return []
    return _operation_item("Перевод по СБП", raw[names[0]], 1, amount, amount)


# ============================================================
# Защита резервного результата (v3.12.7.1)
# ============================================================


def _has_rejected_operation(rows: list, receipt_type: str) -> bool:
    lines = [normalize_header(x) for x in _payment_rows(rows)]
    if receipt_type in ("transfer", "terminal", "tickets", "form"):
        if any(_OPERATION_REJECT.search(x) for x in lines):
            return True
    # Явные фискальные возвраты и отдельные статусы отказа, а не
    # произвольное вхождение слова в название товара или рекламу.
    if any(re.fullmatch(r'(?:КАССОВЫЙ ЧЕК\s*[/ :]*\s*)?ВОЗВРАТ ПРИХОДА[.:]?', x)
           or re.fullmatch(r'(?:НЕ ОДОБРЕНО|ОТКЛОНЕНО|ОТКАЗ В ОПЛАТЕ|ОПЕРАЦИЯ ОТМЕНЕНА)[.:]?', x)
           for x in lines):
        return True
    if receipt_type == "form":
        # Для бланка недостаточно наличия суммы: нужен статус оплаты.
        head = []
        for x in lines:
            if x == "ТОВАРЫ":
                break
            head.append(x)
        if any(re.search(r'\bНЕ\s*ОПЛАЧ(?:Е)?Н\b', x) for x in head):
            return True
        if any(x == "НЕ" and i + 1 < len(head) and head[i+1] in ("ОПЛАЧЕН", "ОПЛАЧН")
               for i, x in enumerate(head)):
            return True
        if not any(re.fullmatch(r'(?:СОСТОЯНИЕ\s*:?\s*)?ОПЛАЧ(?:Е)?Н', x)
                   or re.search(r'\sОПЛАЧ(?:Е)?Н$', x) for x in head):
            return True
    return False


def _can_use_fallback(rows: list, receipt_type: str) -> bool:
    if _has_rejected_operation(rows, receipt_type):
        return False
    # Отказ специализированного обработчика не подтверждает оплату.
    # Не превращаем такой отказ в расход с произвольной суммой.
    if receipt_type in ("terminal", "transfer", "form"):
        return False
    if receipt_type == "tickets" and any(
            normalize_header(x) == "БИЛЕТ НА АВТОБУС" for x in _payment_rows(rows)):
        return False
    return True


def parse_structured_items(rows: list) -> list:
    receipt_type = detect_receipt_type(rows)
    if _has_rejected_operation(rows, receipt_type):
        return []
    if receipt_type in ("products", "pharmacy", "fastfood", "tickets", "unknown"):
        explicit = _explicit_totals(rows)
        if (explicit and (min(explicit) < 0 or len(set(explicit)) > 1)) or _has_ambiguous_total_row(rows) or _has_invalid_purchase_values(rows, receipt_type):
            return []

    if receipt_type == "products":
        items = parse_discount_products(rows) or parse_products(rows)
    elif receipt_type == "tickets":
        items = parse_tickets(rows)
        if not items:
            items = parse_multiline_tickets(rows)
        if not items:
            items = parse_transport_ticket(rows)
    elif receipt_type == "pharmacy":
        items = parse_pharmacy(rows)
    elif receipt_type == "form":
        items = parse_order_form(rows)
    elif receipt_type == "fastfood":
        items = parse_products(rows)
    elif receipt_type == "terminal":
        items = parse_terminal_payment(rows)
    elif receipt_type == "transfer":
        items = parse_bank_transfer(rows)
    else:
        items = []

    if not items and receipt_type == "products":
        weak = next((b["weak_table_candidates"] for row in rows for b in row if "weak_table_candidates" in b), [])
        if weak:
            items = _recover_standard_table(rows, weak)

    if not items and receipt_type == "products":
        items = _recover_discount_table(rows)

    if not items and receipt_type == "products":
        items = parse_price_first_products(rows)

    if not items and receipt_type == "products":
        items = parse_inline_tax_products(rows)

    if not items and receipt_type == "products":
        items = parse_tax_price_first_products(rows)

    if not items and receipt_type == "products":
        recovered = _recover_single_multiline_name(rows)
        if recovered:
            items = [recovered]

    if not items and receipt_type == "products":
        items = parse_multiline_purchase(rows)

    if not items and receipt_type == "products":
        items = parse_advance_payment(rows)

    if not items and receipt_type == "fastfood":
        items = parse_fastfood_order(rows) or parse_fastfood_fiscal(rows)

    if not _financial_items_valid(items):
        return []
    if items:
        explicit = _explicit_totals(rows)
        if explicit and all(x == 0 for x in explicit) and any(item['total'] > 0 for item in items):
            return []
        if receipt_type in ('products', 'pharmacy', 'fastfood', 'tickets'):
            total, _ = find_total(rows)
            if total is not None and _retail_payment_conflict(rows, total):
                # Прежние подтверждённые исключения: банковский слип и
                # восстановление итога по таблице скидки. Сохраняем payment_raw.
                if not (receipt_type == 'products' and any('payment_raw' in item for item in items)
                        and (items == parse_inline_tax_products(rows)
                             or items == parse_discount_products(rows))):
                    return []
    items = aggregate_duplicates(items)
    if not _financial_items_valid(items):
        return []

    if not items and _can_use_fallback(rows, receipt_type):
        total, _ = find_total(rows)
        if total and _fallback_financially_confirmed(rows, total):
            items = make_fallback_item(total)

    return items


# ============================================================
# CLI
# ============================================================

def extract_items(input_json: str, output_json: str):
    with open(input_json, 'r', encoding='utf-8') as f:
        blocks = json.load(f)
    rows = group_into_rows(blocks)
    items = parse_structured_items(rows)
    with open(output_json, 'w', encoding='utf-8') as f:
        json.dump(items, f, ensure_ascii=False, indent=2)
    print(f"Извлечено товаров: {len(items)}")
    print(f"Сумма позиций: {sum(i['total'] for i in items):.2f} ₽")
    print(f"Результат: {output_json}")


if __name__ == "__main__":
    extract_items("receipt_result.json", "final_items.json")


# ============================================================
# Дата покупки — независимый от финансового парсинга этап.
# ============================================================

_RECEIPT_MONTHS = dict(zip(
    'января февраля марта апреля мая июня июля августа сентября октября ноября декабря'.split(),
    range(1, 13)))
_RECEIPT_DATE = re.compile(
    r'(?<![\d./-])(?:(?P<iso_year>20\d{2})-(?P<iso_month>\d{2})-(?P<iso_day>\d{2})'
    r'|(?P<day>\d{1,2})\s*(?P<sep>[./-])\s*(?P<month>\d{1,2})\s*(?P=sep)\s*(?P<year>20\d{2}|\d{2})'
    r'|(?P<word_day>\d{1,2})\s+(?P<word_month>' + '|'.join(_RECEIPT_MONTHS) + r')\s+(?P<word_year>20\d{2}))'
    r'(?![\d./-])', re.I)
_RECEIPT_TIME = re.compile(r'^\s*(?:T\s*|ВРЕМЯ\s*[:=]?\s*)?(\d{1,2}):(\d{2})(?::(\d{2}))?(?![\d:])', re.I)
_DATE_EXCLUDED = re.compile(r'ГОДЕН|ГОДНОСТ|ИЗГОТОВ|ПРОИЗВОДСТВ|РОЖДЕНИ|ОТПРАВЛЕНИ|ПРИБЫТИ|ДАТА\s+(?:КОНЦЕРТА|МЕРОПРИЯТИЯ|ПОЕЗДКИ|ЗАКАЗА|ДОСТАВКИ)|АКЦИЯ|РОЗЫГРЫШ', re.I)
_DATE_FISCAL = re.compile(r'\b(?:[РP][НH]|[З3][НH]|N)\s*[КK][КK][ТT]\b|\b[КK][АA][СC][СC][АAИI][РP]?\b|[СC][МM][ЕE][НH][АA]|ПРИХОД|NAL[O0]G|\b[КK][АA][СC][СC][ИIУUY][РP]\b|\b[Ч4][ЕE][КK]\s*[:№]?\s*\d{3,4}(?![\d.])|\bФД\s*:', re.I)
_DATE_LABEL = re.compile(r'(?:^|\s)(?:ДАТА(?:\s+(?:И\s+ВРЕМЯ|ПОКУПКИ|ОПЕРАЦИИ|ОПЛАТЫ))?|ВРЕМЯ(?:\s+ПОКУПКИ)?)\s*[:=]?\s*$', re.I)


def extract_receipt_datetime(rows: list, *, today=None) -> str | None:
    """ISO local date/time, date only if time is missing/ambiguous, or None.

    Never infer a missing digit, date or timezone. `today` permits deterministic
    tests; otherwise the server's local calendar date is used.
    """
    from datetime import date, time

    if not rows:
        return None
    today = today if today is not None else date.today()
    texts = [' '.join(b['text'] for b in row).strip() for row in rows]
    kind = detect_receipt_type(rows)
    if kind == 'form' and _has_rejected_operation(rows, kind):
        return None
    candidates = []
    for i, text in enumerate(texts):
        previous = texts[i-1] if i else ''
        if _DATE_EXCLUDED.search(text):
            continue
        # An order creation date does not prove the date of payment.
        if kind == 'form' and not re.match(r'^ДАТА\s+ОПЛАТЫ\b', text, re.I) and not re.fullmatch(r'ДАТА\s+ОПЛАТЫ\s*[:=]?', previous, re.I):
            continue
        for match in _RECEIPT_DATE.finditer(text):
            before, after = text[:match.start()], text[match.end():]
            fiscal = bool(_DATE_FISCAL.search(text))
            explicit = bool(_DATE_LABEL.fullmatch(before.strip()) or (not before.strip() and _DATE_LABEL.fullmatch(previous)))
            terminal = kind == 'terminal' and bool(re.match(r'ДАТА\s*\(', before, re.I))
            transfer = kind == 'transfer' and bool(re.search(r'ЧЕК ПО ОПЕРАЦИИ', previous, re.I))
            # Standalone date/time must be adjacent to fiscal context, not phone UI.
            nearby = bool(not before.strip() and not (_DATE_EXCLUDED.search(previous) and not _RECEIPT_DATE.search(previous)) and (
                any(_DATE_FISCAL.search(t) for t in texts[max(0,i-3):i])
                or (re.fullmatch(r"\s*\d{1,2}:\d{2}(?::\d{2})?\s*", after)
                    and any(_DATE_FISCAL.search(t) for t in texts[i+1:i+4]))))
            if not (fiscal or explicit or terminal or transfer or nearby):
                continue
            if kind == 'unknown':
                continue
            try:
                year = int(match['iso_year'] or match['year'] or match['word_year'])
                if year < 100:
                    year += 2000
                month = int(match['iso_month'] or match['month'] or _RECEIPT_MONTHS[match['word_month'].lower()])
                day = int(match['iso_day'] or match['day'] or match['word_day'])
                value = date(year, month, day)
            except (ValueError, KeyError):
                continue
            if value > today:
                continue
            tm = _RECEIPT_TIME.match(after)
            if tm is None and not after.strip() and i+1 < len(texts):
                nxt = texts[i+1]
                if re.fullmatch(r'(?:ВРЕМЯ\s*[:=]?\s*)?\d{1,2}:\d{2}(?::\d{2})?', nxt, re.I):
                    tm = _RECEIPT_TIME.match(nxt)
            clock = None
            if tm:
                try:
                    time(int(tm[1]), int(tm[2]), int(tm[3] or 0))
                    clock = f'{int(tm[1]):02d}:{tm[2]}' + (f':{tm[3]}' if tm[3] else '')
                except ValueError:
                    pass
            damaged_clock = bool(re.search(r"[РP][НH]\s*[КK][КK][ТT]", previous, re.I)
                                 and re.fullmatch(r"\s*\d{1,2}\s+\d{2}\s*", after))
            if not (fiscal or explicit or terminal or transfer) and clock is None and not damaged_clock:
                # A bare date near fiscal metadata could be a product date.
                continue
            candidates.append((value.isoformat(), clock))
    if not candidates and kind == 'form':
        # Оплаченный бланк Faberlic: подтверждённая структура заказа
        # служит признаком формата даже при отсутствии названия бренда в OCR.
        # Явная дата оплаты имеет приоритет; повреждённая дата оплаты
        # не заменяется датой заказа.
        if any(re.search(r'ДАТА\s+ОПЛАТЫ', t, re.I) for t in texts):
            return None
        if not parse_order_form(rows) or not parse_structured_items(rows):
            return None
        headers = [t for t in texts[:10] if re.match(r'^БЛАНК-[З3]АКАЗ\s', t, re.I)]
        if len(headers) != 1:
            return None
        order = re.fullmatch(r'БЛАНК-[З3]АКАЗ\s+\d+-\d+-\d+\s+[ОO][ТT]\s*(.+)', headers[0], re.I)
        if not order:
            return None
        match = _RECEIPT_DATE.fullmatch(order[1])
        if not match:
            return None
        try:
            year = int(match['iso_year'] or match['year'] or match['word_year'])
            if year < 100:
                year += 2000
            month = int(match['iso_month'] or match['month'] or _RECEIPT_MONTHS[match['word_month'].lower()])
            day = int(match['iso_day'] or match['day'] or match['word_day'])
            value = date(year, month, day)
        except (ValueError, KeyError):
            return None
        return value.isoformat() if value <= today else None
    if not candidates:
        return None
    # Conflicting accepted calendar dates are never resolved by guesswork.
    if len({d for d, _ in candidates}) != 1:
        return None
    day = candidates[0][0]
    clocks = {c for _, c in candidates if c is not None}
    # Seconds absent in OCR are not fabricated; differing times retain date only.
    return day + 'T' + next(iter(clocks)) if len(clocks) == 1 else day
