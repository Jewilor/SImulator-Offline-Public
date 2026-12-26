using NUnit.Framework;
using SImulator.ViewModel.Model;
using SImulator.ViewModel.Core;
using SImulator.ViewModel.PlatformSpecific;
using SIPackages;
using SIPackages.Core;

namespace SImulator.ViewModel.Tests;

[TestFixture]
public sealed class HostlessGameTests
{
    [TestCase(true, -100)]
    [TestCase(false, 0)]
    public async Task LegacyPackage_ScoresAnswersAndAllowsAnotherPlayerAfterAMiss(bool subtractOnWrong, int penalty)
    {
        await using var game = await StartAsync(new TestPackageSource(), subtractOnWrong);
        await SelectFirstQuestionAsync(game);
        await AdvanceUntilAsync(game, () => game.HostlessCanBuzz);

        var first = game.Players[0];
        var second = game.Players[1];
        Assert.That(game.OnPlayerPressed(first), Is.True);
        Submit(game, "Самый умный");
        Assert.That(first.Sum, Is.EqualTo(penalty));
        Assert.That(first.Wrong, Is.EqualTo(1));
        Assert.That(game.OnPlayerPressed(first), Is.False);
        Assert.That(game.OnPlayerPressed(second), Is.True);
        Submit(game, "  ИГРЫ   размума!  ");
        Submit(game, "Игры разума");

        Assert.That(second.Sum, Is.EqualTo(100));
        Assert.That(second.Right, Is.EqualTo(1));
        Assert.That(game.Chooser, Is.SameAs(second));
    }

    [TestCase("Киссинджер", "Кисиснджер", null, 100)]
    [TestCase("Марс", "Мрас", null, 100)]
    [TestCase("Марс", "Марш", null, -100)]
    [TestCase("Кошка", "Кочка", "Кочка", -100)]
    [TestCase("Событие 1812", "Собтыие 1813", null, -100)]
    public async Task TextGrading_AllowsTyposWhilePreservingMeaningfulDifferences(
        string key, string answer, string? wrongAnswer, int expectedScore)
    {
        var question = CreateQuestion();
        question.Right.Add(key);

        if (wrongAnswer != null)
        {
            question.Wrong.Add(wrongAnswer);
        }

        await using var game = await StartAsync(new GeneratedPackage(question));
        await SelectFirstQuestionAsync(game);
        await AdvanceUntilAsync(game, () => game.HostlessCanBuzz);
        Assert.That(game.OnPlayerPressed(game.Players[0]), Is.True);
        Submit(game, answer);
        Assert.That(game.Players[0].Sum, Is.EqualTo(expectedScore));
    }

    [TestCase("Трек + исполнитель", "Eminem - Venom ", "Eminem - venom", 100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom ", "Venom - eminem", 100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom ", "Venom Eminem", 100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom ", "Eminem venom", 100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom ", "Веном Эминем", 100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom ", "Эминем Веном", 100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom ", "Веном", -100)]
    [TestCase("Трек + Группа", "No Doubt - Don't Speak", "Don’t Speak — No Doubt", 100)]
    [TestCase("Трек + исполнители", "Miyagi & Эндшпиль - I Got Love", "I Got Love Miyagi Эндшпиль", 100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom", "Venom", -100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom", "Eminem", -100)]
    [TestCase("Трек + исполнитель", "Eminem - Venom", "Venom Drake", -100)]
    [TestCase("Назвать фильм по песне", "Альфа - Бета", "Бета Альфа", -100)]
    [TestCase("Чья фраза?", "Олаф - Холодное сердце", "Холодное сердце Олаф", -100)]
    public async Task TrackAndArtist_OnlyAcceptsCompletePairsForMusicQuestions(
        string instruction, string key, string answer, int expectedScore)
    {
        var question = CreateQuestion();
        question.Parameters[QuestionParameterNames.Question] = TextContent(instruction);
        question.Right.Add(key);
        await using var game = await StartAsync(new GeneratedPackage(question));
        await SelectFirstQuestionAsync(game);
        await AdvanceUntilAsync(game, () => game.HostlessCanBuzz);
        Assert.That(game.OnPlayerPressed(game.Players[0]), Is.True);
        Submit(game, answer);
        Assert.That(game.Players[0].Sum, Is.EqualTo(expectedScore));
    }

