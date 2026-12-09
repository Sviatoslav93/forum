using Forum.Moderation.Api.Features;
using Forum.Moderation.Api.Infrastructure.Auth;
using Forum.Moderation.Api.Infrastructure.Http;
using Forum.Moderation.Api.Infrastructure.Persistence;
using Forum.ServiceDefaults;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddModerationOpenApi();
builder.AddModerationDb();
builder.AddModerationAuthentication();

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.AddFeatures();

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    using var migrationScope = app.Services.CreateScope();
    await migrationScope.ServiceProvider.GetRequiredService<ModerationDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

app.MapFeatures();
app.MapModerationOpenApi();

await app.RunAsync();

public partial class Program;
