using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Zelafy.Marketplace.Infrastructure.Storage;

/// <summary>
/// Onde ficam as fotos dos documentos, na seção "Marketplace:Documents". Há o armazenamento em memória, que serve ao
/// desenvolvimento, e o S3 (um bucket privado), que é o de produção. O S3 fala a API S3 por um endereço configurável,
/// então outro serviço compatível entra por configuração, sem mexer no código.
/// </summary>
internal sealed class DocumentStorageOptions
{
    public const string SectionName = "Marketplace:Documents";

    public const string MemoryStorage = "Memory";

    public const string S3Storage = "S3";

    /// <summary>
    /// Vazio (nenhum armazenamento: enviar um documento falha, o resto do módulo funciona), "Memory" (guarda na
    /// memória do processo e perde tudo ao reiniciar; só para desenvolvimento e testes) ou "S3" (guarda no bucket
    /// descrito em <see cref="S3"/>).
    /// </summary>
    public string Storage { get; set; } = string.Empty;

    /// <summary>Só vale quando <see cref="Storage"/> é "S3": o bucket, a região e a chave de acesso dele.</summary>
    public S3StorageOptions S3 { get; set; } = new();
}

/// <summary>A seção "Marketplace:Documents:S3". A chave secreta vem só do ambiente do servidor, nunca do repositório.</summary>
internal sealed class S3StorageOptions
{
    /// <summary>O bucket privado deste ambiente (um por ambiente).</summary>
    public string BucketName { get; set; } = string.Empty;

    /// <summary>A região do bucket, por exemplo "sa-east-1" (São Paulo). Também entra na assinatura dos pedidos.</summary>
    public string Region { get; set; } = string.Empty;

    /// <summary>O identificador da chave de acesso do usuário do app (um usuário só com acesso a este bucket).</summary>
    public string AccessKeyId { get; set; } = string.Empty;

    /// <summary>A chave secreta do usuário do app. Nunca vai para um log, uma mensagem de erro ou o repositório.</summary>
    public string SecretAccessKey { get; set; } = string.Empty;

    /// <summary>
    /// Vazio no S3 da AWS. Preenchido, o endereço de outro serviço compatível (ou de um servidor de teste); os pedidos
    /// passam a levar o nome do bucket no caminho, que é o que esses serviços esperam.
    /// </summary>
    public string ServiceUrl { get; set; } = string.Empty;
}

internal sealed partial class DocumentStorageOptionsValidator(IHostEnvironment environment) : IValidateOptions<DocumentStorageOptions>
{
    private const string S3Section = DocumentStorageOptions.SectionName + ":S3";

    public ValidateOptionsResult Validate(string? name, DocumentStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Storage.Length != 0 && !IsMemory(options.Storage) && !IsS3(options.Storage))
        {
            return ValidateOptionsResult.Fail(
                $"Marketplace:Documents:Storage não conhece '{options.Storage}'. Valores aceitos: vazio, '{DocumentStorageOptions.MemoryStorage}' ou '{DocumentStorageOptions.S3Storage}'.");
        }

        if (IsS3(options.Storage))
        {
            return ValidateS3(options.S3);
        }

        // Em produção, fotos de documento na memória sumiriam a cada reinício e ninguém conseguiria conferi-las.
        return IsMemory(options.Storage) && environment.IsProduction()
            ? ValidateOptionsResult.Fail($"Marketplace:Documents:Storage '{DocumentStorageOptions.MemoryStorage}' não é permitido em produção.")
            : ValidateOptionsResult.Success;
    }

    internal static bool IsMemory(string storage)
        => string.Equals(storage, DocumentStorageOptions.MemoryStorage, StringComparison.OrdinalIgnoreCase);

    internal static bool IsS3(string storage)
        => string.Equals(storage, DocumentStorageOptions.S3Storage, StringComparison.OrdinalIgnoreCase);

    // Diz tudo o que está errado de uma vez, e nunca repete uma chave na mensagem: o texto vai para o log da partida.
    private ValidateOptionsResult ValidateS3(S3StorageOptions s3)
    {
        List<string> failures = [];

        if (!BucketNamePattern().IsMatch(s3.BucketName))
        {
            failures.Add($"{S3Section}:BucketName precisa ser um nome de bucket válido (de 3 a 63 letras minúsculas, números, pontos e hífens, começando e terminando por letra ou número).");
        }

        if (!RegionPattern().IsMatch(s3.Region))
        {
            failures.Add($"{S3Section}:Region precisa ser o nome de uma região, como 'sa-east-1'.");
        }

        if (!SecretPattern().IsMatch(s3.AccessKeyId))
        {
            failures.Add($"{S3Section}:AccessKeyId é obrigatório e não pode ter espaços.");
        }

        if (!SecretPattern().IsMatch(s3.SecretAccessKey))
        {
            failures.Add($"{S3Section}:SecretAccessKey é obrigatório e não pode ter espaços.");
        }

        if (s3.ServiceUrl.Length != 0)
        {
            var valid = Uri.TryCreate(s3.ServiceUrl, UriKind.Absolute, out var url)
                && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);
            if (!valid)
            {
                failures.Add($"{S3Section}:ServiceUrl precisa ser um endereço http ou https completo, ou ficar vazio (S3 da AWS).");
            }
            else if (environment.IsProduction() && url!.Scheme != Uri.UriSchemeHttps)
            {
                // As fotos dos documentos e a chave de acesso não podem andar em texto aberto.
                failures.Add($"{S3Section}:ServiceUrl precisa ser https em produção.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    // \z (e não $): o $ aceita uma quebra de linha no fim, e uma chave colada com ela quebraria a assinatura dos pedidos.
    [GeneratedRegex("^[a-z0-9][a-z0-9.-]{1,61}[a-z0-9]\\z", RegexOptions.CultureInvariant)]
    private static partial Regex BucketNamePattern();

    [GeneratedRegex("^[a-z]{2}(-[a-z]+)+-[0-9]+\\z", RegexOptions.CultureInvariant)]
    private static partial Regex RegionPattern();

    [GeneratedRegex(@"^\S+\z", RegexOptions.CultureInvariant)]
    private static partial Regex SecretPattern();
}
