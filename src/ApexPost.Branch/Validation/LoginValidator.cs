namespace ApexPost.Branch.Validation;

/// <summary>
/// The sign-in form rule, kept out of the ViewModel: both boxes must be filled before the button is enabled.
/// This is only a convenience check. The API stays the judge of the credentials (it answers 401 or 429).
/// </summary>
public static class LoginValidator
{
    public static bool IsComplete(string? email, string? password) =>
        !string.IsNullOrWhiteSpace(email) && !string.IsNullOrEmpty(password);
}
