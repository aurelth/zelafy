namespace Zelafy.SharedKernel.Storage;

/// <summary>
/// Onde ficam os arquivos que as pessoas enviam (as fotos dos documentos e a foto de perfil). Não faz parte da transação
/// do banco: quem o usa grava o arquivo antes da linha e apaga o arquivo antigo depois dela, e um arquivo que sobra é
/// preferível a uma linha que aponta para o nada. Quem pode ler cada arquivo é regra do módulo que o guardou.
/// </summary>
public interface IFileStorage
{
    /// <summary>Guarda o arquivo sob a chave (lida a partir da posição atual do fluxo até o fim). Uma chave nova nunca existe antes.</summary>
    Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>Abre o arquivo para leitura, ou devolve nulo se ele não existe. Quem chama descarta o fluxo.</summary>
    Task<Stream?> Open(string key, CancellationToken cancellationToken);

    /// <summary>Apaga o arquivo; não faz nada se ele não existe.</summary>
    Task Delete(string key, CancellationToken cancellationToken);
}
