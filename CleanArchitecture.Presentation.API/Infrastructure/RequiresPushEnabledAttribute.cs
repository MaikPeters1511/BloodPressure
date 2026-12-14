using CleanArchitecture.Application.Push;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CleanArchitecture.Presentation.API.Infrastructure;

/// <summary>Antwortet mit 404, solange <c>Push:Enabled</c> nicht gesetzt ist (ADR 0009).</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequiresPushEnabledAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!context.HttpContext.RequestServices.GetRequiredService<PushOptions>().Enabled)
        {
            context.Result = new NotFoundResult();
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
