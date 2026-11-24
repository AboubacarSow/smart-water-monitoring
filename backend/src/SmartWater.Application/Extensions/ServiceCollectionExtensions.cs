using Carter;
using ConduitR;
using ConduitR.DependencyInjection;
using ConduitR.Validation.FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace SmartWater.Application.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddCarter();
        services.AddConduitValidation(typeof(AssemblyReference).Assembly);

        services.AddConduit(options =>
        {
            options.AddHandlersFromAssemblies(typeof(AssemblyReference).Assembly);
            options.PublishStrategy = PublishStrategy.Parallel;
        });

       

        services.AddSingleton(TimeProvider.System);
        
        return services;
    }
}