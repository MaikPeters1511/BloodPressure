using System.Globalization;
using System.Net;
using System.Text;
using CleanArchitecture.Contracts;
using CleanArchitecture.Presentation.Maui.Core.Services;
using Microsoft.Extensions.Time.Testing;
using Refit;

namespace CleanArchitecture.Maui.Tests;

public sealed class FakeSecureStore : ISecureStore
{
    public Dictionary<string, string> Items { get; } = [];
    public Task<string?> GetAsync(string key) => Task.FromResult(Items.GetValueOrDefault(key));
    public Task SetAsync(string key, string value) { Items[key] = value; return Task.CompletedTask; }
    public Task RemoveAsync(string key) { Items.Remove(key); return Task.CompletedTask; }
}

public sealed class FakeAuthApi : IAuthApi
{
    public Func<LoginRequest, Task<TokenResponse>>? OnLogin { get; set; }
    public Func<CredentialsRequest, Task>? OnRegister { get; set; }
    public Func<RefreshRequest, Task<TokenResponse>>? OnRefresh { get; set; }
    public List<string> Calls { get; } = [];
    public List<LoginRequest> LoginRequests { get; } = [];

    /// <summary>Einladungscodes der Registrierungsaufrufe (<c>null</c>, wenn keiner mitgeschickt wurde).</summary>
    public List<string?> InviteCodes { get; } = [];
    public Func<ForgotPasswordRequest, Task>? OnForgotPassword { get; set; }
    public Func<ResetPasswordRequest, Task>? OnResetPassword { get; set; }
    public List<string> ForgotPasswordEmails { get; } = [];
    public List<ResetPasswordRequest> ResetRequests { get; } = [];

    public Task RegisterAsync(CredentialsRequest request, string? inviteCode = null, CancellationToken cancellationToken = default)
    {
        Calls.Add("register");
        InviteCodes.Add(inviteCode);
        return OnRegister?.Invoke(request) ?? Task.CompletedTask;
    }

    public Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        Calls.Add("forgotPassword");
        ForgotPasswordEmails.Add(request.Email);
        return OnForgotPassword?.Invoke(request) ?? Task.CompletedTask;
    }

    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        Calls.Add("resetPassword");
        ResetRequests.Add(request);
        return OnResetPassword?.Invoke(request) ?? Task.CompletedTask;
    }

    public Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        Calls.Add("login");
        LoginRequests.Add(request);
        return OnLogin?.Invoke(request) ?? Task.FromResult(Tokens("access-1", "refresh-1"));
    }

    public Task<TokenResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken = default)
    {
        Calls.Add("refresh");
        return OnRefresh?.Invoke(request) ?? Task.FromResult(Tokens("access-2", "refresh-2"));
    }

    public Func<string, Task>? OnLogout { get; set; }

    public Task LogoutAsync(string authorization, CancellationToken cancellationToken = default)
    {
        Calls.Add("logout");
        return OnLogout?.Invoke(authorization) ?? Task.CompletedTask;
    }

    public Func<string, string, Task>? OnConfirmEmail { get; set; }
    public Func<ResendConfirmationRequest, Task>? OnResend { get; set; }
    public List<(string UserId, string Code)> Confirmed { get; } = [];
    public List<string> Resent { get; } = [];

    public Task ConfirmEmailAsync(string userId, string code, CancellationToken cancellationToken = default)
    {
        Calls.Add("confirmEmail");
        Confirmed.Add((userId, code));
        return OnConfirmEmail?.Invoke(userId, code) ?? Task.CompletedTask;
    }

    public Task ResendConfirmationEmailAsync(ResendConfirmationRequest request, CancellationToken cancellationToken = default)
    {
        Calls.Add("resendConfirmationEmail");
        Resent.Add(request.Email);
        return OnResend?.Invoke(request) ?? Task.CompletedTask;
    }

    public static TokenResponse Tokens(string access, string refresh, int expiresIn = 3600) => new("Bearer", access, expiresIn, refresh);
}

