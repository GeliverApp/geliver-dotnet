using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Geliver.Sdk;
using Xunit;

public class WebhooksTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(-360, false)]
    [InlineData(360, false)]
    public void VerifiesOriginalBytesAndTimestamp(int offset, bool valid)
    {
        var timestamp = (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + offset).ToString(System.Globalization.CultureInfo.InvariantCulture);
        const string json = "{\"şehir\": \"İzmir\"}\n";
        var body = Encoding.UTF8.GetBytes(json);
        const string secret = "deadbeef";
        var signature = Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.delivery.{json}")));
        var headers = new Dictionary<string, string> {
            ["x-geliver-timestamp"] = timestamp, ["X-Geliver-Delivery-Id"] = "delivery",
            ["X-Geliver-Signature"] = "v1=" + signature
        };
        Assert.Equal(valid, Webhooks.Verify(body, headers, secret));
        Assert.Equal(valid, Webhooks.Verify(json, headers, secret: secret));
        Assert.False(Webhooks.Verify(json.TrimEnd(), headers, secret: secret));
        Assert.False(Webhooks.Verify(body, headers, "wrong"));
        Assert.False(Webhooks.Verify(json, headers));
        Assert.True(Webhooks.Verify(json, headers, enableVerification: false));
        headers["X-Geliver-Delivery-Id"] = "other";
        Assert.False(Webhooks.Verify(body, headers, secret));
        headers["X-Geliver-Delivery-Id"] = "delivery";
        headers["X-Geliver-Signature"] = "v1=" + new string('z', 64);
        Assert.False(Webhooks.Verify(body, headers, secret));
        headers["X-Geliver-Signature"] = "v2=" + signature;
        Assert.False(Webhooks.Verify(body, headers, secret));
        headers.Clear();
        Assert.False(Webhooks.Verify(body, headers, secret));
    }

    [Fact]
    public async Task SignedTestSendsSubscriptionId()
    {
        var handler = new CaptureOnceHandler { ResponseJson = "{\"result\":true}" };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(GeliverClient.DefaultBaseUrl) };
        var client = new GeliverClient("test", httpClient: http);
        await client.Webhooks.TestByIdAsync("hook-1");
        Assert.Equal(HttpMethod.Put, handler.LastRequest.Method);
        Assert.Equal("/api/v1/webhook", handler.LastRequest.RequestUri.AbsolutePath);
        using var body = JsonDocument.Parse(handler.LastBody);
        Assert.Single(body.RootElement.EnumerateObject());
        Assert.Equal("hook-1", body.RootElement.GetProperty("id").GetString());
    }
}
