using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using System.Security.Cryptography;
using System.Text;

namespace SImulator.Implementation.ButtonManagers.WebNew;

internal sealed class WebRoomAccess(int port, bool passwordRequired, string password)
{
    private readonly string _cookieName = $"simulator-room-{port}";
    private readonly string _sessionToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public string Code { get; } = !passwordRequired ? "" : password.Length > 0 ? password : Convert.ToHexString(RandomNumberGenerator.GetBytes(5));

    public void Protect(WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            var origin = request.Headers.Origin.ToString();
            if (origin.Length > 0 &&
                !string.Equals(origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            if (!passwordRequired)
            {
                await next(context);
                return;
            }

            var isRoomPage = request.Path == "/" || request.Path == "/index.html";
            if (isRoomPage && HttpMethods.IsPost(request.Method))
            {
                var code = request.HasFormContentType && request.ContentLength is > 0 and <= 4096
                    ? (await request.ReadFormAsync(context.RequestAborted))["code"].ToString()
                    : "";
                context.Response.Headers.CacheControl = "no-store";
                if (!Matches(Code, password.Length == 0 ? code.Trim().ToUpperInvariant() : code))
                {
                    await ShowJoinPageAsync(context, incorrectCode: true);
                    return;
                }

                context.Response.Cookies.Append(_cookieName, _sessionToken, new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Strict,
                    Secure = request.IsHttps,
                    Path = "/",
                });
                context.Response.StatusCode = StatusCodes.Status303SeeOther;
                context.Response.Headers.Location = "/";
                return;
            }

            if (request.Cookies.TryGetValue(_cookieName, out var sessionToken) && Matches(_sessionToken, sessionToken))
            {
                context.Response.Headers.XContentTypeOptions = "nosniff";
                context.Response.Headers.CacheControl = "no-store";
                await next(context);
                return;
            }

            if (isRoomPage && HttpMethods.IsGet(request.Method))
            {
                await ShowJoinPageAsync(context, incorrectCode: false);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        });
    }

    private static bool Matches(string expected, string actual) =>
        actual.Length == expected.Length &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(actual), Encoding.UTF8.GetBytes(expected));

    private static async Task ShowJoinPageAsync(HttpContext context, bool incorrectCode)
    {
        var russian = context.Request.Headers.AcceptLanguage.ToString().StartsWith("ru", StringComparison.OrdinalIgnoreCase);
        var title = russian ? "Вход в SImulator" : "Join SImulator";
        var codeLabel = russian ? "Код входа с экрана организатора" : "Room code shown on the organizer’s screen";
        var submit = russian ? "Продолжить" : "Continue";
        var error = incorrectCode
            ? russian ? "<p role=\"alert\">Неверный код входа.</p>" : "<p role=\"alert\">Incorrect room code.</p>"
            : "";
        context.Response.StatusCode = incorrectCode ? StatusCodes.Status401Unauthorized : StatusCodes.Status200OK;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
        await context.Response.WriteAsync($"""
            <!doctype html>
            <html lang="{(russian ? "ru" : "en")}">
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{title}</title>
            <h1>{title}</h1>
            {error}
            <form method="post" action="/">
                <p><label for="code">{codeLabel}</label></p>
                <input id="code" name="code" type="password" maxlength="256" required autocomplete="off" autocapitalize="none" spellcheck="false">
                <button>{submit}</button>
            </form>
            </html>
            """, context.RequestAborted);
    }
}
