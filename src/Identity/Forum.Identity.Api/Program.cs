using Forum.Identity.Api.Accounts;
using Forum.Identity.Api.Auth;
using Forum.Identity.Api.Db;
using Forum.Identity.Api.Endpoints;
using Forum.ServiceDefaults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddIdentityDb();

// The email is the username. Only a minimum length for passwords, no email confirmation.
// Lockout is on: blocking an account sets a permanent lockout (Accounts/BlockAccount).
builder
    .Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredUniqueChars = 1;
        options.SignIn.RequireConfirmedAccount = false;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<ForumIdentityDbContext>()
    .AddDefaultTokenProviders();

// The sign-in session at the identity server (its own SSO session, separate from the BFF's).
// Named explicitly: browsers share cookies across ports, and the BFF runs on the same host locally.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "forum.identity";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.LoginPath = "/Account/Login";
});

builder.AddForumOpenIddict();
builder.AddAccounts();
builder.Services.AddHostedService<ClientSeeder>();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddHostedService<DemoUserSeeder>();
}

builder.Services.AddRazorPages();

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    // Apply pending migrations before the seeders run (they start with the host, after this).
    using var migrationScope = app.Services.CreateScope();
    await migrationScope.ServiceProvider.GetRequiredService<ForumIdentityDbContext>().Database.MigrateAsync();
}
else
{
    app.UseExceptionHandler("/Error");
}

app.UseAuthentication();
app.UseAuthorization();

app.MapConnectEndpoints();
app.MapRazorPages();

await app.RunAsync();

public partial class Program;
