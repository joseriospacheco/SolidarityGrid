using SolidarityGrid.Node.Domain.Entities;
using SolidarityGrid.Node.Application.DTOs;

namespace SolidarityGrid.Node.Application.Interfaces;

public interface IPaymentService
{
    Task<Payment> AcceptNewPaymentAsync(PayRequest req);
    Task TakeOverAsync(Payment orphanTx);
}
