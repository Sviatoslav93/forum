using System.Data.Common;
using Forum.Moderation.Api.Domain.Reports;
using Microsoft.Extensions.AI;
using OllamaSharp;

namespace Forum.Moderation.Api.Infrastructure.Assessors;

public static class AssessorSetup
{
    /// <summary>
    /// The Aspire resource name of the Ollama model, and so the name of its connection string:
    /// "Endpoint=http://...;Model=qwen2.5:7b".
    /// </summary>
    public const string ConnectionStringName = "assessor";

    /// <summary>
    /// How long one assessment may take. A local model on a CPU, or one that is still loading, needs far more
    /// than the 10 seconds the shared HTTP resilience defaults allow.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(3);

    /// <summary>Registers <see cref="IReportAssessor"/> as a language model served by Ollama.</summary>
    public static WebApplicationBuilder AddReportAssessor(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"AI assessment is on, but connection string '{ConnectionStringName}' is not set."
            );
        var (endpoint, model) = Parse(connectionString);

        // Built by hand, not through IHttpClientFactory: the factory's defaults (Forum.ServiceDefaults) add the
        // standard resilience handler, whose short timeouts and retries don't fit a slow, expensive call. The
        // consumer host retries a failed assessment instead.
        builder.Services.AddChatClient(_ => new OllamaApiClient(
            new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
            {
                BaseAddress = endpoint,
                Timeout = Timeout,
            },
            model
        ));
        builder.Services.AddSingleton<IReportAssessor, LanguageModelReportAssessor>();
        return builder;
    }

    private static (Uri Endpoint, string Model) Parse(string connectionString)
    {
        var parts = new DbConnectionStringBuilder { ConnectionString = connectionString };
        if (
            !parts.TryGetValue("Endpoint", out var endpoint)
            || !Uri.TryCreate(endpoint?.ToString(), UriKind.Absolute, out var uri)
            || !parts.TryGetValue("Model", out var model)
            || string.IsNullOrWhiteSpace(model?.ToString())
        )
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' must be \"Endpoint=<url>;Model=<name>\"."
            );
        }

        return (uri, model.ToString()!);
    }
}
