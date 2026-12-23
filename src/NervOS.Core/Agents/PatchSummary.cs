using System.Text.RegularExpressions;
using NervOS.Core.Writing;

namespace NervOS.Core.Agents;

// Read unified text hunks as data. Header paths are never resolved.
public sealed partial record PatchSummary(int Files, int Added, int Removed)
{
    [GeneratedRegex(@"^@@ -[0-9]+(?:,([0-9]+))? \+[0-9]+(?:,([0-9]+))? @@(?: .*)?$")]
    private static partial Regex Hunk();

    public static PatchSummary? Parse(string text)
    {
        if (!Review.IsPlainText(text)) return null;
        int files = 0, added = 0, removed = 0, left = 0, right = 0;
        bool needTarget = false, needHunk = false;
        foreach (var line in text.AsSpan().EnumerateLines())
        {
            if (line.SequenceEqual(@"\ No newline at end of file")) continue;
            if (left > 0 || right > 0)
            {
                if (line.IsEmpty) return null;
                switch (line[0])
                {
                    case '+': added++; right--; break;
                    case '-': removed++; left--; break;
                    case ' ': left--; right--; break;
                    default: return null;
                }
                if (left < 0 || right < 0) return null;
            }
            else if (needTarget)
            {
                if (!line.StartsWith("+++ ") || line.Length == 4) return null;
                needTarget = false;
                needHunk = true;
            }
            else if (line.StartsWith("@@"))
            {
                var match = Hunk().Match(line.ToString());
                if (files == 0 || !match.Success) return null;
                left = Count(match.Groups[1]);
                right = Count(match.Groups[2]);
                if (left < 0 || right < 0) return null;
                needHunk = false;
            }
            else if (line.StartsWith("--- ") && line.Length > 4 && !needHunk)
            {
                files++;
                needTarget = true;
            }
            else if (!line.IsEmpty && !line.StartsWith("diff --git ") && !line.StartsWith("index ") &&
                !line.StartsWith("new file mode ") && !line.StartsWith("deleted file mode ")) return null;
        }
        return needTarget || needHunk || left + right != 0 || added + removed == 0 ? null : new(files, added, removed);
    }

    private static int Count(Group count) => !count.Success ? 1 :
        int.TryParse(count.Value, out var value) && value <= Review.MaxCharacters ? value : -1;
}
