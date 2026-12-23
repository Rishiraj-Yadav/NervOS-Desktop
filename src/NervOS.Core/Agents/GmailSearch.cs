namespace NervOS.Core.Agents;

public static class GmailSearch
{
    public const int Limit = 5;
    public static bool Valid(string query) => query.Length is > 0 and <= 200 &&
        !string.IsNullOrWhiteSpace(query) && !query.Any(char.IsControl);
}
