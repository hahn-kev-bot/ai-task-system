#if DESKTOP
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Velopack;
using Velopack.Sources;

namespace AiTasks.Host;

/// <summary>What the tray shows about updates. Written by <see cref="Updater"/>.</summary>
public class UpdateState
{
    public string? Version { get; set; }
    /// <summary>A newer version is downloaded; it is applied on the next start, or now from the tray.</summary>
    public string? Ready { get; set; }
    public Action? RestartToUpdate { get; set; }
}

/// <summary>
/// Downloads new releases in the background. Nothing restarts by itself: a downloaded update is applied
/// the next time the app starts (Velopack does that), or when the person picks "Restart to update".
/// </summary>
public class Updater(UpdateState state, ILogger<Updater> logger) : BackgroundService
{
    public const string Repository = "https://github.com/hahn-kev-bot/ai-task-system";

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var manager = new UpdateManager(new GithubSource(Repository, null, false));
        // Not installed means a developer build: there is nothing to update.
        if (!manager.IsInstalled) return;
        state.Version = manager.CurrentVersion?.ToString();
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var update = await manager.CheckForUpdatesAsync();
                if (update is not null)
                {
                    await manager.DownloadUpdatesAsync(update, cancelToken: stop);
                    state.Ready = update.TargetFullRelease.Version.ToString();
                    state.RestartToUpdate = () => manager.ApplyUpdatesAndRestart(update);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("Update check failed: {Reason}", e.Message);
            }
            try { await Task.Delay(TimeSpan.FromHours(6), stop); }
            catch (OperationCanceledException) { }
        }
    }
}

public static class Desktop
{
    private static Mutex? _instance;

    /// <summary>False when the app is already running: this copy opens the UI and should exit.</summary>
    public static bool Claim(string dataDir, string url)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            // No console to print to, so leave the reason where it can be found.
            try { File.AppendAllText(Path.Combine(dataDir, "crash.log"), $"{DateTimeOffset.Now:u} {e.ExceptionObject}\n\n"); }
            catch { }
        };
        _instance = new Mutex(true, "AiTasks.Host." + url.GetHashCode(StringComparison.Ordinal).ToString("x"), out var first);
        if (!first) Open(url);
        return first;
    }

    public static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    public static void ShowTray(WebApplication app, string url)
    {
        var sync = app.Services.GetRequiredService<SyncStatus>();
        var update = app.Services.GetRequiredService<UpdateState>();
        var thread = new Thread(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            var syncLine = new ToolStripMenuItem { Enabled = false };
            var versionLine = new ToolStripMenuItem { Enabled = false };
            var restart = new ToolStripMenuItem("Restart to update", null, (_, _) => update.RestartToUpdate?.Invoke());
            var menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripMenuItem("Open AI Tasks", null, (_, _) => Open(url)) { Font = new Font(menu.Font, FontStyle.Bold) });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(syncLine);
            menu.Items.Add(versionLine);
            menu.Items.Add(restart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Quit", null, (_, _) => app.Lifetime.StopApplication()));
            menu.Opening += (_, _) =>
            {
                syncLine.Text = !sync.Enabled ? "Sync is not set up"
                    : sync.Error is { } error ? "Not syncing: " + (error.Length > 60 ? error[..60] + "…" : error)
                    : sync.LastSuccess is { } at ? $"Synced at {at.ToLocalTime():HH:mm}"
                    : "Waiting for the first sync";
                versionLine.Text = update.Version is { } v ? "Version " + v : "Developer build";
                restart.Visible = update.Ready is not null;
                if (update.Ready is { } ready) restart.Text = $"Restart to update to {ready}";
            };

            using var icon = new NotifyIcon { Icon = DrawIcon(), Text = "AI Tasks", ContextMenuStrip = menu, Visible = true };
            icon.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Open(url); };
            // Say so once when an update is ready, rather than waiting for someone to open the menu.
            string? announced = null;
            using var watch = new System.Windows.Forms.Timer { Interval = 30_000 };
            watch.Tick += (_, _) =>
            {
                if (update.Ready is not { } ready || ready == announced) return;
                announced = ready;
                icon.ShowBalloonTip(10_000, "AI Tasks " + ready + " is ready",
                    "Click here to restart into it now. Otherwise it installs the next time the app starts.", ToolTipIcon.Info);
            };
            icon.BalloonTipClicked += (_, _) => update.RestartToUpdate?.Invoke();
            watch.Start();
            app.Lifetime.ApplicationStopping.Register(Application.Exit);
            Application.Run();
        }) { IsBackground = true, Name = "tray" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    /// <summary>A white tick on a blue disc, drawn here so the app ships no image files.</summary>
    private static Icon DrawIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var disc = new SolidBrush(Color.FromArgb(37, 99, 235));
            g.FillEllipse(disc, 1, 1, 30, 30);
            using var pen = new Pen(Color.White, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(pen, [new PointF(9, 17), new PointF(14, 22), new PointF(23, 11)]);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }
}
#endif
