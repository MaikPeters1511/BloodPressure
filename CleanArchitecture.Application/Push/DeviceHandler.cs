using CleanArchitecture.Contracts;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.IRepository;

namespace CleanArchitecture.Application.Push;

public sealed record RegisterDevice(string UserId, Guid InstallationId, DeviceRegistrationRequest Request)
{
    public override string ToString() => $"RegisterDevice {{ InstallationId = {InstallationId} }}";
}

public sealed record RemoveDevice(string UserId, Guid InstallationId);

public static class DeviceHandler
{
    public static async Task Handle(RegisterDevice command, IDeviceRepository repository, TimeProvider timeProvider, CancellationToken ct)
    {
        var request = command.Request;
        var platform = Enum.Parse<DevicePlatform>(request.Platform, ignoreCase: true);
        var web = platform == DevicePlatform.Web ? request.Subscription : null;
        var now = timeProvider.GetUtcNow().UtcDateTime;

        await repository.RegisterAsync(new DeviceRegistration
        {
            Id = command.InstallationId,
            UserId = command.UserId,
            Platform = platform,
            Token = web?.Endpoint ?? request.Token!,
            P256dh = web?.Keys?.P256dh,
            Auth = web?.Keys?.Auth,
            Culture = request.Culture,
            CreatedAt = now,
            UpdatedAt = now
        }, ct);
    }

    public static Task<bool> Handle(RemoveDevice command, IDeviceRepository repository, CancellationToken ct)
        => repository.RemoveAsync(command.InstallationId, command.UserId, ct);
}
