using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AiTasks.Host;

/// <summary>
/// How the server knows who is asking. It sits behind Cloudflare Access, which signs in the person
/// (or checks the laptop's service token) and passes a signed token on every request.
/// </summary>
public record AccessOptions(string Issuer, string Audience, HashSet<string> Emails, string? SyncClient)
{
    public const string TokenHeader = "Cf-Access-Jwt-Assertion";
    public string CertsUrl => Issuer + "/cdn-cgi/access/certs";

    public static AccessOptions From(IConfiguration config)
    {
        string Need(string key) => config[key] is { Length: > 0 } v
            ? v.Trim()
            : throw new InvalidOperationException($"Server mode needs {key}.");

        // Accept "myteam", "myteam.cloudflareaccess.com" or the full URL.
        var team = Need("AITASKS_ACCESS_TEAM").TrimEnd('/');
        if (!team.Contains('.')) team += ".cloudflareaccess.com";
        if (!team.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) team = "https://" + team;

        var emails = Need("AITASKS_ACCESS_EMAILS").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new AccessOptions(team, Need("AITASKS_ACCESS_AUD"),
            new HashSet<string>(emails, StringComparer.OrdinalIgnoreCase),
            config["AITASKS_ACCESS_SYNC_CLIENT"] is { Length: > 0 } c ? c.Trim() : null);
    }
}

/// <summary>Who a verified token speaks for: a signed-in person, or the laptop's service token.</summary>
public record AccessCaller(string? Email, string? ServiceClient);

/// <summary>Access's signing keys, fetched from the team's certs endpoint and refreshed when a new key id shows up.</summary>
public class AccessKeys(IHttpClientFactory http, AccessOptions options, TimeProvider clock)
{
    public const string HttpClientName = "access-certs";
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(6);
    private static readonly TimeSpan MinRefetch = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private IList<SecurityKey> _keys = [];
    private DateTimeOffset _fetchedAt = DateTimeOffset.MinValue;

    public async Task<IList<SecurityKey>> Get(string? keyId, CancellationToken cancel)
    {
        var age = clock.GetUtcNow() - _fetchedAt;
        var known = keyId is null || _keys.Any(k => k.KeyId == keyId);
        // Keys rotate about every six weeks. An unknown key id means a rotation, or a forged token:
        // refetch for it, but no more than once a minute.
        if (age < MaxAge && (known || age < MinRefetch)) return _keys;

        await _gate.WaitAsync(cancel);
        try
        {
            if (clock.GetUtcNow() - _fetchedAt < MinRefetch) return _keys;
            var json = await http.CreateClient(HttpClientName).GetStringAsync(options.CertsUrl, cancel);
            _keys = new JsonWebKeySet(json).GetSigningKeys();
            _fetchedAt = clock.GetUtcNow();
            return _keys;
        }
        finally { _gate.Release(); }
    }
}

public class AccessVerifier(AccessKeys keys, AccessOptions options, ILogger<AccessVerifier> logger)
{
    private readonly JsonWebTokenHandler _handler = new();

    /// <summary>Returns who the token speaks for, or null when it is missing, forged, expired or for another application.</summary>
    public async Task<AccessCaller?> Verify(string? token, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(token) || !_handler.CanReadToken(token)) return null;
        IList<SecurityKey> signingKeys;
        try { signingKeys = await keys.Get(_handler.ReadJsonWebToken(token).Kid, cancel); }
        catch (HttpRequestException e)
        {
            logger.LogError(e, "Could not fetch Cloudflare Access signing keys from {Url}", options.CertsUrl);
            return null;
        }

        var result = await _handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = options.Issuer,
            ValidAudience = options.Audience,
            IssuerSigningKeys = signingKeys,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        });
        if (!result.IsValid)
        {
            logger.LogWarning("Rejected an Access token: {Reason}", result.Exception?.GetType().Name);
            return null;
        }

        string? Claim(string name) => result.Claims.TryGetValue(name, out var v) && v is string { Length: > 0 } s ? s : null;
        return new AccessCaller(Claim("email"), Claim("common_name"));
    }
}

public static class AccessMiddleware
{
    /// <summary>
    /// Every request must carry a valid Access token. A listed email may do anything;
    /// the sync service token may only reach the sync endpoints.
    /// </summary>
    public static void UseCloudflareAccess(this IApplicationBuilder app)
    {
        var options = app.ApplicationServices.GetRequiredService<AccessOptions>();
        app.Use(async (ctx, next) =>
        {
            if (ctx.Request.Path == "/healthz") { await next(); return; }

            var verifier = ctx.RequestServices.GetRequiredService<AccessVerifier>();
            var caller = await verifier.Verify(ctx.Request.Headers[AccessOptions.TokenHeader], ctx.RequestAborted);
            if (caller is null)
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { error = "A valid Cloudflare Access token is required." });
                return;
            }

            var person = caller.Email is not null && options.Emails.Contains(caller.Email);
            var syncClient = caller.Email is null && options.SyncClient is not null && caller.ServiceClient == options.SyncClient
                             && ctx.Request.Path.StartsWithSegments("/sync");
            if (!person && !syncClient)
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { error = "This account has no access to these tasks." });
                return;
            }
            await next();
        });
    }
}
