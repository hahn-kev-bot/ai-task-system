// Throwaway stub for the "Prove the connector path end to end" ticket.
// One process: an MCP server (Streamable HTTP, stateless) and the smallest OAuth 2.1
// authorization server that Claude's custom connectors accept. Not production code.

using System.ComponentModel;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Server;

// Local mode: `--stdio` runs only the two tools over stdio, with no HTTP and no sign-in.
// Claude starts the process itself, so nothing has to be kept running on the laptop.
if (args.Contains("--stdio"))
{
    var local = Host.CreateApplicationBuilder(args);
    local.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
    local.Services.AddSingleton(new Store(Env("DATA_DIR") ?? "data"));
    local.Services.AddHttpContextAccessor();
    local.Services.AddMcpServer().WithStdioServerTransport().WithTools<StubTools>();
    await local.Build().RunAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args);

var publicUrl = (Env("PUBLIC_URL") ?? "http://localhost:5080").TrimEnd('/');
var password = Env("STUB_PASSWORD") ?? throw new InvalidOperationException("Set STUB_PASSWORD");
var signingKey = Encoding.UTF8.GetBytes(Env("SIGNING_KEY") ?? throw new InvalidOperationException("Set SIGNING_KEY"));
if (signingKey.Length < 32) throw new InvalidOperationException("SIGNING_KEY must be at least 32 characters");
var accessMinutes = int.Parse(Env("ACCESS_TOKEN_MINUTES") ?? "15");
var resource = publicUrl + "/mcp";

var store = new Store(Env("DATA_DIR") ?? "data");
builder.Services.AddSingleton(store);
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithTools<StubTools>();

var app = builder.Build();

// ---- discovery -------------------------------------------------------------

object ResourceMetadata() => new
{
    resource,
    authorization_servers = new[] { publicUrl },
    bearer_methods_supported = new[] { "header" },
    scopes_supported = new[] { "stub", "offline_access" },
};
app.MapGet("/.well-known/oauth-protected-resource", ResourceMetadata);
app.MapGet("/.well-known/oauth-protected-resource/mcp", ResourceMetadata);

object ServerMetadata() => new
{
    issuer = publicUrl,
    authorization_endpoint = publicUrl + "/authorize",
    token_endpoint = publicUrl + "/token",
    registration_endpoint = publicUrl + "/register",
    response_types_supported = new[] { "code" },
    grant_types_supported = new[] { "authorization_code", "refresh_token" },
    code_challenge_methods_supported = new[] { "S256" },
    token_endpoint_auth_methods_supported = new[] { "none" },
    client_id_metadata_document_supported = true,
    scopes_supported = new[] { "stub", "offline_access" },
};
app.MapGet("/.well-known/oauth-authorization-server", ServerMetadata);
app.MapGet("/.well-known/oauth-authorization-server/mcp", ServerMetadata);

// ---- client registration (DCR). CIMD needs no endpoint: any client_id is accepted
// because the redirect URI allowlist below is what protects the code. ---------

app.MapPost("/register", async (HttpContext ctx) =>
{
    var body = await JsonNode.ParseAsync(ctx.Request.Body) as JsonObject ?? new JsonObject();
    var uris = (body["redirect_uris"] as JsonArray)?.Select(u => u?.GetValue<string>() ?? "").ToArray() ?? [];
    if (uris.Length == 0 || !uris.All(RedirectAllowed))
        return Results.Json(new { error = "invalid_redirect_uri" }, statusCode: 400);
    var clientId = "dcr-" + RandomToken(12);
    store.Log(ctx, "oauth.register", new { clientId, client_name = body["client_name"]?.ToString(), uris });
    return Results.Json(new
    {
        client_id = clientId,
        client_name = body["client_name"]?.ToString(),
        redirect_uris = uris,
        grant_types = new[] { "authorization_code", "refresh_token" },
        response_types = new[] { "code" },
        token_endpoint_auth_method = "none",
    }, statusCode: 201);
});

// ---- authorize: a one-field password page ------------------------------------

