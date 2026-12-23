namespace SImulator.ViewModel.Services;

internal static class HostlessTextAnswerChecker
{
    internal static bool IsListedWrong(string answer, IEnumerable<string> wrongAnswers) =>
        wrongAnswers.Select(Normalize).Contains(Normalize(answer), StringComparer.Ordinal);

    internal static bool IsExact(string answer, IEnumerable<string> answers) =>
        answers.Select(Normalize).Contains(Normalize(answer), StringComparer.Ordinal);

    internal static bool? IsRight(string answer, IEnumerable<string> rightAnswers, IEnumerable<string> wrongAnswers)
    {
        var normalized = Normalize(answer);
        var keys = rightAnswers.Select(Normalize).Where(key => key.Length > 0).ToArray();

        if (keys.Length == 0)
        {
            return null;
        }

        if (keys.Contains(normalized, StringComparer.Ordinal))
        {
            return true;
        }

        if (wrongAnswers.Select(Normalize).Contains(normalized, StringComparer.Ordinal))
        {
            return false;
        }

        var answerWords = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return keys.Any(key => HasOnlyTypos(answerWords, key));
    }

    internal static string Normalize(string answer)
    {
        var tokens = answer.Normalize().ToLowerInvariant().Replace('ё', 'е')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        return string.Join(" ", tokens
            .Select(token => token.TrimStart('"', '«', '»', '„', '“', '”').TrimEnd('"', '«', '»', '„', '“', '”', '.', ',', '!', '?', ';', ':'))
            .Where(token => token.Length > 0));
    }

    private static bool HasOnlyTypos(string[] answerWords, string key)
    {
        var keyWords = key.Split(' ');

        if (answerWords.Length != keyWords.Length)
        {
            return false;
        }

        var budget = keyWords.Sum(word => word.Count(char.IsLetter)) >= 12 ? 2 : 1;

        for (var index = 0; index < keyWords.Length; index++)
        {
            var actual = answerWords[index];
            var expected = keyWords[index];

            if (actual == expected)
            {
                continue;
            }

            // Short words, numbers and units can change meaning with a single character.
            if (budget == 0 || expected.Length < 4 || !expected.All(char.IsLetter) || !actual.All(char.IsLetter) ||
                expected.All(character => "ivxlcdm".Contains(character)))
            {
                return false;
            }

            if (expected.Length == 4 && !IsAdjacentSwap(actual, expected))
            {
                return false;
            }

            var allowed = expected.Length >= 12 ? budget : 1;

            if (Math.Abs(actual.Length - expected.Length) > allowed)
            {
                return false;
            }

            var distance = EditDistance(actual, expected);

            if (distance > allowed)
            {
                return false;
            }

            budget -= distance;
        }

        return true;
    }

    private static bool IsAdjacentSwap(string actual, string expected)
    {
        if (actual.Length != expected.Length)
        {
            return false;
        }

        var index = 0;

        while (index < expected.Length && actual[index] == expected[index])
        {
            index++;
        }

        return index < expected.Length - 1 &&
            actual[index] == expected[index + 1] &&
            actual[index + 1] == expected[index] &&
            actual.AsSpan(index + 2).SequenceEqual(expected.AsSpan(index + 2));
    }

    private static int EditDistance(string actual, string expected)
    {
        var beforePrevious = new int[expected.Length + 1];
        var previous = new int[expected.Length + 1];
        var current = new int[expected.Length + 1];

        for (var column = 0; column <= expected.Length; column++)
        {
            previous[column] = column;
        }

        for (var row = 1; row <= actual.Length; row++)
        {
            current[0] = row;

            for (var column = 1; column <= expected.Length; column++)
            {
                var substitution = actual[row - 1] == expected[column - 1] ? 0 : 1;
                current[column] = Math.Min(
                    Math.Min(previous[column] + 1, current[column - 1] + 1),
                    previous[column - 1] + substitution);

                if (row > 1 && column > 1 && actual[row - 1] == expected[column - 2] && actual[row - 2] == expected[column - 1])
                {
                    current[column] = Math.Min(current[column], beforePrevious[column - 2] + 1);
                }
            }

            (beforePrevious, previous, current) = (previous, current, beforePrevious);
        }

        return previous[expected.Length];
    }
}
