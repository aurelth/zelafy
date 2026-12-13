using Microsoft.EntityFrameworkCore;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.SharedKernel.Results;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>Como termina o comando de teste: "ok", "fail" (devolve falha), "throw" (lança) ou "throw-between" (lança entre as duas gravações).</summary>
internal sealed record SaveInBothModules(Guid Id, string Outcome) : ICommand;

internal sealed record ReadAlpha(Guid Id) : IQuery<AlphaRead>;

internal sealed record AlphaRead(bool InTransaction, int Count);

/// <summary>Um comando que grava em dois módulos (dois contextos, duas tabelas) e deve ser tudo ou nada.</summary>
internal sealed class SaveInBothModulesHandler(IDbSession session) : ICommandHandler<SaveInBothModules>
{
    public async Task<Result> Handle(SaveInBothModules command, CancellationToken cancellationToken)
    {
        await using (var alpha = await session.Alpha(cancellationToken))
        {
            alpha.Rows.Add(new Row(command.Id, "alpha"));
            await alpha.SaveChangesAsync(cancellationToken);
        }

        if (command.Outcome == "throw-between")
        {
            throw new InvalidOperationException("boom-between");
        }

        await using (var beta = await session.Beta(cancellationToken))
        {
            beta.Rows.Add(new Row(command.Id, "beta"));
            await beta.SaveChangesAsync(cancellationToken);
        }

        return command.Outcome switch
        {
            "fail" => Result.Failure(Error.Failure("test.save_failed", "Falha de teste.")),
            "throw" => throw new InvalidOperationException("boom"),
            _ => Result.Success(),
        };
    }
}

internal sealed class ReadAlphaHandler(IDbSession session) : IQueryHandler<ReadAlpha, AlphaRead>
{
    public async Task<Result<AlphaRead>> Handle(ReadAlpha query, CancellationToken cancellationToken)
    {
        await using var alpha = await session.Alpha(cancellationToken);
        var count = await alpha.Rows.CountAsync(row => row.Id == query.Id, cancellationToken);

        return new AlphaRead(session.Transaction is not null, count);
    }
}
