using System.Net;
using System.Text.Json;
using Forum.Moderation.Api.IntegrationTests.Fixtures;

namespace Forum.Moderation.Api.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class OpenApiTests(PostgresContainerFixture postgres) : IAsyncLifetime
{
    private static readonly Uri Document = new("/openapi/v1.json", UriKind.Relative);

    private ModerationWebApplicationFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new ModerationWebApplicationFactory(postgres.Container.GetConnectionString());
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Document_IsOpenApi31()
    {
        using var document = await GetDocumentAsync();

        document.RootElement.GetProperty("openapi").GetString().ShouldStartWith("3.1");
    }

    [Fact]
    public async Task Document_DescribesSubmitReport()
    {
        using var document = await GetDocumentAsync();

        var post = document.RootElement.GetProperty("paths").GetProperty("/api/reports").GetProperty("post");
        post.GetProperty("operationId").GetString().ShouldBe("SubmitReport");
        ResponseCodes(post).ShouldBe(["201", "400", "401", "403", "404", "409"], ignoreOrder: true);
        post.GetProperty("security").GetArrayLength().ShouldBePositive();
    }

    [Fact]
    public async Task Document_DescribesGetReportedUser()
    {
        using var document = await GetDocumentAsync();

        var get = document
            .RootElement.GetProperty("paths")
            .GetProperty("/api/reports/users/{userId}")
            .GetProperty("get");
        get.GetProperty("operationId").GetString().ShouldBe("GetReportedUser");
        ResponseCodes(get).ShouldBe(["200", "401", "404"], ignoreOrder: true);
        get.GetProperty("security").GetArrayLength().ShouldBePositive();
    }

    private async Task<JsonDocument> GetDocumentAsync()
    {
        var response = await _factory.CreateClient().GetAsync(Document);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static string[] ResponseCodes(JsonElement operation) =>
        [.. operation.GetProperty("responses").EnumerateObject().Select(r => r.Name)];
}
