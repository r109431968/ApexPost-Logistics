namespace ApexPost.Courier.Services;

/// <summary>Shows a short native message. One implementation per platform (partial class, see Platforms/*/Services).</summary>
public interface IToastService
{
    void Show(string message);
}
