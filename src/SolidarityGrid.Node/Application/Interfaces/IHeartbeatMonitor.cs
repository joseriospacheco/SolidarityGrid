namespace SolidarityGrid.Node.Application.Interfaces;

public interface IHeartbeatMonitor
{
    IReadOnlyDictionary<string, bool> PeerHealthSnapshot { get; }
}