public sealed class FakeBloodPressureApi : IBloodPressureApi
{
    public List<BloodPressureDto> Items { get; } = [];
    public Exception? ListFailWith { get; set; }
    public Exception? CreateFailWith { get; set; }
    public Exception? DeleteFailWith { get; set; }
    public List<(int? Page, int? PageSize, string? Sort)> ListCalls { get; } = [];
    public List<BloodPressureRequest> Created { get; } = [];
    public List<(int Id, string? IfMatch)> Deleted { get; } = [];

    public Task<PagedResult<BloodPressureDto>> GetAllAsync(DateTime? from = null, DateTime? to = null, int? page = null, int? pageSize = null, string? sort = null, CancellationToken cancellationToken = default)
    {
        ListCalls.Add((page, pageSize, sort));
        if (ListFailWith is not null)
        {
            return Task.FromException<PagedResult<BloodPressureDto>>(ListFailWith);
        }

        var size = pageSize ?? 50;
        var current = page ?? 1;
        var ordered = Items.OrderByDescending(i => i.DateTime).ToList();
        return Task.FromResult(new PagedResult<BloodPressureDto>(ordered.Skip((current - 1) * size).Take(size).ToList(), current, size, ordered.Count));
    }

    public Task<BloodPressureDto> CreateAsync(BloodPressureRequest request, CancellationToken cancellationToken = default)
    {
        if (CreateFailWith is not null)
        {
            return Task.FromException<BloodPressureDto>(CreateFailWith);
        }

        Created.Add(request);
        var dto = Make(Items.Count + 1, request.Systolisch, request.Diastolisch, request.DateTime, request.Pulse, request.Oxygen);
        Items.Add(dto);
        return Task.FromResult(dto);
    }

    public Task DeleteAsync(int id, string? ifMatch = null, CancellationToken cancellationToken = default)
    {
        Deleted.Add((id, ifMatch));
        if (DeleteFailWith is not null)
        {
            return Task.FromException(DeleteFailWith);
        }

        Items.RemoveAll(i => i.Id == id);
        return Task.CompletedTask;
    }

    public Task<BloodPressureDto> GetByIdAsync(int id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public Task UpdateAsync(int id, BloodPressureRequest request, string? ifMatch = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public List<StatisticsBucketDto> Buckets { get; } = [];
    public List<(DateTime? From, DateTime? To, string? Interval)> StatisticsCalls { get; } = [];
    public Exception? StatisticsFailWith { get; set; }

    public Task<IReadOnlyList<StatisticsBucketDto>> GetStatisticsAsync(DateTime? from = null, DateTime? to = null, string? interval = null, CancellationToken cancellationToken = default)
    {
        StatisticsCalls.Add((from, to, interval));
        return StatisticsFailWith is not null
            ? Task.FromException<IReadOnlyList<StatisticsBucketDto>>(StatisticsFailWith)
            : Task.FromResult<IReadOnlyList<StatisticsBucketDto>>(Buckets.ToList());
    }

    public List<(string? Format, DateTime? From, DateTime? To)> ExportCalls { get; } = [];
    public Exception? ExportFailWith { get; set; }
    public Task<Stream>? ExportGate { get; set; }

    public async Task<Stream> ExportAsync(string? format = null, DateTime? from = null, DateTime? to = null, CancellationToken cancellationToken = default)
    {
        ExportCalls.Add((format, from, to));
        if (ExportGate is not null)
        {
            await ExportGate;
        }

        return ExportFailWith is not null ? throw ExportFailWith : new MemoryStream("a;b"u8.ToArray());
    }

    public static BloodPressureDto Make(int id, int sys = 120, int dia = 80, DateTime? at = null, int pulse = 65, int oxygen = 98, string category = "Normal", uint version = 7)
        => new(id, sys, dia, at ?? new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc).AddMinutes(id), pulse, oxygen, category, version);

    public void Seed(int count)
    {
        for (var i = 1; i <= count; i++)
        {
            Items.Add(Make(i));
        }
    }
}

public sealed class FakeNavigator : INavigator
{
    public List<string> Visited { get; } = [];
    public Task GoToLoginAsync() { Visited.Add("login"); return Task.CompletedTask; }
    public Task GoToMeasurementsAsync() { Visited.Add("measurements"); return Task.CompletedTask; }
    public Task GoToProfileAsync() { Visited.Add("profile"); return Task.CompletedTask; }
    public Task GoToInsightsAsync() { Visited.Add("insights"); return Task.CompletedTask; }
}

/// <summary>Tipps-API. <c>Enabled = false</c> entspricht dem Server mit abgeschalteter Funktion (404).</summary>
public sealed class FakeInsightApi : IInsightApi
{
    public bool Enabled { get; set; } = true;
    public bool Granted { get; set; } = true;
    public Exception? GenerateFailWith { get; set; }
    public Exception? ConsentFailWith { get; set; }
    public TaskCompletionSource? Gate { get; set; }
    public List<InsightRequest> Requests { get; } = [];
    public List<bool> ConsentChanges { get; } = [];

