using System.Text.Json;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-021 (R-028 §2 row 2, customer side): an invoice issued under «مشتری شماره نمی‌دهد»
/// (customer_phone_declined=true) gets no digital invoice, no SMS, and the customer NEVER
/// sees it in the customer app. The Hub projection must exclude these; this suite pins the
/// app-boundary enforcement (defense-in-depth) failing-build — evidence, never claims.
/// </summary>
public sealed class M021DeclinedInvoiceInvisibilityTests
{
    [Fact]
    public void The_Declined_Flag_And_Phone_Parse_On_List_Rows_And_Details()
    {
        var row = JsonSerializer.Deserialize<CustomerListInvoice>(
            "{\"invoice_id\":\"inv-2\",\"display_number\":2,\"payable_rials\":900,\"customer_phone\":\"09120000000\",\"customer_phone_declined\":true}");
        Assert.NotNull(row);
        Assert.Equal("09120000000", row!.CustomerPhone);
        Assert.True(row.CustomerPhoneDeclined);

        var detail = JsonSerializer.Deserialize<CustomerInvoiceDetail>(
            "{\"store_id\":\"s1\",\"invoice_id\":\"inv-2\",\"display_number\":2,\"payable_rials\":900,\"customer_phone_declined\":true}");
        Assert.NotNull(detail);
        Assert.True(detail!.CustomerPhoneDeclined);

        var plain = JsonSerializer.Deserialize<CustomerListInvoice>("{\"invoice_id\":\"inv-1\",\"display_number\":1}");
        Assert.NotNull(plain);
        Assert.Null(plain!.CustomerPhone);
        Assert.Null(plain.CustomerPhoneDeclined);
    }

    [Fact]
    public void The_Guard_Drops_Declined_Invoices_And_Keeps_Plain_Ones()
    {
        Assert.False(CustomerVisibilityGuard.IsVisible(new CustomerListInvoice { CustomerPhoneDeclined = true }));
        Assert.True(CustomerVisibilityGuard.IsVisible(new CustomerListInvoice()));
        Assert.True(CustomerVisibilityGuard.IsVisible(new CustomerListInvoice { CustomerPhoneDeclined = false, CustomerPhone = "09120000000" }));
        Assert.False(CustomerVisibilityGuard.IsVisible(new CustomerInvoiceDetail { CustomerPhoneDeclined = true }));
        Assert.True(CustomerVisibilityGuard.IsVisible(new CustomerInvoiceDetail()));
    }

    [Fact]
    public void The_Customer_Feed_Never_Renders_Declined_Invoices()
    {
        var state = CustomerInvoicesViewBuilder.Build(
            new CustomerInvoicesResponse
            {
                Stores =
                {
                    new CustomerStoreGroup
                    {
                        StoreId = "s1",
                        StoreName = "فروشگاه نمونه",
                        Invoices =
                        {
                            new CustomerListInvoice { InvoiceId = "inv-declined", DisplayNumber = 3, CustomerPhoneDeclined = true },
                            new CustomerListInvoice { InvoiceId = "inv-ok", DisplayNumber = 2 },
                        },
                    },
                    new CustomerStoreGroup
                    {
                        StoreId = "s2",
                        StoreName = "فروشگاه دیگر",
                        Invoices = { new CustomerListInvoice { InvoiceId = "inv-declined-2", DisplayNumber = 1, CustomerPhoneDeclined = true } },
                    },
                },
            },
            searchQuery: null,
            new HashSet<string>());

        // The declined row is gone, the healthy row stays…
        var section = Assert.Single(state.Stores);
        var card = Assert.Single(section.Invoices);
        Assert.Equal("inv-ok", card.InvoiceId);
        // …and the store group whose only invoice was declined disappears entirely.
        Assert.Equal("s1", section.StoreId);
    }

    [Fact]
    public void Plain_Vector_Feeds_Render_Unchanged()
    {
        var state = CustomerInvoicesViewBuilder.Build(
            new CustomerInvoicesResponse
            {
                Stores =
                {
                    new CustomerStoreGroup
                    {
                        StoreId = "s1",
                        StoreName = "فروشگاه نمونه",
                        Invoices = { new CustomerListInvoice { InvoiceId = "inv-1", DisplayNumber = 1 } },
                    },
                },
            },
            searchQuery: null,
            new HashSet<string>());

        Assert.Single(Assert.Single(state.Stores).Invoices);
    }

    [Fact]
    public void A_Declined_Detail_Shows_The_Missing_Invoice_Answer_Not_The_Invoice()
    {
        var page = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomerInvoiceDetailPage.xaml.cs"));
        Assert.Contains("CustomerVisibilityGuard.IsVisible(result.Value.Invoice)", page);
        Assert.Contains("فاکتور یافت نشد.", page);
        Assert.Contains("CustomerVisibilityGuard.IsVisible(invoice)", File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Logic/CustomerViewState.cs")));
    }
}
