using SImulator.ViewModel.Model;
using SImulator.ViewModel.Properties;
using SImulator.ViewModel.Services;
using SImulator.ViewModel.Contracts;
using SICore;
using SIPackages;
using SIPackages.Core;
using SIUI.ViewModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Utils.Commands;

namespace SImulator.ViewModel;

public sealed partial class GameViewModel
{
    private readonly SimpleCommand _buzzWithoutShowman;
    private readonly Queue<PlayerInfo> _hostlessParticipants = new();
    private readonly List<(PlayerInfo Player, string Answer, Guid Id)> _hostlessDirectAnswers = new();
    private PlayerInfo? _hostlessAnswerer;
    private PlayerInfo? _hostlessStaker;
    private bool _hostlessAnswerRevealed;
    private bool _hostlessDirect;
    private int? _hostlessNumericDeviation;
    private double? _hostlessPointDeviation;
    private int _hostlessPointDuration;
    private Uri? _hostlessPointImage;
    private PointRegion? _hostlessPointRegion;
    private string? _hostlessPointNotice;
    private Guid? _hostlessPointRequest;
    internal string[] HostlessWrongAnswers { get; set; } = [];
    internal string HostlessQuestionText { get; set; } = "";
    private readonly List<string> _hostlessDisplayedText = new();
    internal string HostlessNotes { get; set; } = "";
    public string HostlessReviewNotes => HostlessAnswerRevealed ? HostlessNotes : "";
    private LocalAnswerModel? _localAnswerModel;
    private readonly CancellationTokenSource _answerModelCancellation = new();
    private bool _checkingAnswer;
    private HostlessAssessment? _appeal;
    private readonly HashSet<Guid> _submittedWebAppeals = new();
    private readonly Dictionary<Guid, TaskCompletionSource<string?>> _pendingWebAppeals = new();
    private (Guid Id, PlayerInfo Player)? _liveWebAnswer;
    private Guid _webAppealWindowId;
    private PlayerInfo? _webAppealOwner;
    private bool _webAppealSubmitted;
    private int _hostlessAdvanceGeneration;
    private int? _hostlessMediaGeneration;

    private const int HostlessRevealMs = 8_000;
    private readonly System.Diagnostics.Stopwatch _appealClock = System.Diagnostics.Stopwatch.StartNew();
    private long _appealDeadline;
    private long _hostlessRevealDeadline;
    private int _webQuestionSelectionId;
    private WebQuestionSelection? HostlessQuestionSelection { get; set; }

    internal void OpenHostlessQuestionSelection(IReadOnlyCollection<(int, int)> options)
    {
        var available = options.ToHashSet();
        var themes = LocalInfo.RoundInfo.Select((theme, themeIndex) => new WebQuestionTheme(
            theme.Name, theme.Questions.Select((question, questionIndex) =>
                available.Contains((themeIndex, questionIndex)) ? (int?)question.Price : null).ToArray())).ToArray();

        HostlessQuestionSelection = new(++_webQuestionSelectionId, themes);
        UpdateWebQuestionSelection();
    }

    private void CloseHostlessQuestionSelection()
    {
        if (HostlessQuestionSelection == null)
        {
            return;
        }

        HostlessQuestionSelection = null;
        PresentationController.SelectionCallback = null;
        UpdateWebQuestionSelection();
    }

    private void UpdateWebQuestionSelection()
    {
        if (!PlayWithoutShowman)
        {
            return;
        }

        foreach (var player in Players)
        {
            SendWebQuestionSelection(player);
        }
    }

    private void SendWebQuestionSelection(PlayerInfo player)
    {
        if (PlayWithoutShowman && player.IsConnected && player.Id is { } connectionId)
        {
            _buttonManager?.TryGetCommandExecutor()?.SetQuestionSelection(connectionId,
                ReferenceEquals(player, Chooser) ? HostlessQuestionSelection : null);
        }
    }

