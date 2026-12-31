namespace ApexPost.Courier.Services;

/// <summary>
/// Was the Android FileShareService found by the Xamarin service locator. It used Xamarin Essentials FileSystem and Share;
/// .NET MAUI has the same Share API for Android (share intent + FileProvider) and Windows (DataTransferManager), so this one
/// class serves both platforms and needs no platform half.
/// </summary>
public sealed class FileShareService(IFileSystem fileSystem, IShare share) : IFileShareService
{
    public async Task ShareTextFileAsync(string fileName, string content)
    {
        // The cache folder is one that MAUI's FileProvider can hand to the receiving app on Android.
        var path = Path.Combine(fileSystem.CacheDirectory, fileName);
        await File.WriteAllTextAsync(path, content);

        await share.RequestAsync(new ShareFileRequest
        {
            Title = "Share delivery summary",
            File = new ShareFile(path, "text/plain"),
        });
    }
}
