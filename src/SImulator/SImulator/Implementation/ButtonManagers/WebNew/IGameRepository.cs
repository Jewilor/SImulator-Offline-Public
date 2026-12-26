using System.Collections.Generic;
using System.Threading.Tasks;
using System;

namespace SImulator.Implementation.ButtonManagers.WebNew;

public interface IGameRepository
{
    ICollection<string> BannedNames { get; }

    ConnectionPersonData[] Players { get; }

    string StageName { get; set; }

    Task<bool> TryAddPlayerAsync(string id, string userName);

    Task<bool> TryRemovePlayerAsync(string connectionId, string playerName);

    GameInfo? TryGetGameById(int gameId);

    void OnPlayerPress(string connectionId, string playerName);

    void OnPlayerAnswer(string connectionId, string playerName, string answer, bool isPreliminary);

    void OnPlayerPass(string connectionId, string playerName);

    void OnPlayerStake(string connectionId, string playerName, int stake);

    Task<bool> SetWebPauseAsync(string connectionId, bool paused);

    Task<bool> TryAppealAsync(string connectionId, Guid windowId, string numbers, Func<string, Task> sendResult);

    Task<bool> TrySelectQuestionAsync(string connectionId, int selectionId, int themeIndex, int questionIndex);

    Task<bool> TrySubmitPointAsync(string connectionId, Guid requestId, double x, double y);
}
