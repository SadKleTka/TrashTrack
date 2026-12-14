using DataManager.DataContract;
using Manager.ServiceManager;
using Manager.ServiceManager.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Service.Common.Analysis;
using Service.Common.Map;

namespace Service.Common.ServiceInjector;

/// <summary>
/// Инжектор всего сервиса в билд проекта
/// </summary>
public static class ServiceInjector
{
    public static IServiceCollection AddTheSystem(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");
        services.AddDataBase(connectionString);

        services.Configure<AiOptions>(configuration.GetSection(AiOptions.Section));
        services.AddManager();

        services.Configure<TwoGisOptions>(configuration.GetSection(TwoGisOptions.Section));

        services.AddScoped<IAnalysisService, AnalysisService>();

        return services;
    }
}
