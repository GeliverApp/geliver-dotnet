using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Geliver.Sdk;
using Xunit;

public class OrganizationsTests
{
    [Theory]
    [InlineData("sender-1")]
    [InlineData(null)]
    public async Task GetCurrentReturnsTokenOrganization(string senderId)
    {
        var handler = new CaptureOnceHandler {
            ResponseJson = JsonSerializer.Serialize(new {
                result = true, data = new { organizationID = "org-1", defaultSenderAddressID = senderId }
            })
        };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(GeliverClient.DefaultBaseUrl) };
        var client = new GeliverClient("test", httpClient: http);

        var org = await client.Organizations.GetCurrentAsync();
        Assert.Equal(HttpMethod.Get, handler.LastRequest.Method);
        Assert.Equal("/api/v1/organizations/me", handler.LastRequest.RequestUri.PathAndQuery);
        Assert.Equal("Bearer test", handler.LastRequest.Headers.Authorization.ToString());
        Assert.Equal("org-1", org.OrganizationID);
        Assert.Equal(senderId, org.DefaultSenderAddressID);
    }
}
