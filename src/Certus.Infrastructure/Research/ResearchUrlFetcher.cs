using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Certus.Infrastructure.Research;

public interface IResearchAddressResolver
{
    Task<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken);
}

public interface IResearchUrlTransport
{
    Task<HttpResponseMessage> SendAsync(
        Uri uri,
        IPAddress vettedAddress,
        CancellationToken cancellationToken);
}

public sealed record ResearchFetchedContent(string Content, string MediaType);

public sealed class ResearchUrlFetcher(
    IResearchAddressResolver addressResolver,
    IResearchUrlTransport transport)
{
    private const int MaxRedirects = 5;
    private const int MaxResponseBytes = 2 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public async Task<ResearchFetchedContent> FetchAsync(
        Uri url,
        CancellationToken cancellationToken)
    {
        ValidateUrl(url);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));

        var current = url;
        for (var redirectCount = 0; ; redirectCount++)
        {
            timeout.Token.ThrowIfCancellationRequested();
            var address = await ResolveAndRevalidatePublicAddressAsync(current, timeout.Token);
            using var response = await transport.SendAsync(current, address, timeout.Token);

            if (IsRedirect(response.StatusCode))
            {
                if (redirectCount >= MaxRedirects)
                {
                    throw new InvalidOperationException("The URL exceeded the five-redirect limit.");
                }

                var location = response.Headers.Location
                    ?? throw new InvalidOperationException("The URL returned a redirect without a destination.");
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                ValidateUrl(current);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"The URL returned HTTP status {(int)response.StatusCode}.");
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
            if (mediaType is not ("text/plain" or "text/html"))
            {
                throw new InvalidOperationException("Only text/plain and text/html URL content is supported.");
            }

            var bytes = await ReadBoundedResponseAsync(response.Content, timeout.Token);
            try
            {
                return new ResearchFetchedContent(StrictUtf8.GetString(bytes), mediaType);
            }
            catch (DecoderFallbackException exception)
            {
                throw new InvalidOperationException("The fetched URL content must be valid UTF-8 text.", exception);
            }
        }
    }

    private async Task<IPAddress> ResolveAndRevalidatePublicAddressAsync(
        Uri uri,
        CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(uri.Host, out var literal))
        {
            if (!IsGloballyRoutable(literal))
            {
                throw new InvalidOperationException("The URL resolved to an empty or non-public network address.");
            }

            return literal;
        }

        var addresses = await addressResolver.ResolveAsync(uri.IdnHost, cancellationToken);
        if (addresses.Count == 0 || addresses.Any(address => !IsGloballyRoutable(address)))
        {
            throw new InvalidOperationException("The URL resolved to an empty or non-public network address.");
        }

        var revalidatedAddresses = await addressResolver.ResolveAsync(uri.IdnHost, cancellationToken);
        if (revalidatedAddresses.Count == 0
            || revalidatedAddresses.Any(address => !IsGloballyRoutable(address))
            || !new HashSet<IPAddress>(addresses).SetEquals(revalidatedAddresses))
        {
            throw new InvalidOperationException("The URL resolution changed or became non-public before connection.");
        }

        return addresses[0];
    }

    private static bool IsGloballyRoutable(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var first = bytes[0];
            var second = bytes[1];
            return first != 0
                && first != 10
                && first != 127
                && first < 224
                && !(first == 100 && second >= 64 && second <= 127)
                && !(first == 169 && second == 254)
                && !(first == 172 && second >= 16 && second <= 31)
                && !(first == 192 && (second == 0 || second == 168))
                && !(first == 192 && second == 88 && bytes[2] == 99)
                && !(first == 198 && (second == 18 || second == 19))
                && !(first == 198 && second == 51 && bytes[2] == 100)
                && !(first == 203 && second == 0 && bytes[2] == 113);
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return false;
        }

        var isGlobalUnicast = (bytes[0] & 0xE0) == 0x20;
        var isDocumentation = bytes[0] == 0x20 && bytes[1] == 0x01
            && bytes[2] == 0x0D && bytes[3] == 0xB8;
        var isIetfProtocolAssignment = bytes[0] == 0x20 && bytes[1] == 0x01
            && (bytes[2] & 0xFE) == 0;
        var isBenchmarking = bytes[0] == 0x20 && bytes[1] == 0x01
            && bytes[2] == 0 && bytes[3] == 2;
        var isSixToFour = bytes[0] == 0x20 && bytes[1] == 0x02;
        return isGlobalUnicast
            && !isDocumentation
            && !isIetfProtocolAssignment
            && !isBenchmarking
            && !isSixToFour
            && !address.IsIPv6SiteLocal
            && !address.IsIPv6Multicast;
    }

    private static async Task<byte[]> ReadBoundedResponseAsync(
        HttpContent content,
        CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
        {
            throw new InvalidOperationException("The fetched URL content exceeds the 2 MiB limit.");
        }

        await using var source = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var read = await source.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                return buffer.ToArray();
            }

            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new InvalidOperationException("The fetched URL content exceeds the 2 MiB limit.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
    }

    private static void ValidateUrl(Uri url)
    {
        if (!url.IsAbsoluteUri
            || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrWhiteSpace(url.Host)
            || !string.IsNullOrEmpty(url.UserInfo))
        {
            throw new InvalidOperationException("Only absolute HTTP(S) URLs without credentials are supported.");
        }
    }

    private static bool IsRedirect(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Redirect
            or HttpStatusCode.RedirectMethod
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;
}

public sealed class DnsResearchAddressResolver : IResearchAddressResolver
{
    public async Task<IReadOnlyList<IPAddress>> ResolveAsync(
        string host,
        CancellationToken cancellationToken) =>
        await Dns.GetHostAddressesAsync(host, cancellationToken);
}

public sealed class ResearchUrlTransport : IResearchUrlTransport
{
    private const int MaxResponseBytes = 2 * 1024 * 1024;

    public async Task<HttpResponseMessage> SendAsync(
        Uri uri,
        IPAddress vettedAddress,
        CancellationToken cancellationToken)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            ConnectCallback = async (context, token) =>
            {
                var socket = new Socket(vettedAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(
                        new IPEndPoint(vettedAddress, context.DnsEndPoint.Port),
                        token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        using var response = await client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (response.Content.Headers.ContentLength > MaxResponseBytes)
        {
            throw new InvalidOperationException("The fetched URL content exceeds the 2 MiB limit.");
        }

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var read = await source.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new InvalidOperationException("The fetched URL content exceeds the 2 MiB limit.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        var copy = new HttpResponseMessage(response.StatusCode)
        {
            Content = new ByteArrayContent(buffer.ToArray())
        };
        if (response.Headers.Location is not null)
        {
            copy.Headers.Location = response.Headers.Location;
        }

        if (response.Content.Headers.ContentType is not null)
        {
            copy.Content.Headers.ContentType = response.Content.Headers.ContentType;
        }

        return copy;
    }
}
