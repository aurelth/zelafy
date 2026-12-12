using Microsoft.Extensions.DependencyInjection;

namespace Zelafy.SharedKernel.Cqrs;

/// <summary>
/// Busca o handler no escopo atual. Falta de handler é erro de configuração, não resultado de negócio:
/// lança exceção, com o nome do pedido para facilitar o diagnóstico.
/// </summary>
internal static class HandlerResolution
{
    public static THandler Resolve<THandler>(IServiceProvider services, Type requestType)
        where THandler : notnull
        => services.GetService<THandler>()
           ?? throw new InvalidOperationException(
               $"Nenhum handler registrado para '{requestType.FullName}'. Registre-o com AddCqrs.");
}