    [Test]
    public async Task WebAnswer_UsesTheSameTypoToleranceAndOnlyAcceptsThePlayersFinalSubmission()
    {
        await using var game = await StartAsync(new TestPackageSource());
        var first = game.Players[0];
        var second = game.Players[1];
        Assert.That(game.TryConnectPlayer(first.Name, "phone-1"), Is.True);
        Assert.That(game.TryConnectPlayer(second.Name, "phone-2"), Is.True);
        await SelectFirstQuestionAsync(game);
        await AdvanceUntilAsync(game, () => game.HostlessCanBuzz);

        game.OnPlayerPressed(first.Name);
        Assert.That(game.HostlessAnswerer, Is.SameAs(first));
        game.OnPlayerAnswered(second.Name, "Игры разума", false);
        game.OnPlayerAnswered(first.Name, "Игры разума", true);
        Assert.That(first.Sum, Is.Zero);
        Assert.That(second.Sum, Is.Zero);

        game.OnPlayerAnswered(first.Name, "Игры разуам", false);
        game.OnPlayerAnswered(first.Name, "Игры разума", false);
        Assert.That(first.Sum, Is.EqualTo(100));
        Assert.That(first.Right, Is.EqualTo(1));
    }

    [Test]
    public async Task QuestionWithoutKey_AppliesPenaltyAndAllowsAppealWithoutRequiringReview()
    {
        var question = CreateQuestion();
        question.Parameters[QuestionParameterNames.Answer] = TextContent("An answer shown by the package");
        await using var game = await StartAsync(new GeneratedPackage(question));
        await SelectFirstQuestionAsync(game);
        await AdvanceUntilAsync(game, () => game.HostlessCanBuzz);
        Assert.That(game.OnPlayerPressed(game.Players[0]), Is.True);
        Submit(game, "A submitted answer");
        Assert.That(game.HostlessAnswerRevealed, Is.False);
        Assert.That(game.Players[0].Sum, Is.EqualTo(-100));

        await AdvanceUntilAsync(game, () => game.HostlessAppealsOpen);
        Assert.That(game.HostlessReviewPlayer, Is.Null);
        game.AppealHostlessAnswer.Execute(game.HostlessAssessments.Single());
        Assert.That(game.HostlessReviewAnswer, Is.EqualTo("A submitted answer"));
        game.ScoreReviewedAnswer.Execute("right");
        game.ScoreReviewedAnswer.Execute("right");
        Assert.That(game.Players[0].Sum, Is.EqualTo(100));
    }

