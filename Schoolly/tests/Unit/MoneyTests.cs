using Schoolly.Fees.Domain;

namespace Schoolly.UnitTests;

public class MoneyTests
{
    [Fact]
    public void Rounds_to_two_decimal_places_away_from_zero()
    {
        var money = new Money(1250.555m, "pkr");

        Assert.Equal(1250.56m, money.Amount);
        Assert.Equal("PKR", money.Currency);
    }

    [Fact]
    public void Add_and_subtract_same_currency()
    {
        var tuition = new Money(5000m, "PKR");
        var discount = new Money(500m, "PKR");

        Assert.Equal(5500m, tuition.Add(discount).Amount);
        Assert.Equal(4500m, tuition.Subtract(discount).Amount);
    }

    [Fact]
    public void Combining_different_currencies_throws()
    {
        var pkr = new Money(1000m, "PKR");
        var usd = new Money(10m, "USD");

        Assert.Throws<InvalidOperationException>(() => pkr.Add(usd));
    }
}
