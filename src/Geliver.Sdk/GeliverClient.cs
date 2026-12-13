using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Linq;
using Geliver.Sdk.Models;

namespace Geliver.Sdk;

public partial class GeliverClient
{
    public const string DefaultBaseUrl = "https://api.geliver.io/api/v1";
    public const string Version = "2.1.1";

    private readonly HttpClient _http;
    private readonly int _maxRetries;

    public ShipmentsResource Shipments { get; }
    public TransactionsResource Transactions { get; }
    public AddressesResource Addresses { get; }
    public WebhooksResource Webhooks { get; }
    public ProvidersResource Providers { get; }
    public ParcelTemplatesResource ParcelTemplates { get; }
    public PricesResource Prices { get; }
    public GeoResource Geo { get; }
    public OrganizationsResource Organizations { get; }

    public GeliverClient(string token, string? baseUrl = null, HttpClient? httpClient = null, int maxRetries = 2)
    {
        _http = httpClient ?? new HttpClient { BaseAddress = new Uri((baseUrl ?? DefaultBaseUrl).TrimEnd('/')) };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd($"geliver-csharp/{Version}");
        }
        _maxRetries = maxRetries;

        Shipments = new ShipmentsResource(this);
        Transactions = new TransactionsResource(this);
        Addresses = new AddressesResource(this);
        Webhooks = new WebhooksResource(this);
        Providers = new ProvidersResource(this);
        ParcelTemplates = new ParcelTemplatesResource(this);
        Prices = new PricesResource(this);
        Geo = new GeoResource(this);
        Organizations = new OrganizationsResource(this);
    }

    internal async Task<T?> RequestAsync<T>(HttpMethod method, string path, object? query = null, object? body = null, CancellationToken ct = default, string? responseProperty = "data")
    {
        var url = (_http.BaseAddress?.ToString() ?? DefaultBaseUrl).TrimEnd('/') + path;
        if (query != null)
        {
            var pairs = from pair in ShipmentRequestHelpers.ToDictionary(query)
                        where pair.Value != null
                        select Uri.EscapeDataString(pair.Key) + "=" +
                               Uri.EscapeDataString(Convert.ToString(pair.Value, CultureInfo.InvariantCulture)!);
            var qs = string.Join("&", pairs);
            if (!string.IsNullOrEmpty(qs)) url += "?" + qs;
        }
        var jsonBody = body != null ? JsonSerializer.Serialize(body) : null;

        var attempt = 0;
        while (true)
        {
            var content = jsonBody != null ? new StringContent(jsonBody, Encoding.UTF8, "application/json") : null;
            var req = new HttpRequestMessage(method, url) { Content = content };
            var res = await _http.SendAsync(req, ct);
            var text = await res.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(string.IsNullOrEmpty(text) ? "{}" : text);
            if (!res.IsSuccessStatusCode)
            {
                // A failed write may already have been processed by the server.
                if (method == HttpMethod.Get && ShouldRetry((int)res.StatusCode) && attempt < _maxRetries)
                {
                    attempt++;
                    await Task.Delay(BackoffDelay(attempt), ct);
                    continue;
                }
                var code = doc.RootElement.TryGetProperty("code", out var codeEl) ? codeEl.GetString() : null;
                var msg = doc.RootElement.TryGetProperty("message", out var msgEl) ? (msgEl.GetString() ?? $"HTTP {(int)res.StatusCode}") : $"HTTP {(int)res.StatusCode}";
                var addl = doc.RootElement.TryGetProperty("additionalMessage", out var addlEl) ? addlEl.GetString() : null;
                throw new GeliverApiException(msg, (int)res.StatusCode, code, addl, text);
            }
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, NumberHandling = JsonNumberHandling.AllowReadingFromString };
            options.Converters.Add(new JsonStringEnumConverter());
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                if (responseProperty != null) return doc.RootElement.Deserialize<T>(options);
                return JsonSerializer.SerializeToElement(new { data = doc.RootElement }).Deserialize<T>(options);
            }
            if (doc.RootElement.TryGetProperty("result", out var r) && r.ValueKind == JsonValueKind.False)
            {
                var code = doc.RootElement.TryGetProperty("code", out var codeEl) ? codeEl.GetString() : null;
                var msg = doc.RootElement.TryGetProperty("message", out var msgEl) ? (msgEl.GetString() ?? "API error") : "API error";
                var addl = doc.RootElement.TryGetProperty("additionalMessage", out var addlEl) ? addlEl.GetString() : null;
                throw new GeliverApiException(msg, (int)res.StatusCode, code, addl, text);
            }
            if (responseProperty != null && doc.RootElement.TryGetProperty(responseProperty, out var data))
            {
                return data.Deserialize<T>(options);
            }
            return JsonSerializer.Deserialize<T>(text, options);
        }
    }

    private static bool ShouldRetry(int status) => status == 429 || status >= 500;
    private static TimeSpan BackoffDelay(int attempt)
    {
        var ms = Math.Min(2000, 200 * Math.Pow(2, attempt - 1));
        return TimeSpan.FromMilliseconds(ms);
    }
}

