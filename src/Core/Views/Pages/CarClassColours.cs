namespace Core.Views.Pages;

internal static class CarClassColours
{
    private static readonly string[] Keys = ["Accent", "Slate", "Sage", "Gold", "Danger"];

    public static string Of(string className, IReadOnlyList<string> order)
    {
        int index = -1;
        for (int i = 0; i < order.Count; i++)
            if (string.Equals(order[i], className, StringComparison.OrdinalIgnoreCase)) { index = i; break; }
        if (index < 0) index = className.ToLowerInvariant().Sum(c => c);
        return Keys[index % Keys.Length];
    }
}
