using SolidarityGrid.Node.Domain.Entities;
using SolidarityGrid.Node.Domain.Enums;
using SolidarityGrid.Node.Domain.Interfaces;
using SolidarityGrid.Node.Application.DTOs;
using SolidarityGrid.Node.Application.Interfaces;

namespace SolidarityGrid.Node.Application.Services;

public class PaymentService : IPaymentService
{
    private readonly ITransactionStore _store;
    private readonly IMeshClient _mesh;
    private readonly string _selfId;
    private readonly ILogger<PaymentService> _logger;
    private static readonly Random Rng = new();

    public PaymentService(ITransactionStore store, IMeshClient mesh, IConfiguration config, ILogger<PaymentService> logger)
    {
        _store = store;
        _mesh = mesh;
        _selfId = config["NODE_ID"] ?? Environment.MachineName;
        _logger = logger;
    }

    public async Task<Payment> AcceptNewPaymentAsync(PayRequest req)
    {
        var tx = new Payment
        {
            TxId = "TX-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            OwnerNodeId = _selfId,
            Amount = req.Amount,
            Payload = req.Payload ?? "",
            Status = PaymentStatus.Claimed,
            Version = 1,
            CreatedAtUtc = DateTime.UtcNow
        };

        _store.ApplyIfNewer(tx);
        _logger.LogInformation("[{Self}] Recibí el pago {TxId} por {Amount}. Empiezo a procesar.", _selfId, tx.TxId, tx.Amount);

        await _mesh.BroadcastClaimAsync(new ClaimMessage(tx.TxId, tx.OwnerNodeId, tx.Amount, tx.Payload, tx.Version, tx.CreatedAtUtc));

        _ = ProcessAsync(tx.TxId);

        return tx;
    }

    private async Task ProcessAsync(string txId)
    {
        var delaySeconds = Rng.Next(5, 11);
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
            await CompleteAsync(txId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{Self}] Error procesando {TxId}", _selfId, txId);
        }
    }

    private async Task CompleteAsync(string txId)
    {
        var current = _store.Get(txId);
        if (current is null || current.Status == PaymentStatus.Completed) return;

        var updated = current.Clone();
        updated.Status = PaymentStatus.Completed;
        updated.CompletedBy = _selfId;
        updated.Version = current.Version + 1;

        if (_store.ApplyIfNewer(updated))
        {
            _logger.LogInformation("[{Self}] Transacción {TxId} completada con éxito.", _selfId, txId);
            await _mesh.BroadcastCompleteAsync(new CompleteMessage(txId, _selfId, updated.Version));
        }
    }

    public async Task TakeOverAsync(Payment orphanTx)
    {
        var takenOver = orphanTx.Clone();
        takenOver.OwnerNodeId = _selfId;
        takenOver.Version = orphanTx.Version + 1;

        if (!_store.ApplyIfNewer(takenOver))
        {
            return;
        }

        await _mesh.BroadcastClaimAsync(new ClaimMessage(
            takenOver.TxId, takenOver.OwnerNodeId, takenOver.Amount, takenOver.Payload, takenOver.Version, takenOver.CreatedAtUtc));

        var remainingSeconds = Rng.Next(2, 5);
        await Task.Delay(TimeSpan.FromSeconds(remainingSeconds));
        await CompleteAsync(takenOver.TxId);
    }
}