string[] authFields = ["response_type", "client_id", "redirect_uri", "code_challenge", "code_challenge_method", "state", "scope", "resource"];

app.MapGet("/authorize", (HttpContext ctx) =>
{
    var q = authFields.ToDictionary(f => f, f => ctx.Request.Query[f].ToString());
    return ValidateAuthRequest(q) is { } err ? Results.BadRequest(err) : Results.Content(LoginPage(q, null), "text/html");
});

app.MapPost("/authorize", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var q = authFields.ToDictionary(f => f, f => form[f].ToString());
    if (ValidateAuthRequest(q) is { } err) return Results.BadRequest(err);

    var user = form["user"].ToString().Trim();
    if (user.Length is 0 or > 40 || !FixedEquals(form["password"].ToString(), password))
    {
        await Task.Delay(1500);
        store.Log(ctx, "oauth.login_failed", new { user });
        return Results.Content(LoginPage(q, "Wrong password, or no name given."), "text/html");
    }

    var code = Sign(new JsonObject
    {
        ["typ"] = "code", ["sub"] = user, ["cid"] = q["client_id"], ["ruri"] = q["redirect_uri"],
        ["cc"] = q["code_challenge"], ["jti"] = RandomToken(8),
        ["exp"] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds(),
    });
    store.Log(ctx, "oauth.authorize", new { user, client_id = q["client_id"], redirect_uri = q["redirect_uri"], resource = q["resource"] });
    var sep = q["redirect_uri"].Contains('?') ? '&' : '?';
    var target = $"{q["redirect_uri"]}{sep}code={Uri.EscapeDataString(code)}";
    if (q["state"].Length > 0) target += "&state=" + Uri.EscapeDataString(q["state"]);
    return Results.Redirect(target);
});

// ---- token -------------------------------------------------------------------

app.MapPost("/token", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var grant = form["grant_type"].ToString();
    string sub, clientId;

    if (grant == "authorization_code")
    {
        var code = Verify(form["code"].ToString(), "code");
        if (code is null || !store.UseOnce(code["jti"]!.GetValue<string>())) return OAuthError("invalid_grant", "bad or used code");
        if (code["cid"]!.GetValue<string>() != form["client_id"].ToString()) return OAuthError("invalid_grant", "client mismatch");
        if (code["ruri"]!.GetValue<string>() != form["redirect_uri"].ToString()) return OAuthError("invalid_grant", "redirect mismatch");
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString())));
        if (!FixedEquals(challenge, code["cc"]!.GetValue<string>())) return OAuthError("invalid_grant", "PKCE failed");
        sub = code["sub"]!.GetValue<string>();
        clientId = code["cid"]!.GetValue<string>();
    }
    else if (grant == "refresh_token")
    {
        var rt = Verify(form["refresh_token"].ToString(), "refresh");
        if (rt is null) return OAuthError("invalid_grant", "bad refresh token");
        sub = rt["sub"]!.GetValue<string>();
        clientId = rt["cid"]!.GetValue<string>();
    }
    else return OAuthError("unsupported_grant_type", grant);

    store.Log(ctx, "oauth.token", new { grant, sub, clientId });
    ctx.Response.Headers.CacheControl = "no-store";
    return Results.Json(new
    {
        access_token = Sign(new JsonObject
        {
            ["typ"] = "access", ["sub"] = sub, ["cid"] = clientId, ["aud"] = resource,
            ["exp"] = DateTimeOffset.UtcNow.AddMinutes(accessMinutes).ToUnixTimeSeconds(),
        }),
        token_type = "Bearer",
        expires_in = accessMinutes * 60,
        refresh_token = Sign(new JsonObject
        {
            ["typ"] = "refresh", ["sub"] = sub, ["cid"] = clientId, ["jti"] = RandomToken(8),
            ["exp"] = DateTimeOffset.UtcNow.AddDays(90).ToUnixTimeSeconds(),
        }),
        scope = "stub offline_access",
    });
});

// ---- the MCP endpoint, behind the bearer check --------------------------------

