namespace ApexPost.Branch.Services;

public static partial class ApiAddress
{
    // Windows: the API's HTTPS development address (the ASP.NET Core dev certificate is trusted on this PC).
    private static partial string PlatformBaseAddress() => "https://localhost:54402/";
}