    /// <summary>
    /// Accepts a question selection from the player whose turn it is.
    /// </summary>
    public bool TrySelectQuestion(string connectionId, int selectionId, int themeIndex, int questionIndex)
    {
        if (!PlayWithoutShowman || IsPaused || _isDisposed || Chooser is not { IsConnected: true } chooser ||
            chooser.Id != connectionId || HostlessQuestionSelection is not { } selection || selection.Id != selectionId ||
            themeIndex < 0 || themeIndex >= selection.Themes.Length)
        {
            return false;
        }

        var prices = selection.Themes[themeIndex].Prices;
        if (questionIndex < 0 || questionIndex >= prices.Length || prices[questionIndex] == null ||
            PresentationController.SelectionCallback is not { } select)
        {
            return false;
        }

        select(themeIndex, questionIndex);
        return HostlessQuestionSelection != selection;
    }

    internal void ScheduleHostlessAdvance(int delayMs)
    {
        _hostlessMediaGeneration = null;
        _gameActions.ScheduleHostlessAdvance(delayMs, ++_hostlessAdvanceGeneration);
    }

    internal void AdvanceHostlessQuestion(int generation)
    {
        if (_isDisposed || generation != _hostlessAdvanceGeneration ||
            HostlessAnswerer != null || HostlessReviewPlayer != null || HostlessStaker != null || CheckingHostlessAnswer)
        {
            return;
        }

        if (IsPaused)
        {
            _gameActions.ScheduleHostlessAdvance(500, generation);
            return;
        }

        if (HostlessAnswerRevealed && _continuation == EndQuestion && RemainingRevealTime > 0)
        {
            ScheduleHostlessAdvance(GetRemainingHostlessRevealMs());
            return;
        }

        Next_Executed();
    }

    internal void StartHostlessReveal()
    {
        if (HostlessAnswerRevealed)
        {
            return;
        }

        HostlessAnswerRevealed = true;
        _webAppealWindowId = Guid.NewGuid();
        _webAppealOwner = null;
        _webAppealSubmitted = false;
        _submittedWebAppeals.Clear();
        _hostlessRevealDeadline = _appealClock.ElapsedMilliseconds + HostlessRevealMs;
        HostlessAppealsOpen = HostlessAssessments.Count > 0;
        OnPropertyChanged(nameof(HostlessAppealsOpen));
        if (HostlessAppealsOpen)
        {
            SetAppealDeadline(Settings.Model.AppealPressSeconds);
        }

        UpdateWebAppeals();
    }

    private void SetAppealDeadline(int seconds)
    {
        _appealDeadline = _appealClock.ElapsedMilliseconds + seconds * 1000;
        _ = CloseAppealsAsync(_webAppealWindowId, _appealDeadline);
    }

    private async Task CloseAppealsAsync(Guid window, long deadline)
    {
        while (!_isDisposed && window == _webAppealWindowId && deadline == _appealDeadline)
        {
            var remaining = deadline - _appealClock.ElapsedMilliseconds;
            if (remaining <= 0)
            {
                break;
            }

            await Task.Delay(IsPaused ? Math.Max(250, (int)remaining) : (int)remaining);
        }

        if (_isDisposed || window != _webAppealWindowId || deadline != _appealDeadline)
        {
            return;
        }

        _webAppealSubmitted = true;
        HostlessAppealsOpen = false;
        OnPropertyChanged(nameof(HostlessAppealsOpen));
        UpdateWebAppeals();
        if (HostlessAnswerRevealed && _continuation == EndQuestion)
        {
            ScheduleHostlessAdvance(GetRemainingHostlessRevealMs());
        }
    }

    private long RemainingRevealTime =>
        Math.Max(_hostlessRevealDeadline, HostlessAppealsOpen && !_webAppealSubmitted ? _appealDeadline : 0)
            - _appealClock.ElapsedMilliseconds;

    private int GetRemainingHostlessRevealMs() => (int)Math.Max(100, RemainingRevealTime);

