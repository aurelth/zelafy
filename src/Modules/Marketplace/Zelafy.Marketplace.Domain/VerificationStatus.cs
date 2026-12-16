namespace Zelafy.Marketplace.Domain;

/// <summary>Onde está a verificação do profissional (os estados do Perfil: faltam documentos, em análise, aprovado e precisa de ajuste).</summary>
public enum VerificationStatus
{
    /// <summary>Ainda faltam documentos: a pessoa preencheu o passo 1 e não mandou tudo para análise.</summary>
    Incomplete,

    /// <summary>Os quatro documentos foram enviados e a equipe os está conferindo; nada muda até a decisão.</summary>
    InReview,

    /// <summary>A equipe aprovou: o perfil pode aparecer na busca.</summary>
    Approved,

    /// <summary>A equipe pediu um ajuste (com o motivo): a pessoa troca o que for preciso e manda de novo.</summary>
    NeedsAdjustment,
}
