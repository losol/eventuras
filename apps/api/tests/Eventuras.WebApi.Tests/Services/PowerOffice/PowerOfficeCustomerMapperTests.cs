using System.Linq;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.PowerOffice;
using Xunit;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Tests.Services.PowerOffice;

public class PowerOfficeCustomerMapperTests
{
    [Theory]
    [InlineData("974760673", "974760673")]
    [InlineData("974 760 673", "974760673")]
    [InlineData("NO 974 760 673 MVA", "974760673")]
    [InlineData("NO974760673MVA", "974760673")]
    [InlineData("  ", null)]
    [InlineData("MVA", null)]
    [InlineData(null, null)]
    public void NormalizeVatNumber_Should_Keep_Only_Digits(string? input, string? expected) =>
        Assert.Equal(expected, PowerOfficeCustomerMapper.NormalizeVatNumber(input));

    [Fact]
    public void SelectPrivateCustomerByEmail_Should_Skip_Organization_Customers()
    {
        var organization = new PowerOfficeCustomer { Name = "Oslo kommune", OrganizationNumber = "974760673" };
        var person = new PowerOfficeCustomer { FirstName = "Per", LastName = "Hansen", IsPerson = true };

        var selected = PowerOfficeCustomerMapper.SelectPrivateCustomerByEmail([organization, person]);

        Assert.Same(person, selected);
    }

    [Fact]
    public void SelectPrivateCustomerByEmail_Should_Return_Null_When_Only_Organizations_Match()
    {
        var organization = new PowerOfficeCustomer { Name = "Oslo kommune", OrganizationNumber = "974760673" };

        Assert.Null(PowerOfficeCustomerMapper.SelectPrivateCustomerByEmail([organization]));
    }

    [Fact]
    public void SelectOrganization_Should_Match_Normalized_Number_And_Prefer_Active()
    {
        var archived = new PowerOfficeCustomer { Number = 1, OrganizationNumber = "974760673", IsArchived = true };
        var active = new PowerOfficeCustomer { Number = 2, OrganizationNumber = "974 760 673" };
        var other = new PowerOfficeCustomer { Number = 3, OrganizationNumber = "999999999" };

        Assert.Same(active, PowerOfficeCustomerMapper.SelectOrganization([archived, other, active], "974760673"));
        Assert.Null(PowerOfficeCustomerMapper.SelectOrganization([other], "974760673"));
    }

    [Fact]
    public void HasEmail_Should_Match_Either_Address_Ignoring_Case()
    {
        var customer = new PowerOfficeCustomer { EmailAddress = "Post@Example.com", InvoiceEmailAddress = "faktura@example.com" };

        Assert.True(PowerOfficeCustomerMapper.HasEmail(customer, "post@example.com"));
        Assert.True(PowerOfficeCustomerMapper.HasEmail(customer, "faktura@example.com"));
        Assert.False(PowerOfficeCustomerMapper.HasEmail(customer, "annen@example.com"));
    }

    [Fact]
    public void CreateCustomer_Should_Create_Organization_As_Company()
    {
        var info = new InvoiceInfo
        {
            CustomerName = "Oslo kommune",
            CustomerEmail = "per.hansen@example.com",
            CustomerVatNumber = "NO 974 760 673 MVA",
            CustomerAddress = "Rådhusplassen 1",
            CustomerZip = "0037",
            CustomerCity = "Oslo",
            PaymentMethod = PaymentProvider.PowerOfficeEHFInvoice
        };

        var customer = PowerOfficeCustomerMapper.CreateCustomer(info);

        Assert.Equal("Oslo kommune", customer.Name);
        Assert.False(customer.IsPerson);
        Assert.Equal("974760673", customer.OrganizationNumber);
        Assert.Null(customer.FirstName);
        Assert.Null(customer.LastName);
        Assert.Equal(PowerOfficeInvoiceDeliveryType.EHF, customer.InvoiceDeliveryType);
        Assert.Equal("per.hansen@example.com", customer.InvoiceEmailAddress);
        Assert.Equal("Rådhusplassen 1", customer.MailAddress!.AddressLine1);
        Assert.Equal("0037", customer.MailAddress.ZipCode);
        Assert.Equal("NO", customer.MailAddress.CountryCode);
    }

