using ResourceOrderManager.Api.Domain;

namespace ResourceOrderManager.Tests.Domain;

public class OrderTests
{
    [Fact]
    public void Recalculate_AppliesDiscountAndTaxPerLine()
    {
        var order = new Order
        {
            Items =
            [
                new OrderItem { Description = "Steel", Unit = "sheet", Quantity = 10, UnitPrice = 20, DiscountPercent = 10, TaxPercent = 19 },
                new OrderItem { Description = "Service", Unit = "hour", Quantity = 2, UnitPrice = 50, DiscountPercent = 0, TaxPercent = 0 }
            ]
        };

        order.Recalculate();

        Assert.Equal(314.20m, order.Total);
    }

    [Theory]
    [InlineData(1, 19.99, 0, 0, 19.99)]
    [InlineData(3, 10, 10, 20, 32.40)]
    public void LineTotal_IsRoundedToCurrencyPrecision(decimal quantity, decimal price, decimal discount, decimal tax, decimal expected)
    {
        var item = new OrderItem { Description = "Item", Unit = "pcs", Quantity = quantity, UnitPrice = price, DiscountPercent = discount, TaxPercent = tax };

        Assert.Equal(expected, item.LineTotal);
    }
}
