using System.Linq;
using System.Text.Json;
using Geliver.Sdk.Models;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var secret = Environment.GetEnvironmentVariable("GELIVER_WEBHOOK_SECRET");
if (string.IsNullOrEmpty(secret)) throw new InvalidOperationException("Set GELIVER_WEBHOOK_SECRET");

app.MapPost("/webhooks/geliver", async (HttpRequest req) =>
{
    // Verify the signed bytes before decoding JSON.
    using var buffer = new MemoryStream();
    await req.Body.CopyToAsync(buffer, req.HttpContext.RequestAborted);
    var body = buffer.ToArray();
    var headers = req.Headers.ToDictionary(h => h.Key, h => h.Value.ToString());
    if (!Geliver.Sdk.Webhooks.Verify(body, headers, secret)) return Results.Unauthorized();
    var deliveryId = req.Headers["X-Geliver-Delivery-Id"].ToString();
    // If processing for deliveryId already succeeded, return 2xx without repeating it.
    // On a transient failure, return 5xx so the same delivery can be retried.
    var evt = JsonSerializer.Deserialize<WebhookUpdateTrackingRequest>(body);
    if (evt?.Event == "TRACK_UPDATED")
    {
        Console.WriteLine($"Tracking update: {deliveryId} {evt.Data?.TrackingUrl} {evt.Data?.TrackingNumber}");
    }
    return Results.Ok(new { status = "ok" });
});

app.Run();
