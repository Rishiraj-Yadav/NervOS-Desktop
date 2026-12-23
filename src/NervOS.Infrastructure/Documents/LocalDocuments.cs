using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using NervOS.Application.Ports;
using NervOS.Core.Writing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace NervOS.Infrastructure.Documents;

public sealed partial class LocalDocuments(string? isolatedRoot = null) : IDocuments
{
    public const int MaxBytes = 10_000_000;
    public const int MaxPages = 50;
    private const string Unreadable = "Choose an unlocked, readable local PDF or UTF-8 TXT file.";
    private const string TooLong = "Use a shorter document or paste an excerpt of up to 20,000 characters.";
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly HashSet<string> sources = [];
    private static string PathKey(string path) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Utf8.GetBytes(path.ToUpperInvariant())));
    private readonly HashSet<(uint Volume, ulong Index)> identities = [];

    // BY_HANDLE_FILE_INFORMATION identifies aliases even if a source is renamed.
    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public uint Attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME Creation, Access, Write;
        public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        public readonly (uint, ulong) Identity => (Volume, ((ulong)IndexHigh << 32) | IndexLow);
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInformation info);

    private static FileInformation Inspect(FileStream stream)
    {
        if (!GetFileInformationByHandle(stream.SafeFileHandle, out var info) || info.Identity.Item2 == 0)
            throw new IOException();
        return info;
    }

    internal string ValidatePath(string path)
    {
        if (isolatedRoot != null && !path.StartsWith(isolatedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException();
        if (path.Length < 4 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\' ||
            path.AsSpan(2).Contains(':') || path.Contains('/') || path.EndsWith('.') || path.EndsWith(' ') ||
            new DriveInfo(path[..3]).DriveType != DriveType.Fixed)
            throw new IOException();
        var full = Path.GetFullPath(path);
        if (full != path) throw new IOException();
        var parent = path[..3];
        foreach (var part in path[3..].Split('\\'))
        {
            parent = Path.Combine(parent, part);
            FileAttributes attributes;
            try { attributes = File.GetAttributes(parent); }
            catch (FileNotFoundException) when (parent == path) { break; }
            if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0) throw new IOException();
        }
        return Path.GetExtension(full).ToLowerInvariant();
    }

    public DocumentInput Read(string path) => Import(path, false);
    public DocumentInput Metadata(string path) => Import(path, true);

    public DocumentInput ReadPatch(string path) => Import(path, false, true);

    private DocumentInput Import(string path, bool metadataOnly, bool patch = false)
    {
        var guidance = patch ? "Choose a local UTF-8 .diff or .patch file with up to 20,000 characters." : Unreadable;
        try
        {
            var extension = ValidatePath(path);
            var name = Path.GetFileName(path);
            if ((patch ? extension is not (".diff" or ".patch") : extension is not (".txt" or ".pdf")) || name.Any(char.IsControl))
                throw new DocumentException(guidance);
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var info = Inspect(stream);
            var identity = info.Identity;
            if (patch && (info.Links != 1 || stream.Length > Review.MaxCharacters * 3 + 3)) throw new DocumentException(guidance);
            if (stream.Length > MaxBytes) throw new DocumentException("Choose a file no larger than 10 MB (10,000,000 bytes).");
            if (metadataOnly) return new(name, stream.Length, "");
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            var text = extension == ".pdf" ? Extract(bytes) : Decode(bytes);
            if (patch && (!Review.IsPlainText(text) || !Review.IsPlainText(name)))
                throw new DocumentException(guidance);
            if (text.Length > Review.MaxCharacters) throw new DocumentException(TooLong);
            if (string.IsNullOrWhiteSpace(text) || text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
                throw new DocumentException("No usable text. Choose a text-based PDF or a UTF-8 TXT file without binary data.");
            sources.Add(PathKey(path));
            identities.Add(identity);
            return new(name, bytes.Length, text);
        }
        catch (DocumentException) { throw; }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new DocumentException(guidance); }
    }

    private static string Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(Encoding.UTF8.Preamble)) bytes = bytes[Encoding.UTF8.Preamble.Length..];
        if (bytes.StartsWith("%PDF-"u8)) throw new DocumentException(Unreadable);
        if (bytes.Length > Review.MaxCharacters * 3) throw new DocumentException(TooLong);
        return Utf8.GetString(bytes);
    }

    private static string Extract(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8) || bytes.AsSpan().IndexOf("%%EOF"u8) < 0)
            throw new DocumentException(Unreadable);
        using var pdf = PdfDocument.Open(bytes, new ParsingOptions
        {
            UseLenientParsing = false,
            MaxStackDepth = 64,
            FilterProvider = new LimitedFilters()
        });
        if (pdf.IsEncrypted) throw new DocumentException(Unreadable);
        if (pdf.NumberOfPages > MaxPages) throw new DocumentException("Choose a PDF with at most 50 pages.");
        var text = new StringBuilder();
        for (var i = 1; i <= pdf.NumberOfPages; i++)
        {
            var page = pdf.GetPage(i);
            if (page.Letters.Count > Review.MaxCharacters) throw new DocumentException(TooLong);
            if (i > 1) text.AppendLine();
            text.Append(ContentOrderTextExtractor.GetText(page));
            if (text.Length > Review.MaxCharacters) throw new DocumentException(TooLong);
        }
        return text.ToString();
    }

    private readonly HashSet<string> exports = [];

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr ILCreateFromPathW(string path);
    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(IntPtr item, uint count, IntPtr children, uint flags);

    public bool RevealExport(string path)
    {
        if (isolatedRoot != null || path.Length >= 260) return false;
        lock (exports) if (!exports.Contains(PathKey(path))) return false;
        try
        {
            if (ValidatePath(path) is not (".txt" or ".md") || !File.Exists(path)) return false;
            var item = ILCreateFromPathW(path);
            if (item == IntPtr.Zero) return false;
            try { return SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0) == 0; }
            finally { Marshal.FreeCoTaskMem(item); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public ExportState Export(string path, string output, bool confirmed, bool requireNew)
    {
        string? temp = null;
        try
        {
            if (ValidatePath(path) is not (".txt" or ".md") || string.IsNullOrEmpty(output))
                return ExportState.Failed;
            if (sources.Contains(PathKey(path))) return ExportState.NewFileRequired;
            var exists = File.Exists(path);
            if (exists)
            {
                if (requireNew) return ExportState.NewFileRequired;
                using var target = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var info = Inspect(target);
                if (info.Links != 1 || identities.Contains(info.Identity)) return ExportState.NewFileRequired;
                if ((info.Attributes & (uint)FileAttributes.ReadOnly) != 0) return ExportState.Failed;
                if (!confirmed) return ExportState.Confirm;
            }
            // Stage the full export before replacing any confirmed target.
            var staging = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
            using (var file = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                temp = staging;
                file.Write(Utf8.GetBytes(output));
                file.Flush(true);
            }
            File.Move(temp, path, overwrite: exists);
            temp = null;
            lock (exports) exports.Add(PathKey(path));
            return ExportState.Saved;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return ExportState.Failed;
        }
        finally
        {
            if (temp != null)
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
