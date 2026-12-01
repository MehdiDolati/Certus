using System.Net;
using System.Net.Sockets;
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

    [Theory]
    [InlineData("0.0.0.1")]
    [InlineData("10.0.0.1")]
    [InlineData("100.64.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.0.1")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.0.0.1")]
    [InlineData("192.88.99.1")]
    [InlineData("192.168.0.1")]
    [InlineData("198.18.0.1")]
    [InlineData("198.19.0.1")]
    [InlineData("198.51.100.1")]
    [InlineData("203.0.113.1")]
    [InlineData("224.0.0.1")]
    [InlineData("240.0.0.1")]
    public async Task ResearchUrlFetcher_ReservedIpv4Resolution_Should_RejectBeforeConnect(string address)
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse(address)]);
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("https://research.example/notes"), CancellationToken.None);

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
    public async Task ResearchUrlFetcher_OversizedStreamWithoutContentLength_Should_Reject()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var content = new UnknownLengthContent(new byte[2 * 1024 * 1024 + 1]);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");
        var transport = new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = content
        });
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(
            new Uri("https://research.example/large"),
            CancellationToken.None);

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

    [Fact]
    public async Task ResearchUrlFetcher_PublicIpv4Literal_Should_FetchWithoutDnsResolution()
    {
        var resolver = new FakeAddressResolver();
        var transport = new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("Research notes", Encoding.UTF8, "text/plain")
        });
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var result = await fetcher.FetchAsync(
            new Uri("https://93.184.216.34/notes"),
            CancellationToken.None);

        result.Content.Should().Be("Research notes");
        resolver.Requests.Should().BeEmpty();
        transport.Requests.Should().ContainSingle()
            .Which.Address.Should().Be(IPAddress.Parse("93.184.216.34"));
    }

    [Fact]
    public async Task ResearchUrlFetcher_PrivateIpLiteral_Should_RejectWithoutDnsResolution()
    {
        var resolver = new FakeAddressResolver();
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("http://127.0.0.1/notes"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*non-public*");
        resolver.Requests.Should().BeEmpty();
        transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ResearchUrlFetcher_EmptyDnsResolution_Should_RejectBeforeConnect()
    {
        var resolver = new FakeAddressResolver(Array.Empty<IPAddress>());
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("https://research.example/notes"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*empty or non-public*");
        transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ResearchUrlFetcher_RelativeRedirect_Should_ResolveAgainstCurrentUrl()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var transport = new FakeUrlTransport(
            new HttpResponseMessage(HttpStatusCode.Redirect)
            {
                Headers = { Location = new Uri("/final-notes", UriKind.Relative) }
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("Final content", Encoding.UTF8, "text/plain")
            });
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var result = await fetcher.FetchAsync(
            new Uri("https://research.example/start"),
            CancellationToken.None);

        result.Content.Should().Be("Final content");
        transport.Requests.Select(request => request.Uri.AbsolutePath)
            .Should().ContainInOrder("/start", "/final-notes");
    }

    [Fact]
    public async Task ResearchUrlFetcher_InvalidStatusOrRedirect_Should_Reject()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var failedStatusFetcher = new ResearchUrlFetcher(
            resolver,
            new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.BadGateway)));
        var missingRedirectTargetFetcher = new ResearchUrlFetcher(
            resolver,
            new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.Redirect)));

        var failedStatus = () => failedStatusFetcher.FetchAsync(
            new Uri("https://research.example/status"),
            CancellationToken.None);
        var missingRedirectTarget = () => missingRedirectTargetFetcher.FetchAsync(
            new Uri("https://research.example/redirect"),
            CancellationToken.None);

        await failedStatus.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*HTTP status 502*");
        await missingRedirectTarget.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*without a destination*");
    }

    [Fact]
    public async Task ResearchUrlFetcher_ResponseWithoutMediaType_Should_Reject()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1, 2, 3])
        };
        var fetcher = new ResearchUrlFetcher(resolver, new FakeUrlTransport(response));

        var act = () => fetcher.FetchAsync(
            new Uri("https://research.example/notes"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*text/plain and text/html*");
    }

    [Fact]
    public async Task ResearchUrlFetcher_UrlCredentialsOrInvalidUtf8_Should_Reject()
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var credentialFetcher = new ResearchUrlFetcher(resolver, new FakeUrlTransport());
        var invalidUtf8Content = new ByteArrayContent([0xC3, 0x28]);
        invalidUtf8Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");
        var invalidUtf8Fetcher = new ResearchUrlFetcher(
            resolver,
            new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = invalidUtf8Content
            }));

        var credentials = () => credentialFetcher.FetchAsync(
            new Uri("https://researcher:secret@research.example/notes"),
            CancellationToken.None);
        var invalidUtf8 = () => invalidUtf8Fetcher.FetchAsync(
            new Uri("https://research.example/notes"),
            CancellationToken.None);

        await credentials.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*without credentials*");
        await invalidUtf8.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*valid UTF-8*");
    }

    [Fact]
    public async Task ResearchUrlFetcher_PreCanceledRequest_Should_NotResolveOrConnect()
    {
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var resolver = new FakeAddressResolver([IPAddress.Parse("93.184.216.34")]);
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(
            new Uri("https://research.example/notes"),
            cancellationSource.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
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
    [InlineData("::ffff:127.0.0.1")]
    public async Task ResearchUrlFetcher_NonPublicIpv6Resolution_Should_RejectBeforeConnect(string address)
    {
        var resolver = new FakeAddressResolver([IPAddress.Parse(address)]);
        var transport = new FakeUrlTransport();
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var act = () => fetcher.FetchAsync(new Uri("https://research.example/notes"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ResearchUrlFetcher_PublicIpv6Resolution_Should_ConnectToVettedAddress()
    {
        var vettedAddress = IPAddress.Parse("2606:4700:4700::1111");
        var resolver = new FakeAddressResolver([vettedAddress]);
        var transport = new FakeUrlTransport(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("IPv6 source", Encoding.UTF8, "text/plain")
        });
        var fetcher = new ResearchUrlFetcher(resolver, transport);

        var result = await fetcher.FetchAsync(
            new Uri("https://research.example/notes"),
            CancellationToken.None);

        result.Content.Should().Be("IPv6 source");
        transport.Requests.Should().ContainSingle()
            .Which.Address.Should().Be(vettedAddress);
    }

    [Fact]
    public async Task ResearchUrlTransport_SendAsync_Should_ConnectToVettedAddressAndPreserveResponse()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string body = "The selected source content.";
        var bodyBytes = Encoding.UTF8.GetBytes(body);
        var responseBytes = Encoding.UTF8.GetBytes(
            $"HTTP/1.1 302 Found\r\nLocation: /final-notes\r\nContent-Length: {bodyBytes.Length}\r\nContent-Type: text/plain; charset=utf-8\r\nConnection: close\r\n\r\n{body}");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var serveResponse = ServeResponseAsync(listener, responseBytes, timeout.Token);
        var transport = new ResearchUrlTransport();

        var responseTask = transport.SendAsync(
            new Uri($"http://source.invalid:{port}/notes"),
            IPAddress.Loopback,
            timeout.Token);
        await serveResponse;
        using var response = await responseTask;

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.OriginalString.Should().Be("/final-notes");
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/plain");
        (await response.Content.ReadAsStringAsync()).Should().Be(body);
    }

    [Fact]
    public async Task ResearchUrlTransport_OversizedDeclaredResponse_Should_RejectBeforeReadingContent()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var responseBytes = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 200 OK\r\nContent-Length: {2 * 1024 * 1024 + 1}\r\nContent-Type: text/plain\r\nConnection: close\r\n\r\n");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var serveResponse = ServeResponseAsync(listener, responseBytes, timeout.Token);
        var transport = new ResearchUrlTransport();
        var sendResponse = transport.SendAsync(
            new Uri($"http://source.invalid:{port}/notes"),
            IPAddress.Loopback,
            timeout.Token);

        await serveResponse;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await sendResponse);
        exception.Message.Should().Contain("2 MiB");
    }

    [Fact]
    public async Task ResearchUrlTransport_OversizedUnboundedResponse_Should_RejectWhileReading()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var response = new MemoryStream();
        var headers = Encoding.ASCII.GetBytes(
            "HTTP/1.0 200 OK\r\nContent-Type: text/plain\r\nConnection: close\r\n\r\n");
        response.Write(headers);
        response.Write(new byte[2 * 1024 * 1024 + 1]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var serveResponse = ServeResponseAsync(listener, response.ToArray(), timeout.Token);
        var transport = new ResearchUrlTransport();
        var sendResponse = transport.SendAsync(
            new Uri($"http://source.invalid:{port}/notes"),
            IPAddress.Loopback,
            timeout.Token);

        await serveResponse;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await sendResponse);
        exception.Message.Should().Contain("2 MiB");
    }

    [Fact]
    public async Task ResearchUrlTransport_ConnectionFailure_Should_Propagate()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var transport = new ResearchUrlTransport();

        var act = () => transport.SendAsync(
            new Uri($"http://source.invalid:{port}/notes"),
            IPAddress.Loopback,
            CancellationToken.None);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task DnsResearchAddressResolver_Localhost_Should_ResolveLoopbackAddresses()
    {
        var resolver = new DnsResearchAddressResolver();

        var addresses = await resolver.ResolveAsync("localhost", CancellationToken.None);

        addresses.Should().NotBeEmpty();
        addresses.Should().OnlyContain(address => IPAddress.IsLoopback(address));
    }

    private static async Task ServeResponseAsync(
        TcpListener listener,
        byte[] responseBytes,
        CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        var request = new List<byte>();
        var requestBuffer = new byte[1024];
        while (!ContainsHeaderTerminator(request))
        {
            var read = await stream.ReadAsync(requestBuffer, cancellationToken);
            if (read == 0)
            {
                throw new InvalidOperationException("The HTTP request ended before its headers.");
            }

            request.AddRange(requestBuffer.AsSpan(0, read).ToArray());
        }

        await stream.WriteAsync(responseBytes, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static bool ContainsHeaderTerminator(List<byte> bytes)
    {
        for (var index = 3; index < bytes.Count; index++)
        {
            if (bytes[index - 3] == 13
                && bytes[index - 2] == 10
                && bytes[index - 1] == 13
                && bytes[index] == 10)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class UnknownLengthContent(byte[] bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            stream.WriteAsync(bytes, 0, bytes.Length);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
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
