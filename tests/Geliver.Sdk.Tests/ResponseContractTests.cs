using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Geliver.Sdk;
using Xunit;

public class ResponseContractTests : IDisposable
{
    private readonly CaptureOnceHandler handler = new();
    private readonly HttpClient http;
    private readonly GeliverClient client;

    public ResponseContractTests()
    {
        http = new HttpClient(handler) { BaseAddress = new Uri(GeliverClient.DefaultBaseUrl) };
        client = new GeliverClient("test", httpClient: http);
    }

    public void Dispose() => http.Dispose();

    [Fact]
    public async Task FailedPurchaseIsNotReplayed()
    {
        handler.Status = HttpStatusCode.ServiceUnavailable;
        await Assert.ThrowsAsync<GeliverApiException>(() => client.Transactions.AcceptOfferAsync("offer"));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task BalanceKeepsDebtAndChecksErrors()
    {
        handler.ResponseJson = """{"result":true,"additionalMessage":"Success","data":"150.75","debt":"36.20"}""";
        var org = await client.Organizations.GetBalanceAsync("org");
        Assert.Equal("150.75", org.Balance);
        Assert.Equal("36.20", org.Debt);
        handler.ResponseJson = """{"result":false,"message":"Invalid organization"}""";
        await Assert.ThrowsAsync<GeliverApiException>(() => client.Organizations.GetBalanceAsync("org"));
    }

    [Fact]
    public async Task ListsKeepPaginationAndTypedItems()
    {
        handler.ResponseJson = """{"result":true,"data":[{"id":"x"}],"page":2,"totalRows":4,"totalPages":4}""";
        var page = await client.Shipments.ListWithEnvelopeAsync();
        Assert.Equal(2, page.Page);
        Assert.Equal(4, page.TotalRows);
        Assert.Equal("x", Assert.Single(page.Data).Id);
        Assert.Equal("x", Assert.Single(await client.Shipments.ListAsync()).Id);
        Assert.Equal(4, (await client.Addresses.ListWithEnvelopeAsync()).TotalPages);
        Assert.True((await client.Addresses.ListAsync()).ContainsKey("data"));
        Assert.Equal("x", Assert.Single(await client.Addresses.ListTypedAsync()).Id);

        handler.ResponseJson = """{"result":true,"data":[{"id":"x"}]}""";
        Assert.True((await client.Webhooks.ListAsync()).ContainsKey("data"));
        Assert.Equal("x", Assert.Single((await client.Webhooks.ListWithEnvelopeAsync()).Data).Id);
        Assert.Equal("x", Assert.Single((await client.Providers.ListAccountsWithEnvelopeAsync()).Data).Id);
        Assert.Equal("x", Assert.Single((await client.ParcelTemplates.ListWithEnvelopeAsync()).Data).Id);
        handler.ResponseJson = """[{"id":"x"}]""";
        Assert.Equal("x", Assert.Single(await client.Webhooks.ListTypedAsync()).Id);
        Assert.Equal("x", Assert.Single((await client.Webhooks.ListWithEnvelopeAsync()).Data).Id);
        handler.ResponseJson = """{"result":false,"message":"Invalid query","data":[]}""";
        await Assert.ThrowsAsync<GeliverApiException>(() => client.Addresses.ListWithEnvelopeAsync());
    }

    [Fact]
    public async Task ShipmentReadsOrderItemIDs()
    {
        handler.ResponseJson = """{"result":true,"data":{"id":"s","order":{"itemIDs":["item-1"]}}}""";
        var shipment = await client.Shipments.GetAsync("s");
        Assert.Equal("item-1", Assert.Single(shipment.Order.ItemIDs));
    }

    [Fact]
    public async Task TurkishCultureKeepsDecimalPointsAndCamelCase()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            handler.ResponseJson = """{"result":true,"priceList":[]}""";
            await client.Prices.ListPricesAsync(new { ParamType = "parcel", Weight = 0.75m, Width = 0.15m });
            Assert.Equal("/api/v1/priceList?paramType=parcel&weight=0.75&width=0.15", handler.LastRequest.RequestUri.PathAndQuery);
            handler.ResponseJson = """{"result":true,"data":{"id":"x"}}""";
            await client.Shipments.CreateAsync(new { RecipientAddressID = "r", Weight = 0.75m });
            using var created = JsonDocument.Parse(handler.LastBody);
            Assert.Equal("0.75", created.RootElement.GetProperty("weight").GetString());
            await client.Shipments.UpdatePackageAsync("x", new { Length = 1.25m });
            using var updated = JsonDocument.Parse(handler.LastBody);
            Assert.Equal("1.25", updated.RootElement.GetProperty("length").GetString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
