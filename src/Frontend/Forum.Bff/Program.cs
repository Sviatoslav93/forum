using System.Net;
using System.Net.Http.Headers;
using Forum.Bff.Auth;
using Forum.ServiceDefaults;
using Microsoft.AspNetCore.Authentication;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddProblemDetails();
builder.AddBffAuthentication();

// Routes and clusters live in appsettings.json ("ReverseProxy"): one route per bounded context
// (/api/posts → Discussions), each with "AuthorizationPolicy": "default", so an anonymous call is a
// 401 here and never reaches the API. Cluster addresses (http://discussions) come from Aspire
// service discovery.
builder
    .Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver()
    .AddTransforms(context =>
    {
        // The APIs authenticate with bearer tokens, not cookies: drop the session cookie and
        // send the session's JWT (from its ticket in Redis) instead.
        context.AddRequestHeaderRemove("Cookie");
        context.AddRequestTransform(async transform =>
        {
            var token = await transform.HttpContext.GetTokenAsync(BffAuth.AccessTokenName);
            if (!string.IsNullOrEmpty(token))
            {
                transform.ProxyRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        });

        // The API rejected the token (e.g. it expired): end the BFF session too, so the
        // client's next /bff/user call says "signed out" and it shows the login button.
        context.AddResponseTransform(async transform =>
        {
            if (transform.ProxyResponse?.StatusCode == HttpStatusCode.Unauthorized)
            {
                await transform.HttpContext.SignOutAsync();
            }
        });
    });

var app = builder.Build();

app.MapDefaultEndpoints();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseMiddleware<CsrfHeaderMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

// The Angular production build (wwwroot), from the same origin, so the session cookie works
// without CORS. In development the Angular dev server serves the app and proxies to here.
app.UseStaticFiles();

app.MapBffAuthEndpoints();
app.MapReverseProxy();

// Unknown /api or /bff paths are a 404, not the SPA's index.html.
app.MapFallback("/api/{**rest}", () => Results.NotFound());
app.MapFallback("/bff/{**rest}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

await app.RunAsync();

public partial class Program;
