using Microsoft.Extensions.DependencyInjection;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.SharedKernel.Cqrs;

/// <summary>
/// Contêiner de DI real, com os handlers de exemplo e escopos validados, como na API.
/// Os despachantes e os handlers vivem em um escopo, como em uma requisição. Traz os dublês que o pipeline
/// pede ao host (logger e transação); <c>configure</c> acrescenta registros depois dos do CQRS,
/// então comportamentos próprios ficam por dentro dos que o AddCqrs registra.
/// </summary>
internal sealed class TestHost : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public TestHost(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddPipelineDoubles();
        services.AddSingleton<Recorder>();
        services.AddScoped<ScopeMarker>();
        services.AddCqrsFromTypes([.. SampleHandlers.All, .. PipelineSamples.Types]);
        configure?.Invoke(services);

        _provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });
        _scope = _provider.CreateScope();
    }

    public CallLog Log => _provider.GetRequiredService<CallLog>();

    public LogSink Sink => _provider.GetRequiredService<LogSink>();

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
