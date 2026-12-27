using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Catalog;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.ManageCategories;

/// <summary>Cria uma categoria, desligada e no fim da lista.</summary>
public sealed record CreateCategoryCommand(string? Name, string? Description, string? Icon) : ICommand<AdminCatalogView>;

/// <summary>Troca o nome, a descrição e o ícone. O código não muda.</summary>
public sealed record UpdateCategoryCommand(string Code, string? Name, string? Description, string? Icon) : ICommand<AdminCatalogView>;

/// <summary>Muda o lugar da categoria na Home, a partir de 1.</summary>
public sealed record MoveCategoryCommand(string Code, int Position) : ICommand<AdminCatalogView>;

/// <summary>Liga ou desliga a categoria para os clientes.</summary>
public sealed record SetCategoryActiveCommand(string Code, bool Active) : ICommand<AdminCatalogView>;

internal sealed class CreateCategoryHandler(ICatalogRepository repository) : ICommandHandler<CreateCategoryCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(CreateCategoryCommand command, CancellationToken cancellationToken)
        => repository.ChangeServices(
            catalog => catalog.AddCategory(command.Name, command.Description, command.Icon), cancellationToken);
}

internal sealed class UpdateCategoryHandler(ICatalogRepository repository) : ICommandHandler<UpdateCategoryCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(UpdateCategoryCommand command, CancellationToken cancellationToken)
        => repository.ChangeServices(
            catalog => catalog.EditCategory(command.Code, command.Name, command.Description, command.Icon), cancellationToken);
}

internal sealed class MoveCategoryHandler(ICatalogRepository repository) : ICommandHandler<MoveCategoryCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(MoveCategoryCommand command, CancellationToken cancellationToken)
        => repository.ChangeServices(catalog => catalog.MoveCategory(command.Code, command.Position), cancellationToken);
}

internal sealed class SetCategoryActiveHandler(ICatalogRepository repository) : ICommandHandler<SetCategoryActiveCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(SetCategoryActiveCommand command, CancellationToken cancellationToken)
        => repository.ChangeServices(catalog => catalog.SetCategoryActive(command.Code, command.Active), cancellationToken);
}
