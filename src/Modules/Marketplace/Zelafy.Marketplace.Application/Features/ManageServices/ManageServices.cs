using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Catalog;
using Zelafy.Marketplace.Domain.Catalog;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.ManageServices;

/// <summary>Cria um serviço com as suas perguntas, desligado e no fim da categoria.</summary>
public sealed record CreateServiceCommand(string CategoryCode, string? Name, IReadOnlyList<QuestionInput?>? Questions) : ICommand<AdminCatalogView>;

/// <summary>Troca o nome e a lista de perguntas do serviço, tudo de uma vez. O código não muda.</summary>
public sealed record UpdateServiceCommand(string Code, string? Name, IReadOnlyList<QuestionInput?>? Questions) : ICommand<AdminCatalogView>;

/// <summary>Liga ou desliga o serviço. Desligar o último da categoria desliga a categoria junto.</summary>
public sealed record SetServiceActiveCommand(string Code, bool Active) : ICommand<AdminCatalogView>;

internal sealed class CreateServiceHandler(ICatalogRepository repository) : ICommandHandler<CreateServiceCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(CreateServiceCommand command, CancellationToken cancellationToken)
        => repository.Change(
            async () =>
            {
                var catalog = await repository.LoadServices(cancellationToken);
                var created = catalog.AddService(command.CategoryCode, command.Name);
                return created.IsFailure
                    ? created
                    : await repository.SaveWithQuestions(catalog, created.Value.Code, command.Questions, [], cancellationToken);
            },
            cancellationToken);
}

internal sealed class UpdateServiceHandler(ICatalogRepository repository) : ICommandHandler<UpdateServiceCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(UpdateServiceCommand command, CancellationToken cancellationToken)
        => repository.Change(
            async () =>
            {
                var catalog = await repository.LoadServices(cancellationToken);
                var renamed = catalog.RenameService(command.Code, command.Name);
                if (renamed.IsFailure)
                {
                    return renamed;
                }

                var current = await repository.LoadQuestions(cancellationToken);
                return await repository.SaveWithQuestions(catalog, command.Code, command.Questions, current, cancellationToken);
            },
            cancellationToken);
}

internal sealed class SetServiceActiveHandler(ICatalogRepository repository) : ICommandHandler<SetServiceActiveCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(SetServiceActiveCommand command, CancellationToken cancellationToken)
        => repository.ChangeServices(catalog => catalog.SetServiceActive(command.Code, command.Active), cancellationToken);
}

internal static class ServiceSaving
{
    // O serviço vem antes das perguntas, que apontam para ele; nada é gravado se as perguntas não servirem.
    public static async Task<Result> SaveWithQuestions(
        this ICatalogRepository repository,
        ServiceCatalog catalog,
        string serviceCode,
        IReadOnlyList<QuestionInput?>? inputs,
        IReadOnlyList<CatalogQuestion> current,
        CancellationToken cancellationToken)
    {
        var questions = QuestionKinds.BuildList(serviceCode, inputs, current);
        if (questions.IsFailure)
        {
            return questions;
        }

        await repository.Save(catalog, cancellationToken);
        await repository.ReplaceQuestions(serviceCode, questions.Value, cancellationToken);
        return Result.Success();
    }
}
