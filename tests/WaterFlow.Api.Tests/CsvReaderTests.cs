using WaterFlow.Api.Import;

namespace WaterFlow.Api.Tests;

public class CsvReaderTests
{
    [Fact]
    public void Parse_KeepsQuotedCommasAndEscapedQuotes()
    {
        var table = CsvReader.Parse("AccountNumber,Name\r\n\"NA-1\",\"Doe, \"\"Ada\"\"\"\r\n");

        Assert.Equal(["AccountNumber", "Name"], table.Headers);
        var row = Assert.Single(table.Rows);
        Assert.Equal(2, row.LineNumber);
        Assert.Equal("NA-1", row.Cells[0]);
        Assert.Equal("Doe, \"Ada\"", row.Cells[1]);
    }

    [Fact]
    public void Parse_SkipsBlankLinesAndKeepsFileLineNumbers()
    {
        var table = CsvReader.Parse("AccountNumber,Name\n\nNA-1,Ada\n");

        var row = Assert.Single(table.Rows);
        Assert.Equal(3, row.LineNumber);
        Assert.Equal("Ada", row.Cells[1]);
    }

    [Fact]
    public void Parse_StripsALeadingByteOrderMark()
    {
        var table = CsvReader.Parse("\uFEFFAccountNumber,Name\nNA-1,Ada\n");

        Assert.Equal("AccountNumber", table.Headers[0]);
        Assert.Equal("NA-1", Assert.Single(table.Rows).Cells[0]);
    }

    [Fact]
    public void Parse_EmptyFile_HasNoHeader()
    {
        var table = CsvReader.Parse(" \n\n");

        Assert.Empty(table.Headers);
        Assert.Empty(table.Rows);
    }

    [Fact]
    public void Parse_UnclosedQuote_Throws()
    {
        var exception = Assert.Throws<FormatException>(() => CsvReader.Parse("Name\n\"Ada\n"));

        Assert.Contains("closing quote", exception.Message, StringComparison.Ordinal);
    }
}
