# AFi — аудит переноса парсера на C# (9.12.3, промежуточный)

**Исходный коммит:** `23e9568ad6414443e2bb99ca7c2d5da6280af3e3`  
**Статус:** паритет первичного парсера подтверждён; окончательная приёмка ещё не закрыта.

## 1. Источники и границы

- `docs/CSHARP_PARSER_DESIGN.md`, разделы 7–9: критерии приёмки и этапы.
- `docs/FINAL_AUDIT.md`, `tests/ocr/README.md`: происхождение ожиданий и ограничения.
- `AFi/ocr/test_parser.py`: независимые финансовые значения для трёх документов.
- Результаты локальных запусков владельца проекта, последний прогон после 9.12.2: 2003/2003, 0 сбоев, 0 пропусков, без показанных предупреждений. Это наблюдение по предоставленному журналу, а не новый запуск в среде ассистента.
- Python baseline: `extract_items.py` SHA-256 `1fc64093bc6d04b5786867b132e92e1dfaa8e7238e3c71f9333bbbe886921085`; retry SHA-256 `c8a6e7e0bf66c49ff0490ccaf5a5465dde3978765c2a8445e9c77d362dd444a8`. Схема 2, дата 2026-12-13; манифест `cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213`.

## 2. Подтверждённые результаты

| Показатель | Результат | Проверка |
|---|---:|---|
| Основные документы (50 архивных + 23 телефонных) | 73/73 | ReceiptPublicParityTests.AllFrozenDocumentsMatchPublicParserJson |
| OCR-блоки / позиции | 5620 / 392 | Тот же тест |
| Тип, итог, сумма, все поля и порядок позиций | Без расхождений | ReceiptFinalParityTests.AllFrozenDocumentsMatchPythonFinancialResults; публичный тест |
| Даты | 64 (54 с временем, 10 только дата); 9 null | ReceiptDateParityTests.AllFrozenDocumentsMatchPythonReceiptDates; публичный тест |
| Replay Magnit_2 | 1/1 | DateRetryParityTests.Magnit2MatchesFrozenPythonRetry |
| Входные DTO | Не изменены в проверенной выборке | Публичный тест и unit tests |
| JSON roundtrip, уникальность ID, контроль хешей | Подтверждены в наборе | FixtureContractTests.Schema2RoundTripPreservesAllPrimaryFixtures |
| Независимые финансовые значения | Новый тест, результат ожидает локального прогона | IndependentFinancialReferenceTests.MatchesOriginalReference (3 случая) |

Различия по полному JSON на закреплённых блоках: 0. Не означает 100% точности OCR и не доказывает эквивалентность на всех возможных входах. 23 телефонных эталона включают повторные снимки. Реальные пиксели и OCR-движок не тестируются здесь.

## 3. Архитектурная проверка

По csproj и публичному ReceiptParser: net10.0, nullable, ядро без PackageReference, тестовый проект с уже согласованными xUnit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1 и runner 3.1.5. Оркестрация использует ReceiptParsingPipeline, ReceiptClassifier, ReceiptTotalResolver, PythonNumeric и ReceiptDateExtractor; дата вычисляется независимо от items согласно контракту ядра. DateRetryPolicy остаётся internal и не выполняет графическое преобразование. Различие с HTTP-политикой (дата только при непустых items) должен учитывать адаптер. MAUI, SQLite, ONNX, UI и Python-код данным пакетом не меняются. Проверка всей кодовой базы на все возможные нарушения не завершена.

## 4. Независимые финансовые эталоны

Значения взяты из VERIFIED_RECEIPT_TOTALS и VERIFIED_FORM_ITEMS в `AFi/ocr/test_parser.py`, ранее подтверждены владельцем по фотографиям согласно FINAL_AUDIT. Никакой новой сверки с фотографиями не проводилось. Архивные ID подтверждены генератором schema 1 (`0455862f956b62efcfa5feb313b990e795483f8d`); schema 2 их сохраняет.

| ID | Итог, руб. | Дополнительная проверка |
|---|---:|---|
| 025_Magnit_2 | 129.99 | Итог и сумма позиций |
| 015_Faberlik_1 | 2072 | 6 троек количество/цена/стоимость |
| 016_Faberlik_2 | 989 | 7 троек, включая повторяющиеся, без учёта порядка |

Новый тест не использует expected из приватного JSON для финансовых утверждений, проверяет контрольный хеш манифеста и файла и вызывает публичный интерфейс. Не изменяет финансовые ожидания.

## 5. Карта unit tests

`CSHARP_PARSER_TEST_MAP.csv` — инвентаризация 365 уникальных Python test ID из 38 unittest-модулей закреплённого коммита. `test_parser.py` — отдельный CLI, не unittest-класс. Статусы:

