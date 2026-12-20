using System.Text;

namespace ApexPost.Branch.Models;

/// <summary>Turns enum names into words for the screen: OutForDelivery becomes "Out for delivery".</summary>
public static class DisplayText
{
    public static string For(Enum value) => Words(value.ToString());

    public static string Words(string pascalCase)
    {
        if (string.IsNullOrEmpty(pascalCase))
            return pascalCase;

        var text = new StringBuilder(pascalCase.Length + 4);
        for (var i = 0; i < pascalCase.Length; i++)
        {
            var character = pascalCase[i];
            if (i > 0 && char.IsUpper(character))
                text.Append(' ').Append(char.ToLowerInvariant(character));
            else
                text.Append(character);
        }

        return text.ToString();
    }
}
