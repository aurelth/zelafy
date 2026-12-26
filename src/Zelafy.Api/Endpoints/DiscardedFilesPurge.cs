using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Api.Endpoints;

internal static partial class DiscardedFilesPurge
{
    /// <summary>
    /// Manda apagar os arquivos trocados ou removidos, depois de uma troca ou remoção que deu certo. O arquivo só pode ser
    /// apagado depois que a transação confirmou (se ela fosse desfeita, a linha ainda apontaria para ele): por isso a
    /// limpeza é um segundo comando, depois do primeiro. Ela nunca muda a resposta: se falhar, o que sobrou é apagado na
    /// próxima vez. O token do pedido não vale aqui: se a pessoa desistir da conexão agora, a limpeza do que já foi
    /// confirmado ainda assim acontece.
    /// </summary>
    public static async Task PurgeAfter(this ICommandDispatcher commands, Result confirmed, ICommand<int> purge, ILogger logger)
    {
        if (confirmed.IsFailure)
        {
            return;
        }

        try
        {
            await commands.Dispatch(purge, CancellationToken.None);
        }
#pragma warning disable CA1031 // A limpeza é no melhor esforço: a falha dela não pode derrubar um envio que já deu certo.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            PurgeFailed(logger, exception.GetType().Name);
        }
    }

    // Só o tipo da exceção, nunca a chave do arquivo, o nome dele nem quem enviou.
    [LoggerMessage(
        EventId = 2005,
        Level = LogLevel.Warning,
        Message = "A limpeza dos arquivos descartados falhou ({ExceptionType}); fica para a próxima")]
    private static partial void PurgeFailed(ILogger logger, string exceptionType);
}