    [Fact]
    public void CreateCustomer_Should_Create_Person_With_Name_Split()
    {
        var info = new InvoiceInfo
        {
            CustomerName = "Kari Anne Nordmann",
            CustomerEmail = "kari@example.com",
            CustomerAddress = "",
            PaymentMethod = PaymentProvider.PowerOfficeEmailInvoice
        };

        var customer = PowerOfficeCustomerMapper.CreateCustomer(info);

        Assert.True(customer.IsPerson);
        Assert.Null(customer.Name);
        Assert.Equal("Kari Anne", customer.FirstName);
        Assert.Equal("Nordmann", customer.LastName);
        Assert.Null(customer.OrganizationNumber);
        Assert.Null(customer.MailAddress);
        Assert.Equal(PowerOfficeInvoiceDeliveryType.PdfByEmail, customer.InvoiceDeliveryType);
    }

    [Fact]
    public void CreateCustomer_Should_Create_One_Word_Name_As_Company()
    {
        var customer = PowerOfficeCustomerMapper.CreateCustomer(new InvoiceInfo { CustomerName = "Prince" });

        Assert.False(customer.IsPerson);
        Assert.Equal("Prince", customer.Name);
    }

    [Fact]
    public void CreateCustomer_Should_Leave_Out_Address_Without_Zip_And_City()
    {
        var customer = PowerOfficeCustomerMapper.CreateCustomer(
            new InvoiceInfo { CustomerName = "Kari Nordmann", CustomerAddress = "Storgata 1", CustomerZip = "0155" });

        Assert.Null(customer.MailAddress);
    }

    [Fact]
    public void CreateCustomer_Should_Use_Email_Delivery_For_Ehf_Without_Organization_Number()
    {
        var info = new InvoiceInfo
        {
            CustomerName = "Kari Nordmann",
            CustomerEmail = "kari@example.com",
            PaymentMethod = PaymentProvider.PowerOfficeEHFInvoice
        };

        var customer = PowerOfficeCustomerMapper.CreateCustomer(info);

        Assert.Equal(PowerOfficeInvoiceDeliveryType.PdfByEmail, customer.InvoiceDeliveryType);
    }

    [Fact]
    public void CreateCustomer_Should_Require_Name()
    {
        var info = new InvoiceInfo { CustomerName = " " };

        Assert.Throws<InvoicingException>(() => PowerOfficeCustomerMapper.CreateCustomer(info));
    }

    [Fact]
    public void ToDetails_Should_Prefer_Invoice_Email_And_Normalize_Vat_Number()
    {
        var customer = new PowerOfficeCustomer
        {
            Name = "Oslo kommune",
            EmailAddress = "post@oslo.example",
            InvoiceEmailAddress = "faktura@oslo.example",
            OrganizationNumber = "NO 974 760 673 MVA",
            MailAddress = new PowerOfficeAddress { AddressLine1 = "Rådhusplassen 1", ZipCode = "0037", City = "Oslo" },
            InvoiceDeliveryType = PowerOfficeInvoiceDeliveryType.EHF
        };

        var details = PowerOfficeCustomerMapper.ToDetails(customer);

        Assert.Equal("faktura@oslo.example", details.Email);
        Assert.Equal("974760673", details.VatNumber);
        Assert.Equal(new CustomerAddress("Rådhusplassen 1", "0037", "Oslo", null), details.Address);
        Assert.Equal(InvoiceDelivery.Ehf, details.Delivery);
    }

    [Fact]
    public void ToDetails_Should_Join_Person_Name_When_Name_Is_Missing()
    {
        var customer = new PowerOfficeCustomer { IsPerson = true, FirstName = "Kari", LastName = "Nordmann" };

        Assert.Equal("Kari Nordmann", PowerOfficeCustomerMapper.ToDetails(customer).Name);
    }

