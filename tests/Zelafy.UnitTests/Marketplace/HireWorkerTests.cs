using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zelafy.Marketplace.Application;
using Zelafy.Marketplace.Application.Abstractions;
using Zelafy.Marketplace.Application.Features.ReconcileHires;
using Zelafy.Marketplace.Infrastructure;
using Zelafy.Marketplace.Infrastructure.Hires;
using Zelafy.SharedKernel.Cqrs;
using Zelafy.SharedKernel.Results;
using Zelafy.UnitTests.SharedKernel.Cqrs.Behaviors;

namespace Zelafy.UnitTests.Marketplace;

/// <summary>A rotina das contratações: uma por uma, sem que a falha de uma pare as outras.</summary>
public class HireWorkerTests
{
    private readonly HireWorld _world = new();

    private readonly LogSink _sink = new();

    private readonly CommandsStub _commands;

    public HireWorkerTests() => _commands = new CommandsStub(_world);

    private HireWorker Worker(TimeSpan? interval = null)
    {
        var services = new ServiceCollection()
            .AddScoped<IHireRepository>(_ => _world.Hires)
            .AddScoped<ICommandDispatcher>(_ => _commands)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        return new HireWorker(
            services.GetRequiredService<IServiceScopeFactory>(),
            _world.Gateway,
            Options.Create(new HiringOptions { PollInterval = interval ?? TimeSpan.FromSeconds(30) }),
            new RecordingLogger<HireWorker>(_sink));
    }

    [Fact]
    public async Task ARound_SettlesWhatIsOpen_AndLeavesTheRestAlone()
    {
        var (order, _, cancelled) = await _world.AHiredOrder();
        await _world.CancelByClient(order);
        var (_, _, paid) = await _world.AHiredOrder();
        var (waiting, proposal) = await _world.AnOffer();
        var pix = (await _world.Hire(waiting, HireWorld.Pix(proposal))).Value.Id;
        _world.Gateway.Approve(pix);

        await Worker().RunOnce(default);
        await Worker().RunOnce(default);

        _commands.Seen.Should().BeEquivalentTo([cancelled, pix]).And.NotContain(paid);
        _world.Saved(cancelled).RefundedAt.Should().NotBeNull();
        _world.Saved(pix).PaidAt.Should().NotBeNull();
        _sink.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task OneThatFails_DoesNotStopTheOthers()
    {
        var (first, offer) = await _world.AnOffer();
        var broken = (await _world.Hire(first, HireWorld.Pix(offer))).Value.Id;
        var (second, other) = await _world.AnOffer();
        var pix = (await _world.Hire(second, HireWorld.Pix(other))).Value.Id;
        _world.Gateway.Approve(pix);
        _commands.Broken = broken;

        await Worker().RunOnce(default);

        _world.Saved(pix).PaidAt.Should().NotBeNull();
        var entry = _sink.Entries.Should().ContainSingle().Subject;
        (entry.EventId, entry.Level).Should().Be((5113, LogLevel.Error));
        entry.Message.Should().Contain(nameof(HttpRequestException)).And.NotContain("segredo");
    }

    [Fact]
    public async Task WithoutAProvider_OrWithoutTheRoutine_NothingIsAsked()
    {
        var (order, proposal) = await _world.AnOffer();
        await _world.Hire(order, HireWorld.Pix(proposal));
        _world.Gateway.IsAvailable = false;
        await Worker().RunOnce(default);

        using var off = Worker(TimeSpan.Zero);
        await off.StartAsync(default);
        await off.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));

        _commands.Seen.Should().BeEmpty();
        _sink.Entries.Should().ContainSingle().Which.EventId.Should().Be(5112);
    }

    [Fact]
    public async Task ARoundThatFails_IsLogged_AndAShutdownIsNot()
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var worker = new HireWorker(
            services.GetRequiredService<IServiceScopeFactory>(), _world.Gateway, Options.Create(new HiringOptions()), new RecordingLogger<HireWorker>(_sink));
        await worker.RunOnce(default);
        _sink.Entries.Should().ContainSingle().Which.EventId.Should().Be(5111);

        var (order, proposal) = await _world.AnOffer();
        await _world.Hire(order, HireWorld.Pix(proposal));
        using var shutdown = new CancellationTokenSource();
        await shutdown.CancelAsync();
        await Worker().Invoking(it => it.RunOnce(shutdown.Token)).Should().ThrowAsync<OperationCanceledException>();
        _sink.Entries.Should().ContainSingle();
    }

    [Theory]
    [InlineData("", null)] // o compose manda vazio quando o segredo não existe
    [InlineData("0", 0)]
    [InlineData("1000", 1_000)]
    public void TheFee_ComesFromTheEnvironment_AndMayBeMissing(string value, int? fee)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Marketplace:Hiring:FeeBasisPoints"] = value })
            .Build();
        using var provider = new ServiceCollection().AddMarketplaceModule(configuration).BuildServiceProvider();

        provider.GetRequiredService<IOptions<HiringOptions>>().Value.FeeBasisPoints.Should().Be(fee);
    }

    private sealed class CommandsStub(HireWorld world) : ICommandDispatcher
    {
        public List<Guid> Seen { get; } = [];

        public Guid? Broken { get; set; }

        public Task<Result> Dispatch(ICommand command, CancellationToken cancellationToken = default)
        {
            var id = ((ReconcileHireCommand)command).HireId;
            Seen.Add(id);
            return id == Broken ? throw new HttpRequestException("segredo") : world.Reconcile(id);
        }

        public Task<Result<TResponse>> Dispatch<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
