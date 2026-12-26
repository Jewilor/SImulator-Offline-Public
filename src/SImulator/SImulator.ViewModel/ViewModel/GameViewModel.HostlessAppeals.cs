using SImulator.ViewModel.Contracts;
using SImulator.ViewModel.Model;
using SIUI.ViewModel;
using System.Globalization;

namespace SImulator.ViewModel;

public sealed partial class GameViewModel
{
    private bool CanAppeal(PlayerInfo player)
    {
        if (_isDisposed || _webAppealSubmitted || (_webAppealOwner != null && _webAppealOwner != player))
        {
            return false;
        }

        if (!HostlessAnswerRevealed)
        {
            return _liveWebAnswer?.Player == player && (_webAppealOwner == null || _appealClock.ElapsedMilliseconds < _appealDeadline);
        }

        return HostlessAppealsOpen &&
            _appealClock.ElapsedMilliseconds < _appealDeadline &&
            HostlessAssessments.Any(assessment => assessment.Player == player);
    }

    private IEnumerable<(Guid Id, PlayerInfo Player, HostlessAssessment? Assessment)> GetAppealTargets()
    {
        foreach (var assessment in HostlessAssessments)
        {
            if (assessment != _appeal && !_submittedWebAppeals.Contains(assessment.Id))
            {
                yield return (assessment.Id, assessment.Player, assessment);
            }
        }

        if (!HostlessAnswerRevealed)
        {
            foreach (var (player, answer, id) in _hostlessDirectAnswers)
            {
                if (!string.IsNullOrWhiteSpace(answer) && !_submittedWebAppeals.Contains(id))
                {
                    yield return (id, player, null);
                }
            }

            if (_liveWebAnswer is { } live && !_submittedWebAppeals.Contains(live.Id))
            {
                yield return (live.Id, live.Player, null);
            }
        }
    }

    private void UpdateWebAppeals()
    {
        var executor = _buttonManager?.TryGetCommandExecutor();
        if (executor == null)
        {
            return;
        }

        var targets = GetAppealTargets()
            .Where(item => Players.Contains(item.Player))
            .Select(item => new WebAppeal(Players.IndexOf(item.Player) + 1, item.Player.Name,
                HostlessAnswerRevealed ? item.Assessment?.Answer : null,
                HostlessAnswerRevealed ? item.Assessment?.Points : null))
            .OrderBy(item => item.Number).ToArray();

        foreach (var player in Players.Where(player => player.IsConnected && player.Id != null))
        {
            var window = targets.Length > 0 && CanAppeal(player)
                ? new WebAppealWindow(_webAppealWindowId, HostlessAnswerRevealed, _webAppealOwner == player, targets)
                : null;
            executor.SetAppeals(player.Id!, window);
        }
    }

    private HashSet<int>? ParsePlayerNumbers(string numbers)
    {
        if (numbers.Length is 0 or > 256)
        {
            return null;
        }

        var selected = new HashSet<int>();
        foreach (var part in numbers.Split(','))
        {
            var range = part.Split('-', StringSplitOptions.TrimEntries);
            if (range.Length > 2 ||
                !int.TryParse(range[0], NumberStyles.None, CultureInfo.InvariantCulture, out var first) ||
                !int.TryParse(range[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var last) ||
                first < 1 || last < first || last > Players.Count)
            {
                return null;
            }

            for (var number = first; number <= last; number++)
            {
                selected.Add(number);
            }
        }

        return selected;
    }

    /// <summary>Claims a phase on the first click and submits the selected players on confirmation.</summary>
    public async Task<string?> TryAppealAsync(string connectionId, Guid windowId, string numbers)
    {
        var requester = Players.FirstOrDefault(player => player.IsConnected && player.Id == connectionId);
        if (requester == null || windowId != _webAppealWindowId || !CanAppeal(requester))
        {
            return null;
        }

        if (numbers.Length == 0)
        {
            if (_webAppealOwner != null)
            {
                return null;
            }

            _webAppealOwner = requester;
            SetAppealDeadline(Settings.Model.AppealEntrySeconds);
            PresentationController.ShowAppealNotice(requester.Name);
            UpdateWebAppeals();
            return "Оспаривание открыто";
        }

        if (_webAppealOwner != requester)
        {
            return null;
        }

        var selected = ParsePlayerNumbers(numbers);
        if (selected == null)
        {
            return "Укажите номера игроков, например 1, 2,3 или 1-5";
        }

        var targets = GetAppealTargets().Where(item => selected.Contains(Players.IndexOf(item.Player) + 1)).ToArray();
        if (targets.Length == 0)
        {
            return "У выбранных игроков нет ответов";
        }

        _webAppealSubmitted = true;
        var revealed = HostlessAnswerRevealed;
        var reviews = new List<Task<string?>>();
        foreach (var (id, player, assessment) in targets)
        {
            _submittedWebAppeals.Add(id);
            if (assessment == null)
            {
                var pending = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pendingWebAppeals.Add(id, pending);
                reviews.Add(pending.Task);
            }
            else
            {
                reviews.Add(ReviewWebAppealAsync(assessment, revealed));
            }
        }

        if (revealed && _continuation == EndQuestion)
        {
            ScheduleHostlessAdvance(GetRemainingHostlessRevealMs());
        }

        UpdateWebAppeals();
        var results = await Task.WhenAll(reviews);
        if (results.Length == 1)
        {
            return results[0];
        }

        return string.Join("\n", results.Select((result, index) => $"{targets[index].Player.Name}: {result}"));
    }

    private async Task<string?> ReviewWebAppealAsync(HostlessAssessment assessment, bool revealed)
    {
        var reward = IsCommonPrice ? Price : assessment.Player.Stake;
        decimal? verdict = 1m;
        if (!revealed)
        {
            var basicVerdict = JudgeHostlessAnswer(assessment.Answer);
            verdict = _hostlessNumericDeviation.HasValue || IsHostlessPointAnswer || LocalInfo.LayoutMode == LayoutMode.AnswerOptions
                ? basicVerdict.HasValue ? (basicVerdict.Value ? 1m : -1m) : (decimal?)null
                : await JudgeHostlessTextAsync(assessment.Answer, basicVerdict, isAppeal: true);
        }

        if (_answerModelCancellation.IsCancellationRequested)
        {
            return null;
        }

        // A late model result must not overwrite a full score already granted after the reveal.
        if (verdict is not > 0 || verdict <= assessment.Factor || !Players.Contains(assessment.Player))
        {
            return "Оценка сохранена";
        }

        var points = (int)(reward * verdict.Value);
        var player = assessment.Player;
        player.Sum += points - assessment.Points;
        if (assessment.Factor <= 0)
        {
            player.Right++;
            player.Wrong--;
        }

        _gameLogger.Write("Appeal: {0}, {1} → {2}", player.Name, assessment.Points, points);
        assessment.Factor = verdict.Value;
        assessment.Points = points;
        return $"Оценка изменена: {points:+0;-0;0}";
    }
}
