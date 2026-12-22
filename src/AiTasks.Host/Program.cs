using System.Text.Json;
using System.Text.Json.Serialization;
using AiTasks.Core;
using AiTasks.Host;

#if DESKTOP
// Must come first: the installer and updater start the app with their own arguments and expect it to exit.
Velopack.VelopackApp.Build().Run();
#endif
// A published copy carries its own wwwroot; make it the content root however the app was started.
if (Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot"))) Directory.SetCurrentDirectory(AppContext.BaseDirectory);

var builder = WebApplication.CreateBuilder(args);

var dataDir = builder.Configuration["AITASKS_DATA"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AiTasks");
Directory.CreateDirectory(dataDir);
// Settings can live beside the data instead of in environment variables. Environment variables win.
builder.Configuration.AddJsonFile(Path.Combine(dataDir, "settings.json"), optional: true);
builder.Configuration.AddEnvironmentVariables();

// Two shapes of the same process:
//   local  - the laptop. Loopback only, trusts every caller, serves Claude's tools, starts syncs.
//   server - the VPS. Behind Cloudflare Access, verifies its token on every request, answers syncs.
//            With AITASKS_MCP_KEY it also serves Claude's tools, on a port of their own (McpDoor).
var server = string.Equals(builder.Configuration["AITASKS_MODE"], "server", StringComparison.OrdinalIgnoreCase);
var person = builder.Configuration["AITASKS_PERSON"] ?? Environment.UserName.ToLowerInvariant();
var sync = server ? null : SyncSettings.From(builder.Configuration);
var door = server ? McpDoor.From(builder.Configuration) : null;

var url = builder.Configuration["AITASKS_URL"] ?? (server ? "http://0.0.0.0:8080" : "http://127.0.0.1:5072");
#if DESKTOP
if (!Desktop.Claim(dataDir, url)) return;
builder.Services.AddSingleton<UpdateState>();
builder.Services.AddHostedService<Updater>();
#endif
builder.WebHost.UseUrls(door is null ? [url] : [url, $"http://0.0.0.0:{door.Port}"]);
// Local mode refuses foreign Host headers (DNS rebinding). The server is reached by its public name.
builder.Configuration["AllowedHosts"] = server ? "*" : "localhost;127.0.0.1";

// Workflows ship with the app; a markdown file in <data>/workflows replaces or adds one on this machine.
builder.Services.AddSingleton(new Workflows(Path.Combine(dataDir, "workflows")));
builder.Services.AddAiTasks(Path.Combine(dataDir, "tasks.sqlite"));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(new PersonId(person));
builder.Services.AddSingleton<SyncStatus>();
builder.Services.AddSingleton<ImportSources>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.ConfigureHttpJsonOptions(o => Json.Configure(o.SerializerOptions));

if (server)
{
    builder.Services.AddSingleton(AccessOptions.From(builder.Configuration));
    builder.Services.AddSingleton<AccessKeys>();
    builder.Services.AddSingleton<AccessVerifier>();
    builder.Services.AddHttpClient(AccessKeys.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10));
}
if (!server || door is not null)
{
    builder.Services.AddMcpServer(o => o.ServerInstructions = TaskTools.Instructions)
        .WithHttpTransport(o => o.Stateless = true)
        .WithTools<TaskTools>();
}
if (!server)
{
    if (sync is not null)
    {
        builder.Services.AddSingleton(sync);
        builder.Services.AddHttpClient(SyncSettings.HttpClientName, c =>
        {
            c.BaseAddress = sync.Url;
            c.Timeout = TimeSpan.FromSeconds(60);
            // A Cloudflare Access service token: how a machine, not a person, gets past Access.
            if (sync.ClientId is not null) c.DefaultRequestHeaders.Add("CF-Access-Client-Id", sync.ClientId);
            if (sync.ClientSecret is not null) c.DefaultRequestHeaders.Add("CF-Access-Client-Secret", sync.ClientSecret);
        });
        builder.Services.AddHostedService<SyncWorker>();
    }
}

var app = builder.Build();
await app.Services.OpenReplica();

app.MapGet("/healthz", () => "ok");
// The installable-app files are served before the Access check: a phone's installer can fetch them without
// the Access cookie (Android builds its home-screen app from Google's servers). They hold no data.
app.UseWhen(c => c.Request.Path == "/manifest.webmanifest" || c.Request.Path.StartsWithSegments("/icons"),
    b => b.UseStaticFiles());
if (door is not null) app.UseMcpDoor(door);
// A request on the tools' port has shown the key instead: Access never saw it and has no token for it.
if (server) app.UseWhen(c => door is null || !door.Owns(c), b => b.UseCloudflareAccess());

app.UseDefaultFiles();
app.UseStaticFiles();

// A BoardException is the caller's mistake, said in plain words.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (BoardException e) when (!ctx.Response.HasStarted)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { error = e.Message });
    }
});

// ---- the UI's API: everything here is the person acting -------------------------

var me = new Actor(ActorKind.Person, person);
var api = app.MapGroup("/api");

api.MapGet("/board", async (Board board, Workflows workflows, SyncStatus status) => new
{
    person,
    workflows = workflows.All.ToDictionary(w => w.Name, w => w.Stages.Select(s => new { s.Name, s.Final })),
    areas = await board.Areas(),
    projects = await board.Projects(),
    tasks = await board.Tasks(),
    links = await board.Links(),
    inbox = await board.Inbox(),
    sync = status.Enabled ? status : null,
});

// Read-only history, newest first: who changed what. Undo is not here yet.
api.MapGet("/activity", async (ActivityFeed feed, int? limit) => await feed.Recent(limit ?? 60));

api.MapPost("/tasks/{id:guid}/state", async (Guid id, StateRequest body, Board board) =>
    await board.UpdateTask(me, id, new TaskPatch { State = body.State }));

api.MapPost("/capture", async (CaptureRequest body, Board board) =>
    await board.Capture(me, body.Text, body.Source ?? (server ? "web" : "laptop")));

if (server) app.MapSync();
if (!server || door is not null) app.MapMcp("/mcp");

#if DESKTOP
Desktop.ShowTray(app, url);
#endif
app.Run();

public record PersonId(string Value);
public record StateRequest(TaskState State);
public record CaptureRequest(string Text, string? Source);

public static class Json
{
    public static readonly JsonSerializerOptions Options = Configure(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    public static JsonSerializerOptions Configure(JsonSerializerOptions o)
    {
        o.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        o.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        return o;
    }
}

public partial class Program;
