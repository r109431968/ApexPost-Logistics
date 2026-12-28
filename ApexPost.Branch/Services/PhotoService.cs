namespace ApexPost.Branch.Services;

/// <summary>A photo saved under AppDataDirectory/photos, with what decision D2 compares: its size on disk.</summary>
public sealed record SavedPhoto(string Path, long Bytes, int MaxSize, int Quality, bool FromFile)
{
    public string Details =>
        $"{FormatSize(Bytes)} · {(MaxSize > 0 ? $"longest side up to {MaxSize} px" : "full camera size")} · quality {Quality}" +
        (FromFile ? " · chosen from a file" : "");

    public static string FormatSize(long bytes) => bytes >= 1024 * 1024
        ? $"{bytes / 1024d / 1024d:0.0} MB"
        : $"{Math.Max(1, bytes / 1024d):0} KB";
}

public sealed record PhotoResult(SavedPhoto? Photo, PermissionOutcome Permission, string? Problem);

/// <summary>
/// Parcel photos for UC2.
/// <list type="bullet">
/// <item>Android: MediaPicker.CapturePhotoAsync opens the camera. The camera permission is asked first (decision D4).</item>
/// <item>Windows: no camera flow; the user picks an existing photo file instead (decision D8).</item>
/// <item>Size and quality come from Settings (decision D2). MAUI 10's MediaPickerOptions resizes and compresses the photo;
/// RotateImage applies the EXIF orientation, and PreserveMetaData = false drops the EXIF data (including any GPS tag), so the
/// file is smaller and carries no hidden location; the intake keeps its own location.</item>
/// <item>The photo is copied into AppDataDirectory/photos, so it belongs to the app and is removed with it.</item>
/// </list>
/// </summary>
public sealed class PhotoService
{
    private readonly IMediaPicker _mediaPicker;
    private readonly IFileSystem _fileSystem;
    private readonly AppSettings _settings;

    public PhotoService(IMediaPicker mediaPicker, IFileSystem fileSystem, AppSettings settings)
    {
        _mediaPicker = mediaPicker;
        _fileSystem = fileSystem;
        _settings = settings;
    }

    /// <summary>True on Android with a camera; Windows uses <see cref="PickAsync"/>.</summary>
    public bool CanUseCamera => DeviceInfo.Current.Platform == DevicePlatform.Android && _mediaPicker.IsCaptureSupported;

    public string PhotoFolder => Path.Combine(_fileSystem.AppDataDirectory, "photos");

    public async Task<PhotoResult> TakeAsync(string trackingNumber)
    {
        if (!CanUseCamera)
            return new PhotoResult(null, PermissionOutcome.NotSupported, "The camera is not available on this device. Choose a photo file instead.");

        var permission = await PermissionService.RequestAsync<Permissions.Camera>();
        if (permission != PermissionOutcome.Granted)
            return new PhotoResult(null, permission, PermissionService.MessageFor(permission, "the camera", "You can still save the intake without a photo."));

        try
        {
            var file = await MainThread.InvokeOnMainThreadAsync(() => _mediaPicker.CapturePhotoAsync(CreateOptions(trackingNumber)));
            return file is null
                ? new PhotoResult(null, permission, null)   // the user closed the camera without a photo
                : new PhotoResult(await SaveAsync(file, trackingNumber, fromFile: false), permission, null);
        }
        catch (FeatureNotSupportedException)
        {
            return new PhotoResult(null, PermissionOutcome.NotSupported, "The camera is not available on this device.");
        }
    }

    /// <summary>The alternative where there is no camera flow (Windows): pick an existing photo.</summary>
    public async Task<PhotoResult> PickAsync(string trackingNumber)
    {
        try
        {
            var options = CreateOptions(trackingNumber);
            options.SelectionLimit = 1;
            var files = await MainThread.InvokeOnMainThreadAsync(() => _mediaPicker.PickPhotosAsync(options));
            var file = files?.FirstOrDefault();
            return file is null
                ? new PhotoResult(null, PermissionOutcome.Granted, null)
                : new PhotoResult(await SaveAsync(file, trackingNumber, fromFile: true), PermissionOutcome.Granted, null);
        }
        catch (FeatureNotSupportedException)
        {
            return new PhotoResult(null, PermissionOutcome.NotSupported, "Choosing photos is not available on this device.");
        }
    }

    public static void Delete(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                File.Delete(path);
        }
        catch (IOException exception)
        {
            ErrorLog.Write("Photo delete", exception);
        }
    }

    private MediaPickerOptions CreateOptions(string trackingNumber)
    {
        var maxSize = _settings.PhotoMaxSize;
        return new MediaPickerOptions
        {
            Title = $"Parcel {trackingNumber}",
            MaximumWidth = maxSize > 0 ? maxSize : null,
            MaximumHeight = maxSize > 0 ? maxSize : null,
            CompressionQuality = _settings.PhotoQuality,
            RotateImage = true,
            PreserveMetaData = false
        };
    }

    private async Task<SavedPhoto> SaveAsync(FileResult file, string trackingNumber, bool fromFile)
    {
        Directory.CreateDirectory(PhotoFolder);
        var path = Path.Combine(PhotoFolder, $"{trackingNumber}_{DateTime.Now:yyyyMMdd_HHmmss}.jpg");
        await using (var source = await file.OpenReadAsync())
        await using (var target = File.Create(path))
            await source.CopyToAsync(target);
        return new SavedPhoto(path, new FileInfo(path).Length, _settings.PhotoMaxSize, _settings.PhotoQuality, fromFile);
    }
}
