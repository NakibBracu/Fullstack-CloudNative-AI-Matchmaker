namespace API.Helpers;

/// <summary>
/// Issuer and audience values stamped into every JWT this API signs with "TokenKey".
/// Both token types share one signing key, so the audience is what tells them apart:
/// a Google external-registration token can no longer be used as a login token, or the other way round.
/// </summary>
public static class AuthTokenConstants
{
    public const string Issuer = "MatchMaking.API";

    // Normal login (access) tokens, accepted by [Authorize] endpoints and SignalR hubs.
    public const string AccessAudience = "MatchMaking.Client";

    // 30-minute tokens used only to finish a Google sign-up at /register/external.
    public const string ExternalRegistrationAudience = "MatchMaking.ExternalRegistration";
}