| Статус | Число | Значение |
|---|---:|---|
| mapped | 18 | Сопоставление смысла проверено по исходникам тестов |
| partial | 2 | Есть частичная проверка, нужно сверить исходный набор |
| deferred | 2 | Отличие области тестирования или пока нет прямого эквивалента |
| review | 343 | Кандидаты по классам, не подтверждённые соответствия test ID |

`mapped` относится к смыслу теста, не к идентичному fixture. Сопоставление не является измерением покрытия кода. Оставшиеся строки требуют содержательной сверки, а не массовой смены статуса. Для `test_crop_scaling` проверка реального центрального пикселя вынесена на этап 10; геометрия проверяется сейчас. Для тестов метрик UI/CLI также нужно отдельно определить владельца и область приёмки. Новые тесты ещё не запускались.

## 6. Воспроизведение

Из `C:\AFi`:

```powershell
dotnet build AFi.ReceiptParsing.Tests/AFi.ReceiptParsing.Tests.csproj -c Debug
dotnet test AFi.ReceiptParsing.Tests/AFi.ReceiptParsing.Tests.csproj -c Debug --filter FullyQualifiedName~IndependentFinancialReferenceTests
dotnet test AFi.ReceiptParsing.Tests/AFi.ReceiptParsing.Tests.csproj -c Debug
```

Ожидается 3/3 в новом классе и 2006/2006 в полном наборе; до локального прогона не считать эти значения фактом. Приватные файлы должны оставаться в `tests/ocr/fixtures_private` или указанном `AFI_FIXTURES_DIR`. При отсутствии обязательного набора тест завершится ошибкой, а не пропуском. Перед коммитом проверить список изменений в GitHub Desktop; приватные данные и журналы не добавлять.

## 7. Незакрытые условия и следующий шаг

1. Подтвердить локальный прогон нового независимого финансового теста.
2. Завершить смысловую карту 365 Python test ID, устранить реальные пробелы или обосновать исключения. Не объявлять окончательную приёмку по одному числу 2003.
3. После закрытия критериев 9.12 перейти к 9.13: OcrPoc, тот же runner на сохранённых блоках, smoke-test телефона. Реальный crop, ONNX-адаптер AFi, отмена, офлайн, память и время — отдельные этапы 10–11.

## 8. Сверка входной валидации (9.12.3b.1)

После 9.12.3a владелец подтвердил 3/3 независимых финансовых теста и 2006/2006 общего набора, без сбоев, пропусков и показанных предупреждений. Это результат предоставленного журнала, не повторный запуск.

Сверены 13 методов test_input_validation.py с исходниками OcrBlockValidatorTests, RowGrouperTests, ReceiptParserTests и новым InputValidationContractTests. Новый класс содержит девять Fact, охватывающих исходные сценарии на границе декодера и полной подготовки строк. Для языка C# документированы отличия: tuple заменён массивом, произвольные объекты обрабатываются декодером JSON, типизированный Parse отклоняет null, threshold имеет тип double. Нефинитные значения проверяются через DTO; JSON не допускает литералы NaN/Infinity.

В карте 13 строк уточнены до конкретных методов, но оставлены review до подтверждения локального прогона. Остальные строки не менялись. После успешного прогона можно перевести эти 13 строк в mapped, с сохранением пояснений о границе контракта. Ожидается 2015 тестов; фактический результат пока не получен.

## 9. Сверка классификации и финансовых защит (9.12.3b.2)

Подтверждён локальный прогон 9/9 новых и 2015/2015 всех тестов после 9.12.3b.1, без сбоев, пропусков и показанных предупреждений. 13 строк входной валидации переведены в mapped.

Исходный коммит сверки: `fa4b7a8fe856a3c523de5721f84279aecfe65d45`. Рассмотрены 59 Python test ID из classifier_guard, financial_guard, fallback_guard. Из них 15 сопоставлены с ранее проверенными тестами по конкретным утверждениям, 38 покрыты новыми Fact (ожидают локального запуска), 6 требуют дальнейшей сверки исходных J2/J3 и FORM1/FORM2/PHONE1. Производственный код не изменён.

Текущий CSV: mapped=46, review=315, partial=2, deferred=2. После успешного запуска 38 новых тестов можно подтвердить соответствующие строки. Ожидается 2053 тестов всего.

## 10. Нормализация названий и объединённые заголовки (9.12.3b.3.1)

Подтверждён локальный прогон 38/38 новых и 2053/2053 всех тестов после 9.12.3b.2, без сбоев, пропусков и показанных предупреждений. 38 строк переведены в mapped. Исходный коммит: `574ba80fc20e84288f954741efe8a659726e3ac6`.