    [Test]
    public async Task WebQuestionSelection_HandsTheNextQuestionToTheCorrectPlayer()
    {
        var firstQuestion = CreateQuestion();
        firstQuestion.Right.Add("Correct");
        var secondQuestion = CreateQuestion();
        secondQuestion.Price = 200;
        var buttons = new TestButtonManagerFactory();
        await using var game = await StartAsync(new GeneratedPackage(firstQuestion, secondQuestion), buttons: buttons);
        var first = game.Players[0];
        var second = game.Players[1];
        Assert.That(game.TryConnectPlayer("2", "phone-2"), Is.True);
        Assert.That(game.TryConnectPlayer("1", "phone-1"), Is.True);

        await WaitUntilAsync(() => buttons.Selections.ContainsKey("phone-1"), timeoutMs: 15_000);
        var selection = buttons.Selections["phone-1"];
        Assert.That(buttons.Selections.ContainsKey("phone-2"), Is.False);
        Assert.That(selection.Themes[0].Prices, Is.EqualTo(new int?[] { 100, 200 }));
        Assert.That(game.TrySelectQuestion("phone-2", selection.Id, 0, 0), Is.False);
        Assert.That(game.TrySelectQuestion("phone-1", selection.Id, 0, 2), Is.False);
        Assert.That(game.TrySelectQuestion("phone-1", selection.Id, 0, 0), Is.True);
        Assert.That(game.TrySelectQuestion("phone-1", selection.Id, 0, 1), Is.False);

        await WaitUntilAsync(() => game.HostlessCanBuzz);
        game.OnPlayerPressed(first.Name);
        game.OnPlayerAnswered(first.Name, "Incorrect", false);
        Assert.That(first.Sum, Is.EqualTo(-100));
        Assert.That(game.HostlessCanBuzz, Is.True);
        game.OnPlayerPressed(second.Name);
        game.OnPlayerAnswered(second.Name, "Correct", false);
        Assert.That(second.Sum, Is.EqualTo(100));

        await WaitUntilAsync(() => buttons.Selections.ContainsKey("phone-2"), timeoutMs: 23_000);
        var next = buttons.Selections["phone-2"];
        Assert.That(buttons.Selections.ContainsKey("phone-1"), Is.False);
        Assert.That(game.HostlessReviewPlayer, Is.Null);
        Assert.That(next.Themes[0].Prices, Is.EqualTo(new int?[] { null, 200 }));
        Assert.That(game.TrySelectQuestion("phone-2", selection.Id, 0, 1), Is.False);
        Assert.That(game.TrySelectQuestion("phone-1", next.Id, 0, 1), Is.False);
        Assert.That(game.TrySelectQuestion("phone-2", next.Id, 0, 0), Is.False);
        Assert.That(game.TrySelectQuestion("phone-2", next.Id, 0, 1), Is.True);
    }

    [Test]
    public async Task ChoiceQuestion_GradesTheSelectedLabel()
    {
        var question = CreateQuestion();
        question.Right.Add("B");
        question.Parameters[QuestionParameterNames.AnswerType] = new StepParameter
        {
            SimpleValue = StepParameterValues.SetAnswerTypeType_Select
        };
        question.Parameters[QuestionParameterNames.AnswerOptions] = new StepParameter
        {
            Type = StepParameterTypes.Group,
            GroupValue = new StepParameters { ["A"] = TextContent("One"), ["B"] = TextContent("Two") }
        };

        await using var game = await StartAsync(new GeneratedPackage(question));
        await SelectFirstQuestionAsync(game);
        await AdvanceUntilAsync(game, () => game.HostlessCanBuzz);
        Assert.That(game.OnPlayerPressed(game.Players[0]), Is.True);
        game.LocalInfo.SelectAnswer.Execute(game.LocalInfo.AnswerOptions.Options[1]);
        Assert.That(game.Players[0].Sum, Is.EqualTo(100));
    }

    [Test]
    public async Task HiddenStakeQuestion_UsesEachPlayersStakeWhenAllAnswersAreLocked()
    {
        var question = CreateQuestion();
        question.TypeName = QuestionTypes.StakeAll;
        question.Right.Add("42");
        question.Parameters[QuestionParameterNames.AnswerType] = new StepParameter
        {
            SimpleValue = StepParameterValues.SetAnswerTypeType_Number
        };
        question.Parameters[QuestionParameterNames.AnswerDeviation] = new StepParameter { SimpleValue = "2" };
        await using var game = await StartAsync(new GeneratedPackage(question));
        game.Players[0].Sum = 200;
        game.Players[1].Sum = 300;

        await SelectFirstQuestionAsync(game);
        await AdvanceUntilAsync(game, () => game.HostlessStaker != null);
        Assert.That(game.HostlessStaker, Is.SameAs(game.Players[0]));
        game.HostlessStake = "150";
        game.SubmitHostlessStake.Execute(null);
        Assert.That(game.HostlessStaker, Is.SameAs(game.Players[1]));
        game.HostlessStake = "250";
        game.SubmitHostlessStake.Execute(null);
        await AdvanceUntilAsync(game, () => game.HostlessAnswerer != null);

        Submit(game, "41");
        Assert.That(game.Players[0].Sum, Is.EqualTo(200));
        Assert.That(game.HostlessAnswerer, Is.SameAs(game.Players[1]));
        Submit(game, "37");
        Assert.That(game.Players[0].Sum, Is.EqualTo(350));
        Assert.That(game.Players[1].Sum, Is.EqualTo(50));
    }

