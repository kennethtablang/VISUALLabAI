using Microsoft.Extensions.DependencyInjection;
using VISUALLabAI.Application.Ai;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application;

public static class DependencyInjection
{
    /// <summary>Registers every <see cref="IStepGenerator"/> in this assembly plus the registry.</summary>
    public static IServiceCollection AddVisuaLabApplication(this IServiceCollection services)
    {
        var generatorTypes = typeof(DependencyInjection).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IStepGenerator).IsAssignableFrom(t));

        foreach (var type in generatorTypes)
            services.AddSingleton(typeof(IStepGenerator), type);

        services.AddSingleton<IStepGeneratorRegistry, StepGeneratorRegistry>();
        services.AddScoped<ITutorService, TutorService>();
        return services;
    }
}
