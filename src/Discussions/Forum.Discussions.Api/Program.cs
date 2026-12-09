using Forum.Discussions.Api.Features;
using Forum.Discussions.Api.Infrastructure.Auth;
using Forum.Discussions.Api.Infrastructure.Http;
using Forum.Discussions.Api.Infrastructure.Persistence;
using Forum.ServiceDefaults;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddDiscussionsOpenApi();
builder.AddDiscussionsDb();
builder.AddDiscussionsAuthentication();

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddFeatures();

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    using var migrationScope = app.Services.CreateScope();
    await migrationScope.ServiceProvider.GetRequiredService<DiscussionsDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

app.MapFeatures();
app.MapDiscussionsOpenApi();

await app.RunAsync();

public partial class Program;
