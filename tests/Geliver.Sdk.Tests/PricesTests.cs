using System;
using System.Net.Http;
using System.Threading.Tasks;
using Geliver.Sdk;
using Xunit;

public class PricesTests
{
    [Fact]
    public async Task ListPricesReadsOffersFromPriceList()
    {
        var handler = new CaptureOnceHandler {
            ResponseJson = """{"result":true,"data":null,"priceList":[{"desi":"2.50","offers":[{"totalAmount":"115.76","providerServiceCode":"PTT_STANDART"}]}]}"""
        };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(GeliverClient.DefaultBaseUrl) };
        var prices = new GeliverClient("test", httpClient: http).Prices;

        var entry = Assert.Single(await prices.ListPricesAsync(new { paramType = "parcel" }));
        Assert.Equal(2.50m, entry.Desi);
        var offer = Assert.Single(entry.Offers);
        Assert.Equal("115.76", offer.TotalAmount);
        Assert.Equal("PTT_STANDART", offer.ProviderServiceCode);
        Assert.Equal("/api/v1/priceList?paramType=parcel", handler.LastRequest.RequestUri.PathAndQuery);
    }

    [Fact]
    public async Task EmptyPricesAndApiErrorsStayDistinct()
    {
        var handler = new CaptureOnceHandler { ResponseJson = """{"result":true,"priceList":[]}""" };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(GeliverClient.DefaultBaseUrl) };
        var prices = new GeliverClient("test", httpClient: http).Prices;
        var query = new { paramType = "all" };
        Assert.Empty(await prices.ListPricesAsync(query));
        handler.ResponseJson = """{"result":true,"data":null,"priceList":[],"staticPrices":[]}""";
        var envelope = await prices.ListPricesWithEnvelopeAsync(query);
        Assert.True(envelope.ContainsKey("staticPrices"));
        handler.ResponseJson = """{"result":false,"message":"Invalid parameters","priceList":[]}""";
        await Assert.ThrowsAsync<GeliverApiException>(() => prices.ListPricesAsync(query));
    }
}
