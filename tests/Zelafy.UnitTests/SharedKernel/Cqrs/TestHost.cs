using Microsoft.Extensions.DependencyInjection;
using Zelafy.SharedKernel.Cqrs;

namespace Zelafy.UnitTests.SharedKernel.Cqrs;

/// <summary>
/// Contêiner de DI real, com os handlers de exemplo e escopos validados, como na API.
/// Os despachantes e os handlers vivem em um escopo, como em uma requisição.
/// </summary>
internal sealed class TestHost : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public TestHost()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Recorder>();
        services.AddScoped<ScopeMarker>();
        services.AddCqrsFromTypes(SampleHandlers.All);

        _provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });
        _scope = _provider.CreateScope();
    }

    public Recorder Recorder => _provider.GetRequiredService<Recorder>();

    public ICommandDispatcher Commands => _scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();

    public IQueryDispatcher Queries => _scope.ServiceProvider.GetRequiredService<IQueryDispatcher>();

    public Guid ScopeId => _scope.ServiceProvider.GetRequiredService<ScopeMarker>().Id;

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }
}
