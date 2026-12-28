using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.Tests;

public class CsvShipmentReaderTests
{
    private static string Line(string tracking = "APX-90000001", string weight = "2.5", string name = "Asha Verma",
        string phone = "+91 98765 43210", string city = "Pune", string declared = "")
        => $"{tracking},{weight},{name},{phone},12 Lake Road,{city},411001,IN,,{declared}";

    private static string File(params string[] lines)
        => CsvShipmentReader.HeaderLine + "\n" + string.Join("\n", lines);

    [Fact]
    public void An_empty_file_gives_a_problem_and_no_rows()
    {
        var (rows, problem) = CsvShipmentReader.Read("  \n");

        Assert.Empty(rows);
        Assert.Equal("The file is empty.", problem);
    }

    [Fact]
    public void A_file_without_the_expected_columns_is_refused()
    {
        var (rows, problem) = CsvShipmentReader.Read("a,b,c\n1,2,3");

        Assert.Empty(rows);
        Assert.StartsWith("The first line must name the columns", problem);
    }

    [Fact]
    public void A_header_without_data_is_refused()
    {
        var (_, problem) = CsvShipmentReader.Read(CsvShipmentReader.HeaderLine);

        Assert.Equal("The file has a header but no shipments.", problem);
    }

    [Fact]
    public void A_good_row_is_valid_and_spaces_in_the_phone_number_are_accepted()
    {
        var (rows, problem) = CsvShipmentReader.Read(File(Line()));

        Assert.Null(problem);
        var row = Assert.Single(rows);
        Assert.Equal(CsvRowState.Valid, row.State);
    }

    [Theory]
    [InlineData("APX-1234", "2.5", "Asha", "+91 98765 43210")]
    [InlineData("APX-90000001", "0", "Asha", "+91 98765 43210")]
    [InlineData("APX-90000001", "abc", "Asha", "+91 98765 43210")]
    [InlineData("APX-90000001", "2.5", "", "+91 98765 43210")]
    [InlineData("APX-90000001", "2.5", "Asha", "12345")]
    public void A_row_with_a_bad_value_is_invalid_and_says_why(string tracking, string weight, string name, string phone)
    {
        var (rows, _) = CsvShipmentReader.Read(File(Line(tracking, weight, name, phone)));

        var row = Assert.Single(rows);
        Assert.Equal(CsvRowState.Invalid, row.State);
        Assert.False(string.IsNullOrWhiteSpace(row.Reason));
    }

    [Fact]
    public void The_same_tracking_number_twice_in_the_file_is_not_valid_twice()
    {
        var (rows, _) = CsvShipmentReader.Read(File(Line("APX-90000003"), Line("APX-90000003", name: "Kara")));

        Assert.Equal(CsvRowState.Valid, rows[0].State);
        Assert.Equal(CsvRowState.Invalid, rows[1].State);
    }

    [Fact]
    public void A_quoted_value_may_contain_a_comma()
    {
        var text = CsvShipmentReader.HeaderLine + "\n"
            + "APX-90000004,5.25,Dev Patel,+91 91234 56789,\"Flat 3, Harbour View\",Mumbai,400001,IN,,";

        var (rows, _) = CsvShipmentReader.Read(text);

        var row = Assert.Single(rows);
        Assert.Equal("Flat 3, Harbour View", row.Record.RecipientAddress);
        Assert.Equal(CsvRowState.Valid, row.State);
    }

    [Fact]
    public void The_sample_file_has_valid_and_invalid_rows()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "shipments.csv");

        var (rows, problem) = CsvShipmentReader.Read(System.IO.File.ReadAllText(path));

        Assert.Null(problem);
        Assert.Equal(14, rows.Count);
        Assert.Equal(9, rows.Count(r => r.State == CsvRowState.Valid));
        Assert.Equal(5, rows.Count(r => r.State == CsvRowState.Invalid));
    }
}
