using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Forum.Discussions.Api.IntegrationTests.Fixtures;

// Access tokens shaped like the identity server's ("sub", "name", audience forum-api), signed with a test
// key that the factory makes the API trust instead of the identity server's published keys.
public static class TestTokens
{
    public const string Issuer = "http://identity.test/";
    public const string Audience = "forum-api";

    public static readonly SymmetricSecurityKey SigningKey = new(Encoding.UTF8.GetBytes(new string('k', 64)));

    public static string For(Guid userId, string name, string audience = Audience) =>
        new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = Issuer,
                Audience = audience,
                Subject = new ClaimsIdentity([new Claim("sub", userId.ToString()), new Claim("name", name)]),
                Expires = DateTime.UtcNow.AddHours(1),
                SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
            }
        );
}
