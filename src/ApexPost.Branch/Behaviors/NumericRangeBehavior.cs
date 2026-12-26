using System.Globalization;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// For an Entry that takes a number (the weight): sets <see cref="IsValid"/> to true while the text is a number between
/// <see cref="Minimum"/> and <see cref="Maximum"/>, and shows the text in the danger colour while it is not.
/// A decimal comma is accepted as well as a decimal point. The API still has the final say.
/// </summary>
public sealed class NumericRangeBehavior : Behavior<Entry>
{
    public static readonly BindableProperty MinimumProperty =
        BindableProperty.Create(nameof(Minimum), typeof(double), typeof(NumericRangeBehavior), 0.0);

    public static readonly BindableProperty MaximumProperty =
        BindableProperty.Create(nameof(Maximum), typeof(double), typeof(NumericRangeBehavior), double.MaxValue);

    public static readonly BindableProperty IsValidProperty =
        BindableProperty.Create(nameof(IsValid), typeof(bool), typeof(NumericRangeBehavior), false, BindingMode.OneWayToSource);

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public bool IsValid
    {
        get => (bool)GetValue(IsValidProperty);
        private set => SetValue(IsValidProperty, value);
    }

    protected override void OnAttachedTo(Entry entry)
    {
        base.OnAttachedTo(entry);
        entry.TextChanged += OnTextChanged;
        Apply(entry, entry.Text);
    }

    protected override void OnDetachingFrom(Entry entry)
    {
        entry.TextChanged -= OnTextChanged;
        entry.ClearValue(Entry.TextColorProperty);
        base.OnDetachingFrom(entry);
    }

    /// <summary>True when the text is a number inside the range. Exposed so it can be tested without a screen.</summary>
    public static bool InRange(string? text, double minimum, double maximum) =>
        double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
        && value >= minimum
        && value <= maximum;

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is Entry entry)
        {
            Apply(entry, e.NewTextValue);
        }
    }

    private void Apply(Entry entry, string? text)
    {
        IsValid = InRange(text, Minimum, Maximum);
        if (string.IsNullOrWhiteSpace(text) || IsValid)
        {
            entry.ClearValue(Entry.TextColorProperty);
        }
        else if (Application.Current?.Resources.TryGetValue("Danger", out var danger) == true && danger is Color color)
        {
            entry.TextColor = color;
        }
    }
}
