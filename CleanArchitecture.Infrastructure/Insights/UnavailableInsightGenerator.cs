using CleanArchitecture.Application.Tips;

namespace CleanArchitecture.Infrastructure.Insights;

/// <summary>Platzhalter, solange kein Modell angebunden ist (T11.5): meldet sich als nicht verfügbar, dann gelten die Regeln.</summary>
public sealed class UnavailableInsightGenerator : IInsightGenerator
{
    public Task<string> GenerateAsync(InsightPrompt prompt, CancellationToken cancellationToken)
        => Task.FromException<string>(new NotSupportedException("Kein Sprachmodell angebunden."));
}
