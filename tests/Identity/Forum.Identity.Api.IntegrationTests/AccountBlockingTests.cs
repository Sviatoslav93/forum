using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Forum.Contracts.Identity;
using Forum.Contracts.Moderation;
using Forum.Identity.Api.IntegrationTests.Fixtures;
using FunctionalPrimitives.Errors;

namespace Forum.Identity.Api.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class AccountBlockingTests(PostgresContainerFixture postgres) : IAsyncLifetime
{
    private const string Password = "correct-horse";

    private IdentityWebApplicationFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new IdentityWebApplicationFactory(postgres.Container.GetConnectionString());
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DeleteDatabaseAsync();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ThresholdReached_BlocksTheAccount_SoItGetsNoMoreTokens()
    {
        var browser = new OidcBrowser(_factory.CreateBrowser());
        var email = NewEmail();
        var code = await browser.RegisterAndGetCodeAsync(email, Password);
        var userId = await UserIdAsync(email);

        (await _factory.DeliverAsync(ThresholdReached(userId))).IsSuccess.ShouldBeTrue();

        (await _factory.IsLockedOutAsync(email)).ShouldBeTrue();
        var response = await browser.RedeemAsync(code);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("error")
            .GetString()
            .ShouldBe("invalid_grant");
    }

    [Fact]
    public async Task ThresholdReached_PublishesUserBlocked()
    {
        var email = NewEmail();
        await new OidcBrowser(_factory.CreateBrowser()).RegisterAndGetCodeAsync(email, Password);
        var userId = await UserIdAsync(email);

        await _factory.DeliverAsync(ThresholdReached(userId));

        var message = (await _factory.OutboxMessagesAsync()).ShouldHaveSingleItem();
        message.Type.ShouldBe(nameof(UserBlocked));
        JsonSerializer.Deserialize<UserBlocked>(message.Payload, JsonSerializerOptions.Web)!.UserId.ShouldBe(userId);
    }

    [Fact]
    public async Task ThresholdReached_RedeliveredOrRepeated_PublishesUserBlockedOnce()
    {
        var email = NewEmail();
        await new OidcBrowser(_factory.CreateBrowser()).RegisterAndGetCodeAsync(email, Password);
        var userId = await UserIdAsync(email);
        var reached = ThresholdReached(userId);

        (await _factory.DeliverAsync(reached)).IsSuccess.ShouldBeTrue();
        (await _factory.DeliverAsync(reached)).IsSuccess.ShouldBeTrue();
        (await _factory.DeliverAsync(ThresholdReached(userId))).IsSuccess.ShouldBeTrue();

        (await _factory.OutboxMessagesAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ThresholdReached_UnknownUser_FailsWithNotFound_AndPublishesNothing()
    {
        var result = await _factory.DeliverAsync(ThresholdReached(Guid.NewGuid()));

        result.Errors.ShouldHaveSingleItem().ShouldBeOfType<NotFoundError>();
        (await _factory.OutboxMessagesAsync()).ShouldBeEmpty();
    }

    private async Task<Guid> UserIdAsync(string email) =>
        Guid.Parse((await _factory.FindUserAsync(email)).ShouldNotBeNull().Id);

    private static UserReportThresholdReached ThresholdReached(Guid userId) =>
        new(Guid.CreateVersion7(), DateTimeOffset.UtcNow, userId, ValidReporterCount: 5, Threshold: 5);

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";
}
