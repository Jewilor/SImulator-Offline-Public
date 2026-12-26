using Microsoft.AspNetCore.SignalR;

namespace SImulator.Implementation.ButtonManagers.WebNew;

/// <summary>
/// Provides a SignalR Hub for web clients.
/// </summary>
public sealed class ButtonHubNew(IGameRepository gameRepository, IHubContext<ButtonHubNew, IButtonClient> hubContext) : Hub<IButtonClient>
{
    internal const string SubscribersGroup = "#subscribers";

    public async Task<GameInfo?> TryGetGameInfo(int gameId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, SubscribersGroup, Context.ConnectionAborted);
        return gameRepository.TryGetGameById(gameId);
    }

    public async Task<JoinGame2Result> JoinGame2(JoinGameRequest2 request)
    {
        if (request.Role != GameRole.Player || Context.Items.ContainsKey("userName") ||
            string.IsNullOrWhiteSpace(request.UserName) || request.UserName.Length > 64 ||
            request.UserName.Any(char.IsControl))
        {
            return JoinGame2Result.InvalidRole;
        }

        var info = gameRepository.TryGetGameById(request.GameId);

        if (info == null)
        {
            return JoinGame2Result.GameNotFound;
        }

        if (gameRepository.BannedNames.Contains(request.UserName))
        {
            return JoinGame2Result.Forbidden;
        }

        if (!(await gameRepository.TryAddPlayerAsync(Context.ConnectionId, request.UserName)))
        {
            return JoinGame2Result.InvalidRole;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, request.GameId.ToString(), Context.ConnectionAborted);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, SubscribersGroup, Context.ConnectionAborted);
        await Clients.Group(SubscribersGroup).GamePersonsChanged(request.GameId, gameRepository.Players);

        // Add connection
        Context.Items["userName"] = request.UserName;

        return JoinGame2Result.Success;
    }

    public void SendMessage(Message m)
    {
        if (m?.Text is not string text || !Context.Items.TryGetValue("userName", out var name) ||
            name is not string playerName)
        {
            return;
        }

        var args = text.Split('\n');
        switch (args[0])
        {
            case "ANSWER":
                if (args.Length < 2)
                {
                    return;
                }

                var answer = args[1];
                gameRepository.OnPlayerAnswer(Context.ConnectionId, playerName, answer, false);
                break;

            case "ANSWER_VERSION":
                if (args.Length < 2)
                {
                    return;
                }

                var answerVersion = args[1];
                gameRepository.OnPlayerAnswer(Context.ConnectionId, playerName, answerVersion, true);
                break;

            case "I":
                gameRepository.OnPlayerPress(Context.ConnectionId, playerName);
                break;

            case "INFO":
                SendMessageTo("INFO2", "1", "", "+", "+", "+", "+", playerName, "+", "+", "+", "+");
                SendMessageTo("STAGE_INFO", gameRepository.StageName, "", "-1");
                break;

            case "PASS":
                gameRepository.OnPlayerPass(Context.ConnectionId, playerName);
                break;

            case "SET_STAKE":
                if (args.Length < 3 || !int.TryParse(args[2], out var stake))
                {
                    return;
                }

                gameRepository.OnPlayerStake(Context.ConnectionId, playerName, stake);
                break;

            default:
                break;
        }
    }

    private void SendMessageTo(params string[] args)
    {
        var messageText = string.Join("\n", args);
        var message = new Message { IsSystem = true, Sender = "@", Receiver = "*", Text = messageText };
        Clients.Caller.Receive(message);
    }

    public Task<bool> SetWebPause(bool paused) => Context.Items.ContainsKey("userName")
        ? gameRepository.SetWebPauseAsync(Context.ConnectionId, paused)
        : Task.FromResult(false);

    public Task<bool> RequestAppeal(string request)
    {
        if (!Context.Items.ContainsKey("userName") || request is not { Length: > 0 and <= 300 })
        {
            return Task.FromResult(false);
        }

        var parts = request.Split(':', 2);
        return parts.Length == 2 && System.Guid.TryParse(parts[0], out var id)
            ? gameRepository.TryAppealAsync(Context.ConnectionId, id, parts[1], hubContext.Clients.Client(Context.ConnectionId).HostlessAppealResult)
            : Task.FromResult(false);
    }

    public Task<bool> SelectHostlessQuestion(int selectionId, int themeIndex, int questionIndex) =>
        Context.Items.ContainsKey("userName")
            ? gameRepository.TrySelectQuestionAsync(Context.ConnectionId, selectionId, themeIndex, questionIndex)
            : Task.FromResult(false);

    public Task<bool> SubmitHostlessPoint(string requestId, double x, double y) =>
        Context.Items.ContainsKey("userName") && System.Guid.TryParse(requestId, out var id)
            ? gameRepository.TrySubmitPointAsync(Context.ConnectionId, id, x, y)
            : Task.FromResult(false);

    public async Task LeaveGame()
    {
        var gameId = 1;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameId.ToString());
        var info = gameRepository.TryGetGameById(gameId);

        if (info == null)
        {
            return;
        }

        // Remove connection
        if (Context.Items.Remove("userName", out var name) && name is string playerName)
        {
            if (await gameRepository.TryRemovePlayerAsync(Context.ConnectionId, playerName))
            {
                await Clients.Group(SubscribersGroup).GamePersonsChanged(gameId, gameRepository.Players);
            }
        }
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        try
        {
            await LeaveGame();
            await base.OnDisconnectedAsync(exception);
        }
        catch (Exception exc)
        {
            Console.WriteLine(exc.ToString());
        }
    }
}
