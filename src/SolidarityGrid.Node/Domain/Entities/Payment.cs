using SolidarityGrid.Node.Domain.Enums;

namespace SolidarityGrid.Node.Domain.Entities;

public class Payment
{
    public string TxId { get; set; } = default!;
    public string OwnerNodeId { get; set; } = default!;
    public decimal Amount { get; set; }
    public string Payload { get; set; } = "";
    public PaymentStatus Status { get; set; }
    public int Version { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? CompletedBy { get; set; }

    public Payment Clone() => new()
    {
        TxId = TxId,
        OwnerNodeId = OwnerNodeId,
        Amount = Amount,
        Payload = Payload,
        Status = Status,
        Version = Version,
        CreatedAtUtc = CreatedAtUtc,
        CompletedBy = CompletedBy
    };
}
