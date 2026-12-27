using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Catalog;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;

namespace Zelafy.Marketplace.Application.Features.SaveCommonQuestions;

/// <summary>Troca a lista das perguntas que valem para todos os serviços. As fixas do pedido não fazem parte dela.</summary>
public sealed record SaveCommonQuestionsCommand(IReadOnlyList<QuestionInput?>? Questions) : ICommand<AdminCatalogView>;

internal sealed class SaveCommonQuestionsHandler(ICatalogRepository repository) : ICommandHandler<SaveCommonQuestionsCommand, AdminCatalogView>
{
    public Task<Result<AdminCatalogView>> Handle(SaveCommonQuestionsCommand command, CancellationToken cancellationToken)
        => repository.Change(
            async () =>
            {
                var questions = QuestionKinds.BuildList(null, command.Questions, await repository.LoadQuestions(cancellationToken));
                if (questions.IsSuccess)
                {
                    await repository.ReplaceQuestions(null, questions.Value, cancellationToken);
                }

                return questions;
            },
            cancellationToken);
}
