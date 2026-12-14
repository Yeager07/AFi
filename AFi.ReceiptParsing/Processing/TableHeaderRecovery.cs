using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Независимые правила восстановления шапки таблицы из стабильного Python.</summary>
internal static class TableHeaderRecovery
{
    private static string Label(OcrBlock b) => TextNormalizer.NormalizeHeader(b.Text);
    private static string Line(OcrRow r) => TextNormalizer.NormalizeHeader(string.Join(" ", r.Blocks.Select(b => b.Text)));
    private static OcrBounds Geometry(OcrBlock b)
    {
        var g = OcrGeometry.GetBounds(b);
        return g with { YCenter = PythonNumeric.SumCompensated(b.BoundingBox.Select(p => p.Y)) / 4 };
    }

    internal static IReadOnlyList<OcrRow> RepairDiscountHeaderBlocks(IReadOnlyList<OcrRow> rows,
        IReadOnlyList<OcrBlock> weak)
    {
        var result = rows.ToArray();
        for (int i = 1; i < Math.Min(rows.Count - 1, 5); i++)
        {
            if (Line(rows[i]) != "ЦЕНА ДО СКИДКИ СКИДКА" || rows[i+1].Blocks.Count != 1) continue;
            var end = rows[i+1].Blocks[0];
            if (Label(end) != "ИТОГО" || !rows.Take(i).SelectMany(r => r.Blocks)
                .Any(b => Label(b).Contains("ЧЕК/ПРИХОД", StringComparison.Ordinal))) continue;
            var g = Geometry(rows[i].Blocks[^1]); var e = Geometry(end);
            var candidates = new List<(string Text, OcrBlock Block)>();
            foreach (var b in weak)
            {
                var v = Geometry(b);
                if (!(g.XMax <= v.XMin && v.XMin < v.XMax && v.XMax <= e.XMin &&
                    Math.Abs(v.YCenter-g.YCenter) <= g.Height && Math.Abs(v.YCenter-e.YCenter) <= e.Height)) continue;
                string label = Label(b);
                if (label is "ЦЕНА" or "UЕНА") candidates.Add(("ЦЕНА", b));
                else if (label is "КОЛ-ВО" or "КОN-В0" or "КОN-ВО" or "КОП-В0" or "КОП-ВО")
                    candidates.Add(("КОЛ-ВО", b));
            }
            if (candidates.Count(c => c.Text == "ЦЕНА") != 1 || candidates.Count(c => c.Text == "КОЛ-ВО") > 1) continue;
            var restored = candidates.Select(c => new OcrBlock { Text=c.Text, TextRaw=c.Block.Text,
                HeaderRecovered=true, Confidence=c.Block.Confidence, BoundingBox=(OcrPoint[])c.Block.BoundingBox.Clone(),
                IntegerCoordinateMask=c.Block.IntegerCoordinateMask });
            result[i] = new OcrRow { Blocks=rows[i].Blocks.Concat(restored).OrderBy(b => Geometry(b).XMin).ToArray() };
        }
        return result;
    }

    // Только обнаружение кандидата. Финансовое подтверждение выполняется позже.
    internal static (int RowIndex, OcrBlock Block)? FindStandardTableHeader(IReadOnlyList<OcrRow> rows,
        IReadOnlyList<OcrBlock> weak)
    {
        if (!rows.Take(4).Any(r => Line(r) is "КАССОВЫЙ ЧЕК ПРИХОД" or "КАССОВЫИ ЧЕК ПРИХОД")) return null;
        for (int i=0; i<Math.Min(rows.Count,8); i++)
        {
            var row=rows[i].Blocks;
            var labels=row.Select(b => Label(b).Replace("КОL-ВО", "КОЛ-ВО", StringComparison.Ordinal)).ToArray();
            if (labels.Length!=4 || labels[0] is not ("КЕИМЕНОВАНИЕ" or "НАМНЕНОВАНИЕ" or "НАИМЕНОВАНИЕ") || labels[1] is not ("НАС" or "НДС")) continue;
            string[] aliases; OcrBlock left; OcrBlock? right;
            if (labels[2]=="КОЛ-ВО" && labels[3]=="ЦЕНА")
            { aliases=["СТОММО1В","СТОММО1Ь","СТОИМОСТЬ"]; left=row[3]; right=null; }
            else if (labels[2]=="ЦЕНА" && labels[3]=="СТОИМОСТЬ")
            { aliases=["КОЛ-ВО"]; left=row[1]; right=row[2]; }
            else continue;
            var l=Geometry(left);
            var candidates=weak.Where(b => { var g=Geometry(b); return aliases.Contains(Label(b),StringComparer.Ordinal) &&
                l.XMax<=g.XMin && Math.Abs(g.YCenter-l.YCenter)<=.5*l.Height && .5*l.Height<=g.Height && g.Height<=1.5*l.Height &&
                (right is not null ? g.XMax<=Geometry(right).XMin : g.XMin-l.XMax<=2*l.Height); }).ToArray();
            if (candidates.Length==1) return (i,candidates[0]);
        }
        return null;
    }
}