// Use generated models from Geliver.Sdk.Models instead of local records.

internal static class ShipmentRequestHelpers
{
    public static Dictionary<string, object?> Normalize(object body, bool isTest = false)
    {
        var dict = ToDictionary(body);
        foreach (var side in new[] { "sender", "recipient" })
        {
            var hasID = dict.TryGetValue($"{side}AddressID", out var id) &&
                id is string value && !string.IsNullOrWhiteSpace(value);
            var hasAddress = dict.TryGetValue($"{side}Address", out var address) && address is not null;
            if ((side == "recipient" && hasID == hasAddress) || (side == "sender" && hasID && hasAddress))
            {
                throw new ArgumentException($"Provide exactly one of {side}AddressID or {side}Address");
            }
        }
        if (dict.TryGetValue("senderAddress", out var sender) && sender is not null)
        {
            dict["senderAddress"] = ToDictionary(sender);
        }
        if (dict.TryGetValue("recipientAddress", out var ra) && ra is not null)
        {
            var recipientDict = ToDictionary(ra);
            if (!recipientDict.TryGetValue("phone", out var phone) || string.IsNullOrWhiteSpace(Convert.ToString(phone)))
            {
                throw new ArgumentException("recipientAddress.phone is required");
            }
            dict["recipientAddress"] = recipientDict;
        }
        if (dict.TryGetValue("order", out var orderObj) && orderObj is not null)
        {
            var orderDict = ToDictionary(orderObj);
            if (!orderDict.TryGetValue("sourceCode", out var sourceCode) || string.IsNullOrWhiteSpace(Convert.ToString(sourceCode)))
            {
                orderDict["sourceCode"] = "SDK";
            }
            dict["order"] = orderDict;
        }
        NormalizeMeasurements(dict);
        if (isTest) dict["test"] = true;
        return dict;
    }

    public static void NormalizeMeasurements(Dictionary<string, object?> dict)
    {
        foreach (var k in new[] { "length", "width", "height", "weight" })
        {
            if (dict.TryGetValue(k, out var v) && v is not null) dict[k] = Convert.ToString(v, CultureInfo.InvariantCulture)!;
        }
    }

    public static Dictionary<string, object?> ToDictionary(object body)
    {
        if (body is null) throw new ArgumentNullException(nameof(body));
        if (body is IDictionary<string, object?> dict) return new Dictionary<string, object?>(dict, StringComparer.Ordinal);
        if (body is IDictionary<string, string> dictObj) return dictObj.ToDictionary(k => k.Key, v => (object?)v.Value, StringComparer.Ordinal);
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var prop in body.GetType().GetProperties())
        {
            var name = prop.Name;
            if (!string.IsNullOrEmpty(name))
            {
                name = char.ToLowerInvariant(name[0]) + name.Substring(1);
            }
            result[name] = prop.GetValue(body);
        }
        return result;
    }
}

public class ShipmentsResource
{
    private readonly GeliverClient _c;
    internal ShipmentsResource(GeliverClient c) { _c = c; }

    public Task<Models.Shipment?> CreateAsync(object body, CancellationToken ct = default)
    {
        var dict = ShipmentRequestHelpers.Normalize(body);
        return _c.RequestAsync<Models.Shipment>(HttpMethod.Post, "/shipments", null, dict, ct);
    }
    public Task<Models.Shipment?> GetAsync(string shipmentId, CancellationToken ct = default) => _c.RequestAsync<Models.Shipment>(HttpMethod.Get, $"/shipments/{Uri.EscapeDataString(shipmentId)}", null, null, ct);
    public Task<List<Models.Shipment>?> ListAsync(object? query = null, CancellationToken ct = default) => _c.RequestAsync<List<Models.Shipment>>(HttpMethod.Get, "/shipments", query, null, ct);

