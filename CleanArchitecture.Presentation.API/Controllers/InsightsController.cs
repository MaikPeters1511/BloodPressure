using CleanArchitecture.Application.Tips;
using CleanArchitecture.Contracts;
using CleanArchitecture.Presentation.API.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace CleanArchitecture.Presentation.API.Controllers;

/// <summary>
/// Persönliche Tipps aus dem Regelwerk. Standardmäßig abgeschaltet (<c>Insights:Enabled</c>), solange die Inhalte nicht
/// fachlich freigegeben sind.
/// </summary>
[Route("api/v1/insights")]
[ApiController]
[Authorize]
[RequiresInsightsEnabled]
public class InsightsController(IMessageBus bus) : AuthorizedControllerBase
{
    private const string Note = "Allgemeine Informationen, keine Diagnose oder Behandlung. Bei Beschwerden oder auffälligen Werten ärztlichen Rat einholen.";

    [HttpGet("consent")]
    public async Task<InsightConsentDto> GetConsent(CancellationToken ct)
        => await bus.InvokeAsync<InsightConsentDto>(new GetInsightConsent(UserId), ct);

    /// <summary>Erteilt oder widerruft die Einwilligung. Das Löschen des Profils widerruft sie ebenfalls.</summary>
    [HttpPut("consent")]
    public async Task<InsightConsentDto> PutConsent(InsightConsentRequest request, CancellationToken ct)
        => await bus.InvokeAsync<InsightConsentDto>(new SetInsightConsent(UserId, request.Granted), ct);

    [HttpPost]
    [EndpointDescription(Note + " Ohne Einwilligung 403.")]
    [ProducesResponseType<InsightDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<InsightDto>> Generate(InsightRequest request, CancellationToken ct)
    {
        var result = await bus.InvokeAsync<InsightDto?>(new GenerateInsights(UserId, request), ct);
        return result is null
            ? Problem(statusCode: StatusCodes.Status403Forbidden, title: "Einwilligung fehlt")
            : result;
    }
}
