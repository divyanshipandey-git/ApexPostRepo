namespace ApexPost.Branch.Helpers;

public static class PageExtensions
{
    /// <summary>
    /// Gives the page's behaviors the page's BindingContext. Behaviors in a page's own Behaviors list (for example the Toolkit
    /// EventToCommandBehavior on Appearing) do not inherit it by themselves, so their Command bindings would stay empty.
    /// Call it after the BindingContext is set.
    /// </summary>
    public static void ShareBindingContextWithBehaviors(this VisualElement page)
    {
        foreach (var behavior in page.Behaviors)
        {
            behavior.BindingContext = page.BindingContext;
        }
    }
}
