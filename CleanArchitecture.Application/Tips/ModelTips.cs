using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CleanArchitecture.Contracts;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Tips;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Application.Tips;

public sealed record InsightPrompt(string System, string User, string Language);

/// <summary>Zugang zum Sprachmodell. Liefert die rohe Antwort (JSON mit <c>tips</c>); Fehler dürfen als Ausnahme kommen.</summary>
public interface IInsightGenerator
{
    Task<string> GenerateAsync(InsightPrompt prompt, CancellationToken cancellationToken);
}

/// <summary><c>UseModel</c> bleibt aus, bis ein Modell den Qualitätstest mit fachlicher Prüfung besteht (ADR 0008).</summary>
public sealed record InsightModelOptions(bool UseModel, TimeSpan Timeout)
{
    public TimeSpan Cooldown { get; init; } = TimeSpan.FromMinutes(10);
    public int MaxConcurrent { get; init; } = 2;
}

/// <summary>Ohne <c>Tips</c>: nicht verfügbar oder, mit <c>WaitFor</c>, noch in der Wartezeit.</summary>
public sealed record ModelResult(IReadOnlyList<InsightTipDto>? Tips, TimeSpan? WaitFor);

public sealed class ModelBusyException(TimeSpan retryAfter) : Exception("Das Modell ist ausgelastet.")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}

/// <summary>
/// Baut den Prompt ausschließlich aus zusammengefassten Kennzahlen: keine Benutzerkennung, keine E-Mail, keine Einzelmessung,
/// kein Zeitstempel und kein Text des Nutzers (damit auch keine Prompt-Injection über Eingaben).
/// </summary>
public static class InsightPromptBuilder
{
    public static InsightPrompt Build(
        TipEvaluation evaluation, IReadOnlyList<BloodPressure> readings, int periodDays, int? age, decimal? bmi, string language)
    {
        var statistics = new Dictionary<string, object>
        {
            ["zeitraumTage"] = periodDays,
            ["anzahlMessungen"] = readings.Count,
            ["systolisch"] = Range(evaluation.AverageSystolic, readings.Min(r => r.Systolisch), readings.Max(r => r.Systolisch)),
            ["diastolisch"] = Range(evaluation.AverageDiastolic, readings.Min(r => r.Diastolisch), readings.Max(r => r.Diastolisch)),
            ["puls"] = Range((int)Math.Round(readings.Average(r => r.Pulse), MidpointRounding.AwayFromZero), readings.Min(r => r.Pulse), readings.Max(r => r.Pulse)),
            ["anteilKategorienProzent"] = readings
                .GroupBy(r => BloodPressureClassifier.Classify(r.Systolisch, r.Diastolisch).Category)
                .ToDictionary(g => g.Key.ToString(), g => g.Count() * 100 / readings.Count),
            ["beobachtungen"] = evaluation.Observations.Select(o => o.ToString()).ToArray(),
            ["vorgeschlageneThemen"] = evaluation.Tips.Select(t => t.ToString()).ToArray()
        };
        if (age is { } years)
        {
            statistics["alter"] = years;
        }

        if (bmi is { } value)
        {
            statistics["bmi"] = value;
        }

        var target = language == "en" ? "English" : "Deutsch, in der Du-Form";
        var system =
            "Du formulierst allgemeine Alltagstipps zum Blutdruck. Bewerte die Werte nicht, nenne keine Zahlen in mmHg und stelle keine Diagnose. " +
            "Keine Medikamente, Dosierungen, Nahrungsergänzungsmittel, Trink-, Kalium- oder Fastenempfehlungen, keine Heilversprechen. " +
            "Antworte nur als JSON: {\"tips\":[{\"title\":\"...\",\"text\":\"...\",\"category\":\"measuring|lifestyle\"}]} " +
            "mit 1 bis 5 Tipps, Titel höchstens 60 und Text höchstens 240 Zeichen, vollständige Sätze. " +
            $"Sprache der Antwort: {target}.";

        return new InsightPrompt(system, JsonSerializer.Serialize(statistics), language);
    }

    private static object Range(int average, int min, int max) => new { mittel = average, min, max };
}

/// <summary>Prüft die Antwort des Modells. Im Zweifel wird verworfen; dann gelten die Tipps aus dem Regelwerk.</summary>
public static partial class ModelAnswerValidator
{
    private const int MaxTips = 5;
    private const int MaxTitle = 60;
    private const int MaxText = 240;

