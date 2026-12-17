using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// One PostgreSQL server for local dev; each service owns its own database on it and never reads
// another's.
var postgres = builder.AddPostgres("postgres").WithDataVolume();
var identityDb = postgres.AddDatabase("identity-db", databaseName: "identity");
var discussionsDb = postgres.AddDatabase("discussions-db", databaseName: "discussions");
var moderationDb = postgres.AddDatabase("moderation-db", databaseName: "moderation");

// The message broker for integration events. Each service publishes from its own outbox and consumes
// from its own queue (see Forum.BuildingBlocks.Messaging); the management UI shows the queues.
var messaging = builder.AddRabbitMQ("messaging").WithManagementPlugin().WithDataVolume();

// The BFF's session store: each signed-in user's tokens live here, and the session cookie carries only
// the key. Also holds the BFF's Data Protection keys, so sessions survive a BFF restart.
var redis = builder.AddRedis("redis").WithDataVolume();

// AI assessment of reports: a local language model in an Ollama container. The first run downloads the model
// (~4.7 GB) into the volume. Moderation waits for it, then has it judge every reported post against the forum
// rules. Settings (command line, e.g. `-- Ollama:Gpu=false`, or environment, e.g. Ollama__Gpu=false):
// - Ollama:Gpu (default true) runs the container on the GPU (--gpus all, needs the NVIDIA container runtime);
//   false runs it on the CPU, where an assessment takes tens of seconds.
// - Moderation:Assessment (default true); false runs without the model: reports then count at once.
IResourceBuilder<OllamaModelResource>? assessor = null;
if (builder.Configuration.GetValue("Moderation:Assessment", true))
{
    var ollama = builder.AddOllama("ollama").WithDataVolume();
    if (builder.Configuration.GetValue("Ollama:Gpu", true))
    {
        ollama.WithGPUSupport();
    }

    assessor = ollama.AddModel("assessor", "qwen2.5:7b");
}

// The BFF's client secret at the identity provider: generated once, kept in user secrets.
var bffClientSecret = builder.AddParameter(
    "bff-client-secret",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true
);

// Identity provider: Forum.Identity.Api (OpenIddict + ASP.NET Core Identity) owns accounts, the
// login/register pages and token signing. Its port is pinned (5300, in its launchSettings.json)
// because the token issuer (http://localhost:5300/) must look the same to the browser and the BFF.
var identity = builder
    .AddDotnetProject("identity", "../Forum.Identity.Api/Forum.Identity.Api.csproj")
    .WithReference(identityDb)
    .WaitFor(identityDb)
    .WithReference(messaging)
    .WaitFor(messaging)
    .WithEnvironment("Identity__Clients__Bff__ClientSecret", bffClientSecret);

// Discussions: posts. Accepts the identity server's access tokens (audience forum-api) and keeps its own
// copy of blocked users. Port 5400 (launchSettings.json). The browser reaches it through the BFF (/api/posts).
var discussions = builder
    .AddDotnetProject("discussions", "../Forum.Discussions.Api/Forum.Discussions.Api.csproj")
    .WithReference(discussionsDb)
    .WaitFor(discussionsDb)
    .WithReference(messaging)
    .WaitFor(messaging)
    .WithEnvironment("Auth__Authority", identity.GetEndpoint("http"))
    .WaitFor(identity)
    // The Scalar API reference (Development only), linked from the dashboard.
    .WithUrlForEndpoint("http", _ => new ResourceUrlAnnotation { Url = "/scalar", DisplayText = "API reference" });

// Moderation: reports about users. Keeps its own copies of posts (PostCreated) and blocked users
// (UserBlocked), and publishes UserReportThresholdReached when enough users report someone. Port 5500
// (launchSettings.json). The browser reaches it through the BFF (/api/reports).
var moderation = builder
    .AddDotnetProject("moderation", "../Forum.Moderation.Api/Forum.Moderation.Api.csproj")
    .WithReference(moderationDb)
    .WaitFor(moderationDb)
    .WithReference(messaging)
    .WaitFor(messaging)
    .WithEnvironment("Auth__Authority", identity.GetEndpoint("http"))
    .WaitFor(identity)
    .WithUrlForEndpoint("http", _ => new ResourceUrlAnnotation { Url = "/scalar", DisplayText = "API reference" });
if (assessor is not null)
{
    moderation.WithReference(assessor).WaitFor(assessor).WithEnvironment("Moderation__Assessment__Enabled", "true");
}

// Backend-for-frontend: owns the session cookie, signs users in through Identity, keeps their tokens in
// Redis and proxies /api/posts to Discussions and /api/reports to Moderation with the user's access token.
// Port 5200 (launchSettings.json).
var bff = builder
    .AddDotnetProject("bff", "../Frontend/Forum.Bff/Forum.Bff.csproj")
    .WithExternalHttpEndpoints()
    .WithEnvironment("Auth__Authority", identity.GetEndpoint("http"))
    .WithEnvironment("Auth__ClientSecret", bffClientSecret)
    .WithReference(redis)
    .WaitFor(redis)
    .WaitFor(identity)
    .WithReference(discussions)
    .WaitFor(discussions)
    .WithReference(moderation)
    .WaitFor(moderation);

// The Angular dev server on http://localhost:4200. Its proxy (proxy.conf.json) sends /bff, /api
// and the OpenID Connect callbacks to the BFF, so the browser only ever sees one origin.
builder
    .AddJavaScriptApp("client", "../Frontend/forum-client", "start")
    .WithHttpEndpoint(port: 4200, isProxied: false)
    .WithExternalHttpEndpoints()
    .WaitFor(bff);

await builder.Build().RunAsync();