    /// <summary>List shipments returning full envelope (pagination info + data).</summary>
    public Task<ListEnvelope<List<Models.Shipment>>?> ListWithEnvelopeAsync(object? query = null, CancellationToken ct = default) => _c.RequestAsync<ListEnvelope<List<Models.Shipment>>>(HttpMethod.Get, "/shipments", query, null, ct, responseProperty: null);
    public Task<Models.Shipment?> UpdatePackageAsync(string shipmentId, object body, CancellationToken ct = default)
    {
        var dict = ShipmentRequestHelpers.ToDictionary(body);
        ShipmentRequestHelpers.NormalizeMeasurements(dict);
        return _c.RequestAsync<Models.Shipment>(HttpMethod.Patch, $"/shipments/{Uri.EscapeDataString(shipmentId)}", null, dict, ct);
    }
    public Task<Models.Shipment?> CancelAsync(string shipmentId, CancellationToken ct = default) => _c.RequestAsync<Models.Shipment>(HttpMethod.Delete, $"/shipments/{Uri.EscapeDataString(shipmentId)}", null, null, ct);
    public Task<Models.Shipment?> CloneAsync(string shipmentId, CancellationToken ct = default) => _c.RequestAsync<Models.Shipment>(HttpMethod.Post, $"/shipments/{Uri.EscapeDataString(shipmentId)}", null, null, ct);

    /// <summary>Create a return shipment without purchasing the label yet. Use Transactions.CreateReturnAsync to purchase it immediately.</summary>
    public Task<Models.Shipment?> CreateReturnAsync(string shipmentId, object body, CancellationToken ct = default)
    {
        var dict = ShipmentRequestHelpers.ToDictionary(body);
        if (dict.TryGetValue("willAccept", out var willAcceptObj) && willAcceptObj is bool willAccept && willAccept)
        {
            throw new ArgumentException("Shipments.CreateReturnAsync does not support willAccept=true. Use Transactions.CreateReturnAsync instead.");
        }
        dict.Remove("willAccept");
        dict["isReturn"] = true;
        if (!dict.TryGetValue("count", out var countObj) || countObj is null || (countObj is int i && i <= 0)) dict["count"] = 1;
        return _c.RequestAsync<Models.Shipment>(HttpMethod.Post, $"/shipments/{Uri.EscapeDataString(shipmentId)}", null, dict, ct);
    }

    /// <summary>Create a test shipment by injecting test=true.</summary>
    public Task<Models.Shipment?> CreateTestAsync(object body, CancellationToken ct = default)
    {
        var dict = ShipmentRequestHelpers.Normalize(body, isTest: true);
        return _c.RequestAsync<Models.Shipment>(HttpMethod.Post, "/shipments", null, dict, ct);
    }


    public async Task<Models.Shipment?> WaitForTrackingNumberAsync(string shipmentId, TimeSpan? interval = null, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        interval ??= TimeSpan.FromSeconds(3);
        timeout ??= TimeSpan.FromSeconds(180);
        var start = DateTime.UtcNow;
        while (true)
        {
            var s = await GetAsync(shipmentId, ct);
            if (!string.IsNullOrEmpty(s?.TrackingNumber)) return s;
            if (DateTime.UtcNow - start > timeout) throw new TimeoutException("Timed out waiting for tracking number");
            await Task.Delay(interval.Value, ct);
        }
    }
}

/// <summary>Envelope for list endpoints</summary>
public class ListEnvelope<T>
{
    public bool? Result { get; set; }
    public string? Code { get; set; }
    public string? Message { get; set; }
    public string? AdditionalMessage { get; set; }
    public int? Limit { get; set; }
    public int? Page { get; set; }
    public int? TotalRows { get; set; }
    public int? TotalPages { get; set; }
    public T? Data { get; set; }
}

public class GeliverApiException : HttpRequestException
{
    public string? Code { get; }
    public string? AdditionalMessage { get; }
    public int Status { get; }
    public string? Body { get; }
    public GeliverApiException(string message, int status, string? code, string? additionalMessage, string? body) : base(message)
    {
        Status = status;
        Code = code;
        AdditionalMessage = additionalMessage;
        Body = body;
    }
}

