using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zelafy.Identity.Application;
using Zelafy.Identity.Application.Abstractions;
using Zelafy.Identity.Application.Features.Logout;
using Zelafy.Identity.Application.Features.RefreshSession;
using Zelafy.Identity.Application.Features.RequestLoginCode;
using Zelafy.Identity.Application.Features.UpdateProfile;
using Zelafy.Identity.Application.Features.VerifyLoginCode;
using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.SharedKernel.Storage;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;
using Zelafy.UnitTests.Storage;

namespace Zelafy.UnitTests.Identity;

/// <summary>
/// O módulo montado pelo contêiner de DI, dentro do pipeline de verdade (log, validação e transação), com os
/// dublês no lugar do banco. Prova o que os handlers sozinhos não provam: quando a transação confirma e quando desfaz.
/// </summary>
public sealed class IdentityPipelineTests : IDisposable
{
    private readonly IdentityWorld _world = new();
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public IdentityPipelineTests()
    {
        var services = new ServiceCollection();
        services.AddPipelineDoubles();
        services.AddSingleton<TimeProvider>(_world.Clock);
        services.AddSingleton<ILoginChallengeRepository>(_world.Challenges);
        services.AddSingleton<IUserRepository>(_world.Users);
        services.AddSingleton<ISessionRepository>(_world.Sessions);
        services.AddSingleton<IDiscardedPhotoRepository>(new InMemoryDiscards());
        services.AddSingleton<IFileStorage>(new InMemoryStorage());
        services.AddSingleton<IOtpSender>(_world.Sender);
        services.AddSingleton<ITextSender>(new RecordingTextSender());
        services.AddSingleton<IOtpCodes>(_world.Codes);
        services.AddSingleton<IRefreshTokens>(_world.RefreshTokens);
        services.AddSingleton<IAccessTokens>(_world.AccessTokens);
        services.AddIdentityApplication(new ConfigurationBuilder().Build());

        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        _scope = _provider.CreateScope();
    }

    private ICommandDispatcher Commands => _scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();

    private CallLog Log => _provider.GetRequiredService<CallLog>();

    [Fact]
    public async Task ALoginFromStartToEnd_ThroughTheDispatcher()
    {
        var requested = await Commands.Dispatch(new RequestLoginCodeCommand(IdentityWorld.Phone));
        var confirmed = await Commands.Dispatch(new VerifyLoginCodeCommand(IdentityWorld.Phone, _world.LastSentCode));
        var tokens = confirmed.Value.Session!.Tokens;
        var refreshed = await Commands.Dispatch(new RefreshSessionCommand(tokens.RefreshToken));
        var loggedOut = await Commands.Dispatch(new LogoutCommand(refreshed.Value.Tokens!.RefreshToken));

        requested.Value.Status.Should().Be(LoginCodeRequestStatus.Sent);
        confirmed.Value.Status.Should().Be(LoginCodeVerificationStatus.Accepted);
        refreshed.Value.Status.Should().Be(SessionRefreshStatus.Refreshed);
        loggedOut.IsSuccess.Should().BeTrue();
        Log.Calls.Should().Equal("Begin", "Commit", "Begin", "Commit", "Begin", "Commit", "Begin", "Commit");
    }

    [Fact]
    public async Task AWrongCode_IsASuccessfulCommandSoTheAttemptIsCommitted()
    {
        await Commands.Dispatch(new RequestLoginCodeCommand(IdentityWorld.Phone));
        Log.Calls.Clear();

        var result = await Commands.Dispatch(new VerifyLoginCodeCommand(IdentityWorld.Phone, IdentityWorldExtensions.WrongCode));

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(LoginCodeVerificationStatus.Rejected);
        Log.Calls.Should().Equal("Begin", "Commit");
    }

    [Fact]
    public async Task AReusedRefreshToken_IsCommittedSoTheRevocationSticks()
    {
        await Commands.Dispatch(new RequestLoginCodeCommand(IdentityWorld.Phone));
        var first = (await Commands.Dispatch(new VerifyLoginCodeCommand(IdentityWorld.Phone, _world.LastSentCode)))
            .Value.Session!.Tokens.RefreshToken;
        await Commands.Dispatch(new RefreshSessionCommand(first));
        Log.Calls.Clear();

        var reuse = await Commands.Dispatch(new RefreshSessionCommand(first));

        reuse.Value.Status.Should().Be(SessionRefreshStatus.Rejected);
        Log.Calls.Should().Equal("Begin", "Commit");
        _world.Sessions.Items.Should().OnlyContain(session => session.RevokedAt != null);
    }

    [Fact]
    public async Task AnInvalidPhone_IsRefusedByTheValidationBeforeTheTransactionOpens()
    {
        var result = await Commands.Dispatch(new RequestLoginCodeCommand("123"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("validation.failed");
        result.Error.Details.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ErrorDetail("Phone", "identity.phone.invalid", "Informe um celular válido, com DDD."));
        Log.Calls.Should().BeEmpty();
        _world.Sender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task ChangingTheName_IsCommittedInOneTransaction()
    {
        await Commands.Dispatch(new RequestLoginCodeCommand(IdentityWorld.Phone));
        var userId = (await Commands.Dispatch(new VerifyLoginCodeCommand(IdentityWorld.Phone, _world.LastSentCode)))
            .Value.Session!.UserId;
        await _world.CompleteProfile(userId);
        Log.Calls.Clear();

        var result = await Commands.Dispatch(new UpdateProfileCommand(userId, "Maria de Souza Lima"));

        result.IsSuccess.Should().BeTrue();
        _world.Users.Items.Single().Name!.Value.Should().Be("Maria de Souza Lima");
        Log.Calls.Should().Equal("Begin", "Commit");
    }

    [Fact]
    public async Task AnInvalidNewName_IsRefusedByTheValidationBeforeTheTransactionOpens()
    {
        var result = await Commands.Dispatch(new UpdateProfileCommand(Guid.NewGuid(), "A"));

        result.Error.Code.Should().Be("validation.failed");
        result.Error.Details.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ErrorDetail("Name", "identity.name.invalid", "Informe seu nome, com pelo menos 2 letras."));
        Log.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ChangingTheNameBeforeTheSignUpIsDone_RollsTheTransactionBack()
    {
        await Commands.Dispatch(new RequestLoginCodeCommand(IdentityWorld.Phone));
        var userId = (await Commands.Dispatch(new VerifyLoginCodeCommand(IdentityWorld.Phone, _world.LastSentCode)))
            .Value.Session!.UserId;
        Log.Calls.Clear();

        var result = await Commands.Dispatch(new UpdateProfileCommand(userId, "Maria Souza"));

        result.Error.Should().Be(IdentityErrors.ProfileIncomplete);
        Log.Calls.Should().Equal("Begin", "Rollback");
    }

    [Fact]
    public async Task WhenTheSenderFails_TheTransactionRollsBack()
    {
        _world.Sender.Outcome = Result.Failure(IdentityErrors.OtpSendFailed);

        var result = await Commands.Dispatch(new RequestLoginCodeCommand(IdentityWorld.Phone));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.OtpSendFailed);
        Log.Calls.Should().Equal("Begin", "Rollback");
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }
}
