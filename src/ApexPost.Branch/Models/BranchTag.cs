using System.Text.RegularExpressions;

namespace ApexPost.Branch.Models;

/// <summary>
/// The API has no branch field, so the app keeps the branch inside the one free-text field the API does store, as a
/// leading tag: <c>[Branch: Derby] leave at the side door</c>. This class writes the tag and reads it back, so the
/// form shows the branch and the instructions apart and the details page can show the branch on its own row.
/// </summary>
public static partial class BranchTag
{
    [GeneratedRegex(@"^\s*\[Branch:\s*(?<branch>[^\]]+?)\s*\]\s*(?<rest>.*)$", RegexOptions.Singleline)]
    private static partial Regex TagPattern();

    /// <summary>Puts the branch tag in front of the instructions (no tag when no branch is chosen).</summary>
    public static string? Compose(string? branch, string? instructions)
    {
        var text = instructions?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(branch))
        {
            return text.Length == 0 ? null : text;
        }

        return text.Length == 0 ? $"[Branch: {branch.Trim()}]" : $"[Branch: {branch.Trim()}] {text}";
    }

    /// <summary>Splits stored instructions into the branch (or null) and the instructions without the tag.</summary>
    public static (string? Branch, string Instructions) Parse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return (null, string.Empty);
        }

        var match = TagPattern().Match(stored);
        return match.Success
            ? (match.Groups["branch"].Value, match.Groups["rest"].Value.Trim())
            : (null, stored.Trim());
    }
}
