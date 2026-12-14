# AFi.ReceiptParsing — 9.1

Независимая библиотека `net10.0`. Архитектура: `docs/CSHARP_PARSER_DESIGN.md`.
В 9.1 добавлены только DTO, интерфейс и JSON-контракт. Реализации IReceiptParser пока нет: заглушки, возвращающей фиктивный успех, нет.

Использовать `ReceiptJson.CreateOptions()` при JSON-сериализации. OcrPoint сохраняется парой `[x,y]`, enum — строкой нижнего регистра, nullable поля результата не удаляются. Дополнительные поля позиции хранятся как JsonElement, включая явный null; отсутствующий ключ не создаётся. Числа базовых DTO — double для начального паритета с Python float. Арифметика, точное округление и tolerant decoder повреждённых блоков — этап 9.2. Строгий DTO decoder не заменяет будущую поэлементную валидацию.

Из C:\AFi:

```powershell
dotnet restore AFi.ReceiptParsing.Tests/AFi.ReceiptParsing.Tests.csproj
dotnet test AFi.ReceiptParsing.Tests/AFi.ReceiptParsing.Tests.csproj -c Debug
```

Тесты xUnit проверяют синтетические контракты и roundtrip всех 73 приватных эталонов схемы 2 (5620 блоков, 392 позиции, 64 даты). Они не проверяют распознавание или алгоритмы парсинга. При отсутствии эталонов тест завершается ошибкой; альтернативный путь задаётся переменной AFI_FIXTURES_DIR. Для запуска только синтетических тестов: `dotnet test AFi.ReceiptParsing.Tests/AFi.ReceiptParsing.Tests.csproj --filter FullyQualifiedName~UnitTests`.

Не копировать приватные JSON в новые проекты, не публиковать их. В архиве только исходники и тесты. Тестовые пакеты (xUnit, runner, Microsoft.NET.Test.Sdk) закреплены в csproj; ядро без NuGet-пакетов. Сборка и восстановление пакетов проверяются на рабочем компьютере, так как в окружении подготовки отсутствует .NET SDK.
