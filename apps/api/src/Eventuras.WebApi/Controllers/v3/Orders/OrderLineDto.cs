#nullable enable

using System;
using Eventuras.Domain;
using Eventuras.WebApi.Controllers.v3.Events.Products;

namespace Eventuras.WebApi.Controllers.v3.Orders;

public class OrderLineDto : IEquatable<OrderLineDto>
{
    [Obsolete("For JSON deserialization only, do not use manually", true)]
    public OrderLineDto() => Product = null!;

    public OrderLineDto(OrderLine orderLine)
    {
        ArgumentNullException.ThrowIfNull(orderLine);

        OrderLineId = orderLine.OrderLineId;

        Product = new ProductDto(orderLine.Product);
        if (orderLine.ProductVariant != null)
        {
            ProductVariant = new ProductVariantDto(orderLine.ProductVariant);
        }

        Quantity = orderLine.Quantity;
        ProductName = orderLine.ProductName;
        ProductVariantName = orderLine.ProductVariantName;
        Price = orderLine.Price;
        VatPercent = orderLine.VatPercent;
        LineTotal = orderLine.LineTotal;
        IsRefund = orderLine.IsRefund;
    }

    public int OrderLineId { get; set; }

    public ProductDto Product { get; set; }

    public ProductVariantDto? ProductVariant { get; set; }

    public int Quantity { get; set; }

    /// <summary>Product name as it was when the line was added.</summary>
    public string? ProductName { get; set; }

    /// <summary>Product variant name as it was when the line was added.</summary>
    public string? ProductVariantName { get; set; }

    /// <summary>Unit price excluding VAT, as it was when the line was added.</summary>
    public decimal Price { get; set; }

    /// <summary>VAT rate in percent, as it was when the line was added.</summary>
    public decimal VatPercent { get; set; }

    /// <summary>Line total including VAT: (price + VAT) × quantity. Negative for refund lines.</summary>
    public decimal LineTotal { get; set; }

    /// <summary>True when the line refunds an earlier line (negative quantity).</summary>
    public bool IsRefund { get; set; }

    public bool Equals(OrderLineDto? other)
    {
        if (ReferenceEquals(null, other))
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return OrderLineId == other.OrderLineId
               && Equals(Product.ProductId, other.Product.ProductId)
               && Equals(ProductVariant?.ProductVariantId, other.ProductVariant?.ProductVariantId)
               && Quantity == other.Quantity;
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(null, obj))
        {
            return false;
        }

        if (ReferenceEquals(this, obj))
        {
            return true;
        }

        if (obj.GetType() != typeof(OrderLineDto))
        {
            return false;
        }

        return Equals((OrderLineDto)obj);
    }

    public override int GetHashCode() => HashCode.Combine(OrderLineId, Product, ProductVariant, Quantity);
}