    // Verbotene Themen (ADR 0008) und jede Bewertung der Werte, jeweils Deutsch und Englisch.
    [GeneratedRegex(
        "medikament|tablette|dosis|dosier|\\bmg\\b|ramipril|amlodipin|betablocker|ace-hemmer|ergänzung|ergaenzung|magnesium|kalium|omega|q10|" +
        "diagnos|heilt|heilen|garantiert|trink|liter|wasser|fasten|mmhg|bluthochdruck|normal|" +
        "medication|medicine|\\bpills?\\b|dosage|\\bdose\\b|supplement|potassium|cure|guarantee|drink|water|fasting|hypertension",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Forbidden();

    [GeneratedRegex("\\b(und|der|die|das|du|dein|deine|nicht|ein|eine|nach|mit|dem|den)\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex German();

    [GeneratedRegex("\\b(the|and|your|you|a|an|to|after|with|of)\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex English();

    public static bool TryParse(string raw, string language, out IReadOnlyList<InsightTipDto> tips)
    {
        tips = [];
        try
        {
            using var document = JsonDocument.Parse(raw);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("tips", out var array)
                || array.ValueKind != JsonValueKind.Array
                || array.GetArrayLength() is 0 or > MaxTips)
            {
                return false;
            }

            var result = new List<InsightTipDto>();
            foreach (var element in array.EnumerateArray())
            {
                var title = Text(element, "title");
                var text = Text(element, "text");
                var category = Text(element, "category");
                if (title is null || text is null || category is not ("measuring" or "lifestyle")
                    || title.Length > MaxTitle || text.Length > MaxText
                    || !(text.EndsWith('.') || text.EndsWith('!') || text.EndsWith('?'))
                    || Forbidden().IsMatch(title) || Forbidden().IsMatch(text))
                {
                    return false;
                }

                result.Add(new InsightTipDto(title, text, category));
            }

            var all = string.Join(' ', result.Select(t => $"{t.Title} {t.Text}"));
            var german = German().Count(all);
            var english = English().Count(all);
            if (language == "en" ? english == 0 || german > english : german == 0 || english > german)
            {
                return false;
            }

            tips = result;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String && value.GetString()?.Trim() is { Length: > 0 } text
            ? text
            : null;
}

/// <summary>
/// Holt Tipps vom Modell: höchstens zwei Versuche, jeder mit Zeitlimit. Protokolliert nur Dauer, Ergebnis und Fehlerart,
/// nie Prompt, Antwort oder Werte.
/// </summary>
public sealed partial class ModelTips(IInsightGenerator generator, InsightModelOptions options, ILogger<ModelTips> logger, TimeProvider? time = null)
{
    /// <summary>So lange gilt ein Ergebnis bei unveränderten Daten.</summary>
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromHours(24);

    private static readonly TimeSpan BusyRetry = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly SemaphoreSlim _slots = new(options.MaxConcurrent, options.MaxConcurrent);
    private readonly Lock _gate = new();

    // Nur im Speicher dieser Instanz; bei mehreren Instanzen bräuchte es einen verteilten Zwischenspeicher.
    private readonly Dictionary<string, Entry> _users = [];

    private sealed record Entry(int Epoch, string? Fingerprint, IReadOnlyList<InsightTipDto>? Tips, DateTimeOffset? GeneratedAt);

    /// <summary>
    /// Tipps vom Modell unter den Lastgrenzen: unveränderte Daten kommen aus dem Zwischenspeicher, nach einem Ergebnis gilt
    /// je Nutzer eine Wartezeit, und es laufen nur wenige Aufrufe gleichzeitig (sonst <see cref="ModelBusyException"/>).
    /// </summary>
    public async Task<ModelResult> RequestAsync(string userId, InsightPrompt prompt, CancellationToken cancellationToken)
    {
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{prompt.Language}\n{prompt.System}\n{prompt.User}")));
        int epoch;
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            Prune(now);
            var entry = _users.GetValueOrDefault(userId);
            if (entry?.Tips is { } cached && entry.Fingerprint == fingerprint && now - entry.GeneratedAt < CacheLifetime)
            {
                return new(cached, null);
            }

            if (entry?.GeneratedAt is { } last && last + options.Cooldown > now)
            {
                return new(null, last + options.Cooldown - now);
            }

            epoch = entry?.Epoch ?? 0;
        }

        if (!await _slots.WaitAsync(TimeSpan.Zero, cancellationToken))
        {
            throw new ModelBusyException(BusyRetry);
        }

        try
        {
            var tips = await TryGenerateAsync(prompt, cancellationToken);
            if (tips is not null)
            {
                lock (_gate)
                {
                    // Wurde inzwischen widerrufen, wird nichts mehr aufbewahrt.
                    var current = _users.GetValueOrDefault(userId)?.Epoch ?? 0;
                    _users[userId] = current == epoch
                        ? new(current, fingerprint, tips, _time.GetUtcNow())
                        : new(current, null, null, _time.GetUtcNow());
                }
            }

            return new(tips, null);
        }
        finally
        {
            _slots.Release();
        }
    }

    /// <summary>Verwirft gespeicherte Tipps (Widerruf, Profil gelöscht). Die Wartezeit bleibt, damit sie sich nicht umgehen lässt.</summary>
    public void Forget(string userId)
    {
        lock (_gate)
        {
            var entry = _users.GetValueOrDefault(userId);
            _users[userId] = new((entry?.Epoch ?? 0) + 1, null, null, entry?.GeneratedAt);
        }
    }

    private void Prune(DateTimeOffset now)
    {
        var keep = options.Cooldown > CacheLifetime ? options.Cooldown : CacheLifetime;
        foreach (var key in _users.Where(u => u.Value.GeneratedAt is { } at && now - at > keep).Select(u => u.Key).ToList())
        {
            _users.Remove(key);
        }
    }

    private const int Attempts = 2;

    public bool Enabled => options.UseModel;

    /// <summary><c>null</c>, wenn das Modell nicht erreichbar ist oder keine brauchbare Antwort liefert.</summary>
    private async Task<IReadOnlyList<InsightTipDto>?> TryGenerateAsync(InsightPrompt prompt, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            var watch = Stopwatch.StartNew();
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(options.Timeout);
            try
            {
                var raw = await generator.GenerateAsync(prompt, limit.Token).WaitAsync(limit.Token);
                if (ModelAnswerValidator.TryParse(raw, prompt.Language, out var tips))
                {
                    LogOutcome(logger, "accepted", attempt, watch.ElapsedMilliseconds);
                    return tips;
                }

                LogOutcome(logger, "rejected", attempt, watch.ElapsedMilliseconds);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Bewusst ohne Ausnahmeobjekt: dessen Text könnte Teile der Anfrage enthalten.
                LogOutcome(logger, ex.GetType().Name, attempt, watch.ElapsedMilliseconds);
            }
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Modelltipps: {Outcome} (Versuch {Attempt}, {Milliseconds} ms)")]
    private static partial void LogOutcome(ILogger logger, string outcome, int attempt, long milliseconds);
}
