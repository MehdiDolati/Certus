using System.Net;
using System.Text;
using Certus.Infrastructure.Research;
using FluentAssertions;

namespace Certus.Infrastructure.Tests.Research;

public class ResearchUrlFetcherTests
{
    [Fact]
    public async Task ResearchUrlFetcher_NonPublicResolution_Should_RejectBeforeConnect()
    {
        var resolver = new FakeAddressResolver([IPAddress.Loopback]);
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("http://research.example/notes"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ResearchUrlFetcher_AcceptedResolution_Should_ConnectOnlyThroughVettedAddress()
    {
        var vettedAddress = IPAddress.Parse("93.184.216.34");
        var resolver = new FakeAddressResolver([vettedAddress]);
        var transport = new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("Research notes", Encoding.UTF8, "text/plain")
        });
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var result = await fetcher.FetchAsync(
            new Uri("https://research.example/notes"),
            CancellationToken.None);

        transport.Requests.Should().ContainSingle()
            .Which.Address.Should().Be(vettedAddress);
        result.Content.Should().Be("Research notes");
    }

    [Fact]
    public async Task ResearchUrlFetcher_RedirectToNonPublicResolution_Should_RejectBeforeSecondConnect()
    {
        var resolver = new FakeAddressResolver(
            [IPAddress.Parse("93.184.216.34")],
            [IPAddress.Parse("93.184.216.34")],
            [IPAddress.Parse("10.0.0.7")]);
        var transport = new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.Redirect)
        {
            Headers = { Location = new Uri("http://private.example/notes") }
        });
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(
            new Uri("http://research.example/notes"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        transport.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task ResearchUrlFetcher_ResolutionChangesBeforeConnect_Should_FailClosed()
    {
        var resolver = new FakeAddressResolver(
            [IPAddress.Parse("93.184.216.34")],
            [IPAddress.Parse("1.1.1.1")]);
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("https://research.example/notes"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*resolution changed*");
        transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ResearchUrlFetcher_MixedPublicAndPrivateResolution_Should_RejectEveryAddress()
    {
        var resolver = new FakeAddressResolver([
            IPAddress.Parse("93.184.216.34"),
            IPAddress.Parse("192.168.1.10")
        ]);
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("https://research.example/notes"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ResearchUrlFetcher_UnsupportedMediaType_Should_RejectResponse()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var transport = new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("binary", Encoding.UTF8, "application/octet-stream")
        });
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("https://research.example/data"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*text/plain*text/html*");
    }

    [Fact]
    public async Task ResearchUrlFetcher_OversizedResponse_Should_RejectWithoutReturningTruncatedContent()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var transport = new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                new string('x', 2 * 1024 * 1024 + 1),
                Encoding.UTF8,
                "text/plain")
        });
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("https://research.example/large"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*2 MiB*");
    }

    [Fact]
    public async Task ResearchUrlFetcher_SixthRedirect_Should_RejectBeforeFollowingIt()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var redirects = Enumerable.Range(1, 6)
            .Select(index => new HttpResponseMessage(HttpStatusCode.Redirect)
            {
                Headers = { Location = new Uri($"https://research.example/hop{index}") }
            })
            .ToArray();
        var transport = new FakeUrlTransport(redirects);
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(
            new Uri("https://research.example/start"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*five-redirect*");
        transport.Requests.Should().HaveCount(6);
        transport.Requests.Should().NotContain(request => request.Uri.AbsolutePath == "/hop6");
    }

    [Fact]
    public async Task ResearchUrlFetcher_NonHttpScheme_Should_RejectBeforeResolution()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("file:///notes.txt"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        resolver.Requests.Should().BeEmpty();
        transport.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("fc00::1")]
    [InlineData("fe80::1")]
    [InlineData("2001:db8::1")]
    [InlineData("2001:2::1")]
    [InlineData("2002::1")]
    [InlineData("ff02::1")]
    public async Task ResearchUrlFetcher_NonPublicIpv6Resolution_Should_RejectBeforeConnect(string address)
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse(address)]);
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("https://research.example/notes"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        transport.Requests.Should().BeEmpty();
    }

    private sealed class FakeAddressResolver(params IPAddress[][] results) : IResearchAddressResolver
    {
        private readonly Queue<IPAddress[]> _results = new(results);
        public List<string> Requests { get; } = [];

        public Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
        {
            Requests.Add(host);
            var result = _results.Count > 1 ? _results.Dequeue() : _results.Peek();
            return Task.FromResult<IReadOnlyList<IPAddress>>(result);
        }
    }

    private sealed class FakeUrlTransport(params HttpResponseMessage[] responses) : IResearchUrlTransport
    {
        private readonly Queue<HttpResponseMessage> _responses = new(responses);
        public List<(Uri Uri, IPAddress Address)> Requests { get; } = [];

        public Task<HttpResponseMessage> SendAsync(
            Uri uri,
            IPAddress vettedAddress,
            CancellationToken cancellationToken)
        {
            Requests.Add((uri, vettedAddress));
            if (_responses.Count == 0)
            {
                throw new InvalidOperationException("No fake URL response was configured.");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }
}