    [Test]
    public async Task ImagePoint_UsesTheAuthorsToleranceAndRequiresTheCurrentAnswerer()
    {
        var question = CreateQuestion();
        question.Parameters[QuestionParameterNames.AnswerType] = new StepParameter { SimpleValue = StepParameterValues.SetAnswerTypeType_Point };
        question.Parameters[QuestionParameterNames.AnswerDeviation] = new StepParameter { SimpleValue = "0.07" };
        question.Parameters[QuestionParameterNames.Question].ContentValue!.Insert(0, new ContentItem
        {
            Type = ContentTypes.Image,
            Value = new Uri(Path.Combine(Path.GetTempPath(), "point-test.png")).AbsoluteUri,
            WaitForFinish = false,
        });
        question.Right.Add("0.36,0.49,1.81");
        var buttons = new TestButtonManagerFactory();
        await using var game = await StartAsync(new GeneratedPackage(question), buttons: buttons);
        Assert.That(game.TryConnectPlayer("1", "phone-1"), Is.True);
        Assert.That(game.TryConnectPlayer("2", "phone-2"), Is.True);
        await SelectFirstQuestionAsync(game);
        await WaitUntilAsync(() => game.HostlessCanBuzz);

        game.OnPlayerPressed("1");
        var firstRequest = buttons.PointRequests["phone-1"];
        game.OnPlayerAnswered("1", "0.36,0.49", false);
        Assert.That(game.TrySubmitPoint("phone-2", firstRequest, 0.36, 0.49), Is.False);
        Assert.That(game.TrySubmitPoint("phone-1", firstRequest, double.NaN, 0.49), Is.False);
        Assert.That(game.TrySubmitPoint("phone-1", firstRequest, 0.42, 0.49), Is.True);
        Assert.That(game.Players[0].Sum, Is.EqualTo(-100));

        game.OnPlayerPressed("2");
        var secondRequest = buttons.PointRequests["phone-2"];
        Assert.That(game.TrySubmitPoint("phone-2", firstRequest, 0.36, 0.49), Is.False);
        Assert.That(game.TrySubmitPoint("phone-2", secondRequest, 0.38, 0.50), Is.True);
        Assert.That(game.Players[1].Sum, Is.EqualTo(100));
        Assert.That(buttons.PointRequests, Is.Empty);
    }

    [Test]
    public async Task PointQuestionWithoutCoordinatesOrVision_SkipsWithoutOpeningTheBuzzerOrChargingPoints()
    {
        var question = CreateQuestion();
        question.Parameters[QuestionParameterNames.AnswerType] = new StepParameter { SimpleValue = StepParameterValues.SetAnswerTypeType_Point };
        question.Parameters[QuestionParameterNames.Question].ContentValue!.Insert(0, new ContentItem
        {
            Type = ContentTypes.Image,
            Value = new Uri(Path.Combine(Path.GetTempPath(), "vision-test.png")).AbsoluteUri,
            WaitForFinish = false,
        });

        await using var game = await StartAsync(new GeneratedPackage(question));
        await SelectFirstQuestionAsync(game);
        await WaitUntilAsync(() => game.HostlessAnswerRevealed);
        Assert.That(game.HostlessCanBuzz, Is.False);
        Assert.That(game.HostlessAssessments, Is.Empty);
        Assert.That(game.Players.Select(player => player.Sum), Is.All.EqualTo(0));
    }

    private static async Task<GameViewModel> StartAsync(
        IPackageSource source, bool subtractOnWrong = true, TestButtonManagerFactory? buttons = null, int playerCount = 2)
    {
        var platform = new TestPlatformManager(buttons);
        PlatformManager.Instance = platform;
        var main = new MainViewModel(new AppSettings
        {
            PlayWithoutShowman = true,
            PlayerCount = playerCount,
            UsePlayersKeys = buttons == null ? PlayerKeysModes.None : PlayerKeysModes.WebNew,
            SubstractOnWrong = subtractOnWrong,
            ThinkingTime = 30,
            PlaySounds = false
        }, platform) { PackageSource = source };
        await main.Start.ExecuteAsync(null);
        Assert.That(main.Game, Is.Not.Null);
        return main.Game!;
    }

