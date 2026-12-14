using Refit;

namespace CleanArchitecture.Contracts;

/// <summary>Geräte für Push-Hinweise. Antwortet mit 404, solange Push abgeschaltet ist.</summary>
public interface IDeviceApi
{
    [Put("/api/v1/devices/{installationId}")]
    Task RegisterAsync(Guid installationId, [Body] DeviceRegistrationRequest request, CancellationToken cancellationToken = default);

    [Delete("/api/v1/devices/{installationId}")]
    Task RemoveAsync(Guid installationId, CancellationToken cancellationToken = default);

    [Get("/api/v1/devices/web-push-key")]
    Task<WebPushKeyDto> GetWebPushKeyAsync(CancellationToken cancellationToken = default);
}
