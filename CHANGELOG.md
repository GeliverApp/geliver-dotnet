# Changelog

Bu dosya SDK'daki önemli değişiklikleri listeler.

This file documents notable changes in the SDK.

## Sürüm / Version

- Türkçe: Bu değişiklikler `2.1.1` sürümünde yer alır.
- English: These changes are included in version `2.1.1`.

## Türkçe

### 2.1.1

- Bakiye sorgusu hem bakiye hem de borç tutarını döndürür.
- HTTP istemcisi yalnızca GET isteklerini otomatik tekrarlar.
- Liste yanıtlarında sayfalama ve `data` korunur. `Order.ItemIDs` metin listesi olarak okunur.
- Fiyat sorguları ve paket ölçülerinde bölge ayarından bağımsız ondalık nokta ve doğru alan adları kullanılır.

### 2.1.0

- `ListPricesAsync` doğrudan desiye göre gruplanmış fiyatları döndürür. Tüm yanıtı sözlük olarak okumak için `ListPricesWithEnvelopeAsync` kullanın.

### 2.0.0

- Ham istek gövdesi, teslimat kimliği ve zaman damgasıyla HMAC-SHA256 webhook imzası doğrulanabilir. Kayıtlı webhook kimliğiyle imzalı test teslimatı gönderilebilir.
- Webhook doğrulaması artık varsayılan olarak açık. Alıcıyı güncellerken aboneliğin imza anahtarını doğrulama çağrısına verin.

### 1.3.1

- `Organizations.GetCurrentAsync()` metodunu içeren NuGet paketi için yayın süreci Trusted Publishing kullanır.

### 1.3.0

- `Organizations.GetCurrentAsync()` API token’ına bağlı organizasyonun kimliğini ve varsa varsayılan gönderici adresinin kimliğini döndürür.

### 1.2.0

- Tüm yeni gönderilerde alıcı adresi zorunludur; gönderici adresi verilmezse kurumun varsayılan gönderici adresi kullanılır.
- `Shipments.CreateAsync(...)` ile `IsReturn` ve gönderici/alıcı için bağımsız ID veya satır içi adres seçimi kullanılarak iade gönderisi oluşturulabilir.
- `examples/IncomingShipment` eklendi.

### 1.1.3

#### Eklendi

- `Transactions.CreateReturnAsync(...)` ile ayrık bir iade + etiketi hemen satın alma akışı eklendi.
- İki yeni iade örneği eklendi:
  - iadeyi oluşturup etiketi sonra satın alma
  - iadeyi oluşturup etiketi hemen satın alma

#### Değişti

- `Shipments.CreateReturnAsync(...)` artık sadece shipment döndüren iade oluşturma akışıdır; etiketi satın almaz.
- İade dokümanı iki akışı ayrı anlatır:
  - iadeyi oluşturup etiketi satın almama
  - iadeyi oluşturup etiketi hemen satın alma
- README ve örnekler, etiketin daha sonra `Transactions.AcceptOfferAsync(...)` ile satın alınabileceğini açıklar.

## English

### 2.1.1

- Organization balance requests return both balance and debt.
- Automatic retries apply only to GET requests.
- List envelopes retain pagination and `data`. `Order.ItemIDs` is read as a list of strings.
- Price queries and package measurements use the API field names and a decimal point regardless of locale.

### 2.1.0

- `ListPricesAsync` returns the price list grouped by desi. Use `ListPricesWithEnvelopeAsync` to read the full response as a dictionary.

### 2.0.0

- Verify HMAC-SHA256 webhook signatures over the raw request body, delivery ID and timestamp. Send a signed test delivery using the registered webhook ID.
- Webhook verification is now enabled by default. When upgrading a receiver, pass the subscription signing secret to the verifier.

### 1.3.1

- The release workflow uses NuGet Trusted Publishing for the package containing `Organizations.GetCurrentAsync()`.

### 1.3.0

- `Organizations.GetCurrentAsync()` returns the organization ID for the API token and the default sender address ID, if configured.

### 1.2.0

- All new shipments require a recipient address; the organization default sender address is used when no sender is provided.
- `Shipments.CreateAsync(...)` supports independent returns with `IsReturn`; the backend reverses the delivery direction for carriers.
- Added `examples/IncomingShipment`.

### 1.1.3

#### Added

- Added a dedicated return-transaction flow via `Transactions.CreateReturnAsync(...)`.
- Added return examples for:
  - creating a return and purchasing the label later
  - creating a return and purchasing the label immediately

#### Changed

- `Shipments.CreateReturnAsync(...)` is now shipment-only. It creates the return shipment without purchasing the label.
- Return documentation now separates:
  - return creation without label purchase
  - return creation with immediate label purchase
- Return examples and README guidance now document that label purchase can be done later with `Transactions.AcceptOfferAsync(...)`.