    [Test]
    public async Task Appeal_ReplacesThePenaltyWithHalfCreditOnce()
    {
        await using var game = await StartAsync(new TestPackageSource());
        await SelectFirstQuestionAsync(game);
        await AdvanceUntilAsync(game, () => game.HostlessCanBuzz);
        var player = game.Players[0];
        Assert.That(game.OnPlayerPressed(player), Is.True);
        Submit(game, "Самый умный");
        Assert.That(player.Sum, Is.EqualTo(-100));
        var assessment = game.HostlessAssessments.Single();

        await AdvanceUntilAsync(game, () => game.HostlessAppealsOpen);
        game.AppealHostlessAnswer.Execute(assessment);
        game.ScoreReviewedAnswer.Execute("half");
        game.AppealHostlessAnswer.Execute(assessment);
        game.ScoreReviewedAnswer.Execute("half");
        Assert.That(player.Sum, Is.EqualTo(50));
        Assert.That(player.Right, Is.EqualTo(1));
        Assert.That(player.Wrong, Is.Zero);
    }

    [Test]
    public async Task LiveAppeal_WaitsForSubmissionAndDoesNotChargeThePenaltyTwice()
    {
        var buttons = new TestButtonManagerFactory();
        await using var game = await StartAsync(new TestPackageSource(), buttons: buttons);
        var first = game.Players[0];
        var second = game.Players[1];
        Assert.That(game.TryConnectPlayer(first.Name, "phone-1"), Is.True);
        Assert.That(game.TryConnectPlayer(second.Name, "phone-2"), Is.True);
        await SelectFirstQuestionAsync(game);
        await WaitUntilAsync(() => game.HostlessCanBuzz);
        game.OnPlayerPressed(first.Name);
        var live = buttons.Appeals["phone-1"];
        Assert.That(live.Players.Single().Answer, Is.Null);
        Assert.That(live.Players.Single().Points, Is.Null);
        Assert.That(buttons.Appeals.ContainsKey("phone-2"), Is.False);
        Assert.That(await game.TryAppealAsync("phone-2", live.Id, ""), Is.Null);
        Assert.That(await game.TryAppealAsync("phone-1", live.Id, ""), Is.Not.Null);
        Assert.That(buttons.Appeals["phone-1"].Claimed, Is.True);
        var review = game.TryAppealAsync("phone-1", live.Id, "1");
        Assert.That(review.IsCompleted, Is.False);
        Assert.That(first.Sum, Is.Zero);
        Assert.That(await game.TryAppealAsync("phone-1", live.Id, "1"), Is.Null);
        var board = (TestWebPresentationController)game.PresentationController;
        Assert.That(board.Commands, Does.Contain($"Appeal: {first.Name}"));

        game.OnPlayerAnswered(first.Name, "Самый умный", false);
        Assert.That(await review.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo("Оценка сохранена"));
        Assert.That(first.Sum, Is.EqualTo(-100));
        Assert.That(first.Wrong, Is.EqualTo(1));
        Assert.That(first.Right, Is.Zero);
        Assert.That(buttons.Appeals, Is.Empty);
        game.OnPlayerPressed(second.Name);
        game.OnPlayerAnswered(second.Name, "Игры разума", false);
        await WaitUntilAsync(() => game.HostlessAppealsOpen);
        var after = buttons.Appeals["phone-2"];
        Assert.That(after.Id, Is.Not.EqualTo(live.Id));
        Assert.That(await game.TryAppealAsync("phone-1", live.Id, "1"), Is.Null);
        Assert.That(await game.TryAppealAsync("phone-2", after.Id, ""), Is.Not.Null);
        Assert.That(await game.TryAppealAsync("phone-1", after.Id, ""), Is.Null);
        Assert.That(await game.TryAppealAsync("phone-2", after.Id, "1"), Is.EqualTo("Оценка изменена: +100"));
        Assert.That(first.Sum, Is.EqualTo(100));
        Assert.That(first.Wrong, Is.Zero);
        Assert.That(first.Right, Is.EqualTo(1));
        Assert.That(second.Sum, Is.EqualTo(100));
    }

