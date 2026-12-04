using System.Net;
using System.Text;
using ProjectBrain.Application.AI;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Infrastructure.AI;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class OpenAiPromptEnhancerTests
{
    [Fact]
    public async Task EnhanceAsync_SendsOnlyApprovedDraftWithNonRetentionAndParsesOutput()
    {
        string? body = null;
        string? authorization = null;
        var handler = new DelegateHandler(async (request, cancellationToken) =>
        {
            body = await request.Content!.ReadAsStringAsync(cancellationToken);
            authorization = request.Headers.Authorization?.ToString();
            return JsonResponse("""
                {
                  "id": "resp_test",
                  "status": "completed",
                  "model": "test-model-2026",
                  "output": [
                    {
                      "type": "message",
                      "content": [
                        { "type": "output_text", "text": "Improved prompt" }
                      ]
                    }
                  ]
                }
                """);
        });
        using var client = new HttpClient(handler);
        var enhancer = new OpenAiPromptEnhancer(client, new FakeCredentialStore("sk-fake-unit-test-key"));

        var result = await enhancer.EnhanceAsync(Request());

        Assert.Equal("Improved prompt", result.Content);
        Assert.Equal("OpenAI", result.Provider);
        Assert.Equal("test-model-2026", result.Model);
        Assert.Equal("resp_test", result.ResponseId);
        Assert.Equal("Bearer sk-fake-unit-test-key", authorization);
        Assert.NotNull(body);
        Assert.Contains("\"store\":false", body, StringComparison.Ordinal);
        Assert.Contains("\"input\":\"Local draft\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("sk-fake-unit-test-key", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EnhanceAsync_RequiresExplicitApprovalBeforeReadingCredentialOrCallingProvider()
    {
        var store = new FakeCredentialStore("unused");
        var handler = new DelegateHandler((_, _) => throw new InvalidOperationException("HTTP must not be called."));
        using var client = new HttpClient(handler);
        var enhancer = new OpenAiPromptEnhancer(client, store);

        var exception = await Assert.ThrowsAsync<AiPromptEnhancementException>(
            () => enhancer.EnhanceAsync(Request() with { ContextApproved = false }));

        Assert.Equal(AiPromptEnhancementFailure.ApprovalRequired, exception.Failure);
        Assert.Equal(0, store.ReadCount);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task EnhanceAsync_BlocksDraftWithSecretRiskBeforeAnyNetworkCall()
    {
        var store = new FakeCredentialStore("unused");
        var handler = new DelegateHandler((_, _) => throw new InvalidOperationException("HTTP must not be called."));
        using var client = new HttpClient(handler);
        var enhancer = new OpenAiPromptEnhancer(client, store);
        var riskyDraft = new PromptDraft(
            "Redacted draft",
            [new SecretRiskFinding("Credential assignment", "context")]);

        var exception = await Assert.ThrowsAsync<AiPromptEnhancementException>(() =>
            enhancer.EnhanceAsync(new AiPromptEnhancementRequest(riskyDraft, "test-model", true)));

        Assert.Equal(AiPromptEnhancementFailure.SecretReviewRequired, exception.Failure);
        Assert.Equal(0, store.ReadCount);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task EnhanceAsync_MissingCredentialPreservesLocalDraftWithoutNetworkCall()
    {
        var handler = new DelegateHandler((_, _) => throw new InvalidOperationException("HTTP must not be called."));
        using var client = new HttpClient(handler);
        var enhancer = new OpenAiPromptEnhancer(client, new FakeCredentialStore(null));

        var exception = await Assert.ThrowsAsync<AiPromptEnhancementException>(
            () => enhancer.EnhanceAsync(Request()));

        Assert.Equal(AiPromptEnhancementFailure.MissingCredential, exception.Failure);
        Assert.Contains("preserved", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task EnhanceAsync_RetriesRateLimitWithinBoundThenSucceeds()
    {
        var responses = 0;
        var handler = new DelegateHandler((_, _) => Task.FromResult(
            handlerCallResponse()));
        using var client = new HttpClient(handler);
        var enhancer = new OpenAiPromptEnhancer(client, new FakeCredentialStore("fake"));

        var result = await enhancer.EnhanceAsync(Request());

        Assert.Equal("After retry", result.Content);
        Assert.Equal(2, handler.CallCount);

        HttpResponseMessage handlerCallResponse()
        {
            responses++;
            if (responses == 1)
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero);
                return limited;
            }
            return JsonResponse("""
                {"id":"resp_retry","status":"completed","model":"test-model","output":[{"type":"message","content":[{"type":"output_text","text":"After retry"}]}]}
                """);
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, AiPromptEnhancementFailure.Authentication)]
    [InlineData(HttpStatusCode.TooManyRequests, AiPromptEnhancementFailure.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, AiPromptEnhancementFailure.ProviderUnavailable)]
    public async Task EnhanceAsync_ReturnsSafeTypedProviderFailures(
        HttpStatusCode status,
        AiPromptEnhancementFailure expected)
    {
        var handler = new DelegateHandler((_, _) =>
        {
            var response = new HttpResponseMessage(status);
            if (status is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero);
            return Task.FromResult(response);
        });
        using var client = new HttpClient(handler);
        var enhancer = new OpenAiPromptEnhancer(client, new FakeCredentialStore("fake"));

        var exception = await Assert.ThrowsAsync<AiPromptEnhancementException>(
            () => enhancer.EnhanceAsync(Request()));

        Assert.Equal(expected, exception.Failure);
        Assert.Contains("preserved", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fake", exception.Message, StringComparison.Ordinal);
        Assert.InRange(handler.CallCount, 1, 3);
    }

    [Fact]
    public async Task EnhanceAsync_RejectsIncompleteResponseWithoutReplacingDraft()
    {
        var handler = new DelegateHandler((_, _) => Task.FromResult(JsonResponse(
            """{"id":"resp_bad","status":"incomplete","output":[]}""")));
        using var client = new HttpClient(handler);
        var enhancer = new OpenAiPromptEnhancer(client, new FakeCredentialStore("fake"));

        var exception = await Assert.ThrowsAsync<AiPromptEnhancementException>(
            () => enhancer.EnhanceAsync(Request()));

        Assert.Equal(AiPromptEnhancementFailure.InvalidResponse, exception.Failure);
        Assert.Contains("preserved", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static AiPromptEnhancementRequest Request() => new(
        new PromptDraft("Local draft", []),
        "test-model",
        ContextApproved: true,
        MaxOutputTokens: 500);

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class FakeCredentialStore(string? credential) : IAiCredentialStore
    {
        public int ReadCount { get; private set; }

        public ValueTask<string?> ReadAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReadCount++;
            return ValueTask.FromResult(credential);
        }

        public ValueTask SaveAsync(string value, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask DeleteAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class DelegateHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return callback(request, cancellationToken);
        }
    }
}
