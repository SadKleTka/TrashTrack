using Manager.ServiceManager.Ai;
using Manager.ServiceManager.Photo;
using Manager.ServiceManager.Routing;
using Manager.ServiceManager.TwoGis;
using Microsoft.Extensions.DependencyInjection;

namespace Manager.ServiceManager;

/// <summary>
/// Инжектор менеджеров (кэши, движки, нейросети, сторонние API) в проект
/// </summary>
public static class ManagerInjector
{
    public static IServiceCollection AddManager(this IServiceCollection services)
    {
        // Одна сессия ONNX на всё приложение: загрузка модели дорогая, Run потокобезопасен
        services.AddSingleton<IYoloDetector, YoloDetector>();

        services.AddSingleton<IPhotoInspector, PhotoInspector>();
        services.AddSingleton<IPhotoStorage, PhotoStorage>();

        // Внутри у каждого свой HttpClient: держим их одиночками, чтобы не плодить соединения
        services.AddSingleton<ITwoGisCatalog, TwoGisCatalog>();
        services.AddSingleton<ITwoGisLinkResolver, TwoGisLinkResolver>();
        services.AddSingleton<ITwoGisRouting, TwoGisRouting>();

        services.AddSingleton<IRouteOptimizer, RouteOptimizer>();
        return services;
    }
}
