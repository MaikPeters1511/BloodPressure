using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CleanArchitecture.Presentation.API.Infrastructure;

/// <summary>Antwortet mit 404, solange <c>Insights:Enabled</c> nicht <c>true</c> ist (Standard: aus).</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequiresInsightsEnabledAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        if (!configuration.GetValue("Insights:Enabled", false))
        {
            context.Result = new NotFoundResult();
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
