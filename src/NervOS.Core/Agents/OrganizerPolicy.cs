namespace NervOS.Core.Agents;

public static class OrganizerPolicy
{
    public const string Name = "File Organizer";
    public const int Limit = 25;

    public static string? Category(string extension) => extension.ToLowerInvariant() switch
    {
        ".pdf" or ".txt" or ".docx" or ".rtf" or ".md" or ".odt" => "Documents",
        ".xlsx" or ".csv" or ".ods" => "Spreadsheets",
        ".pptx" or ".odp" => "Presentations",
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".bmp" or ".heic" => "Pictures",
        ".mp3" or ".wav" or ".flac" or ".m4a" => "Audio",
        ".mp4" or ".mkv" or ".mov" or ".avi" => "Videos",
        ".zip" or ".rar" or ".7z" => "Archives",
        _ => null
    };
}
