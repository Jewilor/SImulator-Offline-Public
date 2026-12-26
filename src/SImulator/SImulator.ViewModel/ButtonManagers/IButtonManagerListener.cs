using SImulator.ViewModel.Core;
using SImulator.ViewModel.Model;

namespace SImulator.ViewModel.ButtonManagers;

/// <summary>
/// Listens to button managers events and provides player info to button managers.
/// </summary>
public interface IButtonManagerListener
{
    /// <summary>
    /// Button blocking time in milliseconds.
    /// </summary>
    int ButtonBlockTime { get; }

    /// <summary>
    /// Gets game players.
    /// </summary>
    IEnumerable<PlayerInfo> GamePlayers { get; }

    bool OnKeyPressed(GameKey key);

    bool OnPlayerPressed(PlayerInfo player);

    void OnPlayerPressed(string playerName) { }

    void OnPlayerPassed(string playerName) { }
    
    void OnPlayerAdded(string? id, string playerName) { }

    bool TryConnectPlayer(string playerName, string connectionId) => false;

    bool TryDisconnectPlayer(string playerName) => false;

    void OnPlayerAnswered(string playerName, string answer, bool isPreliminary) { }

    void OnPlayerStake(string playerName, int stake) { }

    bool TrySetWebPause(string connectionId, bool paused) => false;

    Task<string?> TryAppealAsync(string connectionId, Guid windowId, string numbers) => Task.FromResult<string?>(null);

    bool TrySelectQuestion(string connectionId, int selectionId, int themeIndex, int questionIndex) => false;

    bool TrySubmitPoint(string connectionId, Guid requestId, double x, double y) => false;
}
