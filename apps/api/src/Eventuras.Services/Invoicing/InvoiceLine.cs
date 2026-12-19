using Eventuras.Domain;

namespace Eventuras.Services.Invoicing;

public class InvoiceLine
{
    public InvoiceLineType Type { get; set; } = InvoiceLineType.Product;
    public string Description { get; set; }

    public string ProductCode { get; set; }
    public string ProductDescription { get; set; }

    /// <summary>
    ///     Per-product sales account code. When null, the invoicing provider falls
    ///     back to the organization default.
    /// </summary>
    public int? SalesAccount { get; set; }

    public int? Quantity { get; set; }

    public decimal? Price { get; set; }
    public decimal? Total { get; set; }
    public string Currency { get; set; } = "nok"; // TODO: read this from config

    /// <summary>"Product (Variant)", as invoice lines name a product.</summary>
    public static string FormatName(string productName, string variantName) =>
        string.IsNullOrWhiteSpace(variantName) ? productName : $"{productName} ({variantName})";

    /// <summary>One of the product, or variant, as an order line for it would be invoiced.</summary>
    public static InvoiceLine ForProduct(Product product, ProductVariant variant = null) =>
        new()
        {
            Type = InvoiceLineType.Product,
            Description = FormatName(product.Name, variant?.Name),
            ProductCode = OrderLine.FormatItemCode(product.ProductId, variant?.ProductVariantId),
            ProductDescription = variant?.Description ?? product.Description,
            SalesAccount = product.SalesAccount,
            Quantity = 1,
            Price = variant?.Price ?? product.Price
        };
}
