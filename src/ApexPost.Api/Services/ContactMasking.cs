namespace ApexPost.Api.Services;

/// <summary>
/// Data minimisation for personal data in list responses. A courier needs the full phone number only when they open one
/// shipment; the paged list shows it masked so a single call does not hand over every recipient's number.
/// </summary>
public static class ContactMasking
{
    private const int VisibleDigits = 2;

    /// <summary>
    /// Replaces every digit except the last two with <c>*</c> and keeps a leading <c>+</c>, for example
    /// <c>+15550100</c> becomes <c>+*****00</c>. Empty input stays empty.
    /// </summary>
    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrEmpty(phone))
        {
            return string.Empty;
        }

        var digitsToHide = phone.Count(char.IsDigit) - VisibleDigits;
        var chars = phone.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (char.IsDigit(chars[i]) && digitsToHide > 0)
            {
                chars[i] = '*';
                digitsToHide--;
            }
        }

        return new string(chars);
    }
}
