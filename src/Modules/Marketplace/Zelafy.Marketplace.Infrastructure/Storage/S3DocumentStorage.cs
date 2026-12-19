using Amazon.S3;
using Amazon.S3.Model;
using Zelafy.Marketplace.Application.Abstractions;

namespace Zelafy.Marketplace.Infrastructure.Storage;

/// <summary>
/// Guarda as fotos dos documentos num bucket S3 privado. Não pede nada de público (nem ACL, nem URL assinada): quem
/// lê a foto é o painel do Admin, pela API, que abre o arquivo aqui. A criptografia em repouso é a padrão do bucket.
/// </summary>
internal sealed class S3DocumentStorage(IAmazonS3 client, string bucketName) : IDocumentStorage, IDisposable
{
    // O código que o S3 devolve para "esta chave não existe". Um bucket que não existe também responde 404, com outro
    // código, e isso não pode virar "arquivo ausente": é erro de configuração e tem de aparecer.
    private const string NoSuchKey = "NoSuchKey";

    public async Task Put(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        // O envio precisa saber o tamanho antes de começar, e o SDK sempre manda o fluxo desde o byte 0, qualquer que seja a
        // posição em que ele está. Um fluxo que sabe o seu tamanho e está no começo (como o do envio de documento, já
        // limitado a 10 MB) segue direto; os outros passam por uma cópia na memória, que vale do ponto onde o fluxo está
        // até o fim, como a cópia do armazenamento em memória.
        MemoryStream? copy = null;
        try
        {
            var body = content;
            if (!content.CanSeek || content.Position != 0)
            {
                copy = new MemoryStream();
                await content.CopyToAsync(copy, cancellationToken);
                copy.Position = 0;
                body = copy;
            }

            await client.PutObjectAsync(
                new PutObjectRequest
                {
                    BucketName = bucketName,
                    Key = key,
                    InputStream = body,
                    ContentType = contentType,
                    AutoCloseStream = false,
                },
                cancellationToken);
        }
        finally
        {
            copy?.Dispose();
        }
    }

    public async Task<Stream?> Open(string key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        try
        {
            // O arquivo é lido por inteiro antes de devolver: quem lê não segura uma conexão aberta com o S3, e a
            // resposta é descartada aqui. Documento de verificação é uma foto de até 10 MB.
            using var response = await client.GetObjectAsync(bucketName, key, cancellationToken);
            using var buffer = new MemoryStream();
            await response.ResponseStream.CopyToAsync(buffer, cancellationToken);

            return new MemoryStream(buffer.GetBuffer(), 0, (int)buffer.Length, writable: false);
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode == NoSuchKey)
        {
            return null;
        }
    }

    // O S3 responde 204 também quando a chave não existe: apagar duas vezes não é erro.
    public async Task Delete(string key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        await client.DeleteObjectAsync(bucketName, key, cancellationToken);
    }

    public void Dispose() => client.Dispose();
}
