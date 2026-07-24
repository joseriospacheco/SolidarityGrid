using System.Net.Http.Json;
using SolidarityGrid.Node.Domain.Entities;
using SolidarityGrid.Node.Application.DTOs;
using SolidarityGrid.Node.Application.Interfaces;

namespace SolidarityGrid.Node.Infrastructure.Mesh;

public class MeshClient : IMeshClient
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<MeshClient> _logger;
    public IReadOnlyList<string> Peers { get; }

    public MeshClient(IHttpClientFactory httpFactory, ILogger<MeshClient> logger, IConfiguration config)
    {
        _httpFactory = httpFactory;
        _logger = logger;
        var peersEnv = config["PEERS"] ?? "";
        Peers = peersEnv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private HttpClient Client(TimeSpan timeout)
    {
        var c = _httpFactory.CreateClient();
        c.Timeout = timeout;
        return c;
    }

    public async Task<bool> PingHealthAsync(string peerBaseUrl, TimeSpan timeout)
    {
        try
        {
            var client = Client(timeout);
            using var resp = await client.GetAsync($"{peerBaseUrl}/health");
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task BroadcastClaimAsync(ClaimMessage msg)
    {
        await BroadcastAsync("/internal/claim", msg);
    }

    public async Task BroadcastCompleteAsync(CompleteMessage msg)
    {
        await BroadcastAsync("/internal/complete", msg);
    }

    private async Task BroadcastAsync<T>(string path, T payload)
    {
        var tasks = Peers.Select(async peer =>
        {
            try
            {
                var client = Client(TimeSpan.FromSeconds(2));
                using var resp = await client.PostAsJsonAsync($"{peer}{path}", payload);
                if (!resp.IsSuccessStatusCode)
                    _logger.LogWarning("Broadcast a {Peer}{Path} respondio {Status}", peer, path, resp.StatusCode);
            }
            catch (Exception ex)
            {
                _logger.LogDebug("No se pudo contactar a {Peer} en {Path}: {Error}", peer, path, ex.Message);
            }
        });
        await Task.WhenAll(tasks);
    }

    public async Task<List<Payment>> BootstrapStateFromPeersAsync()
    {
        var all = new List<Payment>();
        foreach (var peer in Peers)
        {
            try
            {
                var client = Client(TimeSpan.FromSeconds(3));
                var state = await client.GetFromJsonAsync<NodeStateResponse>($"{peer}/internal/state");
                if (state is not null) all.AddRange(state.Transactions);
            }
            catch (Exception ex)
            {
                _logger.LogDebug("Bootstrap: no se pudo leer estado de {Peer}: {Error}", peer, ex.Message);
            }
        }
        return all;
    }
}
