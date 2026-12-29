namespace Zelafy.SharedKernel.Payments;

public enum PaymentMethod
{
    Pix,

    /// <summary>Cartão de crédito, à vista.</summary>
    Card,
}

public enum PaymentStatus
{
    /// <summary>Cobrado e ainda não pago (um Pix à espera).</summary>
    Pending,

    Approved,

    /// <summary>O banco recusou: nada foi cobrado.</summary>
    Declined,

    /// <summary>Não existe, ou foi cancelado antes de ser pago: ninguém mais consegue pagar.</summary>
    Cancelled,
}

/// <summary>Quem paga. Só passa por aqui a caminho do provedor: não vai para o banco nem para o log.</summary>
public sealed record Payer(string Cpf, string Email)
{
    /// <summary>Nunca os dados: um registro qualquer que escreva este objeto não os revela.</summary>
    public override string ToString() => nameof(Payer);
}

/// <summary>Uma cobrança a fazer.</summary>
/// <param name="Reference">O id de quem cobra: o mesmo id é a mesma cobrança, por mais vezes que seja pedida.</param>
/// <param name="AmountCents">O valor, em centavos.</param>
/// <param name="Method">Pix ou cartão.</param>
/// <param name="Description">O que aparece no comprovante.</param>
/// <param name="Payer">Quem paga.</param>
/// <param name="CardToken">O cartão, já trocado por um código no navegador: o número nunca chega à API. Nulo no Pix.</param>
/// <param name="ExpiresAt">Até quando o Pix pode ser pago.</param>
public sealed record PaymentCharge(
    Guid Reference,
    int AmountCents,
    PaymentMethod Method,
    string Description,
    Payer Payer,
    string? CardToken,
    DateTimeOffset ExpiresAt)
{
    /// <summary>Só a referência: quem paga e o código do cartão não vão para nenhum registro.</summary>
    public override string ToString() => $"{nameof(PaymentCharge)} {Reference}";
}

/// <summary>Como está uma cobrança. <paramref name="PixCode"/> é o "copia e cola", só num Pix à espera.</summary>
public sealed record PaymentState(PaymentStatus Status, string? PixCode = null);

/// <summary>
/// O provedor de pagamentos. Toda chamada pode ser repetida sem cobrar nem devolver duas vezes: quem liga as repetições é a
/// referência. Uma falha de rede é uma exceção, e quem chama tenta de novo depois.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>Falso quando nenhum provedor está ligado: não dá para contratar.</summary>
    bool IsAvailable { get; }

    /// <summary>Se é de mentira: nenhum dinheiro anda, e a tela avisa.</summary>
    bool IsSimulated { get; }

    /// <summary>Cobra, ou devolve como está a cobrança que já existe com essa referência.</summary>
    Task<PaymentState> Charge(PaymentCharge charge, CancellationToken cancellationToken);

    Task<PaymentState> Find(Guid reference, CancellationToken cancellationToken);

    /// <summary>
    /// Impede que uma cobrança à espera seja paga. Devolve como ela ficou: <see cref="PaymentStatus.Approved"/> quer dizer
    /// que foi paga antes, e aí nada muda.
    /// </summary>
    Task<PaymentState> Cancel(Guid reference, CancellationToken cancellationToken);

    /// <summary>Devolve o valor inteiro de uma cobrança paga. Falso se o provedor ainda não aceitou: é para pedir de novo.</summary>
    Task<bool> Refund(Guid reference, CancellationToken cancellationToken);
}

/// <summary>O que só o provedor de mentira faz: quem testa decide que o Pix foi pago.</summary>
public interface ISimulatedPayments
{
    /// <summary>Dá por paga uma cobrança à espera; não faz nada nas outras.</summary>
    void Approve(Guid reference);
}
