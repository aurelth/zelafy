using Microsoft.Extensions.DependencyInjection;
using Zelafy.SharedKernel.Results;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Monta e executa a cadeia de um pedido: busca o handler, os comportamentos registrados, do mais externo
/// ao mais interno (a ordem do registro), e por fim chama o handler. É comum aos comandos e às consultas,
/// então a cadeia é escrita uma só vez e nenhum lado precisa conhecer o outro.
/// </summary>
internal static class RequestPipeline
{
    public static Task<TResult> Execute<THandler, TRequest, TResult>(
        TRequest request,
        Func<THandler, TRequest, CancellationToken, Task<TResult>> handle,
        IServiceProvider services,
        CancellationToken cancellationToken)
        where THandler : notnull
        where TResult : IResult<TResult>
    {
        // O handler é buscado antes dos comportamentos: sem handler, nenhum deles chega a rodar.
        var handler = HandlerResolution.Resolve<THandler>(services, typeof(TRequest));
        var behaviors = services.GetServices<IPipelineBehavior<TRequest, TResult>>().ToArray();

        RequestHandlerDelegate<TResult> next = () => handle(handler, request, cancellationToken);

        // De dentro para fora: o último comportamento registrado fica ao lado do handler.
        for (var index = behaviors.Length - 1; index >= 0; index--)
        {
            var behavior = behaviors[index];
            var inner = next;
            next = () => behavior.Handle(request, inner, cancellationToken);
        }

        return next();
    }
}
