using Amazon;
using Amazon.Runtime;
using Amazon.S3;

namespace Zelafy.Marketplace.Infrastructure.Storage;

/// <summary>Monta o cliente do S3 a partir da configuração, num lugar só para ser testado sem rede.</summary>
internal static class S3ClientFactory
{
    internal static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    internal const int MaxRetries = 2;

    public static AmazonS3Client Create(S3StorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return new AmazonS3Client(new BasicAWSCredentials(options.AccessKeyId, options.SecretAccessKey), CreateConfig(options));
    }

    public static AmazonS3Config CreateConfig(S3StorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var config = new AmazonS3Config
        {
            Timeout = RequestTimeout,
            MaxErrorRetry = MaxRetries,

            // Só calcula e confere somas de verificação quando o S3 exige. O padrão novo do SDK manda uma soma em
            // todo envio, e os serviços compatíveis (e o servidor de teste) nem sempre a entendem; o transporte já é
            // https, e o S3 confere o conteúdo assinado do pedido.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };

        if (options.ServiceUrl.Length == 0)
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region);
        }
        else
        {
            // Outro serviço (ou um servidor de teste): o endereço dele, o bucket no caminho e a região só para assinar.
            config.ServiceURL = options.ServiceUrl;
            config.ForcePathStyle = true;
            config.AuthenticationRegion = options.Region;
        }

        return config;
    }
}
