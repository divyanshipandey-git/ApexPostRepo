using ApexPost.Api.Services;
using Xunit;

namespace ApexPost.Api.Tests;

public class ContactMaskingTests
{
    [Theory]
    [InlineData("+15550100", "+******00")]
    [InlineData("+15551234567", "+*********67")]
    [InlineData("+44 20 7946 0958", "+** ** **** **58")]
    [InlineData("12", "12")]
    [InlineData("7", "7")]
    public void MaskPhone_HidesAllDigitsExceptTheLastTwoAndKeepsTheFormat(string phone, string expected)
    {
        Assert.Equal(expected, ContactMasking.MaskPhone(phone));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MaskPhone_WithNoNumber_ReturnsAnEmptyString(string? phone)
    {
        Assert.Equal(string.Empty, ContactMasking.MaskPhone(phone));
    }

    [Fact]
    public void MaskPhone_NeverReturnsMoreThanTwoOriginalDigits()
    {
        var masked = ContactMasking.MaskPhone("+15551234567");

        Assert.Equal(2, masked.Count(char.IsDigit));
        Assert.DoesNotContain("5551234", masked);
    }
}
