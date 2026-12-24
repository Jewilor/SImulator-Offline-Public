using System.Text.RegularExpressions;

namespace SImulator.ViewModel.Services;

internal static class HostlessTrackAnswerChecker
{
    private const string Track = @"\b(?:трек\w*|песн\w*|композиц\w*|track|song)\b";
    private const string Artist = @"\b(?:исполнител\w*|групп\w*|артист\w*|artist|band|performer)\b";
    private const string Conjunction = @"\s*(?:[+&,/]|\bи\b|\band\b)\s*";

    private static readonly Regex PairRequest = new(
        $@"(?:{Track}{Conjunction}{Artist}|{Artist}{Conjunction}(?:название\s+|title\s+of\s+)?{Track})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex KeySeparator = new(@"\s+[-–—]\s+|[–—]");
    private static readonly Regex WordSeparator = new(@"[\p{Pd}+&,/:]+");

    internal static bool IsRequested(string question) => PairRequest.IsMatch(question);

    // Only the two complete parts may trade places. Word order inside a title or a name still matters.
    internal static bool? Check(string answer, string[] keys, bool allowTypos)
    {
        var actual = Normalize(answer);
        var incomplete = false;
        foreach (var key in keys)
        {
            var parts = KeySeparator.Split(key);
            if (parts.Length == 1)
            {
                parts = key.Split('-');
            }

            if (parts.Length != 2)
            {
                continue;
            }

            var first = Normalize(parts[0]);
            var second = Normalize(parts[1]);
            if (first.Length == 0 || second.Length == 0)
            {
                continue;
            }

            string[] alternatives = [$"{first} {second}", $"{second} {first}"];
            if (allowTypos
                ? HostlessTextAnswerChecker.IsRight(actual, alternatives, []) == true
                : HostlessTextAnswerChecker.IsExact(actual, alternatives))
            {
                return true;
            }

            incomplete |= actual == first || actual == second;
        }

        return incomplete ? false : null;
    }

    private static string Normalize(string text) => HostlessTextAnswerChecker.Normalize(
        WordSeparator.Replace(text, " ").Replace(".", "").Replace("'", "").Replace("’", ""));
}
