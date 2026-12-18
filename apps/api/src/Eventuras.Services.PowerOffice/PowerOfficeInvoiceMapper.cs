#nullable enable annotations
using System.Globalization;
using System.Linq;
using Eventuras.Services.Invoicing;

namespace Eventuras.Services.PowerOffice;

/// <summary>Maps an Eventuras invoice to a PowerOffice v2 sales order and its products.</summary>
public static class PowerOfficeInvoiceMapper
{
    /// <summary>A draft sales order for the customer, with text and product lines in invoice order.</summary>
    /// <param name="projectCode">A project set up for this invoice; else the invoice's own project code.</param>
    public static PowerOfficeSalesOrder CreateSalesOrder(InvoiceInfo info, long customerNo,
        string? projectCode = null) =>
        new()
        {
            CustomerNo = customerNo,
            SalesOrderStatus = PowerOfficeOrderStatus.Draft,
            SalesOrderDate = info.OrderDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ContractNo = NullIfEmpty(info.OrderId),
            // "Deres ref." on the invoice: the reference the payer gave, else their contact person.
            CustomerReference = NullIfEmpty(info.CustomerInvoiceReference) ?? NullIfEmpty(info.CustomerContactName),
            ProjectCode = NullIfEmpty(projectCode) ?? NullIfEmpty(info.ProjectCode),
            SalesOrderLines = info.Lines.Select((line, index) => line.Type == InvoiceLineType.Text
                ? new PowerOfficeSalesOrderLine
                {
                    LineType = PowerOfficeLineType.Text,
                    SortOrder = index,
                    Description = line.Description
                }
                : new PowerOfficeSalesOrderLine
                {
                    LineType = PowerOfficeLineType.Normal,
                    SortOrder = index,
                    ProductCode = line.ProductCode,
                    Description = NullIfEmpty(line.Description),
                    Quantity = line.Quantity,
                    ProductUnitPrice = line.Price
                }).ToList()
        };

    /// <summary>A new product for the line, posting sales to the given account.</summary>
    public static PowerOfficeProduct CreateProduct(InvoiceLine line, int salesAccount) =>
        new()
        {
            Code = line.ProductCode,
            Name = line.Description,
            Description = NullIfEmpty(line.ProductDescription),
            UnitPrice = line.Price,
            StandardSalesAccount = salesAccount
        };

    private static string? NullIfEmpty(string? value) => PowerOfficeCustomerMapper.NullIfEmpty(value);
}