    [Test]
    public async Task WebAppeal_ClosesAfterConfiguredIntervalWhileAnswerIsStillVisible()
    {
        var buttons = new TestButtonManagerFactory();
        await using var game = await StartAsync(new TestPackageSource(), buttons: buttons);
        Assert.That(game.Settings.Model.AppealPressSeconds, Is.EqualTo(9));
        game.Settings.Model.AppealPressSeconds = 2;
        var first = game.Players[0];
        Assert.That(game.TryConnectPlayer(first.Name, "phone-1"), Is.True);
        await SelectFirstQuestionAsync(game);
        await WaitUntilAsync(() => game.HostlessCanBuzz);
        game.OnPlayerPressed(first.Name);
        game.OnPlayerAnswered(first.Name, "Игры разума", false);
        await WaitUntilAsync(() => game.HostlessAppealsOpen);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var appeal = buttons.Appeals["phone-1"];
        await WaitUntilAsync(() => !game.HostlessAppealsOpen);
        Assert.That(timer.Elapsed.TotalSeconds, Is.InRange(1.7, 3.5));
        Assert.That(game.HostlessAnswerRevealed, Is.True);
        Assert.That(buttons.Appeals, Is.Empty);
        Assert.That(await game.TryAppealAsync("phone-1", appeal.Id, ""), Is.Null);
        Assert.That(first.Sum, Is.EqualTo(100));
    }

    [Test]
    public async Task ClaimedAppeal_HasSeparateEntryTimeAndWaitsForWebResume()
    {
        var buttons = new TestButtonManagerFactory();
        await using var game = await StartAsync(new TestPackageSource(), buttons: buttons);
        game.Settings.Model.AppealPressSeconds = 2;
        game.Settings.Model.AppealEntrySeconds = 4;
        var player = game.Players[0];
        Assert.That(game.TryConnectPlayer(player.Name, "phone"), Is.True);
        Assert.That(game.TrySetWebPause("unknown", true), Is.False);
        await SelectFirstQuestionAsync(game);
        await WaitUntilAsync(() => game.HostlessCanBuzz);
        game.OnPlayerPressed(player.Name);
        game.OnPlayerAnswered(player.Name, "Игры разума", false);
        await WaitUntilAsync(() => game.HostlessAppealsOpen);
        var window = buttons.Appeals["phone"];
        Assert.That(await game.TryAppealAsync("phone", window.Id, ""), Is.Not.Null);
        Assert.That(game.TrySetWebPause("phone", true), Is.True);
        await Task.Delay(4200);
        Assert.That(game.IsPaused, Is.True);
        Assert.That(game.TrySetWebPause("phone", false), Is.True);
        await Task.Delay(2300);
        Assert.That(await game.TryAppealAsync("phone", window.Id, "1"), Is.EqualTo("Оценка сохранена"));
    }

