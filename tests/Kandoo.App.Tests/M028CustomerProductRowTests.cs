using System.Text.Json;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-028 §3/§5 parity on the customer invoice detail (R-028 §2 row 3, customer side): each
/// product line row shows the identity parts that distinguish same-name products (type/colour)
/// plus the digit tag and the barcode, worded exactly like the store catalog rows. Only
/// RECORDED values render — plain vector items stay plain (recorded-values honesty).
/// </summary>
public sealed class M028CustomerProductRowTests
{
    [Fact]
    public void Customer_Line_Items_Parse_Product_Identity_Tag_And_Barcode()
    {
        var item = JsonSerializer.Deserialize<CustomerLineItem>(
            "{\"product_name\":\"بادکنک\",\"quantity_millis\":2000,\"unit_price_rials\":900000,\"line_total_rials\":1800000,\"product_type\":\"بادکنک\",\"product_colour\":\"سبز کرومی\",\"digit_tag\":102,\"barcode\":\"626000123456\"}");
        Assert.NotNull(item);
        Assert.Equal("بادکنک", item!.ProductType);
        Assert.Equal("سبز کرومی", item.ProductColour);
        Assert.Equal(102L, item.DigitTag);
        Assert.Equal("626000123456", item.Barcode);

        var plain = JsonSerializer.Deserialize<CustomerLineItem>("{\"product_name\":\"کالا\",\"line_total_rials\":500000}");
        Assert.NotNull(plain);
        Assert.Null(plain!.ProductType);
        Assert.Null(plain.ProductColour);
        Assert.Null(plain.DigitTag);
        Assert.Null(plain.Barcode);
    }

    [Fact]
    public void Customer_Line_Item_Rows_Show_Identity_Tag_And_Barcode_When_Recorded()
    {
        var state = CustomerInvoiceDetailViewBuilder.Build(new CustomerInvoiceDetail
        {
            LineItems =
            {
                new CustomerLineItem
                {
                    ProductName = "بادکنک",
                    QuantityMillis = 2000,
                    LineTotalRials = 1800000,
                    ProductType = "بادکنک",
                    ProductColour = "سبز کرومی",
                    DigitTag = 102,
                    Barcode = "626000123456",
                },
            },
        });

        var meta = Assert.Single(state.Items).MetaLines;
        Assert.NotNull(meta);
        Assert.Contains("نوع بادکنک", meta!);
        Assert.Contains("رنگ سبز کرومی", meta);
        Assert.Contains("تگ ۱۰۲", meta); // Persian digits — ProductRow.TagDisplay parity
        Assert.Contains("بارکد 626000123456", meta); // ProductRow.BarcodeDisplay parity
    }

    [Fact]
    public void Customer_Line_Item_Rows_Stay_Plain_When_Nothing_Extra_Is_Recorded()
    {
        var state = CustomerInvoiceDetailViewBuilder.Build(new CustomerInvoiceDetail
        {
            LineItems = { new CustomerLineItem { ProductName = "کالا", QuantityMillis = 1000, LineTotalRials = 500000 } },
        });

        var row = Assert.Single(state.Items);
        Assert.True(row.MetaLines is null || row.MetaLines.Count == 0);
    }

    [Fact]
    public void The_Invoice_Detail_Page_Renders_The_Item_Meta_Lines()
    {
        var page = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomerInvoiceDetailPage.xaml.cs"));
        Assert.Contains("foreach (var meta in item.MetaLines)", page);
        Assert.Contains("item.MetaLines is { Count: > 0 }", page);
    }

    [Fact]
    public void The_Capture_Fixture_Tagged_Row_Stays_Labelled_As_A_Preview_Sample()
    {
        var tour = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Logic/CustomerScreenCaptureTour.cs"));
        Assert.Contains("کالای نمونهٔ پیش‌نمایش × ۲", tour);
        Assert.Contains("تگ ۱۰۲", tour);
        Assert.Contains("بارکد 626000123456", tour);
    }
}
