using SolidarityGrid.Node.Domain.Entities;

namespace SolidarityGrid.Node.Domain.Interfaces;

public interface ITransactionStore
{
    IEnumerable<Payment> All();
    Payment? Get(string txId);
    bool ApplyIfNewer(Payment incoming);
}
