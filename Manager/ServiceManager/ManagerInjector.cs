using Manager.ServiceManager.Ai;
using Manager.ServiceManager.Photo;
using Manager.ServiceManager.Routing;
using Manager.ServiceManager.Schedule;
using Manager.ServiceManager.TwoGis;
using Microsoft.Extensions.DependencyInjection;

namespace Manager.ServiceManager;

/// <summary>
/// Инжектор менеджеров (кэши, движки, нейросети, сторонние API) в проект
/// </summary>
public static class ManagerInjector
{
    /// <summary>
    /// Зарегистрировать менеджеры: нейросеть, фото, 2ГИС, оптимизатор объезда, график Тазалыка
    /// </summary>
    public static IServiceCollection AddManager(this IServiceCollection services)
    {
        services.AddSingleton<IYoloDetector, YoloDetector>();

        services.AddSingleton<IPhotoInspector, PhotoInspector>();
        services.AddScoped<IPhotoStorage, PhotoStorage>(); // пишет в БД, поэтому живёт столько же, сколько запрос

        services.AddSingleton<ITwoGisCatalog, TwoGisCatalog>();
        services.AddSingleton<ITwoGisLinkResolver, TwoGisLinkResolver>();
        services.AddSingleton<ITwoGisRouting, TwoGisRouting>();

        services.AddSingleton<IRouteOptimizer, RouteOptimizer>();
        services.AddSingleton<ITazalykSchedule, TazalykSchedule>();
        return services;
    }
}