public class TransactionsResource
{
    private readonly GeliverClient _c;
    internal TransactionsResource(GeliverClient c) { _c = c; }
    public Task<Models.Transaction?> AcceptOfferAsync(string offerId, CancellationToken ct = default) => _c.RequestAsync<Models.Transaction>(HttpMethod.Post, "/transactions", null, new { offerID = offerId }, ct);

    /// <summary>Create a return shipment and purchase the label immediately. Returns the created Transaction.</summary>
    public Task<Models.Transaction?> CreateReturnAsync(string shipmentId, object body, CancellationToken ct = default)
    {
        var dict = ShipmentRequestHelpers.ToDictionary(body);
        dict["isReturn"] = true;
        dict["willAccept"] = true;
        if (!dict.TryGetValue("count", out var countObj) || countObj is null || (countObj is int i && i <= 0)) dict["count"] = 1;
        return _c.RequestAsync<Models.Transaction>(HttpMethod.Post, $"/shipments/{Uri.EscapeDataString(shipmentId)}", null, dict, ct);
    }

    /// <summary>One-step label purchase: post shipment details directly to /transactions.</summary>
    public Task<Models.Transaction?> CreateAsync(object body, CancellationToken ct = default)
    {
        var top = ShipmentRequestHelpers.ToDictionary(body);
        object? wrapperProviderAccountID = null;
        object? wrapperProviderServiceCode = null;
        Dictionary<string, object?> dict;
        if (top.TryGetValue("shipment", out var shipmentObj) && shipmentObj is not null)
        {
            top.TryGetValue("providerAccountID", out wrapperProviderAccountID);
            top.TryGetValue("providerServiceCode", out wrapperProviderServiceCode);
            dict = ShipmentRequestHelpers.Normalize(shipmentObj);
        }
        else
        {
            dict = ShipmentRequestHelpers.Normalize(body);
        }
        var wrapper = new Dictionary<string, object?> { ["shipment"] = dict };
        if (wrapperProviderAccountID is null && dict.TryGetValue("providerAccountID", out var providerAccountID) && providerAccountID is not null)
        {
            wrapperProviderAccountID = providerAccountID;
        }
        if (wrapperProviderAccountID is not null)
        {
            wrapper["providerAccountID"] = wrapperProviderAccountID;
            dict.Remove("providerAccountID");
        }
        if (wrapperProviderServiceCode is null && dict.TryGetValue("providerServiceCode", out var providerServiceCode) && providerServiceCode is not null)
        {
            wrapperProviderServiceCode = providerServiceCode;
        }
        if (wrapperProviderServiceCode is not null)
        {
            wrapper["providerServiceCode"] = wrapperProviderServiceCode;
            dict.Remove("providerServiceCode");
        }
        return _c.RequestAsync<Models.Transaction>(HttpMethod.Post, "/transactions", null, wrapper, ct);
    }

    /// <summary>Typed helper for one-step purchase with inline recipient address.</summary>
    public Task<Models.Transaction?> CreateWithRecipientAddressAsync(CreateShipmentWithRecipientAddress body, CancellationToken ct = default) => CreateAsync(body, ct);

    /// <summary>Typed helper for one-step purchase using a saved recipient address.</summary>
    public Task<Models.Transaction?> CreateWithRecipientIDAsync(CreateShipmentWithRecipientID body, CancellationToken ct = default) => CreateAsync(body, ct);
}

