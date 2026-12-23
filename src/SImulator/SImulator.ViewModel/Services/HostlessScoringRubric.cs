using System.Text.RegularExpressions;

namespace SImulator.ViewModel.Services;

internal static class HostlessScoringRubric
{
    private const string Half = @"(?:0[,.]5|50\s*%|1\s*/\s*2)";
    private const string Dash = @"\s+[-–—]\s+";

    private static readonly Regex ShortRule = new(
        $@"^[ \t]*(?<part>[^\r\n:–—]{{1,60}}?)[ \t]*[-–—:][ \t]*{Half}[ \t]*[.!]?[ \t]*\r?$",
        RegexOptions.Multiline | RegexOptions.IgnoreCase);

    private static readonly Regex WrittenRule = new(
        @"(?:половин\w*|50\s*%|1\s*/\s*2|0[,.]5)\s+(?:балл\w*|очк\w*|стоимост\w*)|\bhalf[- ](?:credit|points?)\b",
        RegexOptions.IgnoreCase);

    private static readonly Regex NotesRule = new(
        $@"половин|полбалл|\bhalf\b|\b{Half}(?!\w)", RegexOptions.IgnoreCase);

    internal static string? Read(string question, string notes)
    {
        var shortRule = ShortRule.Match(question + "\n" + notes);
        if (shortRule.Success)
        {
            var part = shortRule.Groups["part"].Value.Trim();
            return $"За «{part}» — половина баллов. Если ключ дан в виде «полный ответ — {part}», левая часть даёт полный балл, правая — половину.";
        }

        if (WrittenRule.IsMatch(question))
        {
            return question;
        }

        return NotesRule.IsMatch(notes) ? notes : null;
    }

    internal static decimal? GradeCompoundKey(string question, string notes, string answer, string[] keys, string[] wrong, bool allowTypos)
    {
        var rule = ShortRule.Match(question + "\n" + notes);
        if (!rule.Success)
        {
            return null;
        }

        var pairs = GetCompoundKeys(keys);

        bool Matches(IEnumerable<string> alternatives) => allowTypos
            ? HostlessTextAnswerChecker.IsRight(answer, alternatives, wrong) == true
            : HostlessTextAnswerChecker.IsExact(answer, alternatives);

        if (Matches(pairs.Select(parts => parts[0])))
        {
            return 1m;
        }

        var partial = pairs.Select(parts => parts[1]).ToArray();
        return Matches(partial) ||
            (Regex.IsMatch(rule.Groups["part"].Value, @"мульт|фильм|аниме|movie|film|anime", RegexOptions.IgnoreCase) &&
                HostlessFilmTitles.IsAlternateTitle(answer, partial))
            ? 0.5m : null;
    }

    internal static string[] GetCompoundReferences(string question, string notes, string[] keys, decimal factor) =>
        ShortRule.IsMatch(question + "\n" + notes)
            ? GetCompoundKeys(keys).Select(parts => parts[factor == 0.5m ? 1 : 0]).ToArray()
            : [];

    private static string[][] GetCompoundKeys(string[] keys) =>
        keys.Select(key => Regex.Split(key, Dash)).Where(parts => parts.Length == 2).ToArray();
}
