using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.StaticFiles;
using SImulator.ViewModel.ButtonManagers;
using SImulator.ViewModel.Contracts;
using System.Data;
using System.IO;
using SImulator.ViewModel.Model;
using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using Utils;

namespace SImulator.Implementation.ButtonManagers.WebNew;

/// <summary>
/// Provides web-based buttons.
/// </summary>
public sealed class WebManagerNew(WebApplication webApplication, IGameRepository gameRepository, IButtonManagerListener buttonManagerListener,
    ConcurrentDictionary<Guid, string> pointImages, string accessCode)
    : ButtonManagerBase(buttonManagerListener), ICommandExecutor
{
    /// <inheritdoc />
    public override string WebAccessCode => accessCode;

    internal static async Task<WebManagerNew> CreateAsync(AppSettings settings, IButtonManagerListener buttonManagerListener, IPlatformService platformService)
    {
        var port = settings.WebPort;
        var builder = WebApplication.CreateBuilder();

        // Configure the URL for the web application
        builder.WebHost.UseUrls($"http://+:{port}/");
        builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

        builder.Services
            .AddSignalR(options => options.HandshakeTimeout = TimeSpan.FromMinutes(1))
            .AddMessagePackProtocol();

        var gameRepository = new GameRepository(buttonManagerListener, platformService);

        builder.Services.AddSingleton<IGameRepository>(gameRepository);

        var webApplication = builder.Build();
        var roomAccess = new WebRoomAccess(port, settings.WebPasswordRequired, settings.WebPassword);
        roomAccess.Protect(webApplication);
        var pointImages = new ConcurrentDictionary<Guid, string>();
        var contentTypes = new FileExtensionContentTypeProvider();
        contentTypes.Mappings[".avif"] = "image/avif";

        var fileProvider = new PhysicalFileProvider(Path.Combine(AppContext.BaseDirectory, "wwwroot2"));

        webApplication.UseDefaultFiles(new DefaultFilesOptions
            {
                FileProvider = fileProvider,
            })
            .UseStaticFiles(new StaticFileOptions
            {
                FileProvider = fileProvider,
            })
            .UseRouting()
            .UseEndpoints(endpoints => endpoints.MapHub<ButtonHubNew>("/sihost"));

        webApplication.MapGet("/api/v1/info/bots", () => Array.Empty<string>());

        webApplication.MapGet("/hostless-point-image/{id:guid}", (Guid id) =>
        {
            if (!pointImages.TryGetValue(id, out var path) || !File.Exists(path) ||
                !contentTypes.TryGetContentType(path, out var contentType) ||
                !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || contentType == "image/svg+xml")
            {
                return Results.NotFound();
            }

            return Results.File(path, contentType);
        });

        webApplication.MapGet("/api/v1/info/host", () => new
        {
            ContentInfos = new[] { new { } },
            StorageInfos = Array.Empty<object>(),
            SiHosts = new object(),
        });

        await webApplication.StartAsync();

        return new WebManagerNew(webApplication, gameRepository, buttonManagerListener, pointImages, roomAccess.Code);
    }

    public override bool ArePlayersManaged() => true;

    public override bool Start()
    {
        return true;
    }

    public override void Stop()
    {
        
    }

    public override ValueTask DisposeAsync() => webApplication.DisposeAsync();

    public override ICommandExecutor? TryGetCommandExecutor() => this;

    public void OnStage(string stageName)
    {
        gameRepository.StageName = stageName;
        SendMessage("STAGE", stageName);
    }

    private void SendMessageTo(string connectionId, params string[] args)
    {
        var messageText = string.Join("\n", args);
        var message = new Message { IsSystem = true, Sender = "@", Receiver = "*", Text = messageText };
        var context = webApplication.Services.GetRequiredService<IHubContext<ButtonHubNew, IButtonClient>>();
        context.Clients.Client(connectionId).Receive(message);
    }

    private void SendMessage(params string[] args)
    {
        var messageText = string.Join("\n", args);
        var message = new Message { IsSystem = true, Sender = "@", Receiver = "*", Text = messageText };
        var context = webApplication.Services.GetRequiredService<IHubContext<ButtonHubNew, IButtonClient>>();
        context.Clients.Group("1").Receive(message);
    }

    public void AskStake(string connectionId, int maximum) => SendMessageTo(connectionId, "ASK_STAKE", "Stake", "1", maximum.ToString(), "1", "", "");

    public void AskTextAnswer() => SendMessage("ANSWER", "text");

    public void AskTextAnswer(string connectionId) => SendMessageTo(connectionId, "ANSWER", "text");

    public void AskOralAnswer(string connectionId) => SendMessageTo(connectionId, "ORAL_ANSWER");

    public void Cancel() => SendMessage("CANCEL");

    public void Cancel(string connectionId) => SendMessageTo(connectionId, "CANCEL");

    public override void OnPlayersChanged()
    {
        try
        {
            var context = webApplication.Services.GetRequiredService<IHubContext<ButtonHubNew, IButtonClient>>();
            context.Clients.Group(ButtonHubNew.SubscribersGroup).GamePersonsChanged(1, gameRepository.Players);
        }
        catch (ObjectDisposedException)
        {
            // Ignore
        }
    }

    public override void DisconnectPlayerById(string id, string name)
    {
        var context = webApplication.Services.GetRequiredService<IHubContext<ButtonHubNew, IButtonClient>>();
        context.Clients.Client(id).Disconnect();
        gameRepository.BannedNames.Add(name);
    }

    public void AskPressButton() => SendMessage("TRY");

    public void SendPauseState(string connectionId, bool paused) =>
        webApplication.Services.GetRequiredService<IHubContext<ButtonHubNew, IButtonClient>>()
            .Clients.Client(connectionId).PauseState(paused);

    public void SetAppeals(string connectionId, WebAppealWindow? appeals)
    {
        var context = webApplication.Services.GetRequiredService<IHubContext<ButtonHubNew, IButtonClient>>();
        context.Clients.Client(connectionId).HostlessAppeals(JsonSerializer.Serialize(appeals, JsonSerializerOptions.Web));
    }

    public void SetQuestionSelection(string connectionId, WebQuestionSelection? selection)
    {
        var context = webApplication.Services.GetRequiredService<IHubContext<ButtonHubNew, IButtonClient>>();
        context.Clients.Client(connectionId).HostlessQuestionSelection(JsonSerializer.Serialize(selection, JsonSerializerOptions.Web));
    }

    public void AskPointAnswer(string connectionId, Guid requestId, Uri image, string caption)
    {
        if (!image.IsFile)
        {
            return;
        }

        pointImages[requestId] = image.LocalPath;
        SendPointInput(connectionId, JsonSerializer.Serialize(new { id = requestId, image = $"/hostless-point-image/{requestId}", caption }));
    }

    public void ClosePointAnswer(string connectionId, Guid requestId)
    {
        pointImages.TryRemove(requestId, out _);
        SendPointInput(connectionId, "null");
    }

    private void SendPointInput(string connectionId, string payload)
    {
        var context = webApplication.Services.GetRequiredService<IHubContext<ButtonHubNew, IButtonClient>>();
        context.Clients.Client(connectionId).HostlessPointInput(payload);
    }
}

