using ApexPost.Branch.Behaviors;

namespace ApexPost.Branch.Controls;

/// <summary>The extra check a form field applies to what is typed, through one of the custom behaviors.</summary>
public enum FieldRule
{
    None,
    TrackingNumber,
    Weight,
}

public partial class FormField : ContentView
{
    public static readonly BindableProperty CaptionProperty =
        BindableProperty.Create(nameof(Caption), typeof(string), typeof(FormField), string.Empty);

    public static readonly BindableProperty TextProperty =
        BindableProperty.Create(nameof(Text), typeof(string), typeof(FormField), string.Empty, BindingMode.TwoWay);

    public static readonly BindableProperty ErrorTextProperty =
        BindableProperty.Create(nameof(ErrorText), typeof(string), typeof(FormField), string.Empty);

    public static readonly BindableProperty PlaceholderProperty =
        BindableProperty.Create(nameof(Placeholder), typeof(string), typeof(FormField), string.Empty);

    public static readonly BindableProperty InputKeyboardProperty =
        BindableProperty.Create(nameof(InputKeyboard), typeof(Keyboard), typeof(FormField), Keyboard.Default);

    public static readonly BindableProperty IsEditableProperty =
        BindableProperty.Create(nameof(IsEditable), typeof(bool), typeof(FormField), true);

    public static readonly BindableProperty RuleProperty = BindableProperty.Create(
        nameof(Rule),
        typeof(FieldRule),
        typeof(FormField),
        FieldRule.None,
        propertyChanged: (bindable, _, newValue) => ((FormField)bindable).ApplyRule((FieldRule)newValue));

    public FormField()
    {
        InitializeComponent();
    }

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string ErrorText
    {
        get => (string)GetValue(ErrorTextProperty);
        set => SetValue(ErrorTextProperty, value);
    }

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public Keyboard InputKeyboard
    {
        get => (Keyboard)GetValue(InputKeyboardProperty);
        set => SetValue(InputKeyboardProperty, value);
    }

    public bool IsEditable
    {
        get => (bool)GetValue(IsEditableProperty);
        set => SetValue(IsEditableProperty, value);
    }

    public FieldRule Rule
    {
        get => (FieldRule)GetValue(RuleProperty);
        set => SetValue(RuleProperty, value);
    }

    // Purely visual: attach the behavior that matches the rule to the entry inside this field.
    private void ApplyRule(FieldRule rule)
    {
        Input.Behaviors.Clear();
        switch (rule)
        {
            case FieldRule.TrackingNumber:
                Input.Behaviors.Add(new TrackingNumberBehavior());
                break;
            case FieldRule.Weight:
                Input.Behaviors.Add(new NumericRangeBehavior { Minimum = 0.01, Maximum = 1000 });
                break;
        }
    }
}
