using SImulator.ViewModel.ButtonManagers;

using SImulator.ViewModel.Contracts;
using SImulator.ViewModel.Core;
using SImulator.ViewModel.Model;
using System.Collections.Concurrent;

namespace SImulator.ViewModel.Tests;

internal sealed class TestButtonManagerFactory : ButtonManagerFactory
{
    public ConcurrentDictionary<string, WebQuestionSelection> Selections { get; } = new();
    public ConcurrentDictionary<string, Guid> PointRequests { get; } = new();
    public ConcurrentDictionary<string, WebAppealWindow> Appeals { get; } = new();

    public override Task<IButtonManager?> CreateAsync(AppSettings settings, IButtonManagerListener listener, IPlatformService platform) =>
        settings.UsePlayersKeys == PlayerKeysModes.WebNew
            ? Task.FromResult<IButtonManager?>(new TestWebButtons(listener, Selections, PointRequests, Appeals))
            : base.CreateAsync(settings, listener, platform);

    private sealed class TestWebButtons(IButtonManagerListener listener, ConcurrentDictionary<string, WebQuestionSelection> selections,
        ConcurrentDictionary<string, Guid> pointRequests, ConcurrentDictionary<string, WebAppealWindow> appeals)
        : ButtonManagerBase(listener), ICommandExecutor
    {
        public override bool ArePlayersManaged() => true;
        public override bool Start() => true;
        public override void Stop() { }
        public override ICommandExecutor TryGetCommandExecutor() => this;
        public void OnStage(string stageName) { }
        public void AskStake(string connectionId, int maximum) { }
        public void AskTextAnswer() { }
        public void AskTextAnswer(string connectionId) { }
        public void AskOralAnswer(string connectionId) { }
        public void Cancel() { }
        public void Cancel(string connectionId) { }
        public void AskPressButton() { }
        public void SetAppeals(string connectionId, WebAppealWindow? window)
        {
            if (window == null)
            {
                appeals.TryRemove(connectionId, out _);
            }
            else
            {
                appeals[connectionId] = window;
            }
        }
        public void AskPointAnswer(string connectionId, Guid requestId, Uri image, string caption) => pointRequests[connectionId] = requestId;
        public void ClosePointAnswer(string connectionId, Guid requestId) => pointRequests.TryRemove(connectionId, out _);

        public void SetQuestionSelection(string connectionId, WebQuestionSelection? selection)
        {
            if (selection == null)
            {
                selections.TryRemove(connectionId, out _);
            }
            else
            {
                selections[connectionId] = selection;
            }
        }
    }
}
