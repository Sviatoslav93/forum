namespace Forum.Bff.Auth;

// Every /api and /bff request must carry "X-CSRF: 1". Browsers only let another site send a
// custom header after a CORS preflight, and the BFF allows no cross-origin requests, so a
// forged request from another site can't include it. Together with the SameSite=Strict
// cookie this stops CSRF without anti-forgery tokens.
internal sealed class CsrfHeaderMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        var isProtected =
            (path.StartsWithSegments("/api") || path.StartsWithSegments("/bff"))
            && !IsSignInNavigation(context.Request);

        if (isProtected && context.Request.Headers[BffAuth.CsrfHeaderName] != "1")
        {
            await Results
                .Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    detail: $"The '{BffAuth.CsrfHeaderName}: 1' header is required."
                )
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    // GET /bff/login and /bff/register are plain browser navigations (they can't carry the
    // header) and only redirect to the identity provider, so a forged one changes nothing.
    private static bool IsSignInNavigation(HttpRequest request) =>
        HttpMethods.IsGet(request.Method)
        && (
            request.Path.Equals("/bff/login", StringComparison.OrdinalIgnoreCase)
            || request.Path.Equals("/bff/register", StringComparison.OrdinalIgnoreCase)
        );
}
