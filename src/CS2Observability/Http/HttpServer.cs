using System.Net;
using System.Text;
using System.Text.Json;
using CS2Observability.Core;
using CS2Observability.Metrics;
using CS2Observability.Models;
using CS2Observability.State;
using CS2Observability.Utils;
using Microsoft.Extensions.Logging;

namespace CS2Observability.Http;

public sealed class HttpServer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly PluginConfiguration _config;
    private readonly StateManager _stateManager;
    private readonly EventStore _eventStore;
    private readonly PrometheusExporter? _prometheusExporter;
    private readonly ILogger _logger;
    private HttpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _listenTask;

    public HttpServer(
        PluginConfiguration config,
        StateManager stateManager,
        EventStore eventStore,
        ILogger logger,
        PrometheusExporter? prometheusExporter = null)
    {
        _config = config;
        _stateManager = stateManager;
        _eventStore = eventStore;
        _logger = logger;
        _prometheusExporter = prometheusExporter;
    }

    public void Start()
    {
        var prefix = HttpListenerHelper.BuildPrefix(_config.HttpBindAddress, _config.HttpPort);
        _listener = new HttpListener();
        _listener.Prefixes.Add(prefix);
        _listener.Start();

        _cts = new CancellationTokenSource();
        _listenTask = Task.Run(() => ListenLoopAsync(_cts.Token));

        _logger.LogInformation("HTTP server listening on {Prefix}", prefix);
    }

    public void Stop()
    {
        _cts?.Cancel();

        try
        {
            _listener?.Stop();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error stopping HTTP listener");
        }

        _listener?.Close();
        _listener = null;
        _cts?.Dispose();
        _cts = null;
    }

    private async Task ListenLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && _listener is { IsListening: true })
        {
            try
            {
                var context = await _listener.GetContextAsync().WaitAsync(cancellationToken);
                _ = Task.Run(() => HandleRequestAsync(context), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "HTTP listener error");
            }
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context)
    {
        try
        {
            var path = context.Request.Url?.AbsolutePath.TrimEnd('/') ?? string.Empty;
            if (path.Length == 0)
            {
                path = "/";
            }

            switch (path)
            {
                case "/health":
                    await WriteJsonAsync(context, new { status = "ok" });
                    break;
                case "/version":
                    await WriteJsonAsync(context, new
                    {
                        plugin = "CS2Observability",
                        version = PluginConstants.ModuleVersion
                    });
                    break;
                case "/status":
                    await WriteStatusAsync(context);
                    break;
                case "/players":
                    await WritePlayersAsync(context);
                    break;
                case "/events":
                    await WriteEventsAsync(context);
                    break;
                case "/metrics":
                    await WriteMetricsAsync(context);
                    break;
                default:
                    context.Response.StatusCode = (int)HttpStatusCode.NotFound;
                    await WriteJsonAsync(context, new { error = "not_found", path });
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to handle HTTP request");
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        }
        finally
        {
            context.Response.Close();
        }
    }

    private async Task WriteStatusAsync(HttpListenerContext context)
    {
        var snapshot = _stateManager.GetSnapshot();
        await WriteJsonAsync(context, new
        {
            online = snapshot.Server.Online,
            hostname = snapshot.Server.Hostname,
            map = snapshot.Server.Map,
            gamemode = snapshot.Server.Gamemode,
            serverMode = snapshot.Server.ServerMode,
            pluginGamemode = snapshot.Server.PluginGamemode,
            players = snapshot.Server.PlayerCount,
            maxPlayers = snapshot.Server.MaxPlayers,
            bots = snapshot.Server.BotCount,
            round = snapshot.Match.Round,
            scoreCt = snapshot.Match.ScoreCt,
            scoreT = snapshot.Match.ScoreT,
            phase = snapshot.Match.Phase.ToString(),
            uptime = snapshot.Server.UptimeSeconds,
            tickrate = snapshot.Server.Tickrate
        });
    }

    private async Task WritePlayersAsync(HttpListenerContext context)
    {
        var snapshot = _stateManager.GetSnapshot();
        var players = snapshot.Players.Select(p => new
        {
            steamid = p.SteamId.ToString(),
            name = p.Name,
            team = p.Team.ToString(),
            score = p.Score,
            ping = p.Ping,
            connectedFor = (int)p.ConnectedSeconds,
            isBot = p.IsBot
        });

        await WriteJsonAsync(context, players);
    }

    private async Task WriteEventsAsync(HttpListenerContext context)
    {
        var limitParam = context.Request.QueryString["limit"];
        int? limit = int.TryParse(limitParam, out var parsed) ? parsed : null;

        var events = _eventStore.GetRecent(limit).Select(e => new
        {
            @event = e.Event,
            ts = e.Timestamp.UtcDateTime.ToString("o"),
            properties = e.Properties
        });

        await WriteJsonAsync(context, events);
    }

    private async Task WriteMetricsAsync(HttpListenerContext context)
    {
        if (!_config.MetricsEnabled || _prometheusExporter is null)
        {
            context.Response.StatusCode = (int)HttpStatusCode.NotFound;
            await WriteJsonAsync(context, new { error = "metrics_disabled" });
            return;
        }

        context.Response.StatusCode = (int)HttpStatusCode.OK;
        context.Response.ContentType = "text/plain; version=0.0.4; charset=utf-8";
        await _prometheusExporter.WriteMetricsAsync(context.Response.OutputStream);
    }

    private static async Task WriteJsonAsync(HttpListenerContext context, object payload)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);
        context.Response.StatusCode = (int)HttpStatusCode.OK;
        context.Response.ContentType = "application/json";
        context.Response.ContentEncoding = Encoding.UTF8;
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes);
    }
}
