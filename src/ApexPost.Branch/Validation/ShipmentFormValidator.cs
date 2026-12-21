using System.Globalization;

namespace ApexPost.Branch.Validation;

/// <summary>What the form checks found: the numbers it could read and the message for each box that could not be read.</summary>
public sealed record ShipmentFormCheck(double Weight, double? DeclaredValue, string WeightError, string DeclaredValueError)
{
    public bool IsValid => WeightError.Length == 0 && DeclaredValueError.Length == 0;
}

/// <summary>
/// The create / edit form rules and their wording, kept out of the ViewModel. Two kinds of check, both only a convenience:
/// <see cref="IsComplete"/> decides whether Save is enabled (required boxes filled), and <see cref="Check"/> reads the two number
/// boxes before anything is sent. The API stays the judge of every value (it answers 400 with a message per field).
/// </summary>
public static class ShipmentFormValidator
{
    /// <summary>Shown above the form when a number box could not be read.</summary>
    public const string SummaryMessage = "Some values are not valid. Please check the marked fields.";

    public const string WeightMessage = "Enter the weight as a number, for example 2.5.";

    public const string DeclaredValueMessage = "Enter the value as a number, for example 120.";

    /// <summary>Required boxes are filled. The tracking number is only asked for on a new shipment.</summary>
    public static bool IsComplete(bool isEditMode, string? trackingNumber, string? weight, string? recipientName, string? recipientPhone, string? recipientAddress, string? recipientCity) =>
        (isEditMode || !string.IsNullOrWhiteSpace(trackingNumber))
        && !string.IsNullOrWhiteSpace(weight)
        && !string.IsNullOrWhiteSpace(recipientName)
        && !string.IsNullOrWhiteSpace(recipientPhone)
        && !string.IsNullOrWhiteSpace(recipientAddress)
        && !string.IsNullOrWhiteSpace(recipientCity);

    /// <summary>Reads the weight (required) and the declared value (optional). Dot decimals, whatever the device language.</summary>
    public static ShipmentFormCheck Check(string weightText, string declaredValueText)
    {
        var weightError = string.Empty;
        if (!double.TryParse(weightText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var weight))
        {
            weightError = WeightMessage;
        }

        double? declared = null;
        var declaredError = string.Empty;
        if (!string.IsNullOrWhiteSpace(declaredValueText))
        {
            if (double.TryParse(declaredValueText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                declared = value;
            }
            else
            {
                declaredError = DeclaredValueMessage;
            }
        }

        return new ShipmentFormCheck(weight, declared, weightError, declaredError);
    }
}
