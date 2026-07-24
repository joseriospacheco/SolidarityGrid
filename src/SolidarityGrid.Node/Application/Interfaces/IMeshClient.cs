using SolidarityGrid.Node.Domain.Entities;
using SolidarityGrid.Node.Application.DTOs;

namespace SolidarityGrid.Node.Application.Interfaces;

public interface IMeshClient
{
    IReadOnlyList<string> Peers { get; }
    Task<bool> PingHealthAsync(string peerBaseUrl, TimeSpan timeout);
    Task BroadcastClaimAsync(ClaimMessage msg);
    Task BroadcastCompleteAsync(CompleteMessage msg);
    Task<List<Payment>> BootstrapStateFromPeersAsync();
}
