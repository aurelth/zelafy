using Microsoft.Extensions.Logging;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Orders;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Orders;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Images;
using Zelafy.SharedKernel.PostalCodes;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Marketplace.Application.Features.SubmitOrder;

/// <summary>
/// Envia um pedido de serviço, com as fotos. O <paramref name="ClientId"/> vem do token de acesso. Enviar de novo o mesmo
/// <see cref="OrderInput.Id"/> devolve o pedido que já existe, sem criar outro. O <paramref name="Order"/> é nulo quando o
/// que chegou não dá para ler, o que a tela nunca manda.
/// </summary>
public sealed record SubmitOrderCommand(Guid ClientId, OrderInput? Order, IReadOnlyList<Stream> Photos) : ICommand<OrderView>
{
    /// <summary>O quanto um envio pode pesar: as fotos no tamanho máximo mais a folga do texto e do multipart.</summary>
    public const long MaxRequestBytes = (OrderPhoto.MaxPerOrder * OrderPhoto.MaxBytes) + (256 * 1024);
}

/// <summary>
/// O pedido como a tela o manda. A rua e o bairro só contam quando o CEP não os diz; <paramref name="Timing"/> e
/// <paramref name="Period"/> são os códigos de <see cref="OrderScheduleView"/>.
/// </summary>
public sealed record OrderInput(
    Guid Id,
    string? Service,
    IReadOnlyList<AnswerInput?>? Answers,
    string? PostalCode,
    string? Street,
    string? Neighborhood,
    string? Number,
    string? Complement,
    string? Description,
    string? Timing,
    DateOnly? Date,
    string? Period);

public sealed record AnswerInput(Guid QuestionId, IReadOnlyList<string>? Values);

internal sealed class SubmitOrderHandler(
    IOrderRepository orders,
    ICatalogRepository catalog,
    IPostalCodeDirectory postalCodes,
    IMunicipalityDirectory municipalities,
    INoticeRepository notices,
    IFileStorage storage,
    TimeProvider time,
    ILogger<SubmitOrderHandler> logger) : ICommandHandler<SubmitOrderCommand, OrderView>
{
    public async Task<Result<OrderView>> Handle(SubmitOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Order is not { } input || input.Id == Guid.Empty)
        {
            return MarketplaceErrors.InvalidOrderAnswers;
        }

        // O que é lento (ler as fotos, procurar o CEP) vem antes da trava: um envio demorado não segura os outros da pessoa.
        var photos = await ReadPhotos(command.Photos, cancellationToken);
        if (photos is null)
        {
            return MarketplaceErrors.InvalidOrderPhotos;
        }

        var checkedOrder = await Check(command.ClientId, input, cancellationToken);
        if (checkedOrder.IsFailure)
        {
            return Result.Failure<OrderView>(checkedOrder.Error);
        }

        var order = checkedOrder.Value;
        await orders.Lock(command.ClientId, cancellationToken);

        if (await orders.Find(command.ClientId, order.Id, cancellationToken) is { } sent)
        {
            return OrderViews.Of(sent, (await orders.ListPhotos(sent.Id, cancellationToken)).Count, hire: null);
        }

        if (await orders.Exists(order.Id, cancellationToken))
        {
            // O id é sorteado na tela: cair no de outra pessoa não acontece sem querer.
            return MarketplaceErrors.OrderNotFound;
        }

        if (await orders.CountOpen(command.ClientId, cancellationToken) >= Order.MaxOpenPerClient)
        {
            return MarketplaceErrors.TooManyOpenOrders;
        }

        await Save(order, photos, cancellationToken);
        return OrderViews.Of(order, photos.Count, hire: null);
    }

    private async Task<Result<Order>> Check(Guid clientId, OrderInput input, CancellationToken cancellationToken)
    {
        if ((await catalog.LoadServices(cancellationToken)).FindOffered(input.Service) is not { } offered)
        {
            return MarketplaceErrors.OrderServiceUnavailable;
        }

        var questions = (await catalog.LoadQuestions(cancellationToken)).ToLookup(question => question.ServiceCode);
        var given = (input.Answers ?? [])
            .Where(answer => answer?.Values is not null)
            .GroupBy(answer => answer!.QuestionId, answer => answer!.Values!)
            .ToDictionary(group => group.Key, group => group.First());
        if (OrderAnswer.Check([.. questions[offered.Service.Code], .. questions[null]], given) is not { } answers)
        {
            return MarketplaceErrors.InvalidOrderAnswers;
        }

        var now = time.GetUtcNow();
        if (OrderCodes.ScheduleOf(input.Timing, input.Date, input.Period, now) is not { } schedule)
        {
            return MarketplaceErrors.InvalidOrderSchedule;
        }

        var place = await postalCodes.FindPlace(municipalities, input.PostalCode, cancellationToken);
        if (place.IsFailure)
        {
            return Result.Failure<Order>(place.Error);
        }

        if (!await catalog.IsServed(place.Value.IbgeCode, cancellationToken))
        {
            return MarketplaceErrors.OrderCityNotServed;
        }

        return OrderAddress.Create(place.Value, input.Street, input.Neighborhood, input.Number, input.Complement) is { } address
            ? Order.Submit(
                input.Id, clientId, offered.Category, offered.Service, answers, address, input.Description, schedule, now)
            : MarketplaceErrors.InvalidOrderAddress;
    }

    /// <summary>As fotos limpas, ou nulo se são demais ou alguma não serve.</summary>
    private static async Task<IReadOnlyList<byte[]>?> ReadPhotos(IReadOnlyList<Stream> sources, CancellationToken cancellationToken)
    {
        if (sources.Count > OrderPhoto.MaxPerOrder)
        {
            return null;
        }

        var photos = new List<byte[]>();
        foreach (var source in sources)
        {
            using var file = new MemoryStream();
            if (!await source.ReadWithin(OrderPhoto.MaxBytes, file, cancellationToken)
                || OrderPhoto.Clean(file.GetBuffer().AsSpan(0, (int)file.Length)) is not { } clean)
            {
                return null;
            }

            photos.Add(clean);
        }

        return photos;
    }

    private async Task Save(Order order, IReadOnlyList<byte[]> photos, CancellationToken cancellationToken)
    {
        // A chave não diz de quem é nem de que pedido: o endereço do arquivo nunca sai do servidor, mas também não conta nada.
        var rows = photos.Select((photo, index) => new OrderPhoto(order.Id, index + 1, $"orders/{Guid.NewGuid():N}", photo.Length)).ToList();
        try
        {
            for (var index = 0; index < photos.Count; index++)
            {
                using var content = new MemoryStream(photos[index], writable: false);
                await storage.Put(rows[index].StorageKey, content, JpegPhoto.ContentType, cancellationToken);
            }

            await orders.Add(order, rows, cancellationToken);
            await notices.AddForNewOrder(order, order.CreatedAt, cancellationToken);
        }
#pragma warning disable CA1031 // Caminho de erro: apagar o que já subiu nunca pode esconder a falha que o motivou.
        catch (Exception)
#pragma warning restore CA1031
        {
            foreach (var row in rows)
            {
                await storage.DeleteQuietly(
                    row.StorageKey,
                    exception => MarketplaceLog.UploadedDocumentNotDeleted(logger, exception.GetType().Name));
            }

            throw;
        }
    }
}
