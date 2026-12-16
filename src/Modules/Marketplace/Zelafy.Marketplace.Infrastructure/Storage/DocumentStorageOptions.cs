using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Zelafy.Marketplace.Infrastructure.Storage;

/// <summary>
/// Onde ficam as fotos dos documentos, na seção "Marketplace:Documents". Por enquanto só há o armazenamento em memória,
/// que serve ao desenvolvimento; o de produção (um serviço de arquivos na nuvem) entra quando o provedor for escolhido.
/// </summary>
internal sealed class DocumentStorageOptions
{
    public const string SectionName = "Marketplace:Documents";

    public const string MemoryStorage = "Memory";

    /// <summary>
    /// Vazio (nenhum armazenamento: enviar um documento falha, o resto do módulo funciona) ou "Memory" (guarda na
    /// memória do processo e perde tudo ao reiniciar; só para desenvolvimento e testes).
    /// </summary>
    public string Storage { get; set; } = string.Empty;
}

internal sealed class DocumentStorageOptionsValidator(IHostEnvironment environment) : IValidateOptions<DocumentStorageOptions>
{
    public ValidateOptionsResult Validate(string? name, DocumentStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Storage.Length != 0 && !IsMemory(options.Storage))
        {
            return ValidateOptionsResult.Fail(
                $"Marketplace:Documents:Storage não conhece '{options.Storage}'. Valores aceitos: vazio ou '{DocumentStorageOptions.MemoryStorage}'.");
        }

        // Em produção, fotos de documento na memória sumiriam a cada reinício e ninguém conseguiria conferi-las.
        return IsMemory(options.Storage) && environment.IsProduction()
            ? ValidateOptionsResult.Fail($"Marketplace:Documents:Storage '{DocumentStorageOptions.MemoryStorage}' não é permitido em produção.")
            : ValidateOptionsResult.Success;
    }

    internal static bool IsMemory(string storage)
        => string.Equals(storage, DocumentStorageOptions.MemoryStorage, StringComparison.OrdinalIgnoreCase);
}
