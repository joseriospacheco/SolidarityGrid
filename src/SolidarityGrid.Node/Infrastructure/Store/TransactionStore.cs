using System.Collections.Concurrent;
using SolidarityGrid.Node.Domain.Entities;
using SolidarityGrid.Node.Domain.Enums;
using SolidarityGrid.Node.Domain.Interfaces;

namespace SolidarityGrid.Node.Infrastructure.Store;

public class TransactionStore : ITransactionStore
{
    private readonly ConcurrentDictionary<string, Payment> _txs = new();
    private readonly ILogger<TransactionStore> _logger;

    public TransactionStore(ILogger<TransactionStore> logger) => _logger = logger;

    public IEnumerable<Payment> All() => _txs.Values.Select(t => t.Clone());

    public Payment? Get(string txId) => _txs.TryGetValue(txId, out var tx) ? tx.Clone() : null;

    public bool ApplyIfNewer(Payment incoming)
    {
        var applied = false;
        _txs.AddOrUpdate(
            incoming.TxId,
            _ => { applied = true; return incoming; },
            (_, existing) =>
            {
                if (existing.Status == PaymentStatus.Completed)
                {
                    return existing;
                }
                if (incoming.Version > existing.Version)
                {
                    applied = true;
                    return incoming;
                }
                return existing;
            });
        return applied;
    }
}
