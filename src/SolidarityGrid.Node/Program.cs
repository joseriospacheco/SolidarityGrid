using SolidarityGrid.Node.Api.Endpoints;
using SolidarityGrid.Node.Api.Extensions;
using SolidarityGrid.Node.Domain.Interfaces;
using SolidarityGrid.Node.Application.Interfaces;

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureLogging();
builder.Services.AddApplicationServices();

var app = builder.Build();

var nodeId = builder.Configuration["NODE_ID"] ?? Environment.MachineName;
var logger = app.Services.GetRequiredService<ILogger<Program>>();

app.Lifetime.ApplicationStarted.Register(() =>
{
    _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
            var store = app.Services.GetRequiredService<ITransactionStore>();
            var mesh = app.Services.GetRequiredService<IMeshClient>();
            var remoteTxs = await mesh.BootstrapStateFromPeersAsync();
            var applied = 0;
            foreach (var tx in remoteTxs)
                if (store.ApplyIfNewer(tx)) applied++;
            logger.LogInformation("[{Node}] Arranqué. Sincronicé {Count} transacciones conocidas por mis peers.", nodeId, applied);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "[{Node}] Fallo en el bootstrap inicial (no crítico).", nodeId);
        }
    });
});

app.MapEndpoints(nodeId);

app.Run();
