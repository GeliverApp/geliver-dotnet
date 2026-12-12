namespace Geliver.Sdk.Models;

/// <summary>Carrier offers for one volumetric weight (desi).</summary>
public class PriceListEntry
{
    public decimal Desi { get; set; }
    public List<Offer> Offers { get; set; } = new();
}
