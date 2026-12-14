using Manager.ServiceManager.Ai;
using Microsoft.Extensions.DependencyInjection;

namespace Manager.ServiceManager;

/// <summary>
/// Инжектор менеджеров (кэши, движки, нейросети) в проект
/// </summary>
public static class ManagerInjector
{
    public static IServiceCollection AddManager(this IServiceCollection services)
    {
        // Одна сессия ONNX на всё приложение: загрузка модели дорогая, Run потокобезопасен
        services.AddSingleton<IYoloDetector, YoloDetector>();
        return services;
    }
}
