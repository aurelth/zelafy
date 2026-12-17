namespace Zelafy.Marketplace.Application.Notices;

/// <summary>
/// Manda por SMS os avisos das decisões sobre os documentos que ainda não saíram. Quem chama (uma rotina em segundo
/// plano, a cada poucos segundos) não precisa saber de tentativas, esperas nem desistências: está tudo aqui. Roda fora
/// de transação, de propósito: uma chamada ao provedor de SMS nunca fica com uma transação do banco aberta.
/// </summary>
public interface IVerificationNoticeDispatcher
{
    /// <summary>
    /// Envia os avisos que já estão na hora (no máximo um lote por chamada) e devolve quantos o provedor aceitou. Um
    /// aviso que falha não impede os outros nem derruba a chamada; só o cancelamento é relançado.
    /// </summary>
    Task<int> DispatchDue(CancellationToken cancellationToken);
}
