using WaterRoute.Infrastructure;
using Xunit;

namespace WaterRouteTester;

/// <summary>Проверки форматирования значений для таблиц и отчётов.</summary>
public sealed class FmtTests
{
    [Fact]
    public void Rub_Kopecks_ReturnsRublesWithSign()
    {
        var text = Fmt.Rub(25000);
        Assert.Contains("250", text);
        Assert.Contains("₽", text);
    }

    [Fact]
    public void Rub_Null_ReturnsEmptyString()
    {
        Assert.Equal("", Fmt.Rub(null));
    }

    [Fact]
    public void YesNo_One_ReturnsYes()
    {
        Assert.Equal("Да", Fmt.YesNo(1));
    }

    [Fact]
    public void YesNo_Zero_ReturnsNo()
    {
        Assert.Equal("Нет", Fmt.YesNo(0));
    }

    [Fact]
    public void Window_StartAndEnd_ReturnsRange()
    {
        var text = Fmt.Window(TimeSpan.FromHours(9), TimeSpan.FromHours(12));
        Assert.Equal("09:00–12:00", text);
    }

    [Fact]
    public void Window_NullStart_ReturnsEmptyString()
    {
        Assert.Equal("", Fmt.Window(null, TimeSpan.FromHours(12)));
    }

    [Theory]
    [InlineData("new", "Новый")]
    [InlineData("planned", "Запланирован")]
    [InlineData("delivered", "Доставлен")]
    [InlineData("cancelled", "Отменён")]
    public void Map_OrderStatus_ReturnsRussianLabel(string code, string expected)
    {
        Assert.Equal(expected, Fmt.Map(Fmt.OrderStatus)(code));
    }

    [Fact]
    public void Map_UnknownCode_ReturnsCode()
    {
        Assert.Equal("unknown", Fmt.Map(Fmt.OrderStatus)("unknown"));
    }

    [Fact]
    public void Default_DateWithoutTime_FormatsAsDate()
    {
        Assert.Equal("01.12.2026", Fmt.Default(new DateTime(2026, 12, 1)));
    }

    [Fact]
    public void Default_DateWithTime_IncludesTime()
    {
        Assert.Equal("01.12.2026 14:30", Fmt.Default(new DateTime(2026, 12, 1, 14, 30, 0)));
    }
}
