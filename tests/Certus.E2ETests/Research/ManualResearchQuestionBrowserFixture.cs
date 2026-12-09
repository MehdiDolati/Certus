using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Certus.Application.Research;
using Certus.Application.Research.DTOs;
using Certus.Application.Research.Exceptions;
using Certus.Application.Research.Ports;
using Certus.Dashboard.Components;
using Certus.Domain.Research.Aggregates;
using Certus.Domain.Research.Entities;
using Certus.Infrastructure.Persistence;
using Certus.Infrastructure.Platform;
using Certus.Infrastructure.Research;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Certus.E2ETests.Research;

internal sealed class ManualResearchQuestionBrowserFixture : IAsyncDisposable
{
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly Regex OpenDrawer = new(@"\bmud-drawer--open\b");
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly string _storage = Path.Combine(Path.GetTempPath(), $"certus-e1-1-{Guid.NewGuid():N}");
    private readonly TestHost _host;
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private Uri _origin = null!;

    private ManualResearchQuestionBrowserFixture(bool providerConfigured)
    {
        Providers = new ProviderProbe(providerConfigured);
        _host = new TestHost(_connection, _storage, Flow, Providers);
    }

    public IPage Page { get; private set; } = null!;
    public FlowProbe Flow { get; } = new();
    public ProviderProbe Providers { get; }
    public ILocator Draft => Page.GetByLabel("Research question", new() { Exact = true });
    public ILocator Save => Page.GetByRole(AriaRole.Button, new() { Name = "Save question", Exact = true });
    public ILocator Detail => Page.Locator(".question-text");

    public static async Task<ManualResearchQuestionBrowserFixture> StartAsync(bool providerConfigured = false)
    {
        var fixture = new ManualResearchQuestionBrowserFixture(providerConfigured);
        try
        {
            await fixture.InitializeAsync();
            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync();
            throw;
        }
    }

