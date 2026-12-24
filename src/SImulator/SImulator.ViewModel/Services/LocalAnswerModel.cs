using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Encodings.Web;
using SImulator.ViewModel.Model;

namespace SImulator.ViewModel.Services;

internal sealed class LocalAnswerModel : IDisposable
{
    private static readonly JsonSerializerOptions ModelInputJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly HttpClient _client = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
    private Process? _process;
    private Prompts _prompts = null!;
    internal string? LastFailure { get; private set; }
    internal bool SupportsImages { get; private set; }

    internal async Task<bool> StartAsync(CancellationToken cancellationToken)
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "answer-model");
        var executable = Path.Combine(directory, "llama-server.exe");
        var weights = Path.Combine(directory, "qwen.gguf");
        var projector = Path.Combine(directory, "mmproj.gguf");
        SupportsImages = File.Exists(projector);

        if (!File.Exists(executable) || !File.Exists(weights))
        {
            LastFailure = "answer-model/llama-server.exe or answer-model/qwen.gguf is missing.";
            return false;
        }

        try
        {
            var promptPath = Path.Combine(directory, "prompts.json");
            await using var stream = File.OpenRead(promptPath);
            var prompts = await JsonSerializer.DeserializeAsync<Prompts>(stream, JsonSerializerOptions.Web, cancellationToken);
            if (prompts == null || string.IsNullOrWhiteSpace(prompts.GradeAnswer) ||
                string.IsNullOrWhiteSpace(prompts.GradeNamedAnswer) || string.IsNullOrWhiteSpace(prompts.LocateImage) ||
                string.IsNullOrWhiteSpace(prompts.ConfirmRegion) ||
                (prompts.GradeTrackAnswer != null && string.IsNullOrWhiteSpace(prompts.GradeTrackAnswer)))
            {
                LastFailure = "answer-model/prompts.json contains a missing or empty prompt.";
                return false;
            }

            _prompts = prompts;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            LastFailure = $"Could not load answer-model/prompts.json: {exception.Message}";
            return false;
        }

        using var portSelector = new TcpListener(IPAddress.Loopback, 0);
        portSelector.Start();
        var port = ((IPEndPoint)portSelector.LocalEndpoint).Port;
        portSelector.Stop();
        _client.BaseAddress = new Uri($"http://127.0.0.1:{port}/");
        var apiKey = Guid.NewGuid().ToString("N");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var startInfo = new ProcessStartInfo(executable)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var arg in new[]
        {
            "-m", weights, "--host", "127.0.0.1", "--port", port.ToString(), "-c", SupportsImages ? "6144" : "4096",
            "--parallel", "1", "--device", "none", "--n-gpu-layers", "0", "--no-ui", "--jinja", "--no-warmup",
            "--api-key", apiKey
        })
        {
            startInfo.ArgumentList.Add(arg);
        }

        if (SupportsImages)
        {
            startInfo.ArgumentList.Add("--mmproj");
            startInfo.ArgumentList.Add(projector);
            startInfo.ArgumentList.Add("--no-mmproj-offload");
            startInfo.ArgumentList.Add("--image-max-tokens");
            startInfo.ArgumentList.Add("1536");
        }

        _process = Process.Start(startInfo);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));

        try
        {
            while (_process is { HasExited: false })
            {
                try
                {
                    using var response = await _client.GetAsync("health", timeout.Token);

                    if (response.IsSuccessStatusCode)
                    {
                        return true;
                    }
                }
                catch (HttpRequestException)
                {
                    // The server can take a moment to begin listening.
                }

                await Task.Delay(250, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LastFailure = "llama-server did not become ready within 90 seconds.";
            return false;
        }

        LastFailure = _process == null ? "llama-server did not start." : $"llama-server exited (0x{_process.ExitCode:X8}).";
        return false;
    }

    internal async Task<PointRegion?> LocateAsync(Uri image, string instruction, CancellationToken cancellationToken)
    {
        LastFailure = null;
        if (!SupportsImages || !image.IsFile || string.IsNullOrWhiteSpace(instruction))
        {
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));

        try
        {
            var file = new FileInfo(image.LocalPath);
            if (!file.Exists || file.Length is <= 0 or > 16 * 1024 * 1024)
            {
                return null;
            }

            var contentType = file.Extension.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".avif" => "image/avif",
                ".bmp" => "image/bmp",
                ".gif" => "image/gif",
                _ => null
            };

            if (contentType == null)
            {
                return null;
            }

            var bytes = await File.ReadAllBytesAsync(file.FullName, timeout.Token);
            using var result = await AnalyzeImageAsync(
                bytes, contentType, instruction,
                _prompts.LocateImage,
                "bbox_2d", new { type = "array", items = new { type = "integer" }, maxItems = 4 }, timeout.Token);
            var box = result.RootElement.GetProperty("bbox_2d").EnumerateArray().Select(value => value.GetInt32()).ToArray();
            if (box.Length != 4 || box.Any(value => value is < 0 or > 1000) ||
                box[0] >= box[2] || box[1] >= box[3] || (box[2] - box[0]) * (box[3] - box[1]) >= 850_000)
            {
                return null;
            }

            return new PointRegion(box[0] / 1000d, box[1] / 1000d, box[2] / 1000d, box[3] / 1000d);
        }
        catch (Exception exc) when (exc is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException
            or InvalidOperationException or ArgumentException or IndexOutOfRangeException or IOException or UnauthorizedAccessException or FormatException)
        {
            LastFailure = exc is OperationCanceledException ? "Local image analysis timed out or was cancelled." : exc.Message;
            return null;
        }
    }

    internal async Task<bool> ConfirmRegionAsync(byte[] crop, string instruction, CancellationToken cancellationToken)
    {
        try
        {
            using var result = await AnalyzeImageAsync(
                crop, "image/png", instruction,
                _prompts.ConfirmRegion,
                "confirmed", new { type = "boolean" }, cancellationToken);
            return result.RootElement.GetProperty("confirmed").GetBoolean();
        }
        catch (Exception exc) when (exc is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException
            or InvalidOperationException or ArgumentException or IndexOutOfRangeException)
        {
            LastFailure = exc is OperationCanceledException ? "Local image verification timed out or was cancelled." : exc.Message;
            return false;
        }
    }

    private async Task<JsonDocument> AnalyzeImageAsync(
        byte[] image, string contentType, string instruction, string prompt, string key, object field, CancellationToken cancellationToken)
    {
        using var response = await _client.PostAsJsonAsync("v1/chat/completions", new
        {
            messages = new object[]
            {
                new { role = "system", content = prompt },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "image_url", image_url = new { url = $"data:{contentType};base64,{Convert.ToBase64String(image)}" } },
                        new { type = "text", text = JsonSerializer.Serialize(new { clue = instruction }, ModelInputJson) }
                    }
                }
            },
            temperature = 0,
            max_tokens = 80,
            response_format = new
            {
                type = "json_object",
                schema = new
                {
                    type = "object",
                    properties = new Dictionary<string, object> { [key] = field },
                    required = new[] { key },
                    additionalProperties = false
                }
            }
        }, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await ReadModelResultAsync(response, cancellationToken);
    }

    private static async Task<JsonDocument> ReadModelResultAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        using var envelope = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return JsonDocument.Parse(envelope.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!);
    }

    // Null means the model could not establish a verdict.
    internal async Task<decimal?> GradeAsync(
        string question, string[] right, string[] wrong, string notes, string? rubric, string answer, CancellationToken cancellationToken,
        bool isAppeal = false, string[]? partial = null, bool isTrack = false)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        LastFailure = null;

        try
        {
            var halfAllowed = rubric != null || partial?.Length > 0;
            var prompt = isTrack ? _prompts.GradeTrackAnswer ?? _prompts.GradeAnswer : _prompts.GradeAnswer;
            if (partial?.Length > 0)
            {
                prompt = _prompts.GradeNamedAnswer;
            }

            var verdicts = halfAllowed ? new[] { "correct", "half", "wrong", "review" } : ["correct", "wrong", "review"];
            var input = JsonSerializer.Serialize(new { question, right, wrong, notes, rubric, answer, isAppeal, partial }, ModelInputJson);
            using var response = await _client.PostAsJsonAsync("v1/chat/completions", new
            {
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = prompt
                    },
                    new { role = "user", content = input }
                },
                temperature = 0,
                max_tokens = 32,
                reasoning_effort = "none",
                chat_template_kwargs = new { enable_thinking = false },
                response_format = new
                {
                    type = "json_object",
                    schema = new
                    {
                        type = "object",
                        properties = new { verdict = new { type = "string", @enum = verdicts } },
                        required = new[] { "verdict" },
                        additionalProperties = false
                    }
                }
            }, timeout.Token);
            response.EnsureSuccessStatusCode();
            using var result = await ReadModelResultAsync(response, timeout.Token);

            return result.RootElement.GetProperty("verdict").GetString() switch
            {
                "correct" => 1m,
                "half" when halfAllowed => 0.5m,
                "wrong" => -1m,
                _ => null
            };
        }
        catch (Exception exc) when (exc is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException or IndexOutOfRangeException)
        {
            LastFailure = exc is OperationCanceledException ? "Local answer check timed out or was cancelled." : exc.Message;
            return null;
        }
    }

    public void Dispose()
    {
        _client.Dispose();

        if (_process is { } process)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The server already exited.
            }

            process.Dispose();
        }
    }

    private sealed record Prompts(
        string GradeAnswer, string GradeNamedAnswer, string LocateImage, string ConfirmRegion, string? GradeTrackAnswer);
}
