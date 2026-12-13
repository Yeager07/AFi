# AFi — проектирование C#-парсера чеков

**Итерация:** v3.13.4 · **Дата:** 13.12.2026 · **Статус:** проектная спецификация для согласования перед реализацией.

## 1. Цель и границы

Перенести поведение стабильного Python-парсера в независимую библиотеку .NET 10, затем подключить её к существующему ONNX PoC и только после приёмки — к AFi. Перенос не является улучшением алгоритмов: любые намеренные изменения результата оформляются отдельным решением и тестом. Python остаётся рабочим источником сравнения. Ни QR, ни внешний API чеков не возвращаются. База SQLite, формы MAUI, хранение фотографий и интерфейс IOcrService в этапе 9 не изменяются.

### Проверенные исходники

Локальные байты трёх файлов сверены по Git blob SHA-1 с текущими файлами ветки по умолчанию Yeager07/AFi (13.12.2026).

| Файл | Версия | SHA-256 |
|---|---|---|
| `AFi/ocr/extract_items.py` | v3.12.8.1.1 (внутренний заголовок 3.12.8.1) | `1fc64093bc6d04b5786867b132e92e1dfaa8e7238e3c71f9333bbbe886921085` |
| `AFi/ocr/receipt_date_retry.py` | v3.12.8.2.1 | `c8a6e7e0bf66c49ff0490ccaf5a5465dde3978765c2a8445e9c77d362dd444a8` |
| `AFi/ocr/app.py` | 2.4 | `911aaef4e391d6ccdd04e59ab1a76ae76145ea81edbfacda1cbb384620ca0ea8` |

Эталон: `tests/ocr/README.md`, схема 2 v3.12.8.3, 73 основных случая, 392 позиции, один отдельный replay. Контрольная дата 2026-12-13 только для тестов. Результаты дат — эталон поведения, а не независимая разметка точности. Приватные JSON не входят в публичный Git. Ссылки: [актуальный аудит](FINAL_AUDIT.md), [инструкция проверки](../tests/ocr/README.md).

## 2. Архитектурное решение

```mermaid
flowchart TD
  A[Адаптер OCR: Paddle или ONNX] --> B[OcrBlock DTO]
  B --> C[ReceiptParser: оркестрация]
  C --> D[Валидация и геометрия]
  D --> E[Группировка и восстановление]
  E --> F[Классификация и извлечение]
  F --> G[Финансовая проверка и агрегация]
  G --> H[Извлечение даты]
  H --> I[ReceiptParseResult]
  I --> J[Адаптер IOcrService]
  E -. внутренние вызовы .-> F
  F -. подтверждение итогов .-> G
```

Схема показывает общий поток, а не строгий однонаправленный граф вызовов. AST-анализ выявил 82 функции верхнего уровня и 257 уникальных прямых связей вызова в extract_items.py. Реальная циклическая компонента: `_explicit_totals → parse_price_first_products → find_total → _explicit_totals`. В Python рекурсию ограничивает параметр `_expected`: подтверждение специального формата не вызывает повторно find_total. Сохранить это условие; тестировать обычный и подтверждённый режимы отдельно. Другой важный факт: group_into_rows вызывает parse_products, классификатор и специализированные восстановители. Поэтому нельзя считать группировку полностью независимой от парсеров.

### Границы проектов

```
AFi.ReceiptParsing/                 net10.0, без MAUI и NuGet
  Models/                          входные и выходные DTO
  Processing/                      OcrGeometry, TextNormalizer, RowGrouper,
                                   RowRecovery, ReceiptClassifier,
                                   PaymentReader, TotalExtractor, ReceiptDateExtractor
  Parsers/                         ProductParser, DiscountParser, TicketParser,
                                   PharmacyParser, FastFoodParser, OrderFormParser,
                                   OperationParser (terminal и transfer)
  Validation/                      FinancialValidator, FallbackGuard, ItemAggregator
  IReceiptParser.cs
  ReceiptParser.cs                 оркестрация и внутренний ParseContext
AFi.ReceiptParsing.Tests/           net10.0, тесты без Android workload
  UnitTests/
  RegressionTests/
OcrPoc/                            существующий MAUI PoC, адаптер ONNX и crop
AFi/                               существующее приложение, интеграция позднее
```

Предлагается одна библиотека, а не отдельная сборка на каждый модуль. Внутренние классы `internal`, публичны только контракт и DTO. Общие низкоуровневые операции не зависят от оркестратора. На этапе паритета связанные правила разрешено временно держать в partial-классе внутреннего контекста, если искусственное разделение вызывает циклический DI. Не заводить DI-контейнер внутри библиотеки. После полного паритета можно отдельно согласовать декомпозицию. Один класс — один файл, за исключением явно согласованного временного partial. `net10.0` и nullable; без ссылок на Android, MAUI, ONNX, HTTP, SQLite и файловые пути. Для тестов предлагается обычный .NET test project; выбор MSTest/xUnit и его версии согласовать на 9.1, поскольку это новые зависимости. Альтернатива без новых пакетов — консольный runner с ненулевым кодом выхода, если пользователь предпочитает.