    private async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _host.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        using var client = _host.CreateClient();
        var services = _host.Services;
        var addresses = services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
        _origin = new Uri(addresses!.Addresses.Single());
        Assert.Equal("127.0.0.1", _origin.Host);
        Assert.True(services.GetRequiredService<IHostEnvironment>().IsEnvironment("Testing"));

        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CertusDbContext>();
            Assert.True(db.Database.IsSqlite());
            Assert.Same(_connection, db.Database.GetDbConnection());
            await db.Database.EnsureCreatedAsync();
        }

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new()
        {
            Channel = Environment.GetEnvironmentVariable("CERTUS_E2E_BROWSER_CHANNEL"),
            Headless = true
        });
        var context = await _browser.NewContextAsync(new() { BaseURL = _origin.AbsoluteUri });
        await context.RouteAsync("**/*", route =>
            Uri.TryCreate(route.Request.Url, UriKind.Absolute, out var uri) &&
            uri.GetLeftPart(UriPartial.Authority) == _origin.GetLeftPart(UriPartial.Authority)
                ? route.ContinueAsync()
                : route.AbortAsync());
        Page = await context.NewPageAsync();
        Page.SetDefaultTimeout((float)Timeout.TotalMilliseconds);
    }

    public async Task OpenAsync(string path = "/research/questions")
    {
        var response = await Page.GotoAsync(path);
        Assert.NotNull(response);
        Assert.True(response.Ok, $"Dashboard returned HTTP {response.Status}.");
        await Flow.InteractiveRead.Task.WaitAsync(Timeout);
        await RoundTripAsync();
    }

    public async Task NavigateAsync(string path)
    {
        await Page.EvaluateAsync("path => Blazor.navigateTo(path)", path);
        await Page.WaitForURLAsync(new Uri(_origin, path).AbsoluteUri);
    }

    public async Task RoundTripAsync()
    {
        var drawer = Page.Locator(".mud-drawer").First;
        var wasOpen = OpenDrawer.IsMatch(await drawer.GetAttributeAsync("class") ?? string.Empty);
        await Page.Locator(".mud-appbar button").First.ClickAsync();
        if (wasOpen)
            await Expect(drawer).Not.ToHaveClassAsync(OpenDrawer);
        else
            await Expect(drawer).ToHaveClassAsync(OpenDrawer);
    }

    public async Task<ResearchQuestionDto> SeedAsync(string text)
    {
        await using var scope = _host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ResearchQuestionService>().CreateAsync(text);
    }

    public async Task<ResearchQuestionDto[]> SavedAsync()
    {
        await using var scope = _host.Services.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<CertusDbContext>().ResearchQuestions
            .AsNoTracking().OrderByDescending(question => question.CreatedAt).ToArrayAsync();
        return rows.Select(question => new ResearchQuestionDto(question.Id, question.QuestionText, question.CreatedAt)).ToArray();
    }

    public async ValueTask DisposeAsync()
    {
        Flow.ReleaseReads();
        try
        {
            if (_browser is not null)
                await _browser.CloseAsync();
        }
        finally
        {
            _playwright?.Dispose();
            try
            {
                await _host.DisposeAsync();
            }
            finally
            {
                await _connection.DisposeAsync();
                if (Directory.Exists(_storage))
                    Directory.Delete(_storage, recursive: true);
            }
        }
    }

    private sealed class TestHost(SqliteConnection connection, string storage, FlowProbe flow, ProviderProbe providers)
        : WebApplicationFactory<App>
    {
        private Dictionary<string, string?> Settings => new()
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=127.0.0.1,1;Database=Unused;Connect Timeout=1",
            ["DataValidation:StorageRoot"] = Path.Combine(storage, "validation"),
            ["ResearchIntake:StorageRoot"] = Path.Combine(storage, "research")
        };

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(Settings));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseStaticWebAssets();
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(Settings));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<CertusDbContext>>();
                services.RemoveAll<DbContextOptions<CertusDbContext>>();
                services.RemoveAll<DbContextOptions>();
                services.RemoveAll<CertusDbContext>();
                services.AddDbContext<CertusDbContext>(options =>
                    options.UseSqlite(connection).AddInterceptors(new SaveFaultInterceptor(flow)));

                var watcher = services.Single(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                    descriptor.ImplementationType == typeof(ConnectionWatcherService));
                services.Remove(watcher);

                services.AddScoped<InteractiveCircuit>();
                services.AddScoped<CircuitHandler>(sp => sp.GetRequiredService<InteractiveCircuit>());
                services.RemoveAll<IResearchQuestionService>();
                services.AddScoped<ResearchQuestionService>();
                services.AddScoped<IResearchQuestionService>(sp => new ObservedQuestionService(
                    sp.GetRequiredService<ResearchQuestionService>(), sp.GetRequiredService<InteractiveCircuit>(), flow));

                services.RemoveAll<IQuestionFormulationAgent>();
                services.RemoveAll<ResearchSharedContextProcessor>();
                services.RemoveAll<IResearchSharedContextProcessor>();
                services.RemoveAll<IResearchAddressResolver>();
                services.RemoveAll<IResearchUrlTransport>();
                services.AddSingleton<IQuestionFormulationAgent>(providers);
                services.AddSingleton<IResearchSharedContextProcessor>(providers);
                services.AddSingleton<IResearchAddressResolver>(providers);
                services.AddSingleton<IResearchUrlTransport>(providers);
            });
        }
    }

    private sealed class InteractiveCircuit : CircuitHandler
    {
        public bool Opened { get; private set; }

        public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
        {
            Opened = true;
            return Task.CompletedTask;
        }
    }

    private sealed class SaveFaultInterceptor(FlowProbe flow) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (flow.FailSave && eventData.Context?.ChangeTracker.Entries<ResearchQuestion>()
                    .Any(entry => entry.State == EntityState.Added) == true)
            {
                throw new DbUpdateException("Injected failure before committing a research question.");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class ObservedQuestionService(
        ResearchQuestionService inner, InteractiveCircuit circuit, FlowProbe flow) : IResearchQuestionService
    {
        private int _activeStoreCalls;

        public Task<ResearchQuestionDto> CreateAsync(string questionText)
        {
            Interlocked.Increment(ref flow.SaveAttempts);
            return InStoreAsync(() => inner.CreateAsync(questionText));
        }

        public Task<IReadOnlyList<ResearchQuestionDto>> GetAllAsync() =>
            ReadAsync(inner.GetAllAsync, circuit.Opened ? flow.TakeList() : null);

        public Task<ResearchQuestionDto?> GetByIdAsync(Guid id) =>
            ReadAsync(() => inner.GetByIdAsync(id), circuit.Opened ? flow.TakeDetail(id) : null);

        private async Task<T> ReadAsync<T>(Func<Task<T>> action, ReadGate? gate)
        {
            try
            {
                var result = await InStoreAsync(action);
                if (gate is not null)
                    await gate.WaitAsync();
                return result;
            }
            finally
            {
                gate?.Finished.TrySetResult();
                if (circuit.Opened)
                    flow.InteractiveRead.TrySetResult();
            }
        }

        private async Task<T> InStoreAsync<T>(Func<Task<T>> action)
        {
            if (Interlocked.Increment(ref _activeStoreCalls) > 1)
                Interlocked.Increment(ref flow.Overlaps);
            try
            {
                return await action();
            }
            finally
            {
                Interlocked.Decrement(ref _activeStoreCalls);
            }
        }
    }

    internal sealed class FlowProbe
    {
        private readonly ConcurrentBag<ReadGate> _reads = [];
        private readonly ConcurrentDictionary<Guid, ReadGate> _details = [];
        private ReadGate? _list;
        public volatile bool FailSave;
        public int SaveAttempts;
        public int Overlaps;
        public TaskCompletionSource InteractiveRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ReadGate HoldList(bool fail = false)
        {
            var gate = NewRead(fail);
            if (Interlocked.CompareExchange(ref _list, gate, null) is not null)
                throw new InvalidOperationException("A list read is already armed.");
            return gate;
        }

        public ReadGate HoldDetail(Guid id, bool fail = false)
        {
            var gate = NewRead(fail);
            if (!_details.TryAdd(id, gate))
                throw new InvalidOperationException("A detail read is already armed for that reference.");
            return gate;
        }

        public ReadGate? TakeList() => Interlocked.Exchange(ref _list, null);
        public ReadGate? TakeDetail(Guid id) => _details.TryRemove(id, out var gate) ? gate : null;

        public void ReleaseReads()
        {
            foreach (var gate in _reads)
                gate.Release();
        }

        private ReadGate NewRead(bool fail)
        {
            var gate = new ReadGate(fail);
            _reads.Add(gate);
            return gate;
        }
    }

    internal sealed class ReadGate(bool fail)
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task WaitAsync()
        {
            Entered.TrySetResult();
            await _release.Task.WaitAsync(Timeout);
            if (fail)
                throw new ResearchQuestionPersistenceException("Injected read failure.", new InvalidOperationException());
        }

        public void Release() => _release.TrySetResult();
    }

    internal sealed class ProviderProbe(bool configured) : IQuestionFormulationAgent, IResearchSharedContextProcessor,
        IResearchAddressResolver, IResearchUrlTransport
    {
        public ConcurrentQueue<(string Boundary, string Payload)> Attempts { get; } = new();

        public Task<QuestionFormulationResult> RespondAsync(QuestionFormulationRequest request, CancellationToken cancellationToken)
        {
            Attempts.Enqueue((nameof(RespondAsync), JsonSerializer.Serialize(request)));
            if (configured)
                throw UnexpectedCall();
            return new UnavailableQuestionFormulationAgent().RespondAsync(request, cancellationToken);
        }

        public Task<ResearchSharedContextDto> ProcessFileAsync(string fileName, Stream content, CancellationToken cancellationToken) =>
            Reject<ResearchSharedContextDto>(nameof(ProcessFileAsync), fileName);

        public Task<ResearchSharedContextDto> ProcessUrlAsync(Uri url, CancellationToken cancellationToken) =>
            Reject<ResearchSharedContextDto>(nameof(ProcessUrlAsync), url.AbsoluteUri);

        public Task<ResearchSharedContextDto> LoadAsync(SharedContextReference reference, CancellationToken cancellationToken) =>
            Reject<ResearchSharedContextDto>(nameof(LoadAsync), JsonSerializer.Serialize(reference));

        public Task DeleteAsync(ResearchSharedContextDto context, CancellationToken cancellationToken) =>
            Reject<object>(nameof(DeleteAsync), JsonSerializer.Serialize(context));

        public Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            Reject<IReadOnlyList<IPAddress>>(nameof(ResolveAsync), host);

        public Task<HttpResponseMessage> SendAsync(Uri uri, IPAddress vettedAddress, CancellationToken cancellationToken) =>
            Reject<HttpResponseMessage>(nameof(SendAsync), uri.AbsoluteUri);

        private Task<T> Reject<T>(string boundary, string payload)
        {
            Attempts.Enqueue((boundary, payload));
            throw UnexpectedCall();
        }

        private static InvalidOperationException UnexpectedCall() =>
            new("The manual workflow attempted to use a Research provider boundary.");
    }
}
