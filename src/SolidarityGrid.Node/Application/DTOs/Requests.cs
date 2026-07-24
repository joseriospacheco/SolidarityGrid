namespace SolidarityGrid.Node.Application.DTOs;

public record PayRequest(decimal Amount, string? Payload);

public record ClaimMessage(string TxId, string OwnerNodeId, decimal Amount, string Payload, int Version, DateTime CreatedAtUtc);

public record CompleteMessage(string TxId, string CompletedBy, int Version);
