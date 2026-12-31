using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace Project.Infrastructure.Middleware;

/// <summary>
/// Gives every request an id and writes it on each of its log lines.
/// It is the first middleware, so the log line about an exception has the id too.
/// </summary>
public class CorrelationIdMiddleware(RequestDelegate next)
{
    private const string HeaderName = "X-Correlation-ID";

    public async Task InvokeAsync(HttpContext context)
    {
        // A client can send its own id. Then one search finds the same action on both sides.
        var sentId = context.Request.Headers[HeaderName].FirstOrDefault();

        // It ends up in the log, so only a real id is accepted and not any text.
        var correlationId = Guid.TryParse(sentId, out var id) ? id : Guid.CreateVersion7();

        // Returned to the client, so a user can send it to support together with the problem.
        context.Response.Headers[HeaderName] = correlationId.ToString();

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}
