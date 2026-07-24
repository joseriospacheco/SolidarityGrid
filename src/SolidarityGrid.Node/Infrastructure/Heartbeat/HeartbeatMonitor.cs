using SolidarityGrid.Node.Domain.Entities;
using SolidarityGrid.Node.Domain.Enums;
using SolidarityGrid.Node.Domain.Interfaces;
using SolidarityGrid.Node.Application.Interfaces;

namespace SolidarityGrid.Node.Infrastructure.Heartbeat;

public class HeartbeatMonitor : BackgroundService, IHeartbeatMonitor
{
    private readonly IMeshClient _mesh;
    private readonly ITransactionStore _store;
    private readonly IPaymentService _engine;
    private readonly string _selfId;
    private readonly ILogger<HeartbeatMonitor> _logger;

    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PingTimeout = TimeSpan.FromSeconds(1.5);
    private const int FailuresToMarkDown = 2;

    private readonly Dictionary<string, int> _consecutiveFailures = new();
    private readonly Dictionary<string, bool> _alive = new();

    public HeartbeatMonitor(IMeshClient mesh, ITransactionStore store, IPaymentService engine,
        IConfiguration config, ILogger<HeartbeatMonitor> logger)
    {
        _mesh = mesh;
        _store = store;
        _engine = engine;
        _selfId = config["NODE_ID"] ?? Environment.MachineName;
        _logger = logger;
        foreach (var peer in _mesh.Peers)
        {
            _consecutiveFailures[peer] = 0;
            _alive[peer] = true;
        }
    }

    public IReadOnlyDictionary<string, bool> PeerHealthSnapshot => _alive;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            foreach (var peer in _mesh.Peers)
            {
                var ok = await _mesh.PingHealthAsync(peer, PingTimeout);
                var wasAlive = _alive[peer];

                if (ok)
                {
                    _consecutiveFailures[peer] = 0;
                    _alive[peer] = true;
                }
                else
                {
                    _consecutiveFailures[peer]++;
                    if (_consecutiveFailures[peer] >= FailuresToMarkDown)
                        _alive[peer] = false;
                }

                if (wasAlive && !_alive[peer])
                {
                    var peerId = PeerIdFromUrl(peer);
                    _logger.LogWarning("[{Self}] Detecté que {Peer} dejó de responder.", _selfId, peerId);
                    await OnPeerDownAsync(peerId);
                }
                else if (!wasAlive && _alive[peer])
                {
                    var peerId = PeerIdFromUrl(peer);
                    _logger.LogInformation("[{Self}] {Peer} volvió a responder.", _selfId, peerId);
                }
            }

            await Task.Delay(PingInterval, stoppingToken);
        }
    }

    private static string PeerIdFromUrl(string url)
    {
        var host = new Uri(url).Host;
        return host;
    }

    private async Task OnPeerDownAsync(string downNodeId)
    {
        var aliveNodes = new List<string> { _selfId };
        foreach (var peer in _mesh.Peers)
        {
            var peerId = PeerIdFromUrl(peer);
            if (peerId != downNodeId && _alive.GetValueOrDefault(peer, true))
                aliveNodes.Add(peerId);
        }

        var rescuer = aliveNodes.OrderBy(n => n, StringComparer.Ordinal).First();
        if (rescuer != _selfId)
        {
            return;
        }

        var pending = _store.All().Where(t => t.OwnerNodeId == downNodeId && t.Status == PaymentStatus.Claimed);
        foreach (var tx in pending)
        {
            _logger.LogWarning("[{Self}] Asumiendo transacción {TxId} (antes en {Old}).", _selfId, tx.TxId, downNodeId);
            await _engine.TakeOverAsync(tx);
        }
    }
}
