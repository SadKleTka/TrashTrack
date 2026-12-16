using DataManager.DataContract;
using Manager.ServiceManager;
using Manager.ServiceManager.Ai;
using Manager.ServiceManager.TwoGis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Security.Authentication;
using Service.Common.Analysis;
using Service.Common.Auth;
using Service.Common.Bins;
using Service.Common.Photo;
using Service.Common.Report;
using Service.Common.Route;
using Service.Common.Schedule;

namespace Service.Common.ServiceInjector;

/// <summary>
/// Инжектор всего сервиса в билд проекта
/// </summary>
public static class ServiceInjector
{
    /// <summary>
    /// Зарегистрировать БД, JWT, настройки, менеджеры и сервисы
    /// </summary>
    public static IServiceCollection AddTheSystem(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");
        services.AddDataBase(connectionString);

        services.AddAuthenticationModule(configuration);

        services.Configure<AiOptions>(configuration.GetSection(AiOptions.Section));
        services.Configure<TwoGisOptions>(configuration.GetSection(TwoGisOptions.Section));
        services.AddManager();

        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.Section));
        services.Configure<ReportOptions>(configuration.GetSection(ReportOptions.Section));
        services.Configure<RouteOptions>(configuration.GetSection(RouteOptions.Section));

        services.AddScoped<IAnalysisService, AnalysisService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IBinService, BinService>();
        services.AddScoped<IRouteService, RouteService>();
        services.AddScoped<IScheduleService, ScheduleService>();
        services.AddScoped<IPhotoService, PhotoService>();

        return services;
    }
}
