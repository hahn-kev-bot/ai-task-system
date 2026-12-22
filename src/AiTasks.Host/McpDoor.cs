using System.Security.Cryptography;
using System.Text;

namespace AiTasks.Host;

/// <summary>
/// The server's second way in, for a Claude session that runs beside it (a container on the same
/// private network). Cloudflare Access cannot vouch for that caller: its requests never pass through
/// Cloudflare. So Claude's tools get a port of their own that the tunnel does not route to, and a
/// shared key. Off unless AITASKS_MCP_KEY is set.
/// </summary>
public record McpDoor(int Port, byte[] Key)
{
    public const int DefaultPort = 8081;
    private const int MinKeyLength = 32;

    public static McpDoor? From(IConfiguration config)
    {
        var key = config["AITASKS_MCP_KEY"]?.Trim();
        if (string.IsNullOrEmpty(key)) return null;
        if (key.Length < MinKeyLength)
            throw new InvalidOperationException($"AITASKS_MCP_KEY must be at least {MinKeyLength} characters.");
        var port = DefaultPort;
        if (config["AITASKS_MCP_PORT"] is { Length: > 0 } text && (!int.TryParse(text, out port) || port is < 1 or > 65535))
            throw new InvalidOperationException("AITASKS_MCP_PORT must be a port number.");
        return new McpDoor(port, Encoding.UTF8.GetBytes(key));
    }

    /// <summary>True for a request that came in on the tools' port. Such a request is never checked by Access.</summary>
    public bool Owns(HttpContext ctx) => ctx.Connection.LocalPort == Port;

    public bool Opens(HttpRequest request)
    {
        const string scheme = "Bearer ";
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)
               && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(header[scheme.Length..].Trim()), Key);
    }
}

public static class McpDoorMiddleware
{
    /// <summary>
    /// The tools' port serves the tools and nothing else, and only to a caller with the key.
    /// Every other port serves everything but the tools.
    /// </summary>
    public static void UseMcpDoor(this IApplicationBuilder app, McpDoor door)
    {
        app.Use(async (ctx, next) =>
        {
            var tools = ctx.Request.Path.StartsWithSegments("/mcp");
            if (door.Owns(ctx) ? !tools : tools)
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            if (tools && !door.Opens(ctx.Request))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { error = "The tools need the key in an Authorization: Bearer header." });
                return;
            }
            await next();
        });
    }
}