app.Use(async (ctx, next) =>
{
    if (!ctx.Request.Path.StartsWithSegments("/mcp")) { await next(); return; }

    var header = ctx.Request.Headers.Authorization.ToString();
    var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? Verify(header[7..].Trim(), "access") : null;
    if (token is null || token["aud"]?.GetValue<string>() != resource)
    {
        store.Log(ctx, "mcp.unauthorized", new { hadHeader = header.Length > 0 });
        ctx.Response.StatusCode = 401;
        ctx.Response.Headers.WWWAuthenticate =
            $"Bearer resource_metadata=\"{publicUrl}/.well-known/oauth-protected-resource/mcp\"";
        return;
    }
    ctx.Items["sub"] = token["sub"]!.GetValue<string>();

    // Record which JSON-RPC call this is and who the client says it is.
    if (HttpMethods.IsPost(ctx.Request.Method))
    {
        ctx.Request.EnableBuffering();
        try
        {
            var msg = await JsonNode.ParseAsync(ctx.Request.Body);
            store.Log(ctx, "mcp." + (msg?["method"]?.ToString() ?? "response"), new
            {
                sub = ctx.Items["sub"],
                tool = msg?["params"]?["name"]?.ToString(),
                clientInfo = msg?["params"]?["clientInfo"]?.ToJsonString(),
                protocol = ctx.Request.Headers["MCP-Protocol-Version"].ToString(),
            });
        }
        catch (JsonException) { }
        ctx.Request.Body.Position = 0;
    }
    await next();
});

app.MapMcp("/mcp");

app.MapGet("/", () => "connector-stub is running");
app.Run();

// ---- helpers ------------------------------------------------------------------

static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

// Codes and tokens only ever go to Claude's hosted callback or to a loopback port (Claude Code).
static bool RedirectAllowed(string uri)
{
    if (uri == "https://claude.ai/api/mcp/auth_callback") return true;
    return Uri.TryCreate(uri, UriKind.Absolute, out var u) && u.Scheme == "http"
        && (u.Host == "localhost" || u.Host == "127.0.0.1") && u.AbsolutePath == "/callback";
}

string? ValidateAuthRequest(Dictionary<string, string> q)
{
    if (q["response_type"] != "code") return "response_type must be code";
    if (q["client_id"].Length == 0) return "client_id required";
    if (!RedirectAllowed(q["redirect_uri"])) return "redirect_uri not allowed";
    if (q["code_challenge_method"] != "S256" || q["code_challenge"].Length == 0) return "PKCE S256 required";
    if (q["resource"].Length > 0 && q["resource"].TrimEnd('/') != resource) return "resource does not match " + resource;
    return null;
}

static string LoginPage(Dictionary<string, string> q, string? error)
{
    var hidden = string.Concat(q.Select(kv =>
        $"<input type=\"hidden\" name=\"{kv.Key}\" value=\"{WebUtility.HtmlEncode(kv.Value)}\">"));
    return $$"""
        <!doctype html><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>Connector stub sign-in</title>
        <style>body{font:16px system-ui;max-width:22rem;margin:3rem auto;padding:0 1rem}
        input{font:inherit;width:100%;padding:.5rem;margin:.25rem 0 1rem;box-sizing:border-box}
        button{font:inherit;padding:.5rem 1rem}.err{color:#b00020}</style>
        <h1>Connector stub</h1>
        <p>Signing in <code>{{WebUtility.HtmlEncode(q["client_id"])}}</code></p>
        {{(error is null ? "" : $"<p class=\"err\">{WebUtility.HtmlEncode(error)}</p>")}}
        <form method="post" action="/authorize">{{hidden}}
        <label>Name (becomes the user id)<input name="user" value="kevin" autocomplete="username"></label>
        <label>Password<input name="password" type="password" autocomplete="current-password" autofocus></label>
        <button>Sign in</button></form>
        """;
}

static IResult OAuthError(string error, string description) =>
    Results.Json(new { error, error_description = description }, statusCode: 400);

