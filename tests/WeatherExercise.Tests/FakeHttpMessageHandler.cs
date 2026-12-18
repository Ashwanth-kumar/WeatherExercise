using System.Net;

namespace WeatherExercise.Tests;

/// <summary>Returns queued responses (or throws queued exceptions) and records requests.</summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _responses = new();

    public List<HttpRequestMessage> Requests { get; } = new();

    public FakeHttpMessageHandler Returns(HttpStatusCode status, string body)
    {
        _responses.Enqueue(() => new HttpResponseMessage(status) { Content = new StringContent(body) });
        return this;
    }

    public FakeHttpMessageHandler Throws(Exception exception)
    {
        _responses.Enqueue(() => throw exception);
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        if (_responses.Count == 0)
        {
            throw new InvalidOperationException("No more fake responses queued.");
        }

        return Task.FromResult(_responses.Dequeue()());
    }
}
