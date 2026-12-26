namespace SImulator.ViewModel.Contracts;

public interface ICommandExecutor
{
    void OnStage(string stageName);

    void AskStake(string connectionId, int maximum);

    void AskTextAnswer();

    void AskTextAnswer(string connectionId);

    void AskOralAnswer(string connectionId);

    void Cancel();

    void Cancel(string connectionId);

    void AskPressButton();

    void SendPauseState(string connectionId, bool paused) { }

    void SetAppeals(string connectionId, WebAppealWindow? appeals) { }

    void SetQuestionSelection(string connectionId, WebQuestionSelection? selection) { }

    void AskPointAnswer(string connectionId, Guid requestId, Uri image, string caption) { }

    void ClosePointAnswer(string connectionId, Guid requestId) { }
}

public sealed record WebAppealWindow(Guid Id, bool Revealed, bool Claimed, WebAppeal[] Players);

public sealed record WebAppeal(int Number, string Name, string? Answer, int? Points);

public sealed record WebQuestionSelection(int Id, WebQuestionTheme[] Themes);

public sealed record WebQuestionTheme(string Name, int?[] Prices);
