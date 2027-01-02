namespace ApexPost.Courier.Services;

/// <summary>Opens the system share sheet with the MAUI Share API.</summary>
public sealed class FileShareService : IFileShareService
{
    public Task ShareTextAsync(string title, string text) =>
        Share.Default.RequestAsync(new ShareTextRequest { Title = title, Subject = title, Text = text });
}