public class AddressesResource
{
    private readonly GeliverClient _c;
    internal AddressesResource(GeliverClient c) { _c = c; }
    public Task<Dictionary<string, object>?> CreateAsync(object body, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Post, "/addresses", null, body, ct);
    public Task<Dictionary<string, object>?> CreateSenderAsync(object body, CancellationToken ct = default)
    {
        var dict = body.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(body));
        if (!dict.TryGetValue("zip", out var zip) && !dict.TryGetValue("Zip", out zip))
        {
            throw new ArgumentException("zip is required for sender addresses");
        }
        if (zip is null || string.IsNullOrWhiteSpace(Convert.ToString(zip)))
        {
            throw new ArgumentException("zip is required for sender addresses");
        }
        dict["isRecipientAddress"] = false;
        return _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Post, "/addresses", null, dict, ct);
    }
    public Task<Dictionary<string, object>?> CreateRecipientAsync(object body, CancellationToken ct = default)
    {
        var dict = body.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(body));
        if (!dict.TryGetValue("phone", out var phone) && !dict.TryGetValue("Phone", out phone))
        {
            throw new ArgumentException("phone is required for recipient addresses");
        }
        if (phone is null || string.IsNullOrWhiteSpace(Convert.ToString(phone)))
        {
            throw new ArgumentException("phone is required for recipient addresses");
        }
        dict["isRecipientAddress"] = true;
        return _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Post, "/addresses", null, dict, ct);
    }
    public Task<Dictionary<string, object>?> ListAsync(object? query = null, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Get, "/addresses", query, null, ct, responseProperty: null);
    public Task<List<Models.Address>?> ListTypedAsync(object? query = null, CancellationToken ct = default) => _c.RequestAsync<List<Models.Address>>(HttpMethod.Get, "/addresses", query, null, ct);
    public Task<ListEnvelope<List<Models.Address>>?> ListWithEnvelopeAsync(object? query = null, CancellationToken ct = default) => _c.RequestAsync<ListEnvelope<List<Models.Address>>>(HttpMethod.Get, "/addresses", query, null, ct, responseProperty: null);
    public Task<Dictionary<string, object>?> GetAsync(string addressId, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Get, $"/addresses/{Uri.EscapeDataString(addressId)}", null, null, ct);
    public Task<Dictionary<string, object>?> DeleteAsync(string addressId, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Delete, $"/addresses/{Uri.EscapeDataString(addressId)}", null, null, ct);
}

public class WebhooksResource
{
    private readonly GeliverClient _c;
    internal WebhooksResource(GeliverClient c) { _c = c; }
    public Task<Dictionary<string, object>?> CreateAsync(string url, string? type = null, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Post, "/webhook", null, type is null ? new { url } : new { url, type }, ct);
    public Task<Dictionary<string, object>?> ListAsync(CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Get, "/webhook", null, null, ct, responseProperty: null);
    public Task<List<Models.Webhook>?> ListTypedAsync(CancellationToken ct = default) => _c.RequestAsync<List<Models.Webhook>>(HttpMethod.Get, "/webhook", null, null, ct);
    public Task<ListEnvelope<List<Models.Webhook>>?> ListWithEnvelopeAsync(CancellationToken ct = default) => _c.RequestAsync<ListEnvelope<List<Models.Webhook>>>(HttpMethod.Get, "/webhook", null, null, ct, responseProperty: null);
    public Task<Dictionary<string, object>?> DeleteAsync(string webhookId, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Delete, $"/webhook/{Uri.EscapeDataString(webhookId)}", null, null, ct);
    public Task<Dictionary<string, object>?> TestByIdAsync(string webhookId, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Put, "/webhook", null, new { id = webhookId }, ct);
    public Task<Dictionary<string, object>?> TestAsync(string type, string url, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Put, "/webhook", null, new { type, url }, ct);
}

public partial class GeliverClient
{
    public Task<byte[]> DownloadLabelAsync(string url, CancellationToken ct = default) => _http.GetByteArrayAsync(url, ct);
    public async Task<byte[]> DownloadLabelForShipmentAsync(string shipmentId, CancellationToken ct = default)
    {
        var s = await Shipments.GetAsync(shipmentId, ct);
        var url = s?.LabelURL ?? throw new HttpRequestException("shipment has no labelURL");
        return await DownloadLabelAsync(url!, ct);
    }
    public Task<string> DownloadResponsiveLabelAsync(string url, CancellationToken ct = default) => _http.GetStringAsync(url, ct);
    public async Task<string> DownloadResponsiveLabelForShipmentAsync(string shipmentId, CancellationToken ct = default)
    {
        var s = await Shipments.GetAsync(shipmentId, ct);
        var url = s?.ResponsiveLabelURL ?? throw new HttpRequestException("shipment has no responsiveLabelURL");
        return await DownloadResponsiveLabelAsync(url, ct);
    }
}

