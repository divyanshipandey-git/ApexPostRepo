namespace ApexPost.Courier.Services;

public interface IToastService
{
    Task ShowAsync(string message);
}