    internal void ScheduleHostlessContent(IReadOnlyCollection<ContentItem> content, bool isLast)
    {
        if (!PlayWithoutShowman || content.LastOrDefault() is not { WaitForFinish: true } waiting)
        {
            return;
        }

        var playableMedia = waiting.Type is ContentTypes.Audio or ContentTypes.Video;
        var delay = waiting.Duration > TimeSpan.Zero
            ? (int)Math.Clamp(waiting.Duration.TotalMilliseconds, 100, 120_000)
            : playableMedia ? 60_000
            : Math.Clamp(1_200 + 55 * content.Where(item => item.Type == ContentTypes.Text).Sum(item => item.Value.Length), 2_000, 15_000);

        if (HostlessAnswerRevealed)
        {
            delay = Math.Min(delay, GetRemainingHostlessRevealMs());
            if (isLast && !playableMedia)
            {
                delay = 100;
            }
        }

        ScheduleHostlessAdvance(delay);
        if (playableMedia && waiting.Duration == TimeSpan.Zero)
        {
            _hostlessMediaGeneration = _hostlessAdvanceGeneration;
            PresentationController.TrackMediaCompletion(waiting.Type);
        }
    }

    public sealed class HostlessAssessment(PlayerInfo player, string answer, decimal factor, int points, Guid id)
    {
        public PlayerInfo Player { get; } = player;
        public string Answer { get; } = answer;
        public decimal Factor { get; internal set; } = factor;
        public int Points { get; internal set; } = points;
        public Guid Id { get; } = id;
    }

    public ObservableCollection<HostlessAssessment> HostlessAssessments { get; } = new();

    public ICommand AppealHostlessAnswer { get; }
    public bool HostlessAppealsOpen { get; private set; }

    public bool CheckingHostlessAnswer
    {
        get => _checkingAnswer;
        private set { _checkingAnswer = value; OnPropertyChanged(); }
    }

    private async Task StartLocalAnswerModelAsync()
    {
        if (!PlayWithoutShowman || !Settings.Model.UseLocalAnswerModel)
        {
            return;
        }

        var model = new LocalAnswerModel();

        string? failure;
        try
        {
            if (await model.StartAsync(_answerModelCancellation.Token))
            {
                _localAnswerModel = model;
                return;
            }

            failure = model.LastFailure;
        }
        catch (Exception exc) when (exc is System.ComponentModel.Win32Exception or IOException or System.Net.Sockets.SocketException)
        {
            failure = exc.Message;
        }

        model.Dispose();
        _platformService.ShowMessage($"{HostlessResources.ModelUnavailable}\n{failure}", false);
    }

    /// <summary>
    /// Whether this game is controlled by the players.
    /// </summary>
    public bool PlayWithoutShowman { get; }

    public bool HostlessCanBuzz => PlayWithoutShowman && State == QuestionState.Pressing;

    public ICommand BuzzWithoutShowman => _buzzWithoutShowman;

    public ICommand SubmitHostlessAnswer { get; }

    public ICommand SkipHostlessAnswer { get; }

    public ICommand SubmitHostlessStake { get; }

    public ICommand ScoreReviewedAnswer { get; }

    public string HostlessAnswer { get; set; } = "";

    public string HostlessStake { get; set; } = "";

    public PlayerInfo? HostlessAnswerer
    {
        get => _hostlessAnswerer;
        private set
        {
            _hostlessAnswerer = value;
            OnPropertyChanged();
        }
    }

    public PlayerInfo? HostlessStaker
    {
        get => _hostlessStaker;
        private set
        {
            _hostlessStaker = value;
            OnPropertyChanged();
        }
    }

    public PlayerInfo? HostlessReviewPlayer { get; private set; }

    public string HostlessReviewAnswer { get; private set; } = "";

