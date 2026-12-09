namespace Forum.Bff.Auth;

// GET /bff/user: who is signed in (their user ID, the token's "sub", and email) and until when. Never
// carries a token.
public sealed record UserInfoResponse(string Id, string Email, DateTimeOffset ExpiresAt);

// POST /bff/logout: the identity provider's end-session URL for the client to navigate to, or
// null when only the BFF session could be ended.
public sealed record LogoutResponse(string? LogoutUrl);
