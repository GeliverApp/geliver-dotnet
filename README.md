# Geliver C# SDK (.NET 6+)

[![NuGet](https://img.shields.io/nuget/v/Geliver.Sdk.svg)](https://www.nuget.org/packages/Geliver.Sdk)

Geliver C# SDK — official .NET client for Geliver Kargo Pazaryeri (Shipping Marketplace) API.
Türkiye’nin e‑ticaret gönderim altyapısı için kolay kargo entegrasyonu sağlar.

• Dokümantasyon (TR/EN): https://docs.geliver.io
• Değişiklik geçmişi: `CHANGELOG.md`

## İçindekiler

- Kurulum
- Hızlı Başlangıç
- Adım Adım
- Webhooklar
- Testler
- Modeller
- Enum Kullanımı
- Notlar ve İpuçları

## Kurulum

NuGet üzerinden yükleyin:

```bash
dotnet add package Geliver.Sdk
```

veya Package Manager Console'da:

```
Install-Package Geliver.Sdk
```

Alternatif olarak, .csproj dosyanıza manuel ekleyin:

```xml
<PackageReference Include="Geliver.Sdk" Version="*" />
```

Yerelde derleme için: `dotnet build src/Geliver.Sdk`

## Hızlı Başlangıç

API token’ının bağlı olduğu organizasyonu `var org = await client.Organizations.GetCurrentAsync();` ile alabilirsiniz. `org.OrganizationID` organizasyonun kimliğidir. Varsayılan gönderici adresi tanımlı değilse `org.DefaultSenderAddressID` değeri `null` olur.

```csharp
using Geliver.Sdk;

var client = new GeliverClient(token: "YOUR_TOKEN");
var sender = await client.Addresses.CreateSenderAsync(new { name = "ACME Inc.", email = "ops@acme.test", phone = "+905051234567", address1 = "Hasan Mahallesi", countryCode = "TR", cityName = "Istanbul", cityCode = "34", districtName = "Esenyurt", zip = "34020" });
var shipment = await client.Shipments.CreateTestAsync(new {
  senderAddressID = sender!["id"],
  recipientAddress = new { name = "John Doe", email = "john@example.com", phone = "+905051234568", address1 = "Atatürk Mahallesi", countryCode = "TR", cityName = "Istanbul", cityCode = "34", districtName = "Kadıköy", zip = "34000" },
  length = 10, width = 10, height = 10, distanceUnit = "cm", weight = 1, massUnit = "kg",
  order = new {
    orderNumber = "WEB-12345",
    // sourceIdentifier alanına mağazanızın tam adresini (ör. https://magazam.com) ekleyin.
    sourceIdentifier = "https://magazam.com",
    totalAmount = "150",
    totalAmountCurrency = "TRY",
  },
});
```

Canlı ortamda `CreateTestAsync(...)` yerine `Shipments.CreateAsync(...)` çağırın.

## Akış (TR)

1. Geliver Kargo API tokenı alın (https://app.geliver.io/apitokens adresinden)
2. Gönderici adresi oluşturun (Addresses.CreateSenderAsync)
3. Gönderiyi alıcıyı ID ile ya da adres nesnesi ile vererek oluşturun (Shipments.CreateAsync)
4. Teklifleri bekleyip kabul edin (Transactions.AcceptOfferAsync)
5. Barkod, takip numarası, etiket URL’leri Transaction içindeki Shipment’ten okunur
6. Test gönderilerinde her GET isteği kargo durumunu bir adım ilerletir; prod'da webhook kurun
7. Etiketleri indirin (Transaction/Shipment içindeki URL'den indirin)
8. İadeyi oluşturup etiketi henüz satın almamak için `Shipments.CreateReturnAsync`; iadeyi oluşturup etiketi hemen satın almak için `Transactions.CreateReturnAsync` kullanın

### Gönderi adresi seçimi

Yeni gönderide alıcı için `RecipientAddressID` veya satır içi `RecipientAddress` alanlarından birini verin. Gönderici için `SenderAddressID` veya `SenderAddress` kullanabilirsiniz; ikisini de vermezseniz backend kurumun varsayılan gönderici adresini kullanır. Bu kural normal ve iade dahil tüm yeni gönderilerde ve tek adım etiket satın alma akışında geçerlidir. Alıcı ID'si için `CreateShipmentWithRecipientID`, satır içi alıcı için `CreateShipmentWithRecipientAddress` kullanın.

```csharp
using Geliver.Sdk;

var client = new GeliverClient(token: "YOUR_TOKEN");

// 1) Gönderici adresi oluşturun. Her gönderici adresi için tek seferlik kullanılır. Gönderici ID'sini saklayınız.
var sender = await client.Addresses.CreateSenderAsync(new {
  name = "ACME Inc.", email = "ops@acme.test", phone = "+905051234567",
  address1 = "Hasan Mahallesi", countryCode = "TR", cityName = "Istanbul", cityCode = "34",
  districtName = "Esenyurt", zip = "34020",
});

// 2) Alıcı adres bilgileri ile Gönderi oluşturun
// Canlıda CreateTestAsync yerine CreateAsync kullanılmalı.
var shipment = await client.Shipments.CreateTestAsync(new {
  senderAddressID = sender!["id"],
  recipientAddress = new {
    name = "John Doe", email = "john@example.com", address1 = "Atatürk Mahallesi", countryCode = "TR", cityName = "Istanbul", cityCode = "34",
    districtName = "Kadıköy", zip = "34000",
  },
  length = 10, width = 10, height = 10, distanceUnit = "cm",
  weight = 1, massUnit = "kg",
  order = new {
    orderNumber = "WEB-12345",
    // sourceIdentifier alanına mağazanızın tam adresini (ör. https://magazam.com) ekleyin.
    sourceIdentifier = "https://magazam.com",
    totalAmount = "150",
    totalAmountCurrency = "TRY",
  },
});

// Etiketler bazı akışlarda create sonrasında hazır olabilir; varsa hemen indirin
if (!string.IsNullOrEmpty(shipment!.LabelURL)) {
  // Ek GET yapmadan doğrudan URL'den indirin
  var prePdf = await client.DownloadLabelAsync(shipment!.LabelURL);
  await File.WriteAllBytesAsync("label_pre.pdf", prePdf);
}
if (!string.IsNullOrEmpty(shipment!.ResponsiveLabelURL)) {
  var preHtml = await client.DownloadResponsiveLabelAsync(shipment!.ResponsiveLabelURL);
  await File.WriteAllTextAsync("label_pre.html", preHtml);
}

var offers = shipment!.Offers;
if (offers?.Cheapest is null)
{
  throw new InvalidOperationException("Teklifler henüz hazır değil; GET /shipments ile tekrar kontrol edin.");
}

var tx = await client.Transactions.AcceptOfferAsync(offers.Cheapest.Id!);
if (tx.Shipment is not null) {
  Console.WriteLine($"Barcode: {tx.Shipment.Barcode}");
  Console.WriteLine($"Tracking number: {tx.Shipment.TrackingNumber}");
  Console.WriteLine($"Label URL: {tx.Shipment.LabelURL}");
  Console.WriteLine($"Tracking URL: {tx.Shipment.TrackingUrl}");
}

// Sadece TEST için: get yaparak gönderi durumu her istekte güncellenir; Prodda webhook veya periyodik tetikleme gerekir.

for (var i = 0; i < 5; i++) { await client.Shipments.GetAsync(shipment!.Id); await Task.Delay(1000); }
var final = await client.Shipments.GetAsync(shipment!.Id);
Console.WriteLine($"Final tracking status: {final!.TrackingStatus?.TrackingStatusCode} {final!.TrackingStatus?.TrackingSubStatusCode}");
```

## Alıcı ID'si ile oluşturma (recipientAddressID)

```csharp
// Önce alıcı adresini oluşturun ve ID alın
var recipient = await client.Addresses.CreateRecipientAsync(new {
  name = "John Doe", email = "john@example.com", address1 = "Atatürk Mahallesi", countryCode = "TR", cityName = "Istanbul", cityCode = "34",
  districtName = "Kadıköy", zip = "34000",
});

// Ardından recipientAddressID ile gönderi oluşturun
// Canlı ortamda CreateTestAsync yerine CreateAsync kullanın.
var createdDirect = await client.Shipments.CreateTestAsync(new {
  senderAddressID = sender!["id"],
  recipientAddressID = recipient!["id"],
  providerServiceCode = "MNG_STANDART",
  length = 10, width = 10, height = 10, distanceUnit = "cm",
  weight = 1, massUnit = "kg",
});
```

---

## Webhooklar

Webhook oluşturma yanıtındaki `data.secret` yalnızca bir kez döner. Bu değeri alıcıda `GELIVER_WEBHOOK_SECRET` olarak saklayın. Doğrulama varsayılan olarak açıktır. Eski alıcı kodunda doğrulamayı kapatan seçeneği kaldırın. JSON'u ayrıştırmadan önce ham gövdeyi doğrulayın. SDK, `X-Geliver-Timestamp`, `X-Geliver-Delivery-Id` ve `X-Geliver-Signature` başlıklarıyla HMAC-SHA256 imzasını ve ±5 dakikalık zaman aralığını kontrol eder.

İmzalanan veri, UTF-8 olarak kodlanmış `timestamp + "." + deliveryID + "."` öneki ile ham gövde baytlarının birleşimidir. Anahtar `data.secret` metninin UTF-8 baytlarıdır. Backend sonucu `v1=<hex>` biçiminde gönderir. Geçersiz imzayı 401 ile reddedin. İmzasız eski bir aboneliği imzalı kullanmak için yeniden oluşturun.

**Tekrar teslimat (idempotency).** Backend bir teslimatı yeniden denerken aynı ID'yi kullanır. İmzayı doğruladıktan sonra aşağıdaki PostgreSQL sorgusunu iş değişikliğiyle aynı transaction içinde çalıştırın. `webhook_receipts.delivery_id` alanı `text PRIMARY KEY` olmalıdır.

```sql
INSERT INTO webhook_receipts (delivery_id) VALUES ($1)
ON CONFLICT (delivery_id) DO NOTHING
RETURNING delivery_id;
```

Satır dönerse iş değişikliğini uygulayıp commit edin. Satır dönmezse teslimat daha önce işlenmiştir. Her iki durumda da başarılı işlemden sonra 2xx dönün. Geçici bir hata olursa rollback yapıp 5xx dönün ki aynı teslimat tekrar işlenebilsin.

```csharp
var headers = req.Headers.ToDictionary(h => h.Key, h => h.Value.ToString());
if (!Webhooks.Verify(rawBodyBytes, headers, secret)) return Results.Unauthorized();
var deliveryId = req.Headers["X-Geliver-Delivery-Id"].ToString();
```

[Webhook alıcısı örneği](examples/WebhookServer/Program.cs)

Kayıtlı aboneliğe imzalı test göndermek için `await client.Webhooks.TestByIdAsync(webhookId)` çağrısını kullanın. Yalnızca tür ve URL ile yapılan test imzasız gönderilir.

## Testler

- Özel bir `HttpMessageHandler` enjekte ederek test yazabilirsiniz.
- Üretilmiş model sınıfları `Geliver.Sdk.Models` altında bulunur (OpenAPI’den otomatik).

Manuel takip kontrolü (isteğe bağlı)

```csharp
var latest = await client.Shipments.GetAsync(created!.Id);
var ts = latest is not null ? (latest as Dictionary<string, object>) : null; // or create a typed wrapper
// If you prefer dynamic, adjust your deserialization to a DTO with TrackingStatus

// Download labels
// Teklif kabulünden sonra Transaction.Shipment içindeki URL'leri kullanın (ek GET yok)
var pdf = await client.DownloadLabelAsync(tx!.Shipment!.LabelURL!);
await File.WriteAllBytesAsync("label.pdf", pdf);
var html = await client.DownloadResponsiveLabelAsync(tx!.Shipment!.ResponsiveLabelURL!);
await File.WriteAllTextAsync("label.html", html);
```

### Gönderi Listeleme, Getir, Güncelle, İptal, Klonla

- Listeleme (docs): https://docs.geliver.io/docs/shipments_and_transaction/get_all_shipments
- Gönderi getir (docs): https://docs.geliver.io/docs/shipments_and_transaction/get_shipment
- Paket güncelle (docs): https://docs.geliver.io/docs/shipments_and_transaction/update_package_shipment
- Gönderi iptal (docs): https://docs.geliver.io/docs/shipments_and_transaction/cancel_shipment
- Gönderi klonla (docs): https://docs.geliver.io/docs/shipments_and_transaction/clone_shipment

```csharp
// Listeleme (sayfalandırma)
var page = await client.Shipments.ListWithEnvelopeAsync(new { page = 1, limit = 20 });
foreach (var shipment in page?.Data ?? new List<Geliver.Sdk.Models.Shipment>())
{
    Console.WriteLine($"{shipment.Id} {shipment.StatusCode}");
}

// Getir
var fetched = await client.Shipments.GetAsync("SHIPMENT_ID");
Console.WriteLine($"Tracking: {fetched?.TrackingStatus?.TrackingStatusCode} {fetched?.TrackingStatus?.TrackingSubStatusCode}");

// Paket güncelle (eni, boyu, yüksekliği ve ağırlığı string gönderin)
await client.Shipments.UpdatePackageAsync(fetched!.Id!, new {
    length = "12.0",
    width = "12.0",
    height = "10.0",
    distanceUnit = "cm",
    weight = "1.2",
    massUnit = "kg",
});

// İptal
await client.Shipments.CancelAsync(fetched.Id!);

// Klonla
var cloned = await client.Shipments.CloneAsync(fetched.Id!);
Console.WriteLine($"Cloned shipment: {cloned?.Id}");
```

Listeleme parametreleri:
- Temel filtreler: `limit`, `page`, `sortBy`, `filter`, `startDate`, `endDate`, `statusFilter`
- Ek filtreler: `invoiceID`, `merchantCode`, `orderNumber`, `providerServiceCode`, `storeIdentifier`, `isReturned`
- `startDate` ve `endDate` ISO 8601 formatında gönderilir
- `statusFilter` değerleri: `CREATED`, `GOT_OFFERS`, `OFFER_ACCEPTED`, `TRACKING_CODE_CREATED`, `LABEL_PRINTED`, `SHIPPED`, `DELIVERED`, `CANCELED`, `RETURNED`, `RETURN_SHIPPED`, `FAILED`

---

## Referans gönderi olmadan kargo bana gelecek

Yeni gönderiyi `Shipments.CreateAsync` ile `IsReturn = true` göndererek oluşturun. İadede `RecipientAddress` müşterinin kargonun alınacağı adresidir; `SenderAddress` sizin teslim adresinizdir. Backend taşıyıcı için yönü ters çevirir. Aşağıdaki örnek sizin için varsayılan gönderici adresini kullanır. `Test = true` yalnızca test içindir.

```csharp
var shipment = await client.Shipments.CreateAsync(new CreateShipmentWithRecipientAddress {
  IsReturn = true,
  Test = true,
  RecipientAddress = new RecipientAddressRequest {
    Name = "Müşteri Adı", Email = "customer@example.com", Phone = "+905051234567",
    Address1 = "Örnek Mahallesi 1", CountryCode = "TR", CityCode = "34", DistrictName = "Kadıköy", Zip = "34000",
  },
  Length = "10", Width = "10", Height = "10", DistanceUnit = "cm", Weight = "1", MassUnit = "kg",
});
```

Çalıştırılabilir örnek: `GELIVER_TOKEN=... dotnet run --project examples/IncomingShipment/IncomingShipment.csproj`. Etiketi satın almak için teklif kabul akışını kullanın.

## Var olan gönderiye bağlı iade oluşturun

```csharp
var returned = await client.Shipments.CreateReturnAsync(shipment!.Id, new { });
```

Not:

- `Shipments.CreateReturnAsync(...)` iadeyi oluşturur, etiketi satın almaz ve `Shipment` döner.
- Etiketi daha sonra satın almak isterseniz, teklif hazır olduğunda normal satın alma akışını `Transactions.AcceptOfferAsync(...)` ile kullanabilirsiniz.
- `providerServiceCode` yalnızca etiketi hemen satın alan iade akışında kullanılır; verilmezse orijinal gönderinin taşıyıcısı seçilir. Etiketi satın almadan iade oluştururken bu alan dikkate alınmaz.
- İade müşteriden orijinal göndericiye gider. `senderAddress` ile müşterinin kargonun alınacağı adresini değiştirebilirsiniz; verilmezse orijinal alıcı adresi kullanılır. Adresleri SDK tarafında ters çevirmeyin. Bu referanslı iade endpoint’i yalnızca inline `senderAddress` kabul eder; yeni gönderi oluşturmadaki `recipientAddress`, `recipientAddressID` ve `senderAddressID` seçenekleri burada geçerli değildir.
- `count` alanı opsiyoneldir (varsayılan `1`). Bu fonksiyon “tek shipment için tek iade” akışı içindir; genelde `1` kullanılmalıdır.

İadeyi oluşturup etiketi hemen satın almak için:

```csharp
var tx = await client.Transactions.CreateReturnAsync(shipment!.Id, new {
  providerServiceCode = "SURAT_STANDART",
});
Console.WriteLine(tx?.Id); // transaction id
Console.WriteLine(tx?.Shipment?.Id); // return shipment id, API döndürüyorsa
```

- `Transactions.CreateReturnAsync(...)` iadeyi oluşturur, etiketi hemen satın alır ve `Transaction` döner.
- `providerServiceCode` yalnızca etiketi hemen satın alan iade akışında kullanılır; verilmezse orijinal gönderinin taşıyıcısı seçilir. Etiketi satın almadan iade oluştururken bu alan dikkate alınmaz.
- İade müşteriden orijinal göndericiye gider. `senderAddress` ile müşterinin kargonun alınacağı adresini değiştirebilirsiniz; verilmezse orijinal alıcı adresi kullanılır. Adresleri SDK tarafında ters çevirmeyin. Bu referanslı iade endpoint’i yalnızca inline `senderAddress` kabul eder; yeni gönderi oluşturmadaki `recipientAddress`, `recipientAddressID` ve `senderAddressID` seçenekleri burada geçerli değildir.
- `count` alanı opsiyoneldir (varsayılan `1`). Bu fonksiyon “tek shipment için tek iade” akışı içindir; genelde `1` kullanılmalıdır.

## Modeller

- Shipment, Transaction, TrackingStatus, Address, ParcelTemplate, ProviderAccount, Webhook, Offer, PriceQuote ve daha fazlası.
- Tam liste: `Geliver.Sdk.Models`.

## Enum Kullanımı (TR)

```csharp
using Geliver.Sdk.Models;

var s = await client.Shipments.GetAsync(shipment!.Id);
if (s!.LabelFileType == ShipmentLabelFileType.PDF) {
  Console.WriteLine("PDF etiket hazır");
}
```

## Notlar ve İpuçları (TR)

- Sayısal alanlar `decimal` olarak işlenir ve JSON string sayılar desteklenir.
- Teklif beklerken 1 sn aralıkla tekrar sorgulayın.
- Test gönderisi için `new { ..., test = true }` veya `CreateTestAsync(...)` kullanın; canlı ortamda `Shipments.CreateAsync(...)` tercih edin.

- Takip numarası ile takip URL'si bazı kargo firmalarında teklif kabulünün hemen ardından oluşmayabilir. Paketi kargo şubesine teslim ettiğinizde veya kargo sizden teslim aldığında bu alanlar tamamlanır. Webhooklar ile değerleri otomatik çekebilir ya da teslimden sonra `shipment` GET isteği yaparak güncel bilgileri alabilirsiniz.
- Şehir/İlçe seçimi: cityCode ve cityName birlikte/ayrı gönderilebilir; cityCode daha güvenlidir. Şehir/ilçe listeleri için API:

```csharp
var cities = await client.Geo.ListCitiesAsync("TR");
var districts = await client.Geo.ListDistrictsAsync("TR", "34");
```

- Adres kuralları: phone alanı hem gönderici hem alıcı adresleri için zorunludur. Zip alanı gönderici adresi için zorunludur; alıcı adresi için opsiyoneldir. `Addresses.CreateSenderAsync(...)` phone/zip eksikse, `Addresses.CreateRecipientAsync(...)` phone eksikse hata verir.

## Hatalar ve İstisnalar

- İstemci şu durumlarda `GeliverApiException` fırlatır: (1) HTTP 4xx/5xx; (2) JSON envelope `result == false`.
- Hata alanları: `Code`, `AdditionalMessage`, `Status`, `Body`, `Message`.

```csharp
try
{
    await client.Shipments.CreateAsync(new { /* ... */ });
}
catch (GeliverApiException ex)
{
    Console.WriteLine($"code: {ex.Code}");
    Console.WriteLine($"message: {ex.Message}");
    Console.WriteLine($"additional: {ex.AdditionalMessage}");
    Console.WriteLine($"status: {ex.Status}");
}
```

## Örnekler

İade örnekleri mevcut ve iade edilebilir bir shipment ID bekler. ID'yi `GELIVER_RETURN_SHIPMENT_ID` ile veya ilk komut satırı argümanı olarak verebilirsiniz.

- Tam akış: `examples/FullFlow/Program.cs`
- İade oluştur, etiketi sonra satın al: `examples/ReturnShipment/Program.cs`
- İade oluştur, etiketi hemen satın al: `examples/ReturnTransaction/Program.cs`
- Tek aşamada gönderi (Create Transaction): örnek kod

```csharp
var tx = await client.Transactions.CreateWithRecipientAddressAsync(new CreateShipmentWithRecipientAddress {
  SenderAddressID = Convert.ToString(sender!["id"]) ?? string.Empty,
  RecipientAddress = new RecipientAddressRequest { Name = "OneStep Recipient", Phone = "+905000000000", Address1 = "Atatürk Mahallesi", CountryCode = "TR", CityName = "Istanbul", CityCode = "34", DistrictName = "Esenyurt" },
  Length = "10.0", Width = "10.0", Height = "10.0", DistanceUnit = "cm", Weight = "1.0", MassUnit = "kg",
  Test = true,
});
```

- Kapıda ödeme: örnek kod

```csharp
var txPod = await client.Transactions.CreateWithRecipientAddressAsync(new CreateShipmentWithRecipientAddress {
  SenderAddressID = Convert.ToString(sender!["id"]) ?? string.Empty,
  RecipientAddress = new RecipientAddressRequest { Name = "POD Recipient", Phone = "+905000000001", Address1 = "Atatürk Mahallesi", CountryCode = "TR", CityName = "Istanbul", CityCode = "34", DistrictName = "Esenyurt" },
  Length = "10.0", Width = "10.0", Height = "10.0", DistanceUnit = "cm", Weight = "1.0", MassUnit = "kg",
  ProviderServiceCode = "PTT_KAPIDA_ODEME",
  ProductPaymentOnDelivery = true,
  Order = new OrderRequest { OrderNumber = "POD-12345", TotalAmount = "150", TotalAmountCurrency = "TRY" },
});
```

- Kendi anlaşmanızla etiket satın alma: örnek kod

```csharp
var txOwn = await client.Transactions.CreateWithRecipientAddressAsync(new CreateShipmentWithRecipientAddress {
  SenderAddressID = Convert.ToString(sender!["id"]) ?? string.Empty,
  RecipientAddress = new RecipientAddressRequest { Name = "OwnAg Recipient", Phone = "+905000000002", Address1 = "Atatürk Mahallesi", CountryCode = "TR", CityName = "Istanbul", CityCode = "34", DistrictName = "Esenyurt" },
  Length = "10.0", Width = "10.0", Height = "10.0", DistanceUnit = "cm", Weight = "1.0", MassUnit = "kg",
  ProviderServiceCode = "SURAT_STANDART",
  ProviderAccountID = "c0dfdb42-012d-438c-9d49-98d13b4d4a2b",
});
```

---

[![Geliver Kargo Pazaryeri](https://geliver.io/geliverlogo.png)](https://geliver.io/)
Geliver Kargo Pazaryeri: https://geliver.io/

Etiketler (Tags): csharp, dotnet, sdk, api-client, geliver, kargo, kargo-pazaryeri, shipping, e-commerce, turkey