    public bool HostlessAnswerRevealed
    {
        get => _hostlessAnswerRevealed;
        internal set
        {
            _hostlessAnswerRevealed = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HostlessReviewNotes));
        }
    }

    internal void ReportGameError(Exception exc) => OnError(exc.ToString());

    internal void SetHostlessNumericAnswer(int deviation) => _hostlessNumericDeviation = deviation;

    internal void SetHostlessPointAnswer(double deviation) =>
        _hostlessPointDeviation = double.IsFinite(deviation) ? Math.Max(0.02, deviation) : 0.02;

    internal bool IsHostlessPointAnswer => PlayWithoutShowman && _hostlessPointDeviation.HasValue;

    internal void SetHostlessPointDuration(int duration) => _hostlessPointDuration = duration;

    internal void SetHostlessQuestionImage(string? uri)
    {
        if (Uri.TryCreate(uri, UriKind.Absolute, out var image))
        {
            _hostlessPointImage = image;
        }
    }

    private string GetHostlessQuestionText() =>
        _hostlessDisplayedText.Count > 0 ? string.Join("\n", _hostlessDisplayedText.Distinct()) : HostlessQuestionText;

    private static readonly Regex FindImageTarget = new(
        @"^\s*(?:найти|найди(?:те)?|укажите|покажите|отметьте|нажмите\s+на|find|locate|click\s+on|tap\s+on|point\s+to)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal bool TryPrepareHostlessPoint(int duration, Action beginAnswer)
    {
        var instruction = GetHostlessQuestionText();
        if (!IsHostlessPointAnswer && _hostlessPointImage != null &&
            _hostlessNumericDeviation == null && LocalInfo.LayoutMode != LayoutMode.AnswerOptions &&
            QuestionAnswers.All(string.IsNullOrWhiteSpace) && FindImageTarget.IsMatch(instruction))
        {
            SetHostlessPointAnswer(0);
        }

        if (!IsHostlessPointAnswer)
        {
            return false;
        }

        SetHostlessPointDuration(duration);
        if (_hostlessPointRegion.HasValue || QuestionAnswers.Any(AnswerChecker.IsPointAnswerKey))
        {
            return false;
        }

        LocateHostlessPointAsync(instruction, beginAnswer);
        return true;
    }

    private async void LocateHostlessPointAsync(string instruction, Action beginAnswer)
    {
        var generation = _hostlessAdvanceGeneration;
        PointRegion? region = null;
        if (_localAnswerModel is { SupportsImages: true } model && _hostlessPointImage is { } image)
        {
            CheckingHostlessAnswer = true;
            PresentationController.SetCaption("Ищем объект на картинке…");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_answerModelCancellation.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(75));

            var candidate = await model.LocateAsync(image, instruction, timeout.Token);
            if (candidate is { } bounds && !timeout.IsCancellationRequested)
            {
                try
                {
                    var crop = await _platformService.CropImageForModelAsync(image, bounds, timeout.Token);
                    if (crop != null && await model.ConfirmRegionAsync(crop, instruction, timeout.Token))
                    {
                        region = bounds;
                    }
                }
                catch (OperationCanceledException) when (timeout.IsCancellationRequested)
                {
                    // The round can continue without scoring a question whose target could not be verified.
                }
            }
        }

        if (_answerModelCancellation.IsCancellationRequested || generation != _hostlessAdvanceGeneration)
        {
            return;
        }

        CheckingHostlessAnswer = false;
        UpdateCaption();
        if (region is { } box)
        {
            _hostlessPointRegion = box;
            beginAnswer();
            return;
        }

        _hostlessPointNotice = "Область ответа не определена. Вопрос пропущен без изменения счёта.";
        _gameLogger.Write("Point answer skipped: {0}", _localAnswerModel?.LastFailure ?? instruction);
        _gameActions.MoveNext();
    }

    internal void ShowHostlessPointRegion()
    {
        if (_hostlessPointRegion is { } box)
        {
            PresentationController.ShowPointRegion(box);
        }
    }

    /// <summary>Submits the selected image point for this player's current turn.</summary>
    public bool TrySubmitPoint(string connectionId, Guid requestId, double x, double y) =>
        HostlessAnswerer is { IsConnected: true } player && player.Id == connectionId &&
        SubmitHostlessPoint(requestId, x, y);

    private bool SubmitHostlessPoint(Guid requestId, double x, double y)
    {
        if (_hostlessPointRequest != requestId || HostlessAnswerer == null || IsPaused || _isDisposed ||
            !double.IsFinite(x) || !double.IsFinite(y) || x is < 0 or > 1 || y is < 0 or > 1)
        {
            return false;
        }

        FinishHostlessAnswer(FormattableString.Invariant($"{x:R},{y:R}"));
        return true;
    }

    private void CloseHostlessPointInput()
    {
        if (_hostlessPointRequest is not { } requestId)
        {
            return;
        }

        if (HostlessAnswerer?.Id is { } connectionId)
        {
            _buttonManager?.TryGetCommandExecutor()?.ClosePointAnswer(connectionId, requestId);
        }

        _hostlessPointRequest = null;
        PresentationController.SetPointInput(null);
    }

    private int ApplyScore(PlayerInfo player, bool right, decimal factor = 1m)
    {
        var amount = IsCommonPrice ? (right ? Price : NegativePrice ?? Price) : player.Stake;

        if (right)
        {
            amount = (int)(amount * factor);
            player.Sum += amount;
            player.Right++;
            _gameLogger.Write("{0} +{1}", player.Name, amount);
        }
        else
        {
            amount = Settings.Model.SubstractOnWrong ? amount : 0;
            player.Sum -= amount;
            player.Wrong++;
        }

        if (!_isQuestion)
        {
            return right ? amount : -amount;
        }

        _answeringHistory.Push(Tuple.Create(player, amount, right));

        var index = Players.IndexOf(player);

        if (right)
        {
            PresentationController.PlayerIsRight(index);
        }
        else
        {
            _gameLogger.Write("{0} -{1}", player.Name, amount);
            PresentationController.PlayerIsWrong(index);
        }

        return right ? amount : -amount;
    }

    private void ResetHostlessQuestion()
    {
        if (!PlayWithoutShowman)
        {
            return;
        }

        CloseHostlessPointInput();
        HostlessAnswerer = null;
        _hostlessAdvanceGeneration++;
        _hostlessMediaGeneration = null;
        HostlessStaker = null;
        HostlessAnswerRevealed = false;
        _hostlessParticipants.Clear();
        _hostlessDirectAnswers.Clear();
        _hostlessDirect = false;
        _hostlessNumericDeviation = null;
        _hostlessPointDeviation = null;
        _hostlessPointDuration = 0;
        _hostlessPointImage = null;
        _hostlessPointRegion = null;
        _hostlessPointNotice = null;
        HostlessWrongAnswers = [];
        HostlessQuestionText = "";
        _hostlessDisplayedText.Clear();
        HostlessNotes = "";
        var appealsWereOpen = HostlessAppealsOpen || _liveWebAnswer != null;
        _liveWebAnswer = null;
        _webAppealWindowId = Guid.Empty;
        _webAppealOwner = null;
        _webAppealSubmitted = false;
        CancelPendingWebAppeals();
        HostlessAssessments.Clear();
        HostlessAppealsOpen = false;
        OnPropertyChanged(nameof(HostlessAppealsOpen));
        _appeal = null;
        _submittedWebAppeals.Clear();
        _hostlessRevealDeadline = 0;
        ShowHostlessReview();
        if (appealsWereOpen)
        {
            UpdateWebAppeals();
        }
    }

    private void CancelPendingWebAppeals()
    {
        foreach (var pending in _pendingWebAppeals.Values)
        {
            pending.TrySetResult("Оспаривание закрыто");
        }

        _pendingWebAppeals.Clear();
    }

    private void OpenHostlessInput(PlayerInfo player)
    {
        HostlessAnswer = "";
        OnPropertyChanged(nameof(HostlessAnswer));
        HostlessAnswerer = player;
        _liveWebAnswer = (Guid.NewGuid(), player);
        _webAppealWindowId = Guid.NewGuid();
        _webAppealOwner = null;
        _webAppealSubmitted = false;
        UpdateWebAppeals();
        if (IsHostlessPointAnswer && _hostlessPointDuration > 0)
        {
            ThinkingTimeMax = _hostlessPointDuration;
        }

        RunThinkingTimer_Executed(0);

        if (IsHostlessPointAnswer)
        {
            var requestId = Guid.NewGuid();
            _hostlessPointRequest = requestId;
            PresentationController.SetPointInput(requestId);
            if (player.IsConnected && player.Id is { } pointConnectionId && _hostlessPointImage is { } image)
            {
                var caption = GetHostlessQuestionText();
                _buttonManager?.TryGetCommandExecutor()?.AskPointAnswer(pointConnectionId, requestId, image, caption);
            }

            return;
        }

        if (player.IsConnected && player.Id is { } connectionId)
        {
            _buttonManager?.TryGetCommandExecutor()?.AskTextAnswer(connectionId);
        }
    }

    private int _hostlessDirectDuration;

    internal void OpenHostlessDirectAnswers(int duration)
    {
        _hostlessDirect = true;
        _hostlessDirectDuration = duration;
        State = QuestionState.Thinking;
        _hostlessParticipants.Clear();
        _hostlessDirectAnswers.Clear();

        var participants = QuestionForAll
            ? Players.Where(player => IsCommonPrice || player.Stake > 0)
            : Players.Where(player => ReferenceEquals(player, _selectedPlayer ?? Chooser)).Take(1);

        foreach (var player in participants)
        {
            _hostlessParticipants.Enqueue(player);
        }

        OpenNextHostlessDirectAnswer();
    }

    private async void OpenNextHostlessDirectAnswer()
    {
        UnselectPlayer();

        if (!_hostlessParticipants.TryDequeue(out var player))
        {
            CheckingHostlessAnswer = true;
            foreach (var (answerer, answer, id) in _hostlessDirectAnswers.ToArray())
            {
                var verdict = await ScoreHostlessAnswerAsync(answerer, answer, id);
                if (_answerModelCancellation.IsCancellationRequested)
                {
                    return;
                }

                if (!QuestionForAll && verdict > 0)
                {
                    Chooser = answerer;
                }
            }

            CheckingHostlessAnswer = false;
            _hostlessDirectAnswers.Clear();
            _gameActions.MoveNext();
            return;
        }

        _selectedPlayer = player;
        player.IsSelected = true;
        ThinkingTimeMax = _hostlessDirectDuration > 0 ? _hostlessDirectDuration
            : QuestionForAll ? Settings.Model.FinalQuestionThinkingTime : Settings.Model.SpecialQuestionThinkingTime;
        OpenHostlessInput(player);
    }

    private void SubmitHostlessText() => SubmitHostlessText(HostlessAnswer);

    private void SubmitHostlessText(string text, string? connectionId = null)
    {
        if (IsHostlessPointAnswer)
        {
            return;
        }

        var answer = text.Trim();

        if (answer.Length is 0 or > 512)
        {
            return;
        }

        if (LocalInfo.LayoutMode == LayoutMode.AnswerOptions)
        {
            var option = LocalInfo.AnswerOptions.Options.FirstOrDefault(
                option => string.Equals(option.Label, answer, StringComparison.OrdinalIgnoreCase));

            if (option == null)
            {
                if (connectionId == null)
                {
                    _platformService.ShowMessage(HostlessResources.ChooseListedOption, false);
                }
                else
                {
                    _buttonManager?.TryGetCommandExecutor()?.AskTextAnswer(connectionId);
                }

                return;
            }

            answer = option.Label;
        }

        FinishHostlessAnswer(answer);
    }

    private async void FinishHostlessAnswer(string answer)
    {
        if (HostlessAnswerer is not { } player || _liveWebAnswer is not { } live || HostlessAnswerRevealed || IsPaused || _isDisposed)
        {
            return;
        }

        CloseHostlessPointInput();
        HostlessAnswerer = null;
        var id = live.Id;
        StopThinkingTimer_Executed(0);

        if (player.IsConnected && player.Id is { } connectionId)
        {
            _buttonManager?.TryGetCommandExecutor()?.Cancel(connectionId);
        }

        if (_hostlessDirect)
        {
            _hostlessDirectAnswers.Add((player, answer, id));
            _liveWebAnswer = null;
            UpdateWebAppeals();
            OpenNextHostlessDirectAnswer();
            return;
        }

        CheckingHostlessAnswer = true;
        var right = await ScoreHostlessAnswerAsync(player, answer, id);
        if (_answerModelCancellation.IsCancellationRequested)
        {
            return;
        }

        CheckingHostlessAnswer = false;
        if (right > 0)
        {
            Chooser = player;
            State = QuestionState.Normal;
            _gameActions.OnRightAnswer(!IsQuestionFinished);
            return;
        }

        ReturnToQuestion();

        if (_selectedPlayers.Count == Players.Count)
        {
            CloseHostlessBuzz();
        }
    }

    private async Task<decimal> ScoreHostlessAnswerAsync(PlayerInfo player, string answer, Guid id)
    {
        if (string.IsNullOrWhiteSpace(answer))
        {
            if (_pendingWebAppeals.Remove(id, out var skipped))
            {
                skipped.TrySetResult("Ответ не отправлен");
            }

            _liveWebAnswer = null;
            UpdateWebAppeals();
            ApplyScore(player, false);
            return -1m;
        }

        var basicVerdict = JudgeHostlessAnswer(answer);
        decimal? factor = basicVerdict.HasValue ? (basicVerdict.Value ? 1m : -1m) : null;

        if (_hostlessNumericDeviation == null && !IsHostlessPointAnswer && LocalInfo.LayoutMode != LayoutMode.AnswerOptions)
        {
            factor = await JudgeHostlessTextAsync(answer, basicVerdict) ?? factor;
        }

        if (_answerModelCancellation.IsCancellationRequested)
        {
            return 0m;
        }

        var finalFactor = factor ?? -1m;
        var points = ApplyScore(player, finalFactor > 0, finalFactor);
        var assessment = new HostlessAssessment(player, answer, finalFactor, points, id);
        HostlessAssessments.Add(assessment);
        _liveWebAnswer = null;
        UpdateWebAppeals();

        if (_pendingWebAppeals.Remove(id, out var pending))
        {
            var result = await ReviewWebAppealAsync(assessment, false);
            pending.TrySetResult(result);
            return assessment.Factor;
        }

        return finalFactor;
    }

    private async Task<decimal?> JudgeHostlessTextAsync(string answer, bool? basicVerdict, bool isAppeal = false)
    {
        // Capture the question before awaiting the model. A web appeal can finish during the next question.
        var question = GetHostlessQuestionText();
        var right = QuestionAnswers;
        var wrong = HostlessWrongAnswers;
        var notes = HostlessNotes;
        if (basicVerdict == true && (!isAppeal || HostlessTextAnswerChecker.IsExact(answer, right)))
        {
            return 1m;
        }

        if (HostlessTextAnswerChecker.IsListedWrong(answer, wrong))
        {
            return -1m;
        }

        var rubric = HostlessScoringRubric.Read(question, notes);
        var isTrack = rubric == null && HostlessTrackAnswerChecker.IsRequested(question);
        if (isTrack && HostlessTrackAnswerChecker.Check(answer, right, allowTypos: !isAppeal) is bool trackVerdict)
        {
            return trackVerdict ? 1m : -1m;
        }

        var exact = HostlessScoringRubric.GradeCompoundKey(question, notes, answer, right, wrong, allowTypos: !isAppeal);
        if (exact.HasValue || !Settings.Model.UseLocalAnswerModel || _localAnswerModel is not { } model ||
            (string.IsNullOrWhiteSpace(question) && right.All(string.IsNullOrWhiteSpace)))
        {
            return exact;
        }

        var partial = HostlessScoringRubric.GetCompoundReferences(question, notes, right, 0.5m);
        if (isTrack)
        {
            // A decorative player and its timestamps are not part of the author's clue.
            question = string.Join("\n", question.Split('\n').Where(line => line.Any(char.IsLetter)));
        }

        var verdict = partial.Length > 0
            ? await model.GradeAsync(question, HostlessScoringRubric.GetCompoundReferences(question, notes, right, 1m),
                wrong, notes, null, answer, _answerModelCancellation.Token, isAppeal, partial)
            : await model.GradeAsync(question, right, wrong, notes, rubric, answer, _answerModelCancellation.Token, isAppeal, isTrack: isTrack);

        if (!_answerModelCancellation.IsCancellationRequested && model.LastFailure is { } failure)
        {
            _gameLogger.Write("Local answer model: {0}", failure);
        }

        return verdict;
    }

    private bool? JudgeHostlessAnswer(string answer)
    {
        var keys = QuestionAnswers.Where(key => !string.IsNullOrWhiteSpace(key)).ToArray();

        if (_hostlessPointDeviation is double pointDeviation)
        {
            if (_hostlessPointRegion is { } region)
            {
                var coordinates = answer.Split(',');
                return coordinates.Length == 2 && ParseNumber(coordinates[0]) is double x &&
                    ParseNumber(coordinates[1]) is double y && region.Contains(x, y);
            }

            return keys.Any(key => AnswerChecker.IsPointAnswerRight(answer, key, pointDeviation));
        }

        if (LocalInfo.LayoutMode == LayoutMode.AnswerOptions)
        {
            var options = LocalInfo.AnswerOptions.Options;
            keys = keys.Where(key => options.Any(option => option.Label == key)).ToArray();
            return keys.Length == 0 ? null : keys.Contains(answer, StringComparer.OrdinalIgnoreCase);
        }

        if (_hostlessNumericDeviation is int deviation)
        {
            var numbers = keys.Select(ParseNumber).OfType<double>().ToArray();
            var value = ParseNumber(answer);

            return numbers.Length == 0
                ? null
                : value.HasValue && numbers.Any(number => Math.Abs(value.Value - number) <= deviation);
        }

        return HostlessTextAnswerChecker.IsRight(answer, keys, HostlessWrongAnswers);
    }

    private static double? ParseNumber(string text) => double.TryParse(
        text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
        double.IsFinite(value) ? value : null;

    private void CloseHostlessBuzz()
    {
        if (!HostlessCanBuzz)
        {
            return;
        }

        State = QuestionState.Normal;
        StopQuestionTimer_Executed(0);
        StopButtons();
        PresentationController.NoAnswer();
        _gameActions.OnRightAnswer(!IsQuestionFinished);
    }

    private bool OpenHostlessStakes()
    {
        _hostlessParticipants.Clear();

        foreach (var player in Players)
        {
            player.Stake = 0;

            if (player.Sum > 0)
            {
                _hostlessParticipants.Enqueue(player);
            }
        }

        OpenNextHostlessStake();
        return HostlessStaker != null;
    }

    private void OpenNextHostlessStake()
    {
        HostlessStake = "";
        OnPropertyChanged(nameof(HostlessStake));
        HostlessStaker = _hostlessParticipants.TryDequeue(out var player) ? player : null;
    }

    private void SaveHostlessStake()
    {
        if (HostlessStaker is not { } player)
        {
            return;
        }

        if (!int.TryParse(HostlessStake, out var stake) || stake < 1 || stake > player.Sum)
        {
            _platformService.ShowMessage(string.Format(HostlessResources.StakeRange, player.Sum), false);
            return;
        }

        player.Stake = stake;
        OpenNextHostlessStake();

        if (HostlessStaker == null)
        {
            _gameActions.MoveNext();
        }
    }

    private void ShowHostlessReview()
    {
        HostlessReviewPlayer = null;
        HostlessReviewAnswer = "";
        OnPropertyChanged(nameof(HostlessReviewPlayer));
        OnPropertyChanged(nameof(HostlessReviewAnswer));
    }

    private void AppealAssessment(object? argument)
    {
        if (!HostlessAppealsOpen || HostlessReviewPlayer != null ||
            argument is not HostlessAssessment assessment || !HostlessAssessments.Contains(assessment) ||
            _submittedWebAppeals.Contains(assessment.Id))
        {
            return;
        }

        BeginAppeal(assessment);
        UpdateWebAppeals();
    }

    private void BeginAppeal(HostlessAssessment assessment)
    {
        _appeal = assessment;
        HostlessReviewPlayer = assessment.Player;
        HostlessReviewAnswer = assessment.Answer;
        OnPropertyChanged(nameof(HostlessReviewPlayer));
        OnPropertyChanged(nameof(HostlessReviewAnswer));
    }

    private void ResolveHostlessReview(decimal factor)
    {
        if (_appeal is not { } appeal)
        {
            return;
        }

        _appeal = null;
        appeal.Player.Sum -= appeal.Points;
        if (appeal.Factor > 0)
        {
            appeal.Player.Right--;
        }
        else
        {
            appeal.Player.Wrong--;
        }

        ApplyScore(appeal.Player, factor > 0, factor);
        HostlessAssessments.Remove(appeal);
        ShowHostlessReview();
        UpdateWebAppeals();

        if (HostlessReviewPlayer == null)
        {
            ScheduleHostlessAdvance(GetRemainingHostlessRevealMs());
        }
    }
}
