using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using DucDang.Platform.Hosting.Common;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Step-10 post-authorization middleware that delegates authenticated user lifecycle verification to the
/// service-local <see cref="IUserLifecycleGuard"/> projection without making cross-service HTTP calls.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class UserLifecycleGuardMiddleware(RequestDelegate next)
{
    private static readonly JsonSerializerOptions ProblemJsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Evaluates lifecycle guard policy for authenticated non-anonymous endpoints.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var action = (endpoint?.Metadata.GetMetadata<RequireUserLifecycleActionAttribute>()
                ?? endpoint?.Metadata.GetMetadata<FastEndpoints.EndpointDefinition>()?.EndpointType
                    .GetCustomAttribute<RequireUserLifecycleActionAttribute>(inherit: true))
            ?.Action ?? UserLifecycleAction.Standard;
        if (action == UserLifecycleAction.WebhookOrSystem)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var identity = context.RequestServices.GetService<ICurrentIdentity>();
        if (identity is null || !identity.IsAuthenticated || identity.UserId is null || identity.UserId == Guid.Empty)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var guard = context.RequestServices.GetService<IUserLifecycleGuard>();
        if (guard is null)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var firebaseUid = identity.FirebaseUid
            ?? context.User.FindFirst("firebase_uid")?.Value
            ?? context.User.FindFirst("sub")?.Value;

        var resolvedUserId = identity.UserId.Value;
        var resolver = context.RequestServices.GetService<ICanonicalUserIdResolver>();
        if (resolver is not null)
        {
            resolvedUserId = await resolver.ResolveAsync(resolvedUserId, firebaseUid, context.RequestAborted)
                .ConfigureAwait(false);
        }

        var decision = await guard.EvaluateAsync(resolvedUserId, firebaseUid, action, context.RequestAborted)
            .ConfigureAwait(false);

        if (decision.IsAllowed)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var statusCode = decision.HttpStatusCode > 0 ? decision.HttpStatusCode : StatusCodes.Status403Forbidden;
        var errorCode = string.IsNullOrWhiteSpace(decision.ErrorCode)
            ? PlatformErrorCodes.Forbidden
            : decision.ErrorCode;

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode == StatusCodes.Status401Unauthorized ? "Token refresh required" : "Account action restricted",
            Detail = decision.Reason ?? "Caller account lifecycle state prevents this operation.",
            Instance = context.Request.Path
        };
        problem.Extensions["errorCode"] = errorCode;

        var correlationId = ProblemDetailsExtensions.ResolveCorrelationId(context);
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            problem.Extensions["correlationId"] = correlationId;
        }

        await JsonSerializer.SerializeAsync(context.Response.Body, problem, ProblemJsonOptions, context.RequestAborted)
            .ConfigureAwait(false);
    }
}
