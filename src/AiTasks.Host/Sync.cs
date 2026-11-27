using System.Net.Http.Json;
using System.Text.Json;
using AiTasks.Core;
using Microsoft.Extensions.Options;
using SIL.Harmony;
using SIL.Harmony.Config;
using SIL.Harmony.Core;

namespace AiTasks.Host;

/// <summary>The three calls Harmony needs from the other replica, served from this replica's own DataModel.</summary>
public static class SyncEndpoints
{
    public static void MapSync(this WebApplication app)
    {
        var json = app.Services.GetRequiredService<IOptions<HarmonyConfig>>().Value.JsonSerializerOptions;
        var sync = app.MapGroup("/sync");
        // A browser can only send JSON cross-site after a preflight, which this server never grants.
        // Insisting on JSON is what stops another site posting commits with the person's Access cookie.
        sync.AddEndpointFilter(async (ctx, next) =>
            HttpMethods.IsPost(ctx.HttpContext.Request.Method) && !ctx.HttpContext.Request.HasJsonContentType()
                ? Results.StatusCode(StatusCodes.Status415UnsupportedMediaType)
                : await next(ctx));

        sync.MapGet("/state", async (DataModel model) => Results.Json(await model.GetSyncState(), json));

        sync.MapPost("/changes", async (HttpRequest request, DataModel model) =>
        {
            var theirs = await JsonSerializer.DeserializeAsync<SyncState>(request.Body, json, request.HttpContext.RequestAborted);
            return theirs is null ? Results.BadRequest() : Results.Json(await model.GetChanges(theirs), json);
        });

        sync.MapPost("/add", async (HttpRequest request, DataModel model) =>
        {
            var commits = await JsonSerializer.DeserializeAsync<Commit[]>(request.Body, json, request.HttpContext.RequestAborted);
            if (commits is null) return Results.BadRequest();
            var added = await ((ISyncable)model).AddRangeFromSync(commits);
            return Results.Json(new { added = added.Length });
        });
    }
}

/// <summary>The other replica, reached over HTTP. Only the calls a sync initiator makes are implemented.</summary>
public class HttpSyncable(HttpClient http, JsonSerializerOptions json) : ISyncable
{
    public async Task<SyncState> GetSyncState() =>
        await http.GetFromJsonAsync<SyncState>("sync/state", json) ?? throw new InvalidOperationException("Empty sync state.");

    public async Task<ChangesResult<Commit>> GetChanges(SyncState otherHeads)
    {
        using var response = await http.PostAsJsonAsync("sync/changes", otherHeads, json);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ChangesResult<Commit>>(json)
            ?? throw new InvalidOperationException("Empty changes result.");
    }

    public async Task<Commit[]> AddRangeFromSync(IEnumerable<Commit> commits)
    {
        var sent = commits.ToArray();
        if (sent.Length == 0) return [];
        using var response = await http.PostAsJsonAsync("sync/add", sent, json);
        response.EnsureSuccessStatusCode();
        return sent;
    }

    public ValueTask<bool> ShouldSync() => new(true);
    public Task<SyncResults> SyncWith(ISyncable remoteModel) => throw new NotSupportedException("The remote replica does not start syncs.");
    public Task SyncMany(ISyncable[] remotes) => throw new NotSupportedException("The remote replica does not start syncs.");
}

public record SyncSettings(Uri Url, string? ClientId, string? ClientSecret, TimeSpan Interval)
{
    public const string HttpClientName = "sync";

    public static SyncSettings? From(IConfiguration config)
    {
        if (config["AITASKS_SYNC_URL"] is not { Length: > 0 } url) return null;
        return new SyncSettings(new Uri(url.TrimEnd('/') + "/"),
            config["AITASKS_SYNC_CLIENT_ID"], config["AITASKS_SYNC_CLIENT_SECRET"],
            TimeSpan.FromSeconds(config.GetValue("AITASKS_SYNC_SECONDS", 20)));
    }
}

/// <summary>What the UI shows about sync: when it last worked, and why it is failing if it is.</summary>
public class SyncStatus
{
    public bool Enabled { get; set; }
    public DateTimeOffset? LastSuccess { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Runs on the laptop. Syncs with the server right after each local write and otherwise on a timer,
/// which is also how the server's changes (phone captures, check-offs) arrive here.
/// </summary>
public class SyncWorker(IServiceProvider services, IHttpClientFactory http, SyncSettings settings, SyncStatus status,
    ChangeSignal signal, IOptions<HarmonyConfig> harmony, ILogger<SyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        status.Enabled = true;
        var remote = new HttpSyncable(http.CreateClient(SyncSettings.HttpClientName), harmony.Value.JsonSerializerOptions);
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<DataModel>().SyncWith(remote);
                if (result.MissingFromLocal.Length + result.MissingFromRemote.Length > 0)
                    logger.LogInformation("Synced: received {In}, sent {Out}", result.MissingFromLocal.Length, result.MissingFromRemote.Length);
                if (status.Error is not null) logger.LogInformation("Sync is working again");
                (status.LastSuccess, status.Error) = (DateTimeOffset.UtcNow, null);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException && !stop.IsCancellationRequested)
            {
                // Being offline is normal for a laptop: say so once, then stay quiet until it changes.
                var reason = e is HttpRequestException { StatusCode: { } code } ? $"The server answered {(int)code}." : e.Message;
                if (status.Error != reason) logger.LogWarning("Sync is failing: {Reason}", reason);
                status.Error = reason;
            }

            try { await signal.Wait(settings.Interval, stop); }
            catch (OperationCanceledException) { }
        }
    }
}
