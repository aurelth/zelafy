using Zelafy.Marketplace.Domain;

namespace Zelafy.Marketplace.Application.Abstractions;

// Os repositórios gravam na hora (sem "salvar depois"): a transação do comando, aberta pelo pipeline, é que
// confirma ou desfaz tudo junto, inclusive o que o Identity gravou na mesma transação.
public interface IProfessionalProfileRepository
{
    /// <summary>O perfil da pessoa, ou nulo se ela ainda não o preencheu.</summary>
    Task<ProfessionalProfile?> Find(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// O perfil da pessoa, travado até o fim da transação do comando: quem pedir o mesmo perfil de novo espera. É o que
    /// faz dois envios de documento, ou um envio e o "mandar para análise", passarem um de cada vez, e o segundo ver o
    /// que o primeiro fez. Só vale dentro de uma transação.
    /// </summary>
    Task<ProfessionalProfile?> FindForUpdate(Guid userId, CancellationToken cancellationToken);

    Task Add(ProfessionalProfile profile, CancellationToken cancellationToken);

    /// <summary>Grava o que o perfil troca: serviços, cidades, texto e o instante da troca.</summary>
    Task Update(ProfessionalProfile profile, CancellationToken cancellationToken);

    /// <summary>Grava a situação da verificação: o estado, o motivo do pedido de ajuste, os instantes do envio e da decisão e quem decidiu.</summary>
    Task UpdateVerification(ProfessionalProfile profile, CancellationToken cancellationToken);

    /// <summary>
    /// Os perfis que estão naquele estado da verificação, até o limite: os que esperam análise, do mais antigo ao mais
    /// novo (quem espera há mais tempo primeiro); os decididos, do mais recente ao mais antigo. Só lê.
    /// </summary>
    Task<IReadOnlyList<ProfessionalProfile>> ListByStatus(VerificationStatus status, int limit, CancellationToken cancellationToken);

    /// <summary>Quantos perfis há em cada estado da verificação (um estado sem perfis fica de fora). Só lê.</summary>
    Task<IReadOnlyDictionary<VerificationStatus, int>> CountByStatus(CancellationToken cancellationToken);
}

public interface IVerificationDocumentRepository
{
    /// <summary>Os documentos que a pessoa enviou, na ordem da lista de <see cref="DocumentTypes.All"/>.</summary>
    Task<IReadOnlyList<VerificationDocument>> List(Guid userId, CancellationToken cancellationToken);

    /// <summary>O documento daquele tipo, ou nulo se a pessoa ainda não o enviou.</summary>
    Task<VerificationDocument?> Find(Guid userId, string type, CancellationToken cancellationToken);

    Task Add(VerificationDocument document, CancellationToken cancellationToken);

    /// <summary>Grava o que a troca do arquivo muda: onde ele está, o tipo, o tamanho, o nome e o instante.</summary>
    Task Update(VerificationDocument document, CancellationToken cancellationToken);

    /// <summary>Tira o documento daquele tipo; não faz nada se ele não existe.</summary>
    Task Remove(Guid userId, string type, CancellationToken cancellationToken);
}

/// <summary>
/// Onde ficam as fotos dos documentos. Não faz parte da transação do banco: quem a usa grava o arquivo antes da linha
/// e apaga o arquivo antigo depois dela, e um arquivo que sobra é preferível a uma linha que aponta para o nada.
/// </summary>
public interface IDocumentStorage
{
    /// <summary>Guarda o arquivo sob a chave (lida a partir da posição atual do fluxo até o fim). Uma chave nova nunca existe antes.</summary>
    Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>
    /// Abre o arquivo para leitura, ou devolve nulo se ele não existe. Quem chama descarta o fluxo. A foto de um documento
    /// só é aberta por quem confere o cadastro (o painel do Admin).
    /// </summary>
    Task<Stream?> Open(string key, CancellationToken cancellationToken);

    /// <summary>Apaga o arquivo; não faz nada se ele não existe.</summary>
    Task Delete(string key, CancellationToken cancellationToken);
}

/// <summary>
/// Os arquivos que deixaram de valer (o documento trocado ou removido) e ainda precisam ser apagados do armazenamento.
/// A linha entra na mesma transação que tira o documento do banco; o arquivo só é apagado depois que a transação
/// confirmou. Assim uma transação desfeita nunca deixa um documento apontando para um arquivo que já não existe, e um
/// arquivo que sobra por uma queda no meio do caminho é apagado na próxima limpeza.
/// </summary>
public interface IDiscardedDocumentRepository
{
    Task Add(string storageKey, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>As chaves ainda por apagar, as mais antigas primeiro, até o limite.</summary>
    Task<IReadOnlyList<string>> ListPending(int limit, CancellationToken cancellationToken);

    /// <summary>Dá a chave por apagada; não faz nada se ela não está na lista.</summary>
    Task Complete(string storageKey, CancellationToken cancellationToken);
}

/// <summary>
/// Os avisos por SMS das decisões sobre os documentos. O aviso entra na mesma transação da decisão; o envio acontece
/// depois, fora da transação, e cada tentativa é reservada antes de enviar (ver <see cref="VerificationNotice"/>).
/// </summary>
public interface IVerificationNoticeRepository
{
    Task Add(VerificationNotice notice, CancellationToken cancellationToken);

    /// <summary>
    /// Os avisos pendentes cuja hora de tentar chegou (<see cref="VerificationNotice.IsDue"/>), do mais antigo ao mais
    /// novo, até o limite. Só lê.
    /// </summary>
    Task<IReadOnlyList<VerificationNotice>> ListDue(DateTimeOffset now, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Reserva a próxima tentativa do aviso, e só se ele continua pendente com o mesmo número de tentativas que quem
    /// pede viu: de dois processos que pedem ao mesmo tempo, só um recebe verdadeiro. Em caso de sucesso o aviso dado
    /// também é atualizado (<see cref="VerificationNotice.StartAttempt"/>). Grava na hora, fora de transação.
    /// </summary>
    Task<bool> TryStartAttempt(VerificationNotice notice, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Dá o aviso por enviado; não faz nada se ele já foi encerrado.</summary>
    Task MarkSent(Guid id, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Desiste do aviso; não faz nada se ele já foi encerrado.</summary>
    Task GiveUp(Guid id, DateTimeOffset now, CancellationToken cancellationToken);
}