## 3. Контракт данных

Предлагаемые сигнатуры (не реализованный C# код):

```csharp
public interface IReceiptParser
{
    ReceiptParseResult Parse(IReadOnlyList<OcrBlock> blocks, DateOnly today);
}
```

`OcrBlock`: `Text` (string), `Confidence` (double), `BoundingBox` (четыре пары double), порядок вершин как в OCR. Входные JSON: text, confidence, bbox. Не допускать coercion bool/string в число; невалидный блок пропускается, а не делает весь чек ошибкой. Для чтения сырых JSON нужен отдельный tolerant decoder (строгая десериализация всего массива в DTO не воспроизводит Python при повреждённой записи). Внешний DTO не содержит `confirmed_total`, `discount_confirmation`, `order_form_items`, `weak_table_candidates` и других служебных признаков. Внутренние строки содержат копии блоков, вычисленные координаты и типизированные признаки восстановления; не сериализовать их в публичный результат. Для каждого вызова создавать новый контекст, не мутировать входные DTO.

`ReceiptType`: products, tickets, pharmacy, fastfood, form, terminal, transfer, unknown. Семь представленных типов + unknown для неподдерживаемых случаев. Не сериализовать числовое значение enum или PascalCase. `ReceiptParseResult` содержит `Items`, `Total`, `ReceiptTotal`, `ReceiptType`, `ReceiptDateTime` в snake_case JSON. `receipt_total` nullable, `total` равен округлённой сумме стоимостей позиций, а не автоматически итогу чека. Пустой items, total=0 и ненулевой receipt_total — допустимый результат отказа; нельзя создавать расход из receipt_total автоматически. `receipt_datetime` — ISO локальная дата, дата с временем до минут либо секунд, или null; без смещения и без добавления вымышленных секунд. `today` явно передаётся адаптером. В HTTP-сервисе дата вычисляется только при непустых items; проверка основных эталонов непосредственно вызывает функцию даты. Сохранять различие контракта парсера и политики прикладного сервиса; отдельный тест на пустой items.

`ReceiptItem` содержит name, name_raw, quantity, price, total. Дополнительно обязательна поддержка ВСЕХ опциональных ключей Python (см. инвентаризацию ниже). Внутри паритета не путать отсутствие свойства с null; сериализовать только фактически присутствующие ключи. Для известных ключей допустимы nullable свойства с omission, если доказано отсутствие явного null; для произвольных дополнительных ключей — внутренний словарь/JsonElement с контролируемой схемой, не принимать поля от внешнего OCR. Порядок items значим, порядок ключей объекта нет. Сырые данные не очищать для улучшения внешнего вида; name_raw хранит исходный распознанный текст.

Текущий `AFi/Services/OcrService.cs` десериализует только имя, quantity, price, total и receipt_datetime. `TryGetPurchaseDate` применяет дату без времени и отвергает будущую дату. Будущий адаптер маппит полный результат ядра в этот контракт; расширение публичной модели приложения и схемы БД не требуется для паритета. Не дублировать модели внутри UI без необходимости.

## 4. Числа, строки, геометрия

- Python смешивает float и Decimal; `Decimal(str(x))`, `quantize(..., ROUND_HALF_EVEN)`, обычный `round(float, 2)`, сравнения с допусками — разные операции. Не заменять их все на `decimal.Round` без теста. Предлагается `double` для координат и confidence и тех промежуточных значений, которые в Python float; `decimal` для подтверждённой денежной арифметики и финального клиентского отображения. Для JSON паритета сохранить точное числовое значение, включая возможный хвост float при агрегации; на границе приложения конвертировать в decimal. Типы внутреннего DTO и конвертер окончательно выбираются после сравнительных тестов 9.1/9.2. Нужен изолированный помощник PythonNumeric с тестами midpoint 2.675, 1.005, отрицательных, 0.1+0.2, количества 0.954 и 2.020, точных Decimal-веток. Не округлять количество преждевременно. Сравнение эталонов числовое точное, без глобальной погрешности; локальный допуск только если он есть в исходной ветке.
- `CultureInfo.InvariantCulture` для парсинга чисел и дат; явная нормализация запятых, Unicode-минусов, похожих букв. Не использовать культуру устройства. В Python upper/strip/regex Unicode имеют отличия от .NET; проверить кириллицу/Ё, латинские омографы, пробелы, границы слов и lookaround. `difflib.SequenceMatcher` — не Levenshtein: реализовать совместимое сравнение, порядок аргументов и tie policy, не заменять на произвольную метрику. `get_cutoff`: до 4 символов 1.0, 5–7 0.80, далее 0.85; равные оценки двух кандидатов оставляют исходное слово. Словари и регулярки переносить как есть, включая защищённые слова и последовательность исправлений. Ввести тесты под ru-RU и en-US.
- Валидация: непустой текст, confidence 0..1, четыре последовательные вершины выпуклого невырожденного четырёхугольника, координаты 0..1e9, только числовые конечные значения. Принять оба направления обхода, не переставлять вершины произвольно. Копировать только text/confidence/bbox. Стабильная сортировка по среднему Y, затем внутри строки min X; порог 15 пикселей исходного OCR-пространства, текущий средний Y пересчитывается после каждого добавления, граница включительная. Стандартный confidence >=0.6; исключения только локально подтверждённых слабых маркеров. Не менять масштаб координат на нормализованные 0..1 без согласования. Адаптер ONNX должен привести координаты к сопоставимому пространству; отдельно проверить размеры и порядок вершин. Python resize не означает, что все движки имеют идентичную геометрию.
- Агрегация: ключ `(name.strip().upper(), round(price,2))`, порядок первого появления; суммируются quantity и total, total_raw агрегируется с fallback на исходный total при наличии хотя бы в одной позиции. Прочие поля сохраняются из первого элемента. Не сортировать позиции и не заменять сумму на qty*price при скидке. В исходнике `aggregate_duplicates` работает на float — сравнить exact JSON с Python, не скрывать отличие округлением.

## 5. Оркестрация и защитные правила

### Группировка

Повторить порядок `group_into_rows`: фильтрация входа → `_repair_fiscal_total_blocks` → `_repair_weak_total_blocks` → отбрасывание низкой уверенности/мусора → stable Y/X → `split_merged_product_rows` → слабая шапка скидки → слабые названия → кандидаты стандартной таблицы (только когда обычный парсер пуст и восстановление успешно) → слабое название покупки → fastfood при соответствующем типе → подтверждение скидки на исходных блоках → подтверждение формы заказа на исходных блоках. Внутренние признаки прикреплять к копии строки, не к исходному OCR. Восстановление строки не считать доказательством при отсутствии независимых денежных/геометрических подтверждений.

### Классификация и итог

`detect_receipt_type` — контекстный классификатор, не набор независимых regex по всему документу. Сильная товарная шапка, билетные признаки, подтверждённый терминал и перевод, служебные строки и защита от ключевого слова в названии. Сохранить последовательность условий Python, тестировать каждый приоритет. `find_total`: сначала неоднозначные/отрицательные явные итоги отвергаются, нулевой итог сохраняется; затем подтверждённый скидочный итог; поиск маркера с исключением вспомогательных сумм и шапки; соседи в порядке -1,+1,-2,+2 (только чистая числовая строка); последний найденный кандидат, максимальная цена в строке. Отдельная проверка склейки итога и налогов по совпадению безналичной оплаты. Fallback суммы переводов/терминала или подтверждённой оплаты продукта только после отсутствия итога. Сохранять источник итога как внутреннюю диагностическую строку.

### Извлечение (точный порядок parse_structured_items)

1. Определить тип; отклонить отменённые/неоплаченные операции. Для retail/tickets/unknown отклонить отрицательные, конфликтующие явные итоги, неоднозначные строки итогов, недопустимые значения покупки.
2. products: скидочный подтверждённый парсер, затем обычный. tickets: однострочный, многострочный, транспортный. pharmacy: аптечный. form: оплаченный бланк. fastfood: обычные товары. terminal/transfer: отдельные подтверждённые операции. unknown: пустой результат.
3. Если products пуст: стандартная таблица со слабыми кандидатами → скидочная таблица → цена-first → inline tax → tax price-first → единственная многострочная позиция → многострочная покупка → аванс. Только при пустом предыдущем результате. Fastfood: электронный заказ → кассовый формат при пустом результате.
4. Проверить финансовые поля и нулевой итог, конфликт платежей. Сохранить узкие исключения `payment_raw` при идентичности результата подтверждённым inline-tax/discount парсерам. Не разрешать исключение по одному наличию поля.
5. Агрегировать, повторно проверить поля. Только затем допустимый общий fallback «Чек» при подтверждённой положительной сумме. Запретить fallback для terminal, transfer, form, автобусного билета и отклонённых операций. Не трактовать generic fallback как полноценно распознанные товары.

Особые форматы и ограничения: товары — количество покупки не равно массе упаковки, НДС не товар; скидки — цена после скидки и подтверждение итога; Faberlic — геометрические колонки, оплата, количество, доставка; fastfood — электронная и фискальная вёрстка, НДС/сервисный сбор; билеты — многострочность, транспортное время отдельно от покупки; терминал и перевод — статус, сумма операции, не комиссия. Подробные правила в исходнике, приложение A содержит карту каждой функции, а не замену исходнику. Запрещено расширять условия восстановления только для получения совпадения на тестах.

## 6. Дата и повторное распознавание

Первичное извлечение использует календарную валидацию и контекст фискальных реквизитов (до 3 соседних строк), явные метки даты/оплаты, формат терминала/перевода. Не брать дату изготовления, годности, отправления, прибытия и прочие исключения. Двузначный год 2000+, будущая дата отклоняется. Разные принятые даты → null; одинаковая дата с разными временами → date-only; неизвестное/повреждённое время не додумывать. Faberlic: оплаченный подтверждённый бланк, дата заказа как дата оплаты по согласованному правилу; явная дата оплаты приоритетна, повреждённая явная дата не заменяется датой заказа. Сохранять локальную строку ISO.

Повторное OCR отделить от ядра, чтобы ядро оставалось независимым от графических библиотек. В ядре разместить `DateRetryPolicy` (выбор области, разбор ответов, итоговое решение); в PoC/адаптере — `IDateCropRecognizer` (ориентированное исходное изображение, crop, OCR). На 9.11 возможен replay без реального движка; на 10 — реальный crop и ONNX. Интерфейс отмены CancellationToken на границе асинхронного адаптера, не ловить отмену как успешный результат. При обычной ошибке повторного OCR оставить позиции и null даты.

Условия Python: только products, первичная дата null, единственная невозможная календарная дата строго DD.MM.YY(YY) HH:mm[:ss] в одном блоке сразу после РН ККТ с >=8 цифрами, само время корректно, других шаблонов дат в строках нет. OCR bbox переносится в EXIF-ориентированное исходное изображение по отдельным масштабам X/Y. Проверить размеры >0 и координаты в пределах, порядок TL/TR/BR/BL; width=max противоположных сторон, height аналогично; min 10×5, aspect 2..30; scale=min(3,max(1,96/height),1800/width), округление размеров, rectification (PIL QUAD/BICUBIC), белая рамка 12 px. Два варианта — RGB и grayscale/autocontrast → RGB. Не обещать точное пиксельное совпадение ONNX и Pillow; геометрия и реальные фото тестируются отдельно.

Для каждого ответа: непустой набор, все confidence 0.8..1, склеить строки в исходном порядке, дата строго валидна и не будущая, ровно одна изменённая цифра в DDMMYYYY, время неизменно; перепроверить полный документ с копией строк и новым текстом. Оба ответа должны дать одинаковый ненулевой ISO результат. Никакой коррекции цифры по догадке. Диагностика `not_eligible/rejected/accepted/error`, попытки, исходный текст, bbox и индекс; не логировать PII в release. Повторный OCR изменяет только дату. Для Magnit_2 первичная дата null, записанные ответы дают 2026-11-08T23:14; сумма 129.99 неизменна. Два прохода одного движка не доказывают независимую точность.

## 7. Стратегия тестирования

1. Синтетические unit tests без приватных данных: переносить смысл каждого из 365 Python-тестов (не обязательно один C# тест на один Python тест, но вести таблицу соответствия test id → C# test id или обоснование исключения). Отрицательные случаи: невалидные bbox, слабые блоки, неоднозначные названия/итоги/даты, отмена, нулевая/отрицательная цена/количество, конфликт платежа, отсутствие результата, Faberlic, OCR retry.
2. Regression runner читает schema v2 из внешнего каталога, проверяет manifest, SHA-256 файлов, идентификаторы, 50 archive +23 phone, 392 позиции, дату as_of. Не проверять SHA C# по хешу Python; хеш Python — идентификатор baseline. Сравнить все ключи объектов, порядок массива и точные числовые значения, строки/null без преобразований; различать bool и number. Не округлять весь результат ради совпадения. Не менять ожидания для прохождения. Печатать только id, путь поля, безопасную категорию ошибки; подробности локально и opt-in. Exit code !=0 при пропуске обязательного эталона или несовпадении; отсутствие private fixtures не считать успешным полным прогоном.
3. Промежуточный паритет: при необходимости формировать локальные snapshots по Python на тех же блоках для строк, classifier, total, промежуточных позиций. Не изменять исходный manifest; хранить отдельно и приватно. Фиксировать версию, параметры, PYTHONHASHSEED при проверке словарных веток; проверять неоднозначности независимо.
4. Replay из retry/magnit_2_date_retry.json: исходный fixture, размеры, два сохранённых ответа, статус, индекс, исходный текст, восстановленная дата, два вызова, неизменность rows; без ONNX и реальной фотографии. Отдельные тесты на отсутствие crop при валидной дате и ошибки геометрии/движка. В текущем Python тесте синтетическое белое изображение, поэтому качество пикселей не проверяется.
5. Независимые эталоны по оригиналам Magnit_2 и двух Faberlic, плюс ручная проверка остальных оригиналов по возможности. Не заявлять 100% OCR accuracy. Реальные интеграционные тесты на Android после подключения ONNX: одинаковые фото, количество/порядок позиций, цена/итог/дата, ошибки, офлайн, холодный/тёплый запуск, память, корректное закрытие/отмена. Сравнить отдельно ошибки OCR и парсинга.

Приёмка этапа 9: 73/73, 392/392, все поля точны, 64 даты (54 date+time, 10 date-only) и 9 null, 1/1 replay; все перенесённые unit tests зелёные; независимые финансовые эталоны совпадают; нет новых зависимостей без согласования. Покрытие неизвестных документов не гарантируется. Показатели времени и памяти на телефоне фиксируются в этапе 10, без выдуманного SLA.

## 8. План итераций и контрольные точки

| Этап | Результат | Критерий перехода |
|---|---|---|
| 9.1 | net10.0 библиотека + runner, DTO, JSON parity comparator | Build/test без Android; roundtrip схемы и отсутствие/наличие полей; согласован framework тестов |
| 9.2 | Валидация, геометрия, числовая совместимость | Тесты invalid bbox/confidence, Unicode чисел, midpoint, точный JSON |
| 9.3 | Нормализация и словари | Сравнение исправлений, protected words, fuzzy ties, культуры |
| 9.4 | Базовая группировка и восстановление | Стабильный Y/X, копии входа; зависимые recovery-ветки помечены pending до 9.7–9.8 |
| 9.5 | Классификация | Промежуточный паритет на эталонах после завершения ticket/payment helpers; не объявлять полный паритет при заглушках |
| 9.6 | Платежи и итог | Проверка конфликтов, знаков, нуля, скидок; special price-first confirmation завершается совместно с 9.7 |
| 9.7 | Товарные форматы | Все цепочки fallback, слабые заголовки, скидки, налоговые и многострочные форматы; закрыть зависимые ветки 9.4–9.6 |
| 9.8 | Tickets/pharmacy/fastfood/form/terminal/transfer | Все специфические форматы и связанные recovery-ветки, полный classifier parity |
| 9.9 | Оркестрация, guard, агрегация | Полный финансовый паритет 73/73, 392/392, отказ не становится расходом |
| 9.10 | Дата и время | 73/73 совпадений, проверка Faberlic и null |
| 9.11 | DateRetryPolicy и replay | 1/1 replay, отрицательные случаи; реальный адаптер изображения позднее |
| 9.12 | Сквозная проверка | Все критерии приёмки; отчёт о различиях и карта unit tests |
| 9.13 | Подключение библиотеки в OcrPoc | Тот же runner на сохранённых блоках; первый smoke-test реального OCR на телефоне |
| 10 | ONNX адаптер AFi, crop, lifecycle и offline | Отдельный согласованный дизайн; проверка устройства, модельных файлов и API level |
| 11 | Комплексные тесты приложения | Формы, история, отсутствие автосохранения ошибочного чека, отказ/ручной ввод, производительность |

Важно: из-за связности исходника 9.4–9.8 не являются полностью независимыми завершёнными модулями. Разрешена временная внутренняя реализация низкоуровневого helper раньше основной итерации, но не заглушка, которая выдаёт ложноположительный результат. Каждый шаг — небольшой коммит после согласования и реальных тестов. До 9.1 выполнить v3.13.5: подтвердить чистый git status, актуальные SHA, полный Python-прогон, затем согласовать имя тега и создать его только по явной команде пользователя. Не фиксировать фиктивные результаты C#.

## 9. Интеграция и риски

Текущий PoC использует LMSupply.Ocr 0.144.0 и Android min 24; AFi пока min 23. Это проверено в csproj. Поднять min SDK только в отдельной согласованной итерации интеграции, после проверки требований выбранного движка и целевого устройства. Не добавлять пакет в AFi на этапе проектирования. Существующий Python-сервис на ПК остаётся доступен для разработки и сравнения; окончательная политика локального fallback/сети решается на этапе 10, не возвращать внешние сервисы чеков. Не заявлять, что текущий OCR уже автономен. Результат с пустым items не должен менять дату, сумму или позиции существующей формы; проверить обе ViewModel и историю отдельно. Обработка даты не должна уничтожать корректные финансовые результаты. Не сохранять сырые чеки, дампы, токены или персональные данные в репозиторий; тестовые данные приватны, игнорирование не защищает ранее отслеживаемые файлы. Сохранять документацию и тестовые инструменты, не публиковать raw fixtures.

| Риск | Контроль |
|---|---|
| Отличия float/decimal, midpoint и сериализации | Сравнительные тесты по отдельным операциям, точный comparator |
| .NET regex/fuzzy отличается от Python | Перенос словарей и тестов, invariant culture |
| Цикл итог ↔ price-first | Явный режим подтверждения, тест отсутствия повторной рекурсии |
| Восстановление потеряет provenance | Внутренний типизированный контекст, копии, проверки источников |
| ONNX bbox/confidence отличается | Отдельный адаптер и тесты реальных фото, не подгонять эталоны |
| Ложное распознавание финансовой операции | Guard, отрицательные тесты и проверка UI, не автосохранять |
| Утечка данных из fixtures/логов | Private path, git ls-files, безопасный вывод |

## Приложение A. Карта функций Python → C#

Статический анализ AST: только прямые вызовы функций верхнего уровня по имени в этом модуле, без вызовов библиотек, локальных функций, динамических вызовов и констант. Номера строк относятся к закреплённому SHA. Таблица — инвентаризация всех 82 функций; CLI вынесен за ядро. Имена C# модулей предварительные, уточнение без изменения поведения допустимо при согласовании.

| Python (строки) | Модуль | Прямые зависимости |
|---|---|---|
| `normalize_header` (221–222) | `TextNormalizer` | — |
| `normalize_vat` (225–229) | `TextNormalizer` | — |
| `normalize_ocr` (232–236) | `TextNormalizer` | `normalize_vat` |
| `clean_edges` (239–243) | `TextNormalizer` | — |
| `get_cutoff` (250–253) | `TextNormalizer` | — |
| `fuzzy_fix_word` (256–266) | `TextNormalizer` | `get_cutoff` |
| `fix_name` (269–304) | `TextNormalizer` | `fuzzy_fix_word` |
| `_repair_fiscal_total_blocks` (311–371) | `RowRecovery` | `normalize_header` |
| `_repair_weak_total_blocks` (374–450) | `RowRecovery` | `_is_product_zone_header`, `normalize_header` |
| `_discount_geometry` (453–455) | `OcrGeometry` | — |
| `_repair_discount_header_blocks` (458–487) | `RowRecovery` | `_discount_geometry`, `normalize_header` |
| `_recover_weak_product_names` (490–540) | `RowRecovery` | `_discount_geometry`, `_extract_prices_from_row`, `_is_product_zone_header`, `_purchase_quantity`, `_should_skip_row`, `normalize_header`, `normalize_ocr`, `parse_products` |
| `_standard_table_header` (547–573) | `RowRecovery` | `_discount_geometry`, `normalize_header` |
| `_recover_standard_table` (576–690) | `RowRecovery` | `_discount_geometry`, `_payment_rows`, `_should_skip_row`, `_standard_table_header`, `clean_edges`, `find_total`, `fix_name`, `normalize_header`, `normalize_ocr` |
| `_validate_ocr_block` (693–721) | `OcrGeometry` | — |
| `group_into_rows` (724–788) | `RowGrouper` | `_recover_discount_total`, `_recover_fastfood_names`, `_recover_order_form`, `_recover_standard_table`, `_recover_weak_product_names`, `_recover_weak_purchase_name`, `_repair_discount_header_blocks`, `_repair_fiscal_total_blocks`, `_repair_weak_total_blocks`, `_standard_table_header`, `_validate_ocr_block`, `detect_receipt_type`, `parse_products`, `split_merged_product_rows` |
| `_is_product_zone_header` (795–820) | `ReceiptClassifier` | `normalize_header` |
| `detect_receipt_type` (823–866) | `ReceiptClassifier` | `_is_auxiliary_total`, `_is_product_zone_header`, `_is_terminal_receipt`, `_payment_rows`, `normalize_header`, `parse_multiline_tickets` |
| `_extract_prices_from_row` (873–882) | `TotalExtractor` | `normalize_ocr` |
| `_is_clean_number_row` (885–892) | `TotalExtractor` | — |
| `_row_has_marker` (895–899) | `TotalExtractor` | `normalize_header`, `normalize_ocr` |
| `_payment_amount` (915–924) | `PaymentReader` | `normalize_ocr` |
| `_payment_rows` (927–928) | `PaymentReader` | — |
| `_is_terminal_receipt` (931–939) | `PaymentReader` | `_payment_rows`, `normalize_header` |
| `_find_payment_total` (942–980) | `PaymentReader` | `_payment_amount`, `_payment_rows`, `normalize_header` |
| `_confirmed_product_payment` (992–1010) | `PaymentReader` | `_payment_rows`, `normalize_header` |
| `_explicit_totals` (1019–1040) | `TotalExtractor` | `_payment_rows`, `normalize_header`, `parse_inline_tax_products`, `parse_price_first_products` |
| `_has_ambiguous_total_row` (1043–1050) | `TotalExtractor` | `_payment_rows`, `normalize_header` |
| `_is_auxiliary_total` (1053–1054) | `TotalExtractor` | `normalize_header` |
| `_has_invalid_purchase_values` (1057–1096) | `FinancialValidator` | `_is_product_zone_header`, `_payment_rows`, `_should_skip_row`, `normalize_header`, `normalize_ocr` |
| `_financial_items_valid` (1099–1108) | `FinancialValidator` | — |
| `_retail_payment_conflict` (1111–1135) | `FinancialValidator` | `_payment_rows`, `normalize_header`, `parse_price_first_products` |
| `_fallback_financially_confirmed` (1138–1139) | `FinancialValidator` | `_retail_payment_conflict` |
| `find_total` (1142–1221) | `TotalExtractor` | `_confirmed_product_payment`, `_explicit_totals`, `_extract_prices_from_row`, `_find_payment_total`, `_has_ambiguous_total_row`, `_is_auxiliary_total`, `_is_clean_number_row`, `_row_has_marker`, `detect_receipt_type`, `normalize_header`, `parse_discount_products` |
| `_should_skip_row` (1228–1237) | `ProductParser` | `_purchase_quantity` |
| `_is_suspicious_latin_name` (1240–1243) | `ProductParser` | — |
| `_purchase_quantity` (1255–1283) | `ProductParser` | `_extract_prices_from_row` |
| `parse_product_row` (1286–1341) | `ProductParser` | `_is_suspicious_latin_name`, `_purchase_quantity`, `_should_skip_row`, `clean_edges`, `fix_name`, `normalize_header`, `normalize_ocr` |
| `_split_product_row` (1348–1405) | `RowRecovery` | `normalize_header`, `normalize_ocr`, `parse_product_row` |
| `_split_header_product_row` (1408–1444) | `RowRecovery` | `_is_product_zone_header`, `_split_product_row`, `normalize_header`, `normalize_ocr`, `parse_product_row` |
| `split_merged_product_rows` (1447–1464) | `RowRecovery` | `_is_product_zone_header`, `_split_header_product_row`, `_split_product_row`, `normalize_header` |
| `_multiline_product_candidate` (1471–1504) | `ProductParser` | `_is_product_zone_header`, `_purchase_quantity`, `_should_skip_row`, `normalize_header`, `normalize_ocr` |
| `_recover_multiline_product` (1507–1518) | `ProductParser` | `_multiline_product_candidate`, `parse_product_row` |
| `_recover_single_multiline_name` (1521–1568) | `ProductParser` | `_is_product_zone_header`, `_multiline_product_candidate`, `find_total`, `normalize_header`, `parse_product_row` |
| `parse_products` (1571–1640) | `ProductParser` | `_confirmed_product_payment`, `_is_product_zone_header`, `_purchase_quantity`, `_recover_multiline_product`, `_should_skip_row`, `clean_edges`, `find_total`, `normalize_header`, `normalize_ocr`, `parse_product_row` |
| `_recover_discount_table` (1648–1694) | `ProductParser` | `_extract_prices_from_row`, `_purchase_quantity`, `normalize_header`, `normalize_ocr`, `parse_products` |
| `_fix_price_first_name` (1709–1716) | `ProductParser` | `fix_name` |
| `parse_price_first_products` (1719–1798) | `ProductParser` | `_fix_price_first_name`, `_should_skip_row`, `clean_edges`, `find_total`, `normalize_header` |
| `_tax_format_bounds` (1804–1829) | `ProductParser` | `_payment_rows`, `normalize_header` |
| `_tax_item` (1832–1836) | `ProductParser` | `_should_skip_row`, `clean_edges`, `fix_name`, `normalize_header` |
| `_fix_tax_name` (1839–1851) | `ProductParser` | — |
| `parse_inline_tax_products` (1854–1891) | `ProductParser` | `_fix_tax_name`, `_payment_rows`, `_tax_format_bounds`, `_tax_item`, `normalize_header` |
| `parse_tax_price_first_products` (1894–1952) | `ProductParser` | `_fix_tax_name`, `_payment_rows`, `_tax_format_bounds`, `_tax_item`, `normalize_header` |
| `parse_tickets` (1955–1996) | `TicketParser` | `clean_edges`, `fix_name`, `normalize_ocr` |
| `parse_multiline_tickets` (2014–2059) | `TicketParser` | `normalize_header`, `normalize_ocr` |
| `parse_pharmacy` (2066–2099) | `PharmacyParser` | `clean_edges`, `fix_name`, `normalize_header`, `normalize_ocr` |
| `aggregate_duplicates` (2106–2123) | `ItemAggregator` | — |
| `make_fallback_item` (2126–2135) | `FallbackGuard` | — |
| `_single_purchase_bounds` (2146–2166) | `ProductParser` | `find_total`, `normalize_header` |
| `parse_multiline_purchase` (2169–2194) | `ProductParser` | `_single_purchase_bounds`, `_tax_item` |
| `_recover_weak_purchase_name` (2197–2224) | `RowRecovery` | `normalize_header`, `parse_multiline_purchase` |
| `parse_advance_payment` (2227–2243) | `ProductParser` | `_single_purchase_bounds` |
| `_recover_discount_total` (2250–2344) | `DiscountParser` | `_discount_geometry`, `fix_name`, `normalize_header` |
| `parse_discount_products` (2347–2349) | `DiscountParser` | — |
| `_recover_fastfood_names` (2357–2394) | `RowRecovery` | `_discount_geometry`, `_fastfood_total`, `normalize_header` |
| `_fastfood_split_payment` (2397–2406) | `FastFoodParser` | `_discount_geometry`, `normalize_header` |
| `_fastfood_name` (2409–2419) | `FastFoodParser` | `fix_name` |
| `_fastfood_total` (2422–2425) | `FastFoodParser` | `normalize_header` |
| `parse_fastfood_order` (2428–2534) | `FastFoodParser` | `_discount_geometry`, `_fastfood_name`, `_fastfood_total`, `_should_skip_row`, `normalize_header` |
| `parse_fastfood_fiscal` (2537–2562) | `FastFoodParser` | `_fastfood_name`, `_fastfood_split_payment`, `_fastfood_total`, `_should_skip_row`, `normalize_header` |
| `_order_form_name` (2569–2579) | `OrderFormParser` | `clean_edges` |
| `_recover_order_form` (2582–2744) | `OrderFormParser` | `_order_form_name`, `clean_edges`, `normalize_header` |
| `parse_order_form` (2747–2748) | `OrderFormParser` | — |
| `_operation_item` (2758–2760) | `OperationParser` | — |
| `parse_transport_ticket` (2763–2788) | `TicketParser` | `_operation_item`, `_payment_amount`, `_payment_rows`, `detect_receipt_type`, `find_total`, `normalize_header` |
| `parse_terminal_payment` (2791–2803) | `OperationParser` | `_find_payment_total`, `_is_terminal_receipt`, `_operation_item`, `_payment_rows`, `detect_receipt_type`, `find_total`, `normalize_header` |
| `parse_bank_transfer` (2806–2821) | `OperationParser` | `_find_payment_total`, `_operation_item`, `_payment_rows`, `detect_receipt_type`, `find_total`, `normalize_header` |
| `_has_rejected_operation` (2829–2855) | `FallbackGuard` | `_payment_rows`, `normalize_header` |
| `_can_use_fallback` (2858–2868) | `FallbackGuard` | `_has_rejected_operation`, `_payment_rows`, `normalize_header` |
| `parse_structured_items` (2871–2956) | `ReceiptParser` | `_can_use_fallback`, `_explicit_totals`, `_fallback_financially_confirmed`, `_financial_items_valid`, `_has_ambiguous_total_row`, `_has_invalid_purchase_values`, `_has_rejected_operation`, `_recover_discount_table`, `_recover_single_multiline_name`, `_recover_standard_table`, `_retail_payment_conflict`, `aggregate_duplicates`, `detect_receipt_type`, `find_total`, `make_fallback_item`, `parse_advance_payment`, `parse_bank_transfer`, `parse_discount_products`, `parse_fastfood_fiscal`, `parse_fastfood_order`, `parse_inline_tax_products`, `parse_multiline_purchase`, `parse_multiline_tickets`, `parse_order_form`, `parse_pharmacy`, `parse_price_first_products`, `parse_products`, `parse_tax_price_first_products`, `parse_terminal_payment`, `parse_tickets`, `parse_transport_ticket` |
| `extract_items` (2963–2972) | `CLI (вне библиотеки)` | `group_into_rows`, `parse_structured_items` |
| `extract_receipt_datetime` (2997–3100) | `ReceiptDateExtractor` | `_has_rejected_operation`, `detect_receipt_type`, `parse_order_form`, `parse_structured_items` |

## Приложение B. Функции модуля повторного OCR

| Python | Предлагаемый владелец |
|---|---|
| `_parse` | DateRetryPolicy (строгий разбор даты и времени) |
| `find_damaged_date` | DateRetryPolicy (контекст и выбор блока) |
| `_crop` | Адаптер изображения (геометрия и обработка пикселей) |
| `retry_receipt_datetime` | Оркестратор retry в адаптере + DateRetryPolicy (валидация ответов) |
| `app.py:recognize_date_crop` | Адаптер OCR (не часть парсера) |
| `app.py:recognize_receipt` | Прикладной pipeline/IOcrService adapter |

## Приложение C. Поля и типы эталона schema 2

Частота полей получена из 73 основных эталонов, без публикации значений. Типы Python JSON после чтения стандартным json.loads; `int` и `float` — JSON number. Это не полный перечень потенциальных полей для всех веток, поэтому при переносе дополнительно сверить литералы словарей и операции присваивания в исходнике.

| Поле | Число позиций | Типы |
|---|---:|---|
| `name` | 392 | str |
| `name_raw` | 392 | str |
| `quantity` | 392 | float |
| `price` | 392 | float |
| `total` | 392 | float |
| `total_raw` | 14 | float |
| `price_before_discount` | 3 | float |
| `discount` | 3 | float |
| `receipt_total_raw` | 3 | float |
| `payment_raw` | 2 | float |
| `price_inferred` | 2 | bool |
| `ocr_price_tokens` | 2 | list |
| `price_raw` | 3 | float |
| `total_raw_text` | 1 | str |

Распределение типов основных эталонов: `fastfood` — 7, `form` — 4, `pharmacy` — 2, `products` — 54, `terminal` — 1, `tickets` — 4, `transfer` — 1.

## Приложение D. Команды проверки baseline

Из `C:\AFi` с активным OCR-окружением:

```powershell
python tests/ocr/verify_fixtures.py --parser AFi/ocr/extract_items.py --retry AFi/ocr/receipt_date_retry.py --fixtures tests/ocr/fixtures_private
cd AFi/ocr
python -m unittest discover -v
```

Ожидается PASS 73/73, items=392, failures=0; Dates=64, with_time=54, date_only=10, missing=9; RETRY PASS 1/1; 365 модульных тестов. После реализации C# runner команды будут документированы отдельно; на момент проектирования этих проектов ещё нет.

**Решения, требующие подтверждения:** конкретный тестовый framework, представление смешанной числовой арифметики, временный partial/context при необходимости, параметры ONNX и стратегия локального fallback. Эта спецификация не создаёт проекты и не утверждает, что C# реализован или протестирован.