    [Test]
    public async Task WebAppeal_OnlyParticipantsCanClaimAndConfirmOnce()
    {
        var buttons = new TestButtonManagerFactory();
        await using var game = await StartAsync(new TestPackageSource(), buttons: buttons);
        var first = game.Players[0];
        var second = game.Players[1];
        Assert.That(game.TryConnectPlayer(first.Name, "phone-1"), Is.True);
        Assert.That(game.TryConnectPlayer(second.Name, "phone-2"), Is.True);
        await SelectFirstQuestionAsync(game);
        await WaitUntilAsync(() => game.HostlessCanBuzz);
        Assert.That(await game.TryAppealAsync("phone-2", Guid.NewGuid(), ""), Is.Null);
        game.OnPlayerPressed(first.Name);
        game.OnPlayerAnswered(first.Name, "Игры разума", false);
        await WaitUntilAsync(() => game.HostlessAppealsOpen);
        var window = buttons.Appeals["phone-1"];
        Assert.That(buttons.Appeals.ContainsKey("phone-2"), Is.False);
        Assert.That(await game.TryAppealAsync("unknown", window.Id, ""), Is.Null);
        Assert.That(await game.TryAppealAsync("phone-2", window.Id, ""), Is.Null);
        Assert.That(await game.TryAppealAsync("phone-1", window.Id, "1"), Is.Null);
        Assert.That(await game.TryAppealAsync("phone-1", window.Id, ""), Is.Not.Null);
        Assert.That(await game.TryAppealAsync("phone-1", window.Id, "1,1"), Is.EqualTo("Оценка сохранена"));
        Assert.That(game.HostlessReviewPlayer, Is.Null);
        Assert.That(await game.TryAppealAsync("phone-1", window.Id, "1"), Is.Null);
        Assert.That(first.Sum, Is.EqualTo(100));
    }

