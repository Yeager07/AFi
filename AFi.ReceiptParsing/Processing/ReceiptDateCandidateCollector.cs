using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Контекстный отбор дат до разрешения противоречий.</summary>
internal static class ReceiptDateCandidateCollector
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Regex Rx(string pattern) => new(pattern.Replace(@"\s", Space), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Excluded = Rx(@"ГОДЕН|ГОДНОСТ|ИЗГОТОВ|ПРОИЗВОДСТВ|РОЖДЕНИ|ОТПРАВЛЕНИ|ПРИБЫТИ|ДАТА\s+(?:КОНЦЕРТА|МЕРОПРИЯТИЯ|ПОЕЗДКИ|ЗАКАЗА|ДОСТАВКИ)|АКЦИЯ|РОЗЫГРЫШ");
    private static readonly Regex Fiscal = Rx(@"\b(?:[РP][НH]|[З3][НH]|N)\s*[КK][КK][ТT]\b|\b[КK][АA][СC][СC][АAИI][РP]?\b|[СC][МM][ЕE][НH][АA]|ПРИХОД|NAL[O0]G|\b[КK][АA][СC][СC][ИIУUY][РP]\b|\b[Ч4][ЕE][КK]\s*[:№]?\s*\d{3,4}(?![\d.])|\bФД\s*:");
    private static readonly Regex Label = Rx(@"\A(?:(?:^|\s)(?:ДАТА(?:\s+(?:И\s+ВРЕМЯ|ПОКУПКИ|ОПЕРАЦИИ|ОПЛАТЫ))?|ВРЕМЯ(?:\s+ПОКУПКИ)?)\s*[:=]?\s*)\z");
    private static readonly Regex FormPaymentStart = Rx(@"^ДАТА\s+ОПЛАТЫ\b");
    private static readonly Regex FormPaymentLabel = Rx(@"\AДАТА\s+ОПЛАТЫ\s*[:=]?\z");
    private static readonly Regex TerminalLabel = Rx(@"^ДАТА\s*\(");
    private static readonly Regex TransferLabel = Rx(@"ЧЕК ПО ОПЕРАЦИИ");
    private static readonly Regex StandaloneClock = Rx(@"\A\s*\d{1,2}:\d{2}(?::\d{2})?\s*\z");
    private static readonly Regex Registration = Rx(@"[РP][НH]\s*[КK][КK][ТT]");
    private static readonly Regex DamagedClock = Rx(@"\A\s*\d{1,2}\s+\d{2}\s*\z");

    internal static IReadOnlyList<(DateOnly Date, string? Clock)> Collect(
        IReadOnlyList<OcrRow>? rows, ReceiptType type, DateOnly today)
    {
        if (rows is null || rows.Count == 0 || type == ReceiptType.Unknown) return [];
        if (type == ReceiptType.Form && ReceiptPaymentAnalyzer.HasRejectedOperation(rows, type)) return [];
        var texts = rows.Select(ReceiptClassifier.RowText).ToArray();
        var candidates = new List<(DateOnly Date, string? Clock)>();
        for (int i = 0; i < texts.Length; i++)
        {
            string text = texts[i], previous = i == 0 ? "" : texts[i - 1];
            if (Excluded.IsMatch(text)) continue;
            if (type == ReceiptType.Form && !FormPaymentStart.IsMatch(text) && !FormPaymentLabel.IsMatch(previous)) continue;
            foreach (Match match in ReceiptDatePatterns.Date.Matches(text))
            {
                string before = text[..match.Index], after = text[(match.Index + match.Length)..];
                string prefix = ReceiptClassifier.Trim(before);
                bool fiscal = Fiscal.IsMatch(text);
                bool explicitlyLabelled = Label.IsMatch(prefix) || (prefix.Length == 0 && Label.IsMatch(previous));
                bool terminal = type == ReceiptType.Terminal && TerminalLabel.IsMatch(before);
                bool transfer = type == ReceiptType.Transfer && TransferLabel.IsMatch(previous);
                bool nearby = prefix.Length == 0 && !(Excluded.IsMatch(previous) && !ReceiptDatePatterns.Date.IsMatch(previous)) &&
                    (texts.Skip(Math.Max(0, i - 3)).Take(Math.Min(i, 3)).Any(t => Fiscal.IsMatch(t)) ||
                     (StandaloneClock.IsMatch(after) && texts.Skip(i + 1).Take(3).Any(t => Fiscal.IsMatch(t))));
                if (!(fiscal || explicitlyLabelled || terminal || transfer || nearby)) continue;
                if (ReceiptDatePatterns.ReadDate(match, today) is not DateOnly date) continue;
                var timeMatch = ReceiptDatePatterns.Time.Match(after);
                if (!timeMatch.Success && ReceiptClassifier.Trim(after).Length == 0 && i + 1 < texts.Length && ReceiptDatePatterns.SplitTime.IsMatch(texts[i + 1]))
                    timeMatch = ReceiptDatePatterns.Time.Match(texts[i + 1]);
                string? clock = ReceiptDatePatterns.ReadClock(timeMatch);
                bool damaged = Registration.IsMatch(previous) && DamagedClock.IsMatch(after);
                if (!(fiscal || explicitlyLabelled || terminal || transfer) && clock is null && !damaged) continue;
                candidates.Add((date, clock));
            }
        }
        return candidates;
    }
}
