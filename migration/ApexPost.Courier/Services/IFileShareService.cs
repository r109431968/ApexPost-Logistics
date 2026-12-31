namespace ApexPost.Courier.Services;

/// <summary>Saves a text file and opens the platform share sheet.</summary>
public interface IFileShareService
{
    Task ShareTextFileAsync(string fileName, string content);
}
