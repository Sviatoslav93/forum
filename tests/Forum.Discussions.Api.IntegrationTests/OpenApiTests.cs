using System.Net;
using System.Text.Json;
using Forum.Discussions.Api.IntegrationTests.Fixtures;

namespace Forum.Discussions.Api.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class OpenApiTests(PostgresContainerFixture postgres) : IAsyncLifetime
{
    private static readonly Uri Document = new("/openapi/v1.json", UriKind.Relative);

    private DiscussionsWebApplicationFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new DiscussionsWebApplicationFactory(postgres.Container.GetConnectionString());
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Document_InDevelopment_IsServedWithoutToken()
    {
        var response = await _factory.CreateClient().GetAsync(Document);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Document_IsOpenApi31()
    {
        // Most client generators cannot read 3.2 yet.
        using var document = await GetDocumentAsync();

        document.RootElement.GetProperty("openapi").GetString().ShouldStartWith("3.1");
    }

    [Fact]
    public async Task Document_DescribesCreatePost()
    {
        using var document = await GetDocumentAsync();

        var post = document.RootElement.GetProperty("paths").GetProperty("/api/posts").GetProperty("post");
        post.GetProperty("operationId").GetString().ShouldBe("CreatePost");
        ResponseCodes(post).ShouldBe(["201", "400", "401", "403"], ignoreOrder: true);
        post.TryGetProperty("requestBody", out _).ShouldBeTrue();
        post.GetProperty("security").GetArrayLength().ShouldBePositive();
    }

    [Fact]
    public async Task Document_DescribesListPosts()
    {
        using var document = await GetDocumentAsync();

        var get = document.RootElement.GetProperty("paths").GetProperty("/api/posts").GetProperty("get");
        get.GetProperty("operationId").GetString().ShouldBe("ListPosts");
        ResponseCodes(get).ShouldBe(["200", "400", "401"], ignoreOrder: true);
        get.GetProperty("parameters")
            .EnumerateArray()
            .Select(p => p.GetProperty("name").GetString())
            .ShouldBe(["limit", "before"], ignoreOrder: true);
        get.GetProperty("security").GetArrayLength().ShouldBePositive();
    }

    [Fact]
    public async Task Document_DeclaresBearerSecurityScheme()
    {
        using var document = await GetDocumentAsync();

        var bearer = document
            .RootElement.GetProperty("components")
            .GetProperty("securitySchemes")
            .GetProperty("Bearer");
        bearer.GetProperty("type").GetString().ShouldBe("http");
        bearer.GetProperty("scheme").GetString().ShouldBe("bearer");
    }

    private async Task<JsonDocument> GetDocumentAsync()
    {
        var json = await _factory.CreateClient().GetStringAsync(Document);
        return JsonDocument.Parse(json);
    }

    private static string[] ResponseCodes(JsonElement operation) =>
        [.. operation.GetProperty("responses").EnumerateObject().Select(r => r.Name)];
}
