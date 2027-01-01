using System.Threading.Tasks;

namespace ApexPost.Courier.Services
{
    public interface IFileShareService
    {
        Task ShareTextAsync(string title, string text);
    }
}
