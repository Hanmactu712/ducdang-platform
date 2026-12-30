using DucDang.Platform.Primitives.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Optional per-route <c>errorCode</c> overrides for HTTP <c>413 Payload Too Large</c> rejections.
/// </summary>
/// <remarks>
/// Configured via <c>PlatformHostProfile</c> to return domain-specific RFC 7807 error codes on webhook/upload routes.
/// </remarks>
public sealed class KernelBodySizeErrorCodeOptions
{
    /// <summary>Route Error Codes.</summary>
    public Dictionary<string, string> RouteErrorCodes { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Thrown when an incoming HTTP request body exceeds its configured global or per-route byte limit.
/// Caught by <see cref="KernelExceptionHandlerMiddleware"/> and translated into RFC 7807 <c>413</c>.
/// </summary>
public sealed class RequestPayloadTooLargeException(long limitBytes, string errorCode)
    : Exception($"Request payload exceeded maximum allowed size of {limitBytes} bytes.")
{
    /// <summary>Limit Bytes.</summary>
    public long LimitBytes { get; } = limitBytes;
    /// <summary>Error Code.</summary>
    public string ErrorCode { get; } = errorCode;
}

/// <summary>
/// Enforces global and per-route streaming request body-size limits without buffering the body in memory,
/// and normalizes bodiless <c>GET</c>/<c>DELETE</c>/<c>HEAD</c> requests carrying empty JSON <c>Content-Type</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelBodySizeLimitMiddleware(
    RequestDelegate next,
    IOptionsMonitor<PlatformHostOptions> hostOptions,
    IOptionsMonitor<KernelBodySizeErrorCodeOptions>? errorCodeOptions = null)
{
    /// <summary>Invoke Async.</summary>
    /// <param name="context">context.</param>
    /// <returns>Operation result.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var currentHostOpts = hostOptions?.CurrentValue ?? new PlatformHostOptions();
        var currentErrorCodeOpts = errorCodeOptions?.CurrentValue ?? new KernelBodySizeErrorCodeOptions();

        // Clear Content-Type on bodiless GET/DELETE/HEAD requests so FastEndpoints doesn't fail JSON deserialization
        var method = context.Request.Method;
        if ((HttpMethods.IsGet(method) || HttpMethods.IsDelete(method) || HttpMethods.IsHead(method))
            && (context.Request.ContentLength is null or 0)
            && !string.IsNullOrEmpty(context.Request.ContentType))
        {
            context.Request.ContentType = null;
        }

        var path = context.Request.Path.Value ?? "/";
        var limit = ResolveBodySizeLimit(path, currentHostOpts);
        var errorCode = ResolveErrorCode(path, currentErrorCodeOpts);

        var maxBodyFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (maxBodyFeature is { IsReadOnly: false })
        {
            maxBodyFeature.MaxRequestBodySize = limit;
        }

        if (context.Request.ContentLength is long contentLength && contentLength > limit)
        {
            throw new RequestPayloadTooLargeException(limit, errorCode);
        }

        var originalBody = context.Request.Body;
        if (originalBody is not null && originalBody != Stream.Null)
        {
            context.Request.Body = new CountingReadStream(originalBody, limit, errorCode);
        }

        try
        {
            await next(context);
        }
        finally
        {
            context.Request.Body = originalBody!;
        }
    }

    internal static long ResolveBodySizeLimit(string path, PlatformHostOptions options)
    {
        var bestMatchLen = -1;
        var resolvedLimit = options.DefaultMaxRequestBodyBytes;

        foreach (var (routePrefix, limit) in options.RouteBodySizeLimits)
        {
            if (IsRouteMatch(path, routePrefix) && routePrefix.Length > bestMatchLen)
            {
                bestMatchLen = routePrefix.Length;
                resolvedLimit = limit;
            }
        }

        return resolvedLimit;
    }

    internal static string ResolveErrorCode(string path, KernelBodySizeErrorCodeOptions options)
    {
        var bestMatchLen = -1;
        var resolvedCode = PlatformErrorCodes.PayloadTooLarge;

        foreach (var (routePrefix, code) in options.RouteErrorCodes)
        {
            if (IsRouteMatch(path, routePrefix) && routePrefix.Length > bestMatchLen && !string.IsNullOrWhiteSpace(code))
            {
                bestMatchLen = routePrefix.Length;
                resolvedCode = code;
            }
        }

        return resolvedCode;
    }

    private static bool IsRouteMatch(string requestPath, string routePrefix)
    {
        if (string.IsNullOrWhiteSpace(routePrefix))
        {
            return false;
        }

        if (requestPath.Equals(routePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var normalized = routePrefix;
        if (normalized.Contains('{'))
        {
            var braceIdx = normalized.IndexOf('{');
            normalized = normalized[..braceIdx];
        }

        normalized = normalized.TrimEnd('/');
        if (normalized.Length == 0)
        {
            return routePrefix.Trim() == "/";
        }

        return requestPath.Equals(normalized, StringComparison.OrdinalIgnoreCase)
            || (requestPath.StartsWith(normalized, StringComparison.OrdinalIgnoreCase)
                && requestPath.Length > normalized.Length
                && requestPath[normalized.Length] == '/');
    }

    private sealed class CountingReadStream(Stream inner, long maxBytes, string errorCode) : Stream
    {
        private long _bytesRead;

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush() => inner.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = inner.Read(buffer, offset, count);
            AccountBytes(read);
            return read;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            var read = await inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
            AccountBytes(read);
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            AccountBytes(read);
            return read;
        }

        private void AccountBytes(int read)
        {
            if (read <= 0)
            {
                return;
            }

            _bytesRead += read;
            if (_bytesRead > maxBytes)
            {
                throw new RequestPayloadTooLargeException(maxBytes, errorCode);
            }
        }
    }
}
