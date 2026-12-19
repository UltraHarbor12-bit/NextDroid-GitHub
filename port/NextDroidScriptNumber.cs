using System.Globalization;

// Decimal point in event scripts is independent of the Android locale.
public static class NextDroidScriptNumber
{
    public static float Parse(string token)
    {
        return float.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
