using System.Net;
using System.Net.Sockets;

public class Montalbano
{
    private HttpClient _httpClient;

    public Montalbano()
    {
        _httpClient = CreateHttpClient();
    }

    public string WhatsAppOSINT(string phone)
    {
        return GetRequest($"http://127.0.0.1/check/{phone}");
    }

    private string GetRequest(string url)
    {
        HttpResponseMessage response = _httpClient.GetAsync(url).GetAwaiter().GetResult();

        string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        response.Dispose();

        return body;
    }

    private HttpClient CreateHttpClient()
    {
        SocketsHttpHandler handler = new SocketsHttpHandler
        {
            ConnectCallback = async (ctx, ct) =>
            {
                Socket socket = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp)
                {
                    NoDelay = true,
                    DualMode = true,
                };

                await socket.ConnectAsync(ctx.DnsEndPoint, ct).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            },

            UseProxy = false,
            Proxy = null,
            UseCookies = false,
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.None,

            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10),
            PooledConnectionLifetime = Timeout.InfiniteTimeSpan,
            MaxConnectionsPerServer = int.MaxValue,

            EnableMultipleHttp2Connections = true
        };

        HttpClient client = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(99999),
            DefaultRequestVersion = HttpVersion.Version11,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrHigher
        };

        return client;
    }
}