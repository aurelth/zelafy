using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Persistence;
using Zelafy.TestSupport;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>
/// O pipeline do CQRS, a transação e o EF Core juntos, contra o PostgreSQL: é o caminho que todo comando dos
/// módulos vai seguir. Duas tabelas de dois "módulos" gravadas pelo mesmo comando são tudo ou nada.
/// </summary>
public sealed class SharedTransactionTests(PersistenceDatabase fixture)
    : DatabaseTestsBase(fixture), IClassFixture<PersistenceDatabase>
{
    [Fact]
    public async Task ASuccessfulCommand_PersistsWhatBothModulesWrote()
    {
        var id = Guid.NewGuid();

        var result = await Send(new SaveInBothModules(id, "ok"));

        result.IsSuccess.Should().BeTrue();
        (await RowsOf("alpha_rows", id)).Should().Be(1);
        (await RowsOf("beta_rows", id)).Should().Be(1);
    }

    [Fact]
    public async Task AFailedResult_PersistsNothingFromEitherModule()
    {
        var id = Guid.NewGuid();

        var result = await Send(new SaveInBothModules(id, "fail"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("test.save_failed");
        (await RowsOf("alpha_rows", id)).Should().Be(0);
        (await RowsOf("beta_rows", id)).Should().Be(0);
    }

    [Theory]
    [InlineData("throw", "boom")]
    [InlineData("throw-between", "boom-between")]
    public async Task AnException_PersistsNothingFromEitherModuleAndPropagates(string outcome, string message)
    {
        var id = Guid.NewGuid();

        var act = () => Send(new SaveInBothModules(id, outcome));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(message);
        (await RowsOf("alpha_rows", id)).Should().Be(0);
        (await RowsOf("beta_rows", id)).Should().Be(0);
    }

    [Fact]
    public async Task AQuery_RunsOutsideATransactionAndSeesWhatWasCommitted()
    {
        var id = Guid.NewGuid();
        await Send(new SaveInBothModules(id, "ok"));
        await using var scope = Host.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<IQueryDispatcher>().Dispatch(new ReadAlpha(id));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new AlphaRead(InTransaction: false, Count: 1));
    }

    [Fact]
    public async Task AContextThatIgnoresTheSharedTransaction_CannotOpenItsOwnInsideIt()
    {
        await using var scope = Host.CreateScope();
        var work = scope.ServiceProvider.GetRequiredService<IAtomicWork>();
        var session = scope.ServiceProvider.GetRequiredService<IDbSession>();
        await work.Begin(CancellationToken.None);
        var connection = await session.GetOpenConnection(CancellationToken.None);
        await using var stray = new AlphaContext(new DbContextOptionsBuilder<AlphaContext>().UseNpgsql(connection).Options);

        var act = () => stray.Database.BeginTransactionAsync();

        await act.Should().ThrowAsync<InvalidOperationException>("o Npgsql não aceita uma segunda transação na conexão");
        await work.Rollback(CancellationToken.None);
    }

    private async Task<Zelafy.SharedKernel.Results.Result> Send(SaveInBothModules command)
    {
        await using var scope = Host.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ICommandDispatcher>().Dispatch(command);
    }

    // O nome da tabela vem só dos literais dos testes acima, nunca de fora.
    private Task<long> RowsOf(string table, Guid id)
        => Database.Scalar<long>($"SELECT count(*) FROM {table} WHERE id = @id", new NpgsqlParameter("id", id));
}
