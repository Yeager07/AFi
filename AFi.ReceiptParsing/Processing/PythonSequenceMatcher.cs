namespace AFi.ReceiptParsing.Processing;

/// <summary>Строковая часть difflib.SequenceMatcher без пользовательского isjunk.</summary>
internal static class PythonSequenceMatcher
{
    internal static double Ratio(string a, string b, bool autojunk = true)
    {
        return RatioPoints(PythonUnicode.CodePoints(a), PythonUnicode.CodePoints(b), autojunk);
    }

    private static double RatioPoints(int[] a, int[] b, bool autojunk)
    {
        var positions = new Dictionary<int, List<int>>();
        for (int j = 0; j < b.Length; j++)
        {
            if (!positions.TryGetValue(b[j], out var indices))
                positions[b[j]] = indices = new List<int>();
            indices.Add(j);
        }
        if (autojunk && b.Length >= 200)
        {
            int limit = b.Length / 100 + 1;
            foreach (var key in positions.Where(p => p.Value.Count > limit).Select(p => p.Key).ToArray())
                positions.Remove(key);
        }

        // Как в Python: находим самый длинный непрерывный фрагмент,
        // затем независимо исследуем участки слева и справа.
        var pending = new Stack<(int Alo, int Ahi, int Blo, int Bhi)>();
        pending.Push((0, a.Length, 0, b.Length));
        long matches = 0;
        while (pending.TryPop(out var range))
        {
            var (alo, ahi, blo, bhi) = range;
            int bestI = alo, bestJ = blo, bestSize = 0;
            var previous = new Dictionary<int, int>();
            for (int i = alo; i < ahi; i++)
            {
                var current = new Dictionary<int, int>();
                if (positions.TryGetValue(a[i], out var indices))
                {
                    foreach (int j in indices)
                    {
                        if (j < blo) continue;
                        if (j >= bhi) break;
                        int size = previous.GetValueOrDefault(j - 1) + 1;
                        current[j] = size;
                        // Строгое > сохраняет приоритет ранней позиции a, затем b.
                        if (size > bestSize)
                        {
                            bestI = i - size + 1;
                            bestJ = j - size + 1;
                            bestSize = size;
                        }
                    }
                }
                previous = current;
            }
            // Популярные символы исключены из поиска, но могут расширять совпадение.
            while (bestI > alo && bestJ > blo && a[bestI - 1] == b[bestJ - 1])
            { bestI--; bestJ--; bestSize++; }
            while (bestI + bestSize < ahi && bestJ + bestSize < bhi &&
                   a[bestI + bestSize] == b[bestJ + bestSize])
                bestSize++;
            if (bestSize == 0) continue;
            matches += bestSize;
            if (alo < bestI && blo < bestJ)
                pending.Push((alo, bestI, blo, bestJ));
            if (bestI + bestSize < ahi && bestJ + bestSize < bhi)
                pending.Push((bestI + bestSize, ahi, bestJ + bestSize, bhi));
        }
        long total = (long)a.Length + b.Length;
        return total == 0 ? 1.0 : 2.0 * matches / total;
    }

    internal static string[] GetCloseMatches(string word, IEnumerable<string> possibilities,
        int n = 3, double cutoff = 0.6)
    {
        if (n <= 0) throw new ArgumentOutOfRangeException(nameof(n));
        if (!(cutoff >= 0 && cutoff <= 1)) throw new ArgumentOutOfRangeException(nameof(cutoff));
        var target = PythonUnicode.CodePoints(word);
        // Python сравнивает (candidate, word), а не наоборот. Быстрые
        // верхние оценки difflib опущены: они не изменяют конечный результат.
        return possibilities.Select(candidate => (Candidate: candidate,
                Score: RatioPoints(PythonUnicode.CodePoints(candidate), target, true)))
            .Where(x => x.Score >= cutoff)
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Candidate, Comparer<string>.Create(CompareCodePoints))
            .Take(n).Select(x => x.Candidate).ToArray();
    }

    private static int CompareCodePoints(string? a, string? b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a is null) return -1;
        if (b is null) return 1;
        var left = PythonUnicode.CodePoints(a);
        var right = PythonUnicode.CodePoints(b);
        for (int i = 0; i < Math.Min(left.Length, right.Length); i++)
            if (left[i] != right[i]) return left[i].CompareTo(right[i]);
        return left.Length.CompareTo(right.Length);
    }
}