static string RandomToken(int bytes) => Base64Url(RandomNumberGenerator.GetBytes(bytes));

static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

static byte[] FromBase64Url(string s)
{
    s = s.Replace('-', '+').Replace('_', '/');
    return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
}

static bool FixedEquals(string a, string b) =>
    CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

string Sign(JsonObject payload)
{
    var body = Base64Url(Encoding.UTF8.GetBytes(payload.ToJsonString()));
    return body + "." + Base64Url(HMACSHA256.HashData(signingKey, Encoding.ASCII.GetBytes(body)));
}

JsonObject? Verify(string token, string type)
{
    try
    {
        var parts = token.Split('.');
        if (parts.Length != 2) return null;
        var mac = Base64Url(HMACSHA256.HashData(signingKey, Encoding.ASCII.GetBytes(parts[0])));
        if (!FixedEquals(mac, parts[1])) return null;
        var payload = JsonNode.Parse(FromBase64Url(parts[0])) as JsonObject;
        if (payload?["typ"]?.GetValue<string>() != type) return null;
        return payload["exp"]!.GetValue<long>() > DateTimeOffset.UtcNow.ToUnixTimeSeconds() ? payload : null;
    }
    catch (Exception e) when (e is FormatException or JsonException or InvalidOperationException) { return null; }
}

// ---- tools and storage ----------------------------------------------------------

[McpServerToolType]
public class StubTools(Store store, IHttpContextAccessor http)
{
    [McpServerTool(Name = "stub_read", ReadOnly = true)]
    [Description("Read the connector stub: who the server thinks is calling, the notes written so far, and the most recent calls the server has received.")]
    public string Read()
    {
        return JsonSerializer.Serialize(new
        {
            caller = http.HttpContext?.Items["sub"],
            serverTimeUtc = DateTimeOffset.UtcNow,
            notes = store.Notes(),
            recentCalls = store.Recent(25),
        });
    }

    [McpServerTool(Name = "stub_write", Destructive = false)]
    [Description("Append a note to the connector stub. Say in the note which client and situation this is, for example 'phone app chat' or 'scheduled task run'.")]
    public string Write([Description("The note text")] string text)
    {
        var note = store.AddNote(http.HttpContext?.Items["sub"]?.ToString() ?? "?", text);
        return JsonSerializer.Serialize(new { saved = true, note });
    }
}

public class Store
{
    private readonly string _notesPath, _callsPath;
    private readonly Lock _lock = new();
    private readonly HashSet<string> _used = [];

    public Store(string dir)
    {
        Directory.CreateDirectory(dir);
        _notesPath = Path.Combine(dir, "notes.jsonl");
        _callsPath = Path.Combine(dir, "calls.jsonl");
    }

    public bool UseOnce(string id) { lock (_lock) return _used.Add(id); }

    public object AddNote(string sub, string text)
    {
        var note = new { at = DateTimeOffset.UtcNow, by = sub, text };
        lock (_lock) File.AppendAllText(_notesPath, JsonSerializer.Serialize(note) + "\n");
        return note;
    }

    public JsonNode?[] Notes() => ReadLines(_notesPath, 200);
    public JsonNode?[] Recent(int n) => ReadLines(_callsPath, n);

    public void Log(HttpContext ctx, string what, object detail)
    {
        var entry = new
        {
            at = DateTimeOffset.UtcNow,
            what,
            ip = ctx.Request.Headers["CF-Connecting-IP"].FirstOrDefault() ?? ctx.Connection.RemoteIpAddress?.ToString(),
            ua = ctx.Request.Headers.UserAgent.ToString(),
            detail,
        };
        var line = JsonSerializer.Serialize(entry);
        Console.WriteLine(line);
        lock (_lock) File.AppendAllText(_callsPath, line + "\n");
    }

    private JsonNode?[] ReadLines(string path, int last)
    {
        lock (_lock)
        {
            if (!File.Exists(path)) return [];
            return File.ReadLines(path).TakeLast(last).Select(l => JsonNode.Parse(l)).ToArray();
        }
    }
}
