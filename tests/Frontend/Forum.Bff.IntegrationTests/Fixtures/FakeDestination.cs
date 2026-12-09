using System.Net;
using Yarp.ReverseProxy.Forwarder;

namespace Forum.Bff.IntegrationTests.Fixtures;

// Stands in for a forum API behind the BFF: YARP sends every proxied request here instead of over
// the network. It records what arrived and answers with a canned response.
public sealed class FakeDestination : HttpMessageHandler, IForwarderHttpClientFactory
{
    private readonly List<ProxiedRequest> _requests = [];

    public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

    public string ResponseBody { get; set; } = """{"items":[],"nextCursor":null}""";

    public IReadOnlyList<ProxiedRequest> Requests => _requests;

    public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context) => new(this, disposeHandler: false);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        _requests.Add(
            new ProxiedRequest(
                request.Method,
                request.RequestUri!.Host,
                request.RequestUri.PathAndQuery,
                request.Headers.Authorization?.ToString(),
                request.Headers.Contains("Cookie"),
                request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)
            )
        );

        return new HttpResponseMessage(StatusCode)
        {
            Content = new StringContent(ResponseBody, System.Text.Encoding.UTF8, "application/json"),
        };
    }
}

public sealed record ProxiedRequest(
    HttpMethod Method,
    string Host,
    string PathAndQuery,
    string? Authorization,
    bool HasCookie,
    string? Body
);
