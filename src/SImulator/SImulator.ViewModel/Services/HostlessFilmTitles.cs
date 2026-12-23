namespace SImulator.ViewModel.Services;

internal static class HostlessFilmTitles
{
    private static readonly Lazy<string[][]> Titles = new(LoadTitles);

    internal static bool IsAlternateTitle(string answer, IEnumerable<string> references)
    {
        var value = HostlessTextAnswerChecker.Normalize(answer);
        var keys = references.Select(HostlessTextAnswerChecker.Normalize).ToHashSet(StringComparer.Ordinal);
        return Titles.Value.Any(pair => pair.Contains(value, StringComparer.Ordinal) && pair.Any(keys.Contains));
    }

    private static string[][] LoadTitles()
    {
        using var stream = typeof(HostlessFilmTitles).Assembly.GetManifestResourceStream("SImulator.AnimatedFilmTitles")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !line.StartsWith('#'))
            .Select(line => line.Split('\t').Select(HostlessTextAnswerChecker.Normalize).ToArray())
            .ToArray();
    }
}