public class ProvidersResource
{
    private readonly GeliverClient _c;
    internal ProvidersResource(GeliverClient c) { _c = c; }
    public Task<List<Models.ProviderAccount>?> ListAccountsAsync(CancellationToken ct = default) => _c.RequestAsync<List<Models.ProviderAccount>>(HttpMethod.Get, "/provideraccounts", null, null, ct);
    public Task<ListEnvelope<List<Models.ProviderAccount>>?> ListAccountsWithEnvelopeAsync(CancellationToken ct = default) => _c.RequestAsync<ListEnvelope<List<Models.ProviderAccount>>>(HttpMethod.Get, "/provideraccounts", null, null, ct, responseProperty: null);
    public Task<Models.ProviderAccount?> CreateAccountAsync(object body, CancellationToken ct = default) => _c.RequestAsync<Models.ProviderAccount>(HttpMethod.Post, "/provideraccounts", null, body, ct);
    public Task<Dictionary<string, object>?> DeleteAccountAsync(string providerAccountId, bool? isDeleteAccountConnection = null, CancellationToken ct = default)
    {
        var query = isDeleteAccountConnection is null ? null : new { isDeleteAccountConnection };
        return _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Delete, $"/provideraccounts/{Uri.EscapeDataString(providerAccountId)}", query, null, ct);
    }
}

public class ParcelTemplatesResource
{
    private readonly GeliverClient _c;
    internal ParcelTemplatesResource(GeliverClient c) { _c = c; }
    public Task<Models.ParcelTemplate?> CreateAsync(object body, CancellationToken ct = default) => _c.RequestAsync<Models.ParcelTemplate>(HttpMethod.Post, "/parceltemplates", null, body, ct);
    public Task<List<Models.ParcelTemplate>?> ListAsync(CancellationToken ct = default) => _c.RequestAsync<List<Models.ParcelTemplate>>(HttpMethod.Get, "/parceltemplates", null, null, ct);
    public Task<ListEnvelope<List<Models.ParcelTemplate>>?> ListWithEnvelopeAsync(CancellationToken ct = default) => _c.RequestAsync<ListEnvelope<List<Models.ParcelTemplate>>>(HttpMethod.Get, "/parceltemplates", null, null, ct, responseProperty: null);
    public Task<Dictionary<string, object>?> DeleteAsync(string templateId, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Delete, $"/parceltemplates/{Uri.EscapeDataString(templateId)}", null, null, ct);
}

public class PricesResource
{
    private readonly GeliverClient _c;
    internal PricesResource(GeliverClient c) { _c = c; }
    /// <summary>Get price offers grouped by desi from the priceList response field.</summary>
    public Task<List<PriceListEntry>?> ListPricesAsync(object query, CancellationToken ct = default) =>
        _c.RequestAsync<List<PriceListEntry>>(HttpMethod.Get, "/priceList", query, null, ct, responseProperty: "priceList");

    /// <summary>Get the full pricing response, including additional fields such as staticPrices.</summary>
    public Task<Dictionary<string, object>?> ListPricesWithEnvelopeAsync(object query, CancellationToken ct = default) => _c.RequestAsync<Dictionary<string, object>>(HttpMethod.Get, "/priceList", query, null, ct, responseProperty: null);
}

public class GeoResource
{
    private readonly GeliverClient _c;
    internal GeoResource(GeliverClient c) { _c = c; }
    public Task<List<Models.City>?> ListCitiesAsync(string countryCode, CancellationToken ct = default) => _c.RequestAsync<List<Models.City>>(HttpMethod.Get, "/cities", new { countryCode }, null, ct);
    public Task<List<Models.District>?> ListDistrictsAsync(string countryCode, string cityCode, CancellationToken ct = default) => _c.RequestAsync<List<Models.District>>(HttpMethod.Get, "/districts", new { countryCode, cityCode }, null, ct);
}

public class OrganizationsResource
{
    private readonly GeliverClient _c;
    internal OrganizationsResource(GeliverClient c) { _c = c; }
    /// <summary>Get the organization and default sender address IDs for this API token.</summary>
    public Task<Models.CurrentOrganization?> GetCurrentAsync(CancellationToken ct = default) =>
        _c.RequestAsync<Models.CurrentOrganization>(HttpMethod.Get, "/organizations/me", null, null, ct);

    private sealed record BalanceResponse(string? Data, string? Debt);

    public async Task<Models.Organization?> GetBalanceAsync(string organizationId, CancellationToken ct = default)
    {
        var balance = await _c.RequestAsync<BalanceResponse>(HttpMethod.Get,
            $"/organizations/{Uri.EscapeDataString(organizationId)}/balance", ct: ct, responseProperty: null);
        return balance == null ? null : new Models.Organization { Balance = balance.Data, Debt = balance.Debt };
    }
}
