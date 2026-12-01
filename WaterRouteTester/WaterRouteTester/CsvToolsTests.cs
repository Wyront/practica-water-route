using System.Text;
using WaterRoute.Infrastructure;
using Xunit;

namespace WaterRouteTester;

/// <summary>Проверки чтения и записи CSV: разделители, кавычки, защита от CSV-инъекций.</summary>
public sealed class CsvToolsTests
{
    private static string TempFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wr_{Guid.NewGuid():N}.csv");
        return path;
    }

    [Fact]
    public void Read_SemicolonDelimited_ReturnsAllFields()
    {
        var path = TempFile();
        File.WriteAllText(path, "warehouse;sku;quantity\nЦентральный склад;WT-019;50\n", new UTF8Encoding(true));
        try
        {
            var rows = CsvTools.Read(path);
            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { "Центральный склад", "WT-019", "50" }, rows[1]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Read_QuotedValueWithSemicolon_KeepsWholeValue()
    {
        var path = TempFile();
        File.WriteAllText(path, "sku;comment\nWT-019;\"Поставка №1; срочно\"\n", new UTF8Encoding(true));
        try
        {
            var rows = CsvTools.Read(path);
            Assert.Equal("Поставка №1; срочно", rows[1][1]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Read_CommaDelimited_DetectsDelimiter()
    {
        var path = TempFile();
        File.WriteAllText(path, "a,b,c\n1,2,3\n", new UTF8Encoding(true));
        try
        {
            var rows = CsvTools.Read(path);
            Assert.Equal(new[] { "1", "2", "3" }, rows[1]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Read_EmptyLines_Skipped()
    {
        var path = TempFile();
        File.WriteAllText(path, "a;b\n\n1;2\n\n", new UTF8Encoding(true));
        try
        {
            Assert.Equal(2, CsvTools.Read(path).Count);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Write_FormulaCell_IsEscapedWithApostrophe()
    {
        var path = TempFile();
        try
        {
            CsvTools.Write(path, ["name"], [["=SUM(A1:A2)"]]);
            var text = File.ReadAllText(path);
            Assert.Contains("'=SUM(A1:A2)", text);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Write_ValueWithSemicolon_IsQuoted()
    {
        var path = TempFile();
        try
        {
            CsvTools.Write(path, ["name"], [["Вода; 19 л"]]);
            Assert.Contains("\"Вода; 19 л\"", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Write_ThenRead_RoundTripsValues()
    {
        var path = TempFile();
        try
        {
            CsvTools.Write(path, ["client", "note"], [["ООО «Ручеёк»", "позвонить за 30 минут"]]);
            var rows = CsvTools.Read(path);
            Assert.Equal(new[] { "ООО «Ручеёк»", "позвонить за 30 минут" }, rows[1]);
        }
        finally { File.Delete(path); }
    }
}
