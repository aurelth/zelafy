using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Storage;

public static class StorageServiceCollectionExtensions
{
    /// <summary>
    /// Registra onde ficam os arquivos que as pessoas enviam (<see cref="IFileStorage"/>), o mesmo para todos os módulos:
    /// a memória, o S3 ou nenhum, conforme a configuração, que é validada na partida.
    /// </summary>
    public static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<FileStorageOptions>()
            .Bind(configuration.GetSection(FileStorageOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<FileStorageOptions>, FileStorageOptionsValidator>());

        // Um só para o processo: as fotos guardadas na memória precisam sobreviver de um pedido para o outro, e o
        // cliente do S3 é feito para ser compartilhado.
        services.TryAddSingleton<InMemoryFileStorage>();
        services.TryAddSingleton<IFileStorage>(ChooseFileStorage);

        return services;
    }

    private static IFileStorage ChooseFileStorage(IServiceProvider provider)
    {
        var options = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value;

        if (FileStorageOptionsValidator.IsMemory(options.Storage))
        {
            return provider.GetRequiredService<InMemoryFileStorage>();
        }

        // O contêiner descarta o armazenamento (e o cliente do S3 dentro dele) quando a API para.
        return FileStorageOptionsValidator.IsS3(options.Storage)
            ? new S3FileStorage(S3ClientFactory.Create(options.S3), options.S3.BucketName)
            : new UnconfiguredFileStorage();
    }
}