internal sealed class GameRepository(IButtonManagerListener listener, IPlatformService platformService) : IGameRepository
{
    public ConnectionPersonData[] Players => [.. listener.GamePlayers.Select(p => new ConnectionPersonData
        {
            Role = GameRole.Player,
            IsOnline = p.IsConnected,
            Name = p.Name
        })];

    public ICollection<string> BannedNames { get; } = new HashSet<string>();

    public string StageName { get; set; } = "Before";

    public GameInfo? TryGetGameById(int gameId) => new()
    {
        GameID = 1,
        GameName = "SIGame",
        StartTime = DateTime.Now,
        Persons = Players,
        Rules = GameRules.FalseStart
    };

    public Task<bool> TryAddPlayerAsync(string id, string playerName) => UI.ExecuteAsync(
        () => listener.TryConnectPlayer(playerName, id),
        exc => platformService.ShowMessage(exc.Message));

    public Task<bool> TryRemovePlayerAsync(string connectionId, string playerName) => UI.ExecuteAsync(
        () => IsCurrentConnection(connectionId, playerName) && listener.TryDisconnectPlayer(playerName),
        exc => platformService.ShowMessage(exc.Message));

    public void OnPlayerPress(string connectionId, string playerName) => UI.Execute(
        () =>
        {
            if (IsCurrentConnection(connectionId, playerName))
            {
                listener.OnPlayerPressed(playerName);
            }
        },
        exc => platformService.ShowMessage(exc.Message));

    public void OnPlayerAnswer(string connectionId, string playerName, string answer, bool isPreliminary) => UI.Execute(
        () =>
        {
            if (IsCurrentConnection(connectionId, playerName))
            {
                listener.OnPlayerAnswered(playerName, answer, isPreliminary);
            }
        },
        exc => platformService.ShowMessage(exc.Message));

    public void OnPlayerPass(string connectionId, string playerName) => UI.Execute(
        () =>
        {
            if (IsCurrentConnection(connectionId, playerName))
            {
                listener.OnPlayerPassed(playerName);
            }
        },
        exc => platformService.ShowMessage(exc.Message));

    private bool IsCurrentConnection(string connectionId, string playerName) =>
        listener.GamePlayers.Any(player => player.IsConnected && player.Id == connectionId && player.Name == playerName);

    public void OnPlayerStake(string connectionId, string playerName, int stake) => UI.Execute(
        () =>
        {
            if (IsCurrentConnection(connectionId, playerName))
            {
                listener.OnPlayerStake(playerName, stake);
            }
        },
        exc => platformService.ShowMessage(exc.Message));

    public Task<bool> SetWebPauseAsync(string connectionId, bool paused) =>
        UI.ExecuteAsync(() => listener.TrySetWebPause(connectionId, paused),
            exc => platformService.ShowMessage(exc.Message));

    public async Task<bool> TryAppealAsync(string connectionId, Guid windowId, string numbers, Func<string, Task> sendResult)
    {
        var review = await UI.ExecuteAsync(() => listener.TryAppealAsync(connectionId, windowId, numbers),
            exc => platformService.ShowMessage(exc.Message));
        if (review == null || (review.IsCompletedSuccessfully && review.Result == null))
        {
            return false;
        }

        if (numbers.Length > 0)
        {
            _ = SendAppealResultAsync(review, sendResult);
        }

        return true;
    }

    private static async Task SendAppealResultAsync(Task<string?> review, Func<string, Task> sendResult)
    {
        try
        {
            if (await review is { } result)
            {
                await sendResult(result);
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
        }
    }

    public Task<bool> TrySelectQuestionAsync(string connectionId, int selectionId, int themeIndex, int questionIndex) =>
        UI.ExecuteAsync(() => listener.TrySelectQuestion(connectionId, selectionId, themeIndex, questionIndex),
            exc => platformService.ShowMessage(exc.Message));

    public Task<bool> TrySubmitPointAsync(string connectionId, Guid requestId, double x, double y) =>
        UI.ExecuteAsync(() => listener.TrySubmitPoint(connectionId, requestId, x, y), exc => platformService.ShowMessage(exc.Message));
}