    public InsightDto Result { get; set; } = new(
        new DateTime(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc), new DateTime(2026, 10, 5, 12, 0, 0, DateTimeKind.Utc),
        new DateTime(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc), "rules",
        ["Beobachtung eins"], [new InsightTipDto("Weniger Salz", "Salztext", "lifestyle"), new InsightTipDto("Ruhig messen", "Messtext", "measuring")],
        "Sprich mit deiner Ärztin.", "Keine Diagnose.");

    private static ApiException Off() => ApiExceptions.Create(HttpStatusCode.NotFound);

    public Task<InsightConsentDto> GetConsentAsync(CancellationToken cancellationToken = default)
        => Enabled ? Task.FromResult(Consent()) : Task.FromException<InsightConsentDto>(Off());

    public Task<InsightConsentDto> SetConsentAsync(InsightConsentRequest request, CancellationToken cancellationToken = default)
    {
        ConsentChanges.Add(request.Granted);
        if (ConsentFailWith is not null)
        {
            return Task.FromException<InsightConsentDto>(ConsentFailWith);
        }

        Granted = request.Granted;
        return Task.FromResult(Consent());
    }

    public async Task<InsightDto> GenerateAsync(InsightRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        if (Gate is not null)
        {
            await Gate.Task.WaitAsync(cancellationToken);
        }

        return GenerateFailWith is not null ? throw GenerateFailWith : Result;
    }

    private InsightConsentDto Consent() => new(Granted, Granted ? new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc) : null);
}

public sealed class FakeDialogs : IDialogService
{
    public bool ConfirmResult { get; set; } = true;
    public List<string> Announcements { get; } = [];
    public int ConfirmCalls { get; private set; }

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
    {
        ConfirmCalls++;
        return Task.FromResult(ConfirmResult);
    }

    public void Announce(string message) => Announcements.Add(message);
}

public sealed class FakeShare : IShareService
{
    public List<(string Name, string Content)> Shared { get; } = [];
    public Exception? FailWith { get; set; }

    public async Task ShareFileAsync(string fileName, Stream content, string title)
    {
        if (FailWith is not null)
        {
            throw FailWith;
        }

        using var reader = new StreamReader(content);
        Shared.Add((fileName, await reader.ReadToEndAsync()));
    }
}

public sealed class FakeReminderApi : IReminderApi
{
    public ReminderSettingsDto Stored { get; set; } = new("UTC", []);
    public Exception? GetFailWith { get; set; }
    public Exception? PutFailWith { get; set; }
    public List<ReminderSettingsDto> Puts { get; } = [];

