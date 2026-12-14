using CleanArchitecture.Application.Push;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.IRepository;
using Microsoft.Extensions.Logging.Abstractions;

namespace CleanArchitecture.Tests;

/// <summary>Erinnerungen werden ohne Persistenz mit begrenzten Versuchen zugestellt; der Start mit Push prüft den Sender.</summary>
[Category("Unit")]
public class ReminderPushTests
{
    private readonly FakePushSender _sender = new();
    private readonly Devices _devices = new();

    private ReminderPushNotifier Notifier(bool enabled = true) => new(
        _devices, _sender, new PushOptions(enabled) { ReminderRetryDelay = TimeSpan.Zero }, TimeProvider.System,
        NullLogger<ReminderPushNotifier>.Instance);

    private void AddDevice(string token, string culture = "de")
        => _devices.Items.Add(new DeviceRegistration { Id = Guid.NewGuid(), UserId = "u1", Token = token, Culture = culture });

    [Test]
    public async Task SendsTheGenericTextInTheDeviceCulture()
    {
        AddDevice("T1", "en");

        await Notifier().NotifyAsync("u1", CancellationToken.None);

        await Assert.That(_sender.Sent.Single().Message)
            .IsEqualTo(new PushMessage("New notice in the app", "New notice in the app"));
    }

    [Test]
    public async Task Failure_IsRetriedThreeTimes_AndDoesNotThrow()
    {
        AddDevice("T1");
        _sender.Result = _ => throw new InvalidOperationException("Anbieter nicht erreichbar");

        await Notifier().NotifyAsync("u1", CancellationToken.None);

        await Assert.That(_sender.Sent).Count().IsEqualTo(3);
    }

    [Test]
    public async Task InvalidRegistration_RemovesTheDevice_WithoutRetry()
    {
        AddDevice("T1");
        _sender.Result = _ => PushSendResult.InvalidRegistration;

        await Notifier().NotifyAsync("u1", CancellationToken.None);

        await Assert.That(_devices.Items).IsEmpty();
        await Assert.That(_sender.Sent).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Disabled_SendsNothing()
    {
        AddDevice("T1");

        await Notifier(enabled: false).NotifyAsync("u1", CancellationToken.None);

        await Assert.That(_sender.Sent).IsEmpty();
    }

    [Test]
    public async Task StartingEnabledInProductionWithoutSender_IsRejected()
    {
        var unconfigured = new UnconfiguredPushSender();

        await Assert.That(() => PushStartupCheck.Validate(new PushOptions(true), isProduction: true, unconfigured))
            .Throws<InvalidOperationException>();
        await Assert.That(() => PushStartupCheck.Validate(new PushOptions(false), isProduction: true, unconfigured)).ThrowsNothing();
        await Assert.That(() => PushStartupCheck.Validate(new PushOptions(true), isProduction: true, _sender)).ThrowsNothing();
    }

    private sealed class Devices : IDeviceRepository
    {
        public List<DeviceRegistration> Items { get; } = [];

        public Task<IReadOnlyList<DeviceRegistration>> GetForUserAsync(string userId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<DeviceRegistration>>(Items.Where(d => d.UserId == userId).ToList());

        public Task RegisterAsync(DeviceRegistration registration, CancellationToken cancellationToken = default)
        {
            Items.Add(registration);
            return Task.CompletedTask;
        }

        public Task<bool> RemoveAsync(Guid id, string userId, CancellationToken cancellationToken = default)
            => Task.FromResult(Items.RemoveAll(d => d.Id == id && d.UserId == userId) > 0);

        public Task DeleteAllForUserAsync(string userId, CancellationToken cancellationToken = default)
        {
            Items.RemoveAll(d => d.UserId == userId);
            return Task.CompletedTask;
        }

        public Task DeleteNotRefreshedSinceAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
        {
            Items.RemoveAll(d => d.UpdatedAt < cutoffUtc);
            return Task.CompletedTask;
        }
    }
}
