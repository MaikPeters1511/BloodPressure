using CleanArchitecture.Application.Push;
using CleanArchitecture.Contracts;
using CleanArchitecture.Presentation.API.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace CleanArchitecture.Presentation.API.Controllers;

/// <summary>Geräte für Push-Hinweise. Abgeschaltet, bis Datenschutztext und Einwilligung geprüft sind (<c>Push:Enabled</c>).</summary>
[Route("api/v1/devices")]
[ApiController]
[Authorize]
[RequiresPushEnabled]
public class DevicesController(IMessageBus bus, PushOptions options) : AuthorizedControllerBase
{
    [HttpPut("{installationId:guid}")]
    public async Task<IActionResult> Put(Guid installationId, DeviceRegistrationRequest request, CancellationToken ct)
    {
        await bus.InvokeAsync(new RegisterDevice(UserId, installationId, request), ct);
        return NoContent();
    }

    [HttpDelete("{installationId:guid}")]
    public async Task<IActionResult> Delete(Guid installationId, CancellationToken ct)
        => await bus.InvokeAsync<bool>(new RemoveDevice(UserId, installationId), ct) ? NoContent() : NotFound();

    /// <summary>Öffentlicher VAPID-Schlüssel für Web-Push.</summary>
    [HttpGet("web-push-key")]
    public ActionResult<WebPushKeyDto> GetWebPushKey()
        => options.WebPushPublicKey is { Length: > 0 } key ? new WebPushKeyDto(key) : NotFound();
}