    public Task<ReminderSettingsDto> GetAsync(CancellationToken cancellationToken = default)
        => GetFailWith is not null ? Task.FromException<ReminderSettingsDto>(GetFailWith) : Task.FromResult(Stored);

    public Task<ReminderSettingsDto> PutAsync(ReminderSettingsDto settings, CancellationToken cancellationToken = default)
    {
        Puts.Add(settings);
        if (PutFailWith is not null)
        {
            return Task.FromException<ReminderSettingsDto>(PutFailWith);
        }

        Stored = settings;
        return Task.FromResult(settings);
    }
}

public sealed class FakeNotificationApi : INotificationApi
{
    public List<NotificationDto> Items { get; } = [];
    public List<Guid> MarkedRead { get; } = [];
    public Exception? GetFailWith { get; set; }
    public Exception? MarkFailWith { get; set; }

    public Task<IReadOnlyList<NotificationDto>> GetAllAsync(CancellationToken cancellationToken = default)
        => GetFailWith is not null
            ? Task.FromException<IReadOnlyList<NotificationDto>>(GetFailWith)
            : Task.FromResult<IReadOnlyList<NotificationDto>>(Items.ToList());

    public Task MarkAsReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (MarkFailWith is not null)
        {
            return Task.FromException(MarkFailWith);
        }

        MarkedRead.Add(id);
        var index = Items.FindIndex(n => n.Id == id);
        Items[index] = Items[index] with { IsRead = true };
        return Task.CompletedTask;
    }
}

public sealed class FakeProfileApi : IProfileApi
{
    public ProfileDto Stored { get; set; } = new(null, null, null);
    public Exception? GetFailWith { get; set; }
    public Exception? PutFailWith { get; set; }
    public List<ProfileDto> Puts { get; } = [];
    public int Deletes { get; private set; }

    public Task<ProfileDto> GetAsync(CancellationToken cancellationToken = default)
        => GetFailWith is not null ? Task.FromException<ProfileDto>(GetFailWith) : Task.FromResult(Stored);

    public Task<ProfileDto> PutAsync(ProfileDto profile, CancellationToken cancellationToken = default)
    {
        Puts.Add(profile);
        if (PutFailWith is not null)
        {
            return Task.FromException<ProfileDto>(PutFailWith);
        }

        Stored = profile;
        return Task.FromResult(profile);
    }

    public Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        Deletes++;
        Stored = new ProfileDto(null, null, null);
        return Task.CompletedTask;
    }
}

public sealed class FakeSettingsStore : ISettingsStore
{
    public Dictionary<string, string> Items { get; } = [];
    public string? Get(string key) => Items.GetValueOrDefault(key);
    public void Set(string key, string? value)
    {
        if (value is null)
        {
            Items.Remove(key);
        }
        else
        {
            Items[key] = value;
        }
    }
}

public sealed class FakeThemeApplier : IThemeApplier
{
    public List<string> Applied { get; } = [];
    public void Apply(string theme) => Applied.Add(theme);
}

public static class ApiExceptions
{
    public static ApiException Create(HttpStatusCode status, string? json = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "http://api.test/x");
        var response = new HttpResponseMessage(status)
        {
            RequestMessage = request,
            Content = new StringContent(json ?? "", Encoding.UTF8, json is null ? "text/plain" : "application/problem+json")
        };
        return ApiException.Create(request, HttpMethod.Get, response, RefitSettings.ForJsonContext(ContractsJsonContext.Default)).GetAwaiter().GetResult();
    }

    /// <summary>401 wie die Login-API: <c>detail</c> ist "NotAllowed" (E-Mail unbestätigt) oder "Failed" (Zugangsdaten falsch).</summary>
    public static ApiException LoginRejected(string detail)
        => Create(HttpStatusCode.Unauthorized, System.Text.Json.JsonSerializer.Serialize(new { title = "Unauthorized", status = 401, detail }));

    /// <summary>401 wie die Login-API bei eingeschalteter 2FA ohne Code: <c>detail</c> "RequiresTwoFactor".</summary>
    public static ApiException RequiresTwoFactor() => LoginRejected("RequiresTwoFactor");

    /// <summary>400 mit ProblemDetails <c>detail</c>, z. B. "InviteCodeInvalid".</summary>
    public static ApiException BadRequestDetail(string detail)
        => Create(HttpStatusCode.BadRequest, System.Text.Json.JsonSerializer.Serialize(new { title = "Bad Request", status = 400, detail }));

    public static ApiException Validation(string field, string message)
        => Create(HttpStatusCode.BadRequest, System.Text.Json.JsonSerializer.Serialize(new
        {
            title = "Ungültige Eingabe",
            status = 400,
            errors = new Dictionary<string, string[]> { [field] = [message] }
        }));
}