    [TestCase("2,3", new[] { -100, 100, 100, -100, -100 })]
    [TestCase("1-5", new[] { 100, 100, 100, 100, 100 })]
    [TestCase("1-3,2,3-5", new[] { 100, 100, 100, 100, 100 })]
    public async Task WebAppeal_GrantsFullCreditOnlyToSelectedPlayers(string numbers, int[] expected)
    {
        var buttons = new TestButtonManagerFactory();
        await using var game = await StartAsync(new TestPackageSource(), buttons: buttons, playerCount: 5);
        for (var index = 0; index < game.Players.Count; index++)
        {
            Assert.That(game.TryConnectPlayer(game.Players[index].Name, $"phone-{index + 1}"), Is.True);
        }

        await SelectFirstQuestionAsync(game);
        foreach (var player in game.Players)
        {
            await WaitUntilAsync(() => game.HostlessCanBuzz);
            game.OnPlayerPressed(player.Name);
            game.OnPlayerAnswered(player.Name, "Самый умный", false);
        }

        await WaitUntilAsync(() => game.HostlessAppealsOpen);
        var window = buttons.Appeals["phone-2"];
        Assert.That(window.Players.Select(player => player.Number), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
        Assert.That(await game.TryAppealAsync("phone-2", window.Id, ""), Is.Not.Null);
        Assert.That(buttons.Appeals.Keys, Is.EquivalentTo(new[] { "phone-2" }));
        Assert.That(await game.TryAppealAsync("phone-3", window.Id, ""), Is.Null);
        Assert.That(await game.TryAppealAsync("phone-3", window.Id, "1-5"), Is.Null);
        foreach (var invalid in new[] { "0", "6", "3-1", "1,,2", "1-2-3", "1,a" })
        {
            Assert.That(await game.TryAppealAsync("phone-2", window.Id, invalid), Does.Contain("Укажите номера"));
        }

        Assert.That(game.Players.Select(player => player.Sum), Is.All.EqualTo(-100));
        Assert.That(await game.TryAppealAsync("phone-2", window.Id, numbers), Is.Not.Null);
        Assert.That(game.Players.Select(player => player.Sum), Is.EqualTo(expected));
        Assert.That(await game.TryAppealAsync("phone-2", window.Id, "1-5"), Is.Null);
        Assert.That(game.Players.Select(player => player.Sum), Is.EqualTo(expected));
    }

    [TestCase("Беймакс", 100)]
    [TestCase("Город героев", 50)]
    [TestCase("Гордо героев", 50)]
    [TestCase("Big Hero 6", 50)]
    public async Task HalfCreditInQuestion_UsesBothPartsOfThePackKey(string answer, int expectedScore)
    {
        var question = CreateQuestion();
        question.Parameters[QuestionParameterNames.Question] = TextContent("Назвать персонажа\nмульт - 0.5");
        question.Parameters[QuestionParameterNames.Answer] = TextContent("Показ эталона");
        question.Right.Add("Беймакс - Город героев");
        await using var game = await StartAsync(new GeneratedPackage(question));
        await SelectFirstQuestionAsync(game);
        await WaitUntilAsync(() => game.HostlessCanBuzz);

        var player = game.Players[0];
        Assert.That(game.OnPlayerPressed(player), Is.True);
        Submit(game, answer);
        await WaitUntilAsync(() => game.HostlessAppealsOpen);

        Assert.That(player.Sum, Is.EqualTo(expectedScore));
        Assert.That(game.HostlessAssessments.Single().Points, Is.EqualTo(expectedScore));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task NoAnswer_ContinuesAfterRevealWithoutReview(bool pressed)
    {
        var question = CreateQuestion();
        question.Parameters[QuestionParameterNames.Answer] = TextContent("Показ эталона");
        await using var game = await StartAsync(new GeneratedPackage(question, CreateQuestion()));
        game.Settings.Model.ThinkingTime = 1;
        game.Settings.Model.ThinkingTime2 = 1;

        await SelectFirstQuestionAsync(game);
        await WaitUntilAsync(() => game.HostlessCanBuzz);
        if (pressed)
        {
            Assert.That(game.OnPlayerPressed(game.Players[0]), Is.True);
        }

        await WaitUntilAsync(() => game.HostlessAnswerRevealed);
        var revealStarted = System.Diagnostics.Stopwatch.StartNew();
        await WaitUntilAsync(() => game.Price == 0, timeoutMs: 10_000);
        Assert.That(revealStarted.Elapsed.TotalSeconds, Is.InRange(7.7, 9.5));
        Assert.That(game.HostlessReviewPlayer, Is.Null);
        Assert.That(game.HostlessAppealsOpen, Is.False);
        Assert.That(game.HostlessAssessments, Is.Empty);
        Assert.That(game.Players[0].Sum, Is.EqualTo(pressed ? -100 : 0));
    }

    private static async Task SelectFirstQuestionAsync(GameViewModel game)
    {
        await AdvanceUntilAsync(game, () => game.PresentationController.SelectionCallback != null);
        game.LocalInfo.SelectQuestion.Execute(game.LocalInfo.RoundInfo[0].Questions[0]);
        await Task.Delay(1800);
    }

    private static async Task AdvanceUntilAsync(GameViewModel game, Func<bool> reachedStage)
    {
        for (var attempt = 0; attempt < 20 && !reachedStage(); attempt++)
        {
            game.Next.Execute(null);
            await Task.Delay(250);
        }

        Assert.That(reachedStage(), Is.True, "The game did not reach the expected stage.");
    }

    private static async Task WaitUntilAsync(Func<bool> reachedStage, int timeoutMs = 8_000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline && !reachedStage())
        {
            await Task.Delay(50);
        }

        Assert.That(reachedStage(), Is.True, "The game did not reach the expected stage automatically.");
    }

    private static void Submit(GameViewModel game, string answer)
    {
        game.HostlessAnswer = answer;
        game.SubmitHostlessAnswer.Execute(null);
    }

    private static Question CreateQuestion()
    {
        var question = new Question { Price = 100 };
        question.Parameters[QuestionParameterNames.Question] = TextContent("Question");
        return question;
    }

    private static StepParameter TextContent(string text) => new()
    {
        Type = StepParameterTypes.Content,
        ContentValue = [new ContentItem { Type = ContentTypes.Text, Value = text }]
    };

    private sealed class GeneratedPackage(params Question[] questions) : IPackageSource
    {
        public string Name => "Test";
        public string Token => "";

        public Task<(string filePath, bool isTemporary)> GetPackageFileAsync(CancellationToken cancellationToken = default)
        {
            var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.siq");
            using var stream = File.Create(path);
            using var document = SIDocument.Create(Name, "Tests", stream);
            var round = new Round { Name = "Round" };
            var theme = new Theme { Name = "Theme" };
            foreach (var question in questions)
            {
                theme.Questions.Add(question);
            }
            round.Themes.Add(theme);
            document.Package.Rounds.Add(round);
            document.Save();
            return Task.FromResult((path, true));
        }
    }
}
