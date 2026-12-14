using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Восстановление итогов до фильтрации confidence. Вход уже валидирован и скопирован.</summary>
internal static class TotalMarkerRecovery
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private const RegexOptions Options = RegexOptions.CultureInvariant;
    private static string Trim(string s)
    {
        int a = 0, b = s.Length;
        while (a < b && PythonUnicode.IsSpace(s[a])) a++;
        while (b > a && PythonUnicode.IsSpace(s[b-1])) b--;
        return s[a..b];
    }
    private static string Label(OcrBlock b) => Trim(TextNormalizer.NormalizeHeader(b.Text));
    private static string Pattern(string p) => p.Replace(@"\s", Space);
    private static Match Full(string s, string p, bool ignoreCase = false) =>
        Regex.Match(s, @"\A(?:" + Pattern(p) + @")\z", Options | (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None));
    private static bool Search(string s, string p) => Regex.IsMatch(s, Pattern(p), Options);
    private static OcrBounds Geom(OcrBlock b)
    {
        var g = OcrGeometry.GetBounds(b);
        return g with { YCenter = PythonNumeric.SumCompensated(b.BoundingBox.Select(p => p.Y)) / 4 };
    }
    private static decimal? Money(OcrBlock b, bool weak)
    {
        var m = Full(Trim(b.Text), weak
            ? @"[. *:≡=]*([0-9]+[.,][0-9]{2})\s*(?:RUB|[РP][УY][БB6EЕ]|₽)?[. ]*"
            : @"[. *:]*([0-9]+[.,][0-9]{2})", weak);
        return m.Success ? PythonNumeric.ParseDecimal(m.Groups[1].Value.Replace(',', '.')) : null;
    }
    private static List<(decimal Amount, OcrBlock Block)> Near(OcrBlock label, IEnumerable<OcrBlock> strong, bool weak)
    {
        var g = Geom(label);
        var result = new List<(decimal, OcrBlock)>();
        foreach (var b in strong)
        {
            var amount = Money(b, weak);
            if (amount is null) continue;
            var other = Geom(b);
            if (other.XMin > Math.Max(g.XMin + g.Height, g.XMax) && Math.Abs(other.YCenter - g.YCenter) <= 0.55 * g.Height)
                result.Add((amount.Value, b));
        }
        return result;
    }
    private static IReadOnlyList<OcrBlock> Replace(IReadOnlyList<OcrBlock> blocks, OcrBlock target, double? total) =>
        blocks.Select(b => ReferenceEquals(b,target) ? new OcrBlock {
            Text = "ИТОГ:", TextRaw = b.Text, MarkerRecovered = true, ConfirmedTotal = total,
            Confidence = b.Confidence, BoundingBox = (OcrPoint[])b.BoundingBox.Clone(), IntegerCoordinateMask = b.IntegerCoordinateMask
        } : b).ToArray();

    internal static IReadOnlyList<OcrBlock> RepairFiscalTotalBlocks(IReadOnlyList<OcrBlock> blocks)
    {
        try { return FiscalCore(blocks); }
        catch (OverflowException) { return blocks; }
        catch (FormatException) { return blocks; }
    }
    private static IReadOnlyList<OcrBlock> FiscalCore(IReadOnlyList<OcrBlock> blocks)
    {
        var strong = blocks.Where(b => b.Confidence >= .6).ToArray();
        if (!strong.Any(b => Search(TextNormalizer.NormalizeHeader(b.Text), @"КАССОВ(?:ЫЙ|ИЙ) ЧЕК\b"))) return blocks;
        var payments = strong.Where(b => Full(Label(b), @"(?:ОПЛАТА|СГЛАТА|ПАТЯ)\s*:\s*БЕЗНАЛИ-?\s*Ч?Н[ЫИ]МИ[. *:]*").Success).ToArray();
        if (payments.Length != 1) return blocks;
        var payment = payments[0]; var amounts = Near(payment, strong, false);
        if (amounts.Count != 1 || amounts[0].Amount <= 0) return blocks;
        var pay = amounts[0]; var pg = Geom(payment); var candidates = new List<OcrBlock>();
        foreach (var b in blocks)
        {
            if (b.Confidence < .5 || !Full(Label(b), @"ИТ(?:0Г|ОF)[. :]*").Success) continue;
            var g = Geom(b); var dy = pg.YCenter - g.YCenter;
            if (!(g.Height > 0 && dy > 0 && dy <= 5*g.Height && Math.Abs(pg.XMin-g.XMin)<=g.Height)) continue;
            if (!blocks.Any(t => { var y=Geom(t).YCenter; var l=TextNormalizer.NormalizeHeader(t.Text); return y>g.YCenter && y<pg.YCenter && l.Contains("НАЛОГИ",StringComparison.Ordinal) && l.Contains("НДС",StringComparison.Ordinal); })) continue;
            var sums = Near(b,strong,false);
            if (sums.Count==1 && sums[0].Amount==pay.Amount && !ReferenceEquals(sums[0].Block,pay.Block) && Math.Abs(Geom(sums[0].Block).XMin-Geom(pay.Block).XMin)<=g.Height) candidates.Add(b);
        }
        return candidates.Count==1 ? Replace(blocks,candidates[0],null) : blocks;
    }

    // Вспомогательный предикат шапки: тот же контракт будет использован классификатором.
    private static readonly string[] Headers = ["НАИМЕНОВАНИЕ","НАЙМЕНОВАНИЕ","НАИМ. ПР.","НАИМ ПР","ЦЕНА СО СКИДКОЙ","ЦЕНА ДО СКИДКИ","ДО СКИДКИ","КОЛ-ВО","КОЛИЧ."];
    private static readonly HashSet<string> Allowed = new(StringComparer.Ordinal) {"ЦЕНА","СТОИМОСТЬ","НДС","НАС","КОЛ-ВО","КОЛ","КОЛИЧЕСТВО","СУММА","ИТОГО"};
    internal static bool IsProductZoneHeader(string text)
    {
        var upper=TextNormalizer.NormalizeHeader(text);
        if (Headers.Any(h=>upper.Contains(h,StringComparison.Ordinal))) return true;
        if (PythonUnicode.CodePoints(upper).Any(PythonUnicode.IsDigit)) return false;
        static string[] Words(string s)=>Regex.Matches(s,@"[А-ЯЁ]+(?:-[А-ЯЁ]+)?",Options).Select(m=>m.Value).ToArray();
        var words=Words(upper);
        var fuzzy=Regex.Replace(upper,@"\bКОL-ВО\b","КОЛ-ВО",Options); var fw=Words(fuzzy);
        const string reference="НАИМЕНОВАНИЕ";
        var candidates=fw.Where(w=>w.Length==reference.Length && w.Zip(reference).Count(p=>p.First!=p.Second)==1).ToArray();
        if (candidates.Length==1 && fw.Contains("ЦЕНА") && fw.Contains("СТОИМОСТЬ") && fw.All(w=>Allowed.Contains(w)||w==candidates[0]) &&
            PythonUnicode.CodePoints(fuzzy).All(c=>c is >= 'А' and <= 'Я' or 'Ё' or '.' or '-' || PythonUnicode.IsSpace(c))) return true;
        return words.Length>0 && words.All(Allowed.Contains) && words.Contains("ЦЕНА") && words.Any(w=>w is "СТОИМОСТЬ" or "КОЛ-ВО" or "КОЛ" or "КОЛИЧЕСТВО");
    }
    internal static IReadOnlyList<OcrBlock> RepairWeakTotalBlocks(IReadOnlyList<OcrBlock> blocks)
    {
        try { return WeakCore(blocks); }
        catch (OverflowException) { return blocks; }
        catch (FormatException) { return blocks; }
    }
    private static IReadOnlyList<OcrBlock> WeakCore(IReadOnlyList<OcrBlock> blocks)
    {
        var valid=blocks.Where(b=>b.Confidence>=.5).ToArray(); var strong=valid.Where(b=>b.Confidence>=.6).ToArray();
        if (!strong.Any(b=>Label(b)=="ПРИХОД") || !strong.Any(b=>Search(Label(b),@"ККТ\s*:?\s*\d{10,}"))) return blocks;
        if (blocks.Any(b=>b.MarkerRecovered) || strong.Any(b=>Search(Label(b),@"^(?:НАЛИЧ|СДАЧА|ВОЗВРАТ|ОТМЕНА|КОМИССИЯ)"))) return blocks;
        var advances=strong.Where(b=>Full(Label(b),@"ПРЕДВАРИТЕ[ЛП]ЬНАЯ ОП[ЛП]АТА \(АВАНС\)").Success).ToArray();
        var cashless=strong.Where(b=>Full(Label(b),@"БЕЗНАЛИЧ?Н[ЫИ]МИ").Success).ToArray();
        if (advances.Length+cashless.Length!=1) return blocks;
        bool ticket=advances.Length!=0; var payment=ticket?advances[0]:cashless[0];
        if (ticket ? !strong.Any(b=>Full(Label(b),@"(?:\d+\.\s*)?БИЛЕТ").Success) : !strong.Any(b=>IsProductZoneHeader(Label(b)))) return blocks;
        var amounts=Near(payment,strong,true); if (amounts.Count!=1 || amounts[0].Amount<=0) return blocks;
        var pay=amounts[0]; var pg=Geom(payment); var candidates=new List<OcrBlock>();
        foreach (var b in valid)
        {
            if (b.Confidence>=.6 || !Full(Label(b),ticket?"ИТОГ":"ИТОГ?").Success) continue;
            var g=Geom(b); var dy=pg.YCenter-g.YCenter;
            if (!(g.Height>0 && dy>0 && dy<=2*g.Height && Math.Abs(pg.XMin-g.XMin)<=g.Height)) continue;
            var sums=Near(b,strong,true);
            if (sums.Count!=1 || sums[0].Amount!=pay.Amount || ReferenceEquals(sums[0].Block,pay.Block)) continue;
            if (ticket)
            {
                var calculations=new List<decimal>(); bool failed=false;
                foreach (var c in strong)
                {
                    var m=Full(Label(c),@"(\d+(?:[.,]\d+)?)\s*[XХ×*]\s*(\d+[.,]\d{2})");
                    if (!m.Success || Geom(c).YCenter>=g.YCenter) continue;
                    var q=PythonNumeric.ParseDecimal(m.Groups[1].Value.Replace(',','.')); var price=PythonNumeric.ParseDecimal(m.Groups[2].Value.Replace(',','.'));
                    var vals=Near(c,strong,true);
                    if (q<=0 || q!=decimal.Truncate(q) || vals.Count!=1 || q*price!=vals[0].Amount) {failed=true;break;}
                    calculations.Add(vals[0].Amount);
                }
                if (!failed && calculations.Count>0 && PythonNumeric.SumDecimal(calculations)==pay.Amount) candidates.Add(b);
            }
            else if (strong.Any(c=>IsProductZoneHeader(Label(c)) && Geom(c).YCenter<g.YCenter)) candidates.Add(b);
        }
        return candidates.Count==1?Replace(blocks,candidates[0],PythonNumeric.FloatFromDecimal(pay.Amount)):blocks;
    }
}
