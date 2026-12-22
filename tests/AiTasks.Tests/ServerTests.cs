using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using AiTasks.Core;
using AiTasks.Host;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SIL.Harmony;
using SIL.Harmony.Config;

namespace AiTasks.Tests;

/// <summary>The host in server mode, with a stand-in for Cloudflare Access's signing keys.</summary>
public sealed class ServerTests : IAsyncLifetime
{
    private const string Issuer = "https://testteam.cloudflareaccess.com";
    private const string Audience = "aud-tag-of-this-application";
    private const string SyncClient = "abc123.access";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"aitasks-server-{Guid.NewGuid():N}");
    private readonly RsaSecurityKey _accessKey = new(RSA.Create(2048)) { KeyId = "key-1" };
    private readonly RsaSecurityKey _strangerKey = new(RSA.Create(2048)) { KeyId = "key-1" };
    private WebApplicationFactory<Program> _factory = null!;

    public Task InitializeAsync()
    {
        var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(new RsaSecurityKey(_accessKey.Rsa.ExportParameters(false)) { KeyId = "key-1" });
        var certs = JsonSerializer.Serialize(new { keys = new[] { new { kid = jwk.Kid, kty = jwk.Kty, alg = "RS256", use = "sig", e = jwk.E, n = jwk.N } } });

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("AITASKS_MODE", "server");
            host.UseSetting("AITASKS_DATA", _dir);
            host.UseSetting("AITASKS_PERSON", "kevin");
            host.UseSetting("AITASKS_ACCESS_TEAM", "testteam");
            host.UseSetting("AITASKS_ACCESS_AUD", Audience);
            host.UseSetting("AITASKS_ACCESS_EMAILS", "kevin@example.org, Other@Example.org");
            host.UseSetting("AITASKS_ACCESS_SYNC_CLIENT", SyncClient);
            host.ConfigureTestServices(services => services.AddHttpClient(AccessKeys.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new CertsHandler(certs)));
        });
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    private sealed class CertsHandler(string certs) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) =>
            Task.FromResult(request.RequestUri!.AbsoluteUri == Issuer + "/cdn-cgi/access/certs"
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(certs) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    private string Token(string? email = "kevin@example.org", string? commonName = null, string audience = Audience,
        string issuer = Issuer, RsaSecurityKey? key = null, int expiresInMinutes = 30)
    {
        var claims = new Dictionary<string, object> { ["type"] = "app", ["sub"] = email is null ? "" : "user-1" };
        if (email is not null) claims["email"] = email;
        if (commonName is not null) claims["common_name"] = commonName;
        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            IssuedAt = now.AddMinutes(expiresInMinutes - 60),
            NotBefore = now.AddMinutes(expiresInMinutes - 60),
            Expires = now.AddMinutes(expiresInMinutes),
            SigningCredentials = new SigningCredentials(key ?? _accessKey, SecurityAlgorithms.RsaSha256),
        });
    }

    private HttpClient Client(string? token)
    {
        var client = _factory.CreateClient();
        if (token is not null) client.DefaultRequestHeaders.Add(AccessOptions.TokenHeader, token);
        return client;
    }

    private async Task<HttpStatusCode> Get(string path, string? token) => (await Client(token).GetAsync(path)).StatusCode;

    [Fact]
    public async Task A_listed_person_gets_in_and_everyone_else_is_turned_away()
    {
        Assert.Equal(HttpStatusCode.OK, await Get("/api/board", Token()));
        Assert.Equal(HttpStatusCode.OK, await Get("/api/board", Token(email: "OTHER@example.org")));
        Assert.Equal(HttpStatusCode.OK, await Get("/", Token()));

        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/api/board", null));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/", null));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/api/board", "not-a-token"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/api/board", Token(audience: "another-application")));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/api/board", Token(issuer: "https://evil.cloudflareaccess.com")));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/api/board", Token(expiresInMinutes: -10)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/api/board", Token(key: _strangerKey)));

        Assert.Equal(HttpStatusCode.Forbidden, await Get("/api/board", Token(email: "stranger@example.org")));
    }

    [Fact]
    public async Task Only_the_install_files_are_open_without_a_token()
    {
        Assert.Equal(HttpStatusCode.OK, await Get("/manifest.webmanifest", null));
        Assert.Equal(HttpStatusCode.OK, await Get("/icons/icon-192.png", null));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/index.html", null));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/icons/../api/board", null));
        Assert.Equal(HttpStatusCode.Unauthorized, await Get("/api/activity", null));
    }

    [Fact]
    public async Task The_sync_service_token_reaches_sync_and_nothing_else()
    {
        var service = Token(email: null, commonName: SyncClient);
        Assert.Equal(HttpStatusCode.OK, await Get("/sync/state", service));
        Assert.Equal(HttpStatusCode.Forbidden, await Get("/api/board", service));
        Assert.Equal(HttpStatusCode.Forbidden, await Get("/sync/state", Token(email: null, commonName: "someone-else.access")));
    }

    [Fact]
    public async Task Sync_refuses_a_body_a_cross_site_form_could_send()
    {
        var response = await Client(Token()).PostAsync("/sync/add", new StringContent("[]", System.Text.Encoding.UTF8, "text/plain"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task There_are_no_claude_tools_on_the_server_without_a_key()
    {
        var response = await Client(Token()).PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/list" });
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
    }

    private const string DoorKey = "a-key-long-enough-to-be-accepted-0123456789";

    /// <summary>The same server with Claude's tools switched on, and a client that arrives on the port given.</summary>
    private (WebApplicationFactory<Program> Server, Func<int, string?, HttpClient> On) WithTools()
    {
        var server = _factory.WithWebHostBuilder(host =>
        {
            host.UseSetting("AITASKS_DATA", Path.Combine(_dir, "with-tools"));
            host.UseSetting("AITASKS_MCP_KEY", DoorKey);
        });
        return (server, (port, key) =>
        {
            var client = new HttpClient(server.Server.CreateHandler(ctx => ctx.Connection.LocalPort = port)) { BaseAddress = server.Server.BaseAddress };
            if (key is not null) client.DefaultRequestHeaders.Add("Authorization", "Bearer " + key);
            return client;
        });
    }

    private static HttpRequestMessage Rpc(string method, object? parameters = null, string? actor = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method, @params = parameters }) };
        request.Headers.Add("Accept", "application/json, text/event-stream");
        if (actor is not null) request.Headers.Add("X-AiTasks-Actor", actor);
        return request;
    }

    [Fact]
    public async Task With_a_key_set_the_tools_answer_on_their_own_port_to_the_key_alone()
    {
        var (server, on) = WithTools();
        await using var _ = server;

        var listed = await on(McpDoor.DefaultPort, DoorKey).SendAsync(Rpc("tools/list"));
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        Assert.Contains("board_overview", await listed.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, (await on(McpDoor.DefaultPort, null).SendAsync(Rpc("tools/list"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await on(McpDoor.DefaultPort, DoorKey + "x").SendAsync(Rpc("tools/list"))).StatusCode);
        // An Access token is worth nothing here: Access never sees this port.
        var person = on(McpDoor.DefaultPort, null);
        person.DefaultRequestHeaders.Add(AccessOptions.TokenHeader, Token());
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.SendAsync(Rpc("tools/list"))).StatusCode);
    }

    [Fact]
    public async Task The_tools_port_serves_nothing_else_and_the_public_port_never_serves_the_tools()
    {
        var (server, on) = WithTools();
        await using var _ = server;

        // The key opens the tools, not the person's API, the UI or sync.
        var keyed = on(McpDoor.DefaultPort, DoorKey);
        Assert.Equal(HttpStatusCode.NotFound, (await keyed.GetAsync("/api/board")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await keyed.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await keyed.GetAsync("/sync/state")).StatusCode);

        // The port the tunnel reaches: the tools are not there, whoever asks and whatever they carry.
        var signedIn = on(8080, DoorKey);
        signedIn.DefaultRequestHeaders.Add(AccessOptions.TokenHeader, Token());
        Assert.Equal(HttpStatusCode.NotFound, (await signedIn.SendAsync(Rpc("tools/list"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await on(8080, DoorKey).SendAsync(Rpc("tools/list"))).StatusCode);
        // And it still asks for an Access token for everything else.
        Assert.Equal(HttpStatusCode.OK, (await signedIn.GetAsync("/api/board")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await on(8080, DoorKey).GetAsync("/api/board")).StatusCode);
    }

    [Fact]
    public async Task A_change_made_through_the_servers_tools_is_attributed_to_the_run_that_made_it()
    {
        var (server, on) = WithTools();
        await using var _ = server;

        var made = await on(McpDoor.DefaultPort, DoorKey).SendAsync(
            Rpc("tools/call", new { name = "create_area", arguments = new { name = "Home" } }, actor: "sweep"));
        Assert.Equal(HttpStatusCode.OK, made.StatusCode);

        var phone = on(8080, null);
        phone.DefaultRequestHeaders.Add(AccessOptions.TokenHeader, Token());
        var board = await phone.GetFromJsonAsync<JsonElement>("/api/board");
        Assert.Equal("Home", board.GetProperty("areas")[0].GetProperty("name").GetString());
        var activity = await phone.GetStringAsync("/api/activity");
        Assert.Contains("sweep", activity, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_short_key_refuses_to_start()
    {
        await using var server = _factory.WithWebHostBuilder(host => host.UseSetting("AITASKS_MCP_KEY", "too-short"));
        Assert.Throws<InvalidOperationException>(() => { server.CreateClient(); });
    }

    [Fact]
    public async Task Two_replicas_sync_both_ways_over_http()
    {
        // The laptop: a second replica with its own database, syncing as the service token.
        var laptopDb = Path.Combine(_dir, "laptop.sqlite");
        Directory.CreateDirectory(_dir);
        await using var laptop = new ServiceCollection().AddAiTasks(laptopDb).BuildServiceProvider();
        await laptop.OpenReplica();
        await using var scope = laptop.CreateAsyncScope();
        var board = scope.ServiceProvider.GetRequiredService<Board>();
        var model = scope.ServiceProvider.GetRequiredService<DataModel>();
        var remote = new HttpSyncable(Client(Token(email: null, commonName: SyncClient)),
            scope.ServiceProvider.GetRequiredService<IOptions<HarmonyConfig>>().Value.JsonSerializerOptions);
        var claude = new Actor(ActorKind.Claude, "kevin");

        // Claude organises things on the laptop.
        var work = await board.CreateArea(claude, "Work");
        var task = await board.AddTask(claude, "Review sync PR", work.Id, tags: ["review"]);
        await board.AddLink(claude, task.Id, "github-pr", "https://github.com/sillsdev/harmony/pull/1", "harmony#1");
        await model.SyncWith(remote);

        // The phone sees it, checks it off and captures a thought.
        var phone = Client(Token());
        var seen = await phone.GetFromJsonAsync<JsonElement>("/api/board");
        Assert.Equal("Review sync PR", seen.GetProperty("tasks")[0].GetProperty("title").GetString());
        Assert.Equal("harmony#1", seen.GetProperty("links")[0].GetProperty("label").GetString());
        (await phone.PostAsJsonAsync($"/api/tasks/{task.Id}/state", new { state = "completed" })).EnsureSuccessStatusCode();
        (await phone.PostAsJsonAsync("/api/capture", new { text = "renew passport" })).EnsureSuccessStatusCode();

        // Meanwhile Claude retitles the same task on the laptop: a different field, so both edits survive.
        await board.UpdateTask(claude, task.Id, new TaskPatch { Title = "Review the sync PR" });
        var result = await model.SyncWith(remote);
        Assert.True(result.IsSynced);

        var merged = (await board.Tasks(includeClosed: true)).Single();
        Assert.Equal(TaskState.Completed, merged.State);
        Assert.Equal("Review the sync PR", merged.Title);
        var entry = (await board.Inbox()).Single();
        Assert.Equal("renew passport", entry.Text);
        Assert.Equal("web", entry.Source);

        var after = await phone.GetFromJsonAsync<JsonElement>("/api/board");
        Assert.Equal(0, after.GetProperty("tasks").GetArrayLength());

        // Nothing left to exchange.
        var again = await model.SyncWith(remote);
        Assert.Empty(again.MissingFromLocal);
        Assert.Empty(again.MissingFromRemote);
    }

    [Fact]
    public async Task The_laptop_host_syncs_by_itself_after_a_write_and_on_its_timer()
    {
        var laptopDir = Path.Combine(_dir, "laptop-host");
        var serviceToken = Token(email: null, commonName: SyncClient);
        await using var laptop = new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseSetting("AITASKS_MODE", "local");
            host.UseSetting("AITASKS_DATA", laptopDir);
            host.UseSetting("AITASKS_PERSON", "kevin");
            host.UseSetting("AITASKS_SYNC_URL", "http://server/");
            host.UseSetting("AITASKS_SYNC_SECONDS", "1");
            // Route the laptop's sync calls into the server under test, past a stand-in for Access.
            host.ConfigureTestServices(services => services.AddHttpClient(SyncSettings.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => _factory.Server.CreateHandler())
                .ConfigureHttpClient(c => c.DefaultRequestHeaders.Add(AccessOptions.TokenHeader, serviceToken)));
        });
        var local = laptop.CreateClient();
        var phone = Client(Token());

        async Task<JsonElement> Eventually(HttpClient client, Func<JsonElement, bool> until)
        {
            for (var attempt = 0; ; attempt++)
            {
                var board = await client.GetFromJsonAsync<JsonElement>("/api/board");
                if (until(board)) return board;
                if (attempt == 100) Assert.Fail("Timed out waiting for sync: " + board.GetRawText());
                await Task.Delay(100);
            }
        }

        // Written on the laptop, it reaches the server without anyone asking.
        (await local.PostAsJsonAsync("/api/capture", new { text = "from the laptop" })).EnsureSuccessStatusCode();
        await Eventually(phone, b => b.GetProperty("inbox").GetArrayLength() == 1);

        // Written on the phone, it reaches the laptop on the next tick.
        (await phone.PostAsJsonAsync("/api/capture", new { text = "from the phone" })).EnsureSuccessStatusCode();
        var board = await Eventually(local, b => b.GetProperty("inbox").GetArrayLength() == 2);
        Assert.False(board.GetProperty("sync").TryGetProperty("error", out _));
        SqliteConnection.ClearAllPools();
    }
}
