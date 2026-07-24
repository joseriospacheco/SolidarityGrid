using SolidarityGrid.Node.Domain.Interfaces;
using SolidarityGrid.Node.Application.Interfaces;
using SolidarityGrid.Node.Application.Services;
using SolidarityGrid.Node.Infrastructure.Store;
using SolidarityGrid.Node.Infrastructure.Mesh;
using SolidarityGrid.Node.Infrastructure.Heartbeat;

namespace SolidarityGrid.Node.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static void ConfigureLogging(this WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(o =>
        {
            o.TimestampFormat = "HH:mm:ss ";
            o.SingleLine = true;
        });
    }

    public static void AddApplicationServices(this IServiceCollection services)
    {
        services.AddHttpClient();
        services.AddSingleton<ITransactionStore, TransactionStore>();
        services.AddSingleton<IMeshClient, MeshClient>();
        services.AddSingleton<IPaymentService, PaymentService>();
        services.AddSingleton<IHeartbeatMonitor, HeartbeatMonitor>();
        services.AddHostedService(sp => (HeartbeatMonitor)sp.GetRequiredService<IHeartbeatMonitor>());
    }
}
