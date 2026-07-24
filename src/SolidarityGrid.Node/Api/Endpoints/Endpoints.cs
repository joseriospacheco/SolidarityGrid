using SolidarityGrid.Node.Domain.Entities;
using SolidarityGrid.Node.Domain.Enums;
using SolidarityGrid.Node.Domain.Interfaces;
using SolidarityGrid.Node.Application.DTOs;
using SolidarityGrid.Node.Application.Interfaces;

namespace SolidarityGrid.Node.Api.Endpoints;

public static class Endpoints
{
    public static void MapEndpoints(this WebApplication app, string nodeId)
    {
        app.MapGet("/health", () => Results.Ok(new { nodeId, status = "alive" }));

        app.MapPost("/pay", async (IPaymentService engine, PayRequest req) =>
        {
            var tx = await engine.AcceptNewPaymentAsync(req);
            return Results.Accepted($"/status/{tx.TxId}", new { tx.TxId, tx.Status, tx.OwnerNodeId });
        });

        app.MapGet("/status/{txId}", (ITransactionStore store, string txId) =>
        {
            var tx = store.Get(txId);
            return tx is null ? Results.NotFound() : Results.Ok(tx);
        });

        app.MapPost("/internal/claim", (ITransactionStore store, ClaimMessage msg) =>
        {
            var tx = new Payment
            {
                TxId = msg.TxId,
                OwnerNodeId = msg.OwnerNodeId,
                Amount = msg.Amount,
                Payload = msg.Payload,
                Status = PaymentStatus.Claimed,
                Version = msg.Version,
                CreatedAtUtc = msg.CreatedAtUtc
            };
            store.ApplyIfNewer(tx);
            return Results.Ok();
        });

        app.MapPost("/internal/complete", (ITransactionStore store, CompleteMessage msg) =>
        {
            var existing = store.Get(msg.TxId);
            if (existing is null) return Results.NotFound();

            var updated = existing.Clone();
            updated.Status = PaymentStatus.Completed;
            updated.CompletedBy = msg.CompletedBy;
            updated.Version = msg.Version;
            store.ApplyIfNewer(updated);
            return Results.Ok();
        });

        app.MapGet("/internal/state", (ITransactionStore store, IHeartbeatMonitor monitor) =>
        {
            var peerHealth = monitor.PeerHealthSnapshot.ToDictionary(
                kv => new Uri(kv.Key).Host, kv => kv.Value);
            return Results.Ok(new NodeStateResponse(nodeId, store.All(), peerHealth));
        });
    }
}
