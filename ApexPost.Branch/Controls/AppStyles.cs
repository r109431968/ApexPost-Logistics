namespace ApexPost.Branch.Controls;

/// <summary>Finds a named style of Resources/Styles/Styles.xaml from code (used to switch a button's look).</summary>
internal static class AppStyles
{
    public static Style? Find(string key) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true ? value as Style : null;
}