public static class Clock
{
    public static FakeTimeProvider Fixed() => new(new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero));
}

public static class Culture
{
    public static CultureInfo De { get; } = new("de");
    public static CultureInfo En { get; } = new("en");
}

public sealed class FakeLanguageApplier : ILanguageApplier
{
    public List<CultureInfo> Applied { get; } = [];
    public void Apply(CultureInfo culture) => Applied.Add(culture);
}


/// <summary>
/// Verhält sich wie <c>POST /api/auth/manage/2fa</c>: leere Anfrage = Status, <c>Enable</c> mit gültigem Code schaltet ein (Codes einmalig),
/// ein falscher Code ist ein 400 (ValidationProblem).
/// </summary>
public sealed class FakeTwoFactorBackend : ITwoFactorApi
{
    public const string Key = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP";
    public const string ValidCode = "123456";

    public bool Enabled { get; set; }
    public int CodesLeft { get; set; }
    public Exception? FailWith { get; set; }
    public List<TwoFactorRequest> Requests { get; } = [];
    public int Generation { get; private set; }

    public string[] NewCodes() => Enumerable.Range(1, 10).Select(i => $"code{Generation}-{i:00}").ToArray();

    public Task<TwoFactorResponse> ManageTwoFactorAsync(TwoFactorRequest request, CancellationToken cancellationToken = default) => HandleAsync(request);

    public Task<TwoFactorResponse> HandleAsync(TwoFactorRequest request)
    {
        Requests.Add(request);
        if (FailWith is not null)
        {
            return Task.FromException<TwoFactorResponse>(FailWith);
        }

        // Solange 2FA eingeschaltet ist, braucht jede Änderung (ausschalten, neue Codes, neuer Schlüssel) den aktuellen Code.
        if (Enabled && request.Enable != true && (request.Enable == false || request.ResetRecoveryCodes || request.ResetSharedKey)
            && request.TwoFactorCode != ValidCode)
        {
            return Task.FromException<TwoFactorResponse>(ApiExceptions.Validation("twoFactorCode", "Invalid authenticator code."));
        }

        string[]? codes = null;
        if (request.Enable == true)
        {
            if (request.TwoFactorCode != ValidCode)
            {
                return Task.FromException<TwoFactorResponse>(ApiExceptions.Validation("InvalidTwoFactorCode", "Invalid authenticator code."));
            }

            Enabled = true;
            Generation++;
            codes = NewCodes();
            CodesLeft = codes.Length;
        }
        else if (request.Enable == false)
        {
            Enabled = false;
            CodesLeft = 0;
        }
        else if (request.ResetRecoveryCodes)
        {
            Generation++;
            codes = NewCodes();
            CodesLeft = codes.Length;
        }

        return Task.FromResult(new TwoFactorResponse(Key, CodesLeft, codes, Enabled, false));
    }
}

public sealed class FakeLauncher : ILauncherService
{
    public List<Uri> Opened { get; } = [];
    public bool Result { get; set; } = true;

    public Task<bool> OpenAsync(Uri uri)
    {
        Opened.Add(uri);
        return Task.FromResult(Result);
    }
}