    [Fact]
    public void BuildPatch_Should_Replace_Only_Differing_Fields_Of_A_Person_And_Keep_Unknown_Delivery()
    {
        var customer = new PowerOfficeCustomer
        {
            IsPerson = true,
            Name = "Kari Hansen",
            FirstName = "Kari",
            LastName = "Hansen",
            EmailAddress = "kari@example.com",
            MailAddress = new PowerOfficeAddress { AddressLine1 = "Bryggen 2", ZipCode = "5003", City = "Bergen" },
            InvoiceDeliveryType = PowerOfficeInvoiceDeliveryType.Print
        };
        var details = new CustomerDetails("Kari Nordmann", "kari@example.com", null,
            new CustomerAddress("Storgata 1", "0155", "Oslo", "NO"), InvoiceDelivery.Other);

        var patch = PowerOfficeCustomerMapper.BuildPatch(customer, details);

        Assert.Equal(
            [
                ("/FirstName", "Kari"), ("/LastName", "Nordmann"),
                ("/MailAddress/AddressLine1", "Storgata 1"), ("/MailAddress/ZipCode", "0155"),
                ("/MailAddress/City", "Oslo"), ("/MailAddress/CountryCode", "NO")
            ],
            patch.Select(o => (o.Path, (string?)o.Value)));
        Assert.All(patch, o => Assert.Equal("replace", o.Op));
    }

    [Fact]
    public void BuildPatch_Should_Set_Organization_Name_Email_Address_And_Delivery()
    {
        var customer = new PowerOfficeCustomer { Name = "Firma AS", OrganizationNumber = "974760673" };
        var details = new CustomerDetails("Firma Norge AS", "faktura@firma.example", "974760673",
            new CustomerAddress("Storgata 1", "0155", "Oslo", "NO"), InvoiceDelivery.Ehf);

        var patch = PowerOfficeCustomerMapper.BuildPatch(customer, details);

        Assert.Equal(["/Name", "/EmailAddress", "/InvoiceEmailAddress", "/MailAddress", "/InvoiceDeliveryType"],
            patch.Select(o => o.Path));
        Assert.Equal("EHF", patch[^1].Value);
        var address = Assert.IsType<PowerOfficeAddress>(patch[3].Value);
        Assert.Equal("0155", address.ZipCode);
    }

    [Fact]
    public void BuildPatch_Should_Be_Empty_When_Nothing_Differs()
    {
        var customer = new PowerOfficeCustomer
        {
            Name = "Firma AS",
            OrganizationNumber = "974760673",
            InvoiceEmailAddress = "faktura@firma.example",
            InvoiceDeliveryType = PowerOfficeInvoiceDeliveryType.EHF
        };

        Assert.Empty(PowerOfficeCustomerMapper.BuildPatch(customer, PowerOfficeCustomerMapper.ToDetails(customer)));
    }

    [Fact]
    public void DescribeChanges_Should_Name_Who_And_List_Applied_Fields_With_Both_Values()
    {
        var note = PowerOfficeCustomerMapper.DescribeChanges(
        [
            new CustomerFieldChange(CustomerField.Name, "Kari Hansen", "Kari Nordmann", true),
            new CustomerFieldChange(CustomerField.Email, null, "kari@example.com", true),
            new CustomerFieldChange(CustomerField.Address, "Bryggen 2", "Storgata 1", false)
        ], "Ola Admin");

        Assert.Equal(
            "Kundeopplysninger oppdatert fra Eventuras av Ola Admin:\nNavn: Kari Hansen → Kari Nordmann\nE-post: (tom) → kari@example.com",
            note);
    }

    [Fact]
    public void DescribeChanges_Should_Return_Null_When_Nothing_Was_Applied() =>
        Assert.Null(PowerOfficeCustomerMapper.DescribeChanges(
            [new CustomerFieldChange(CustomerField.Address, "Bryggen 2", "Storgata 1", false)], "Ola Admin"));
}
