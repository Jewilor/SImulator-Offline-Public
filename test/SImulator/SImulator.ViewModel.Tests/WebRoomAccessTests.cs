using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using SImulator.Implementation.ButtonManagers.WebNew;
using SImulator.ViewModel.Model;
using System.Text;
using System.Text.Json;

namespace SImulator.ViewModel.Tests;

[TestFixture]
public sealed class WebRoomAccessTests
{
    [TestCase(true, " Пароль+Ё ", " Пароль+Ё ", 303)]
    [TestCase(true, " Пароль+Ё ", " пароль+ё ", 401)]
    [TestCase(true, " Пароль+Ё ", "Пароль+Ё", 401)]
    [TestCase(true, "", null, 303)]
    [TestCase(false, "", null, 204)]
    public async Task LoginHonorsRoomSettings(bool required, string password, string? input, int status)
    {
        await using var app = WebApplication.CreateBuilder().Build();
        var room = new WebRoomAccess(80, required, password);
        room.Protect(app);
        app.Run(context => { context.Response.StatusCode = 204; return Task.CompletedTask; });
        var context = new DefaultHttpContext { RequestServices = app.Services };
        var body = Encoding.UTF8.GetBytes("code=" + Uri.EscapeDataString(input ?? room.Code.ToLowerInvariant()));
        context.Request.Method = required ? "POST" : "GET";
        context.Request.Path = required ? "/" : "/sihost";
        context.Request.ContentType = "application/x-www-form-urlencoded";
        context.Request.ContentLength = body.Length;
        context.Request.Body = new MemoryStream(body);
        await ((IApplicationBuilder)app).Build()(context);
        Assert.That(context.Response.StatusCode, Is.EqualTo(status));
        Assert.That(context.Response.Headers.ContainsKey("Set-Cookie"), Is.EqualTo(status == 303));
    }

    [Test]
    public void SettingsPersistWithoutThePassword()
    {
        var settings = new AppSettings { WebPassword = "secret", WebPasswordRequired = false, AppealEntrySeconds = 31 };
        var saved = JsonSerializer.Serialize(settings);
        using var document = JsonDocument.Parse(saved);
        Assert.That(document.RootElement.TryGetProperty(nameof(AppSettings.WebPassword), out _), Is.False);
        var loaded = JsonSerializer.Deserialize<AppSettings>(saved)!;
        Assert.That(loaded.WebPasswordRequired, Is.False);
        Assert.That(loaded.AppealEntrySeconds, Is.EqualTo(31));
        Assert.That(loaded.WebPassword, Is.Empty);
    }
}
