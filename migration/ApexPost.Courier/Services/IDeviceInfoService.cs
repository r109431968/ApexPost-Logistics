namespace ApexPost.Courier.Services;

/// <summary>Describes the courier's device for the page header. One implementation per platform (partial class, see Platforms/*/Services).</summary>
public interface IDeviceInfoService
{
    string GetDeviceDescription();
}
