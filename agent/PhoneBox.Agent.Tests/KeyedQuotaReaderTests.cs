using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class KeyedQuotaReaderTests
{
    private sealed class Handler : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Urls.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        }
    }

    [Fact]
    public async Task AKeyRefusedByOneSiteIsStillTriedAtTheOtherOne()
    {
        var handler = new Handler();
        var http = new HttpClient(handler);
        var site = "https://a.example/usage";
        var spec = new KeyedQuotaSpec
        {
            Id = "x", Name = "X", DefaultPlan = "Plan", NoKeyMessage = "no key",
            Url = () => site, HealthyMs = 180_000, Parse = (_, _) => null,
        };
        var reader = new KeyedQuotaReader(spec, () => http, () => "key-1", () => true, NullLogger.Instance);

        await reader.TickAsync(1_000_000, default);
        // a minute later the same key at the same site is held back (the refusal window), not sent again
        await reader.TickAsync(1_061_000, default);
        Assert.Equal(["https://a.example/usage"], handler.Urls);

        // the other site is another address: the refusal of the first one does not stand in for it
        site = "https://b.example/usage";
        await reader.TickAsync(1_122_000, default);
        Assert.Equal(["https://a.example/usage", "https://b.example/usage"], handler.Urls);
        Assert.Contains("did not accept", reader.Current!.Error);
    }
}
