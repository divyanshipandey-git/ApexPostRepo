using System.Text;
using System.Text.RegularExpressions;

namespace ApexPost.Branch.Behaviors;

/// <summary>
/// For an Entry that takes a tracking number: upper-cases what is typed, lets through only "APX-" followed by up to eight
/// digits (typing digits alone adds the "APX-" for you), and sets <see cref="IsValid"/> to true only when the text is a
/// complete tracking number. While the text is not complete the entry shows its text in the danger colour.
/// </summary>
public sealed partial class TrackingNumberBehavior : Behavior<Entry>
{
    private const string Prefix = "APX-";
    private const int DigitCount = 8;

    public static readonly BindableProperty IsValidProperty =
        BindableProperty.Create(nameof(IsValid), typeof(bool), typeof(TrackingNumberBehavior), false, BindingMode.OneWayToSource);

    [GeneratedRegex(@"^APX-\d{8}$")]
    private static partial Regex CompletePattern();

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

    /// <summary>The part of <paramref name="text"/> that fits the pattern, upper-case. Exposed so it can be tested without a screen.</summary>
    public static string Normalize(string? text)
    {
        var upper = (text ?? string.Empty).Trim().ToUpperInvariant();
        if (upper.Length > 0 && char.IsDigit(upper[0]))
        {
            upper = Prefix + upper;
        }

        var result = new StringBuilder();
        foreach (var ch in upper)
        {
            var index = result.Length;
            if (index < Prefix.Length)
            {
                if (ch != Prefix[index])
                {
                    break;
                }
            }
            else if (!char.IsAsciiDigit(ch) || index >= Prefix.Length + DigitCount)
            {
                break;
            }

            result.Append(ch);
        }

        return result.ToString();
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is Entry entry)
        {
            Apply(entry, e.NewTextValue);
        }
    }

    private void Apply(Entry entry, string? text)
    {
        var clean = Normalize(text);
        if (!string.Equals(text, clean, StringComparison.Ordinal))
        {
            // Not inside the TextChanged event: changing the text there fights with the two-way binding and the keyboard.
            entry.Dispatcher.Dispatch(() =>
            {
                // Work from the text as it is now: more characters may have arrived since this change was queued.
                var latest = Normalize(entry.Text);
                if (!string.Equals(entry.Text, latest, StringComparison.Ordinal))
                {
                    entry.Text = latest;
                    entry.CursorPosition = latest.Length; // otherwise the next typed character lands before the text just written
                }
            });
        }

        IsValid = CompletePattern().IsMatch(clean);
        if (clean.Length == 0 || IsValid)
        {
            entry.ClearValue(Entry.TextColorProperty);
        }
        else if (Application.Current?.Resources.TryGetValue("Danger", out var danger) == true && danger is Color color)
        {
            entry.TextColor = color;
        }
    }
}
