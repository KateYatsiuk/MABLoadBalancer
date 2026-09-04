using System.Net;

namespace MABLoadBalancer.Core.UnitTests.Helpers;

/// <summary>
/// Configurable in-process HttpMessageHandler for use in unit tests.
/// Avoids any real network I/O.
/// </summary>
public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public FakeHttpMessageHandler(HttpStatusCode statusCode = HttpStatusCode.OK, string body = "ok")
        : this(_ => new HttpResponseMessage(statusCode) { Content = new StringContent(body) }) { }

    public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        _responder = responder;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(_responder(request));
    }
}
