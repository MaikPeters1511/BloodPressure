using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;
using CleanArchitecture.Application.Tips;
using Microsoft.Extensions.AI;
using OpenAI;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace CleanArchitecture.Infrastructure.Insights;

/// <summary>Adresse (inklusive <c>/v1</c>) und Modellname; <c>ApiKey</c> nur, wenn der Dienst einen verlangt (LM Studio nicht).</summary>
public sealed record LlmOptions(Uri Endpoint, string Model, string? ApiKey);

/// <summary>
/// Sprachmodell über eine OpenAI-kompatible Schnittstelle (LM Studio). Zeitlimit und Circuit Breaker liegen hier, der eine
/// Wiederholversuch in <see cref="ModelTips"/>; die versteckten Wiederholungen und das Logging des SDK sind abgeschaltet.
/// </summary>
public sealed class OpenAiInsightGenerator : IInsightGenerator, IDisposable
{
    /// <summary>So viele Fehler in Folge (innerhalb einer Minute) öffnen den Circuit Breaker für 30 Sekunden.</summary>
    public const int FailuresBeforeBreak = 4;

    private const float Temperature = 0.2f;
    private const int MaxOutputTokens = 700;

    private static readonly JsonElement Schema = JsonSerializer.Deserialize<JsonElement>(
        """
        {"type":"object","additionalProperties":false,"required":["tips"],"properties":{"tips":{"type":"array","minItems":1,"maxItems":5,
        "items":{"type":"object","additionalProperties":false,"required":["title","text","category"],"properties":{
        "title":{"type":"string"},"text":{"type":"string"},"category":{"type":"string","enum":["measuring","lifestyle"]}}}}}}
        """);

    private readonly HttpClient _http;
    private readonly IChatClient _chat;
    private readonly ResiliencePipeline _pipeline;

    public OpenAiInsightGenerator(LlmOptions options, TimeSpan timeout, HttpMessageHandler? handler = null)
    {
        _http = new HttpClient(handler ?? CreateHandler(options.Endpoint)) { Timeout = Timeout.InfiniteTimeSpan };
        var client = new OpenAIClient(
            // Das SDK verlangt einen Schlüssel; LM Studio ignoriert ihn.
            new ApiKeyCredential(string.IsNullOrWhiteSpace(options.ApiKey) ? "lm-studio" : options.ApiKey),
            new OpenAIClientOptions
            {
                Endpoint = options.Endpoint,
                Transport = new HttpClientPipelineTransport(_http),
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
                NetworkTimeout = timeout + TimeSpan.FromSeconds(5),
                ClientLoggingOptions = new ClientLoggingOptions { EnableLogging = false }
            });
        _chat = client.GetChatClient(options.Model).AsIChatClient();
        _pipeline = new ResiliencePipelineBuilder()
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = 1.0,
                MinimumThroughput = FailuresBeforeBreak,
                SamplingDuration = TimeSpan.FromMinutes(1),
                BreakDuration = TimeSpan.FromSeconds(30),
                // Abbrüche durch den Aufrufer sind kein Fehler des Modells; Zeitüberschreitungen kommen als TimeoutRejectedException.
                ShouldHandle = new PredicateBuilder().Handle<Exception>(ex => ex is not OperationCanceledException)
            })
            .AddTimeout(new TimeoutStrategyOptions { Timeout = timeout })
            .Build();
    }

    /// <summary>
    /// Ohne Weiterleitungen: sie könnten die Kennzahlen an einen anderen Rechner schicken. Ein Dienst auf diesem Rechner
    /// wird nie über einen Proxy angesprochen.
    /// </summary>
    public static SocketsHttpHandler CreateHandler(Uri endpoint) => new() { AllowAutoRedirect = false, UseProxy = !endpoint.IsLoopback };

    public async Task<string> GenerateAsync(InsightPrompt prompt, CancellationToken cancellationToken)
        => await _pipeline.ExecuteAsync(
            async token =>
            {
                var response = await _chat.GetResponseAsync(
                    [new ChatMessage(ChatRole.System, prompt.System), new ChatMessage(ChatRole.User, prompt.User)],
                    new ChatOptions
                    {
                        Temperature = Temperature,
                        MaxOutputTokens = MaxOutputTokens,
                        ResponseFormat = ChatResponseFormat.ForJsonSchema(Schema, "insight_tips")
                    },
                    token);
                return response.Text;
            },
            cancellationToken);

    public void Dispose()
    {
        _chat.Dispose();
        _http.Dispose();
    }
}
