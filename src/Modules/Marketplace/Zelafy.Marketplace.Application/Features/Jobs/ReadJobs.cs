using Microsoft.Extensions.Logging;
using Zelafy.Identity.Application.Contracts;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.Orders;
using Zelafy.Marketplace.Application.Hires;
using Zelafy.Marketplace.Domain;
using Zelafy.Marketplace.Domain.Hires;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;

namespace Zelafy.Marketplace.Application.Features.Jobs;

/// <summary>Os serviços para que o profissional foi contratado. Valem mesmo que o cadastro dele tenha voltado para a análise.</summary>
public sealed record ListJobsQuery(Guid ProfessionalId) : IQuery<IReadOnlyList<JobSummaryView>>;

public sealed record GetJobQuery(Guid ProfessionalId, Guid HireId) : IQuery<JobView>;

/// <summary>Uma foto do pedido de um serviço contratado, pela posição (a partir de 1). Um serviço cancelado não tem mais fotos.</summary>
public sealed record GetJobPhotoQuery(Guid ProfessionalId, Guid HireId, int Position) : IQuery<OrderPhotoContent>;

internal static class JobAccess
{
    /// <summary>O serviço, se é desse profissional e foi pago alguma vez. Antes disso ele não sabe que está sendo contratado.</summary>
    public static async Task<Hire?> FindJob(this IHireRepository hires, Guid professionalId, Guid hireId, CancellationToken cancellationToken)
        => await hires.Find(hireId, cancellationToken) is { Status: HireStatus.Paid or HireStatus.Cancelled } hire
            && hire.ProfessionalId == professionalId
                ? hire
                : null;
}

internal sealed class ListJobsHandler(IHireRepository hires) : IQueryHandler<ListJobsQuery, IReadOnlyList<JobSummaryView>>
{
    internal const int Limit = 200;

    public async Task<Result<IReadOnlyList<JobSummaryView>>> Handle(ListJobsQuery query, CancellationToken cancellationToken)
    {
        var jobs = await hires.ListJobs(query.ProfessionalId, Limit, cancellationToken);
        return Result.Success<IReadOnlyList<JobSummaryView>>([.. jobs.Select(row => HireViews.SummaryOf(row.Hire, row.Order))]);
    }
}

internal sealed class GetJobHandler(
    IHireRepository hires,
    IProposalRepository proposals,
    IOrderRepository orders,
    IUserDirectory directory,
    IUserContacts contacts) : IQueryHandler<GetJobQuery, JobView>
{
    public async Task<Result<JobView>> Handle(GetJobQuery query, CancellationToken cancellationToken)
    {
        if (await hires.FindJob(query.ProfessionalId, query.HireId, cancellationToken) is not { } hire)
        {
            return MarketplaceErrors.HireNotFound;
        }

        var order = (await proposals.FindOrder(hire.OrderId, cancellationToken))!;
        var proposal = (await proposals.Find(hire.ProposalId, cancellationToken))!;
        var photos = hire.Status == HireStatus.Paid ? (await orders.ListPhotos(order.Id, cancellationToken)).Count : 0;
        var people = await directory.Find([order.ClientId], cancellationToken);
        var phone = hire.Status == HireStatus.Paid ? await contacts.FindPhone(order.ClientId, cancellationToken) : null;
        return HireViews.JobOf(hire, order, proposal, photos, people.GetValueOrDefault(order.ClientId), phone);
    }
}

internal sealed class GetJobPhotoHandler(IHireRepository hires, IOrderRepository orders, IFileStorage storage, ILogger<GetJobPhotoHandler> logger)
    : IQueryHandler<GetJobPhotoQuery, OrderPhotoContent>
{
    public async Task<Result<OrderPhotoContent>> Handle(GetJobPhotoQuery query, CancellationToken cancellationToken)
        => await hires.FindJob(query.ProfessionalId, query.HireId, cancellationToken) is { Status: HireStatus.Paid } hire
            ? await orders.OpenPhoto(storage, logger, hire.OrderId, query.Position, cancellationToken)
            : MarketplaceErrors.HireNotFound;
}