Рассмотрены 22 Python test ID: 7 нормализации, 8 объединённых заголовков, 7 объединённых строк. Добавлено 15 прямых аналогов для первых двух модулей; x_min и y_center синтетических строк воспроизводятся через bbox. Один сценарий отсутствия заголовка сопоставлен с RowPreparationTests.DoesNotSplitOutsideProductZone. Шесть сценариев merged_rows остаются review до отдельной сверки исходной геометрии и границы контракта. Производственный код не изменён.

CSV: mapped=85, review=276, partial=2, deferred=2. Из review 15 ожидают локального запуска. Ожидается 2068 тестов.

## 11. Восстановление OCR и исходная геометрия (9.12.3b.3.2a)

Локальный прогон 15/15 новых и 2068/2068 всех тестов после 9.12.3b.3.1 подтверждён владельцем, без сбоев, пропусков и показанных предупреждений. 15 соответствующих строк переведены в mapped. Исходный коммит: `9490ada753e333a996ed90eb8e48ab0e5593db46`.

В группе 34 сценария: 6 оставшихся merged_rows, 6 fiscal_markers, 18 ocr_recovery_guard, 4 header_recovery. Добавлено 24 Fact: 6 + 6 + 10 + 2. Использованы обезличенные данные из Python-тестов (44 блока Monetka_7, 20 PHONE_13, 18 AUDIT_10), не приватные fixtures. Сценарий missing_coordinates проверяет типизированную границу C#: отсутствующая bbox отбрасывается декодером и Prepare; прямой внутренний вызов Python splitter не воспроизводится. Для untrusted_discount_metadata проверяется отсутствие служебного подтверждения, отсутствие итога и пустой конечный результат, без отдельного вызова discount parser. Производственный код не изменён.

Текущий CSV: mapped=100, review=261, partial=2, deferred=2. Из review 24 ожидают локального запуска. После подтверждения результатов — до 124 mapped с оговорками о границе контракта. Ожидается 2092 теста. Оставшиеся 10 сценариев группы, не подтверждённые в данном пакете:
- `test_header_recovery.py::HeaderRecoveryTests.test_phone_monetka_16`
- `test_header_recovery.py::HeaderRecoveryTests.test_phone_magnit_1`
- `test_ocr_recovery_guard.py::OcrRecoveryGuardTests.test_recalculate_metadata_for_real_receipt`
- `test_ocr_recovery_guard.py::OcrRecoveryGuardTests.test_weak_total_payment_overlapping_label`
- `test_ocr_recovery_guard.py::OcrRecoveryGuardTests.test_repeated_weak_total_marker`
- `test_ocr_recovery_guard.py::OcrRecoveryGuardTests.test_matching_but_conflicting_discount_total_and_payment`
- `test_ocr_recovery_guard.py::OcrRecoveryGuardTests.test_form_payment_wrong_column`
- `test_ocr_recovery_guard.py::OcrRecoveryGuardTests.test_form_weak_negative_status`
- `test_ocr_recovery_guard.py::OcrRecoveryGuardTests.test_discount_weak_name_cannot_be_used_twice`
- `test_ocr_recovery_guard.py::OcrRecoveryGuardTests.test_standard_table_weak_name_cannot_be_used_twice`

Не считать этап 9.12.3b.3.2 завершённым до содержательной проверки этих 10 сценариев.

## 12. Дополнительные сценарии восстановления OCR (9.12.3b.3.2b, часть 1)

Исходный коммит: `d359a88a0d7e443a55f9c5ef26f8c71d9d92c274`. Владелец подтвердил 24/24 новых и 2092/2092 всех тестов без сбоев, пропусков и показанных предупреждений. 24 строки OcrRecoveryContractTests переведены в mapped.

Добавлены 6 Fact на исходных обезличенных наборах: Monetka_16 (76 блоков), Magnit_1 из test_header_recovery (18), Magnit_1 из test_weak_totals (14), discount_phone (24). Проверяются исходные финансовые и текстовые утверждения, повторное вычисление служебных данных, конфликт геометрии оплаты, дубликат маркера и конфликт скидки. Новые строки оставлены review до локального прогона. Ожидается 2098 тестов.

Остаются четыре сценария из test_ocr_recovery_guard: form_payment_wrong_column, form_weak_negative_status, discount_weak_name_cannot_be_used_twice, standard_table_weak_name_cannot_be_used_twice. Их не считаем закрытыми. Производственный код не изменён. Текущий CSV: mapped=124, review=237, partial=2, deferred=2.
