using SolidarityGrid.Node.Domain.Entities;

namespace SolidarityGrid.Node.Application.DTOs;

public record NodeStateResponse(string NodeId, IEnumerable<Payment> Transactions, IDictionary<string, bool> PeerHealth);
