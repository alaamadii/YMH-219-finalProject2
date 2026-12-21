using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ProjectBrain.Application.AI;

namespace ProjectBrain.Infrastructure.AI;

/// <summary>Optional OpenAI Responses API enhancement. The offline draft remains the source of truth.</summary>
public sealed class OpenAiPromptEnhancer : IAiPromptEnhancer
{
    public static readonly Uri ResponsesEndpoint = new("https://api.openai.com/v1/responses");

    private const int MaximumInputCharacters = 100_000;
    private const int MaximumModelCharacters = 200;
    private const int MaximumAttempts = 3;
    private static readonly TimeSpan MaximumRetryDelay = TimeSpan.FromSeconds(10);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly IAiCredentialStore _credentialStore;
    private readonly TimeSpan _requestTimeout;

    public OpenAiPromptEnhancer(
        HttpClient httpClient,
        IAiCredentialStore credentialStore,
        TimeSpan? requestTimeout = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
        _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(30);
        if (_requestTimeout <= TimeSpan.Zero || _requestTimeout > TimeSpan.FromMinutes(2))
            throw new ArgumentOutOfRangeException(nameof(requestTimeout));
    }

    public async Task<AiPromptEnhancementResult> EnhanceAsync(
        AiPromptEnhancementRequest request,
        CancellationToken cancellationToken = default)
    {
        Validate(request);
        cancellationToken.ThrowIfCancellationRequested();

        var apiKey = await _credentialStore.ReadAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new AiPromptEnhancementException(
                AiPromptEnhancementFailure.MissingCredential,
                "OpenAI enhancement is not configured. The local draft was preserved.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_requestTimeout);

        try
        {
            return await SendWithBoundedRetryAsync(request, apiKey, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiPromptEnhancementException(
                AiPromptEnhancementFailure.Timeout,
                "OpenAI enhancement timed out. The local draft was preserved.");
        }
        catch (HttpRequestException exception)
        {
            throw new AiPromptEnhancementException(
                AiPromptEnhancementFailure.ProviderUnavailable,
                "OpenAI enhancement could not connect. The local draft was preserved.",
                exception);
        }
    }

    private async Task<AiPromptEnhancementResult> SendWithBoundedRetryAsync(
        AiPromptEnhancementRequest request,
        string apiKey,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaximumAttempts; attempt++)
        {
            using var message = CreateRequest(request, apiKey);
            using var response = await _httpClient.SendAsync(
                message,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.IsSuccessStatusCode)
                return await ParseResponseAsync(response, request.Model, cancellationToken);

            var retryable = response.StatusCode == HttpStatusCode.TooManyRequests ||
                (int)response.StatusCode >= 500;
            if (retryable && attempt + 1 < MaximumAttempts)
            {
                await Task.Delay(GetRetryDelay(response, attempt), cancellationToken);
                continue;
            }

            throw CreateProviderException(response.StatusCode);
        }

        throw new InvalidOperationException("The bounded retry loop ended unexpectedly.");
    }

    private static HttpRequestMessage CreateRequest(AiPromptEnhancementRequest request, string apiKey)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, ResponsesEndpoint);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        message.Content = JsonContent.Create(new
        {
            model = request.Model.Trim(),
            instructions = request.ProjectQuestion ? AiPromptEnhancementRequest.AssistantInstruction : "Improve the supplied software-engineering prompt without inventing project facts. Preserve requirements, source labels, constraints, and the statement that this is an unexecuted draft. Return only the improved prompt.",
            input = request.Draft.Content,
            max_output_tokens = request.MaxOutputTokens,
            store = false
        }, options: JsonOptions);
        return message;
    }

    private static async Task<AiPromptEnhancementResult> ParseResponseAsync(
        HttpResponseMessage response,
        string requestedModel,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = document.RootElement;
            var responseId = RequiredString(root, "id");
            var model = OptionalString(root, "model") ?? requestedModel.Trim();
            var status = OptionalString(root, "status");
            if (!string.Equals(status, "completed", StringComparison.Ordinal))
                throw InvalidResponse();

            if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
                throw InvalidResponse();

            var text = new List<string>();
            foreach (var item in output.EnumerateArray())
            {
                if (!string.Equals(OptionalString(item, "type"), "message", StringComparison.Ordinal) ||
                    !item.TryGetProperty("content", out var content) ||
                    content.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var part in content.EnumerateArray())
                {
                    if (string.Equals(OptionalString(part, "type"), "output_text", StringComparison.Ordinal) &&
                        part.TryGetProperty("text", out var value) &&
                        value.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(value.GetString()))
                        text.Add(value.GetString()!);
                }
            }

            var enhanced = string.Join(Environment.NewLine, text).Trim();
            if (enhanced.Length == 0 || enhanced.Length > MaximumInputCharacters)
                throw InvalidResponse();

            return new AiPromptEnhancementResult(enhanced, "OpenAI", model, responseId);
        }
        catch (JsonException exception)
        {
            throw new AiPromptEnhancementException(
                AiPromptEnhancementFailure.InvalidResponse,
                "OpenAI returned an unreadable response. The local draft was preserved.",
                exception);
        }
    }

    private static void Validate(AiPromptEnhancementRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Draft);
        if (!request.ContextApproved)
            throw new AiPromptEnhancementException(
                AiPromptEnhancementFailure.ApprovalRequired,
                "Review and approve the displayed context before sending it to OpenAI.");
        if (request.Draft.RequiresReview)
            throw new AiPromptEnhancementException(
                AiPromptEnhancementFailure.SecretReviewRequired,
                "Resolve the local secret-risk findings before sending context to OpenAI.");
        if (string.IsNullOrWhiteSpace(request.Draft.Content) ||
            request.Draft.Content.Length > MaximumInputCharacters)
            throw new ArgumentException("The local draft must contain 1 to 100,000 characters.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Model) || request.Model.Trim().Length > MaximumModelCharacters)
            throw new ArgumentException("The model identifier must contain 1 to 200 characters.", nameof(request));
        if (request.MaxOutputTokens is < 64 or > 10_000)
            throw new ArgumentOutOfRangeException(nameof(request), "Output tokens must be between 64 and 10,000.");
    }

    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        var delay = retryAfter?.Delta;
        if (delay is null && retryAfter?.Date is { } retryDate)
            delay = retryDate - DateTimeOffset.UtcNow;
        delay ??= TimeSpan.FromMilliseconds(250 * (1 << attempt));
        return delay.Value < TimeSpan.Zero
            ? TimeSpan.Zero
            : delay.Value > MaximumRetryDelay ? MaximumRetryDelay : delay.Value;
    }

    private static AiPromptEnhancementException CreateProviderException(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new(
            AiPromptEnhancementFailure.Authentication,
            "OpenAI rejected the credential. The local draft was preserved."),
        HttpStatusCode.TooManyRequests => new(
            AiPromptEnhancementFailure.RateLimited,
            "OpenAI is rate limiting requests. Try again later; the local draft was preserved."),
        _ => new(
            AiPromptEnhancementFailure.ProviderUnavailable,
            "OpenAI enhancement is temporarily unavailable. The local draft was preserved.")
    };

    private static string RequiredString(JsonElement element, string propertyName) =>
        OptionalString(element, propertyName) ?? throw InvalidResponse();

    private static string? OptionalString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static AiPromptEnhancementException InvalidResponse() => new(
        AiPromptEnhancementFailure.InvalidResponse,
        "OpenAI returned an incomplete response. The local draft was preserved.");
}
