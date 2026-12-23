using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Infrastructure.Documents;

public sealed partial class LocalDocuments : IPackageFiles
{
    private void ValidatePackagePath(string path)
    {
        var stem = Path.GetFileName(path).Split('.')[0].TrimEnd();
        if (System.Text.RegularExpressions.Regex.IsMatch(stem, @"(?i)^(con|prn|aux|nul|com[0-9¹²³]|lpt[0-9¹²³])$") ||
            ValidatePath(path) != ".nervos") throw new IOException();
    }

    public AgentPackage ReadPackage(string path)
    {
        try
        {
            ValidatePackagePath(path);
            using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Inspect(input).Links != 1 || input.Length is 0 or > AgentPackage.MaxBytes)
                throw new PackageException("Choose a single local .nervos file up to 32 KiB.");
            var bytes = new byte[input.Length];
            input.ReadExactly(bytes);
            return AgentPackage.Decode(bytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new PackageException("Could not read this package. Choose a local .nervos file without links.");
        }
    }

    public void WritePackage(string path, AgentPackage package)
    {
        string? temp = null;
        try
        {
            package.CheckForPrivateText();
            var bytes = package.Encode();
            ValidatePackagePath(path);
            if (File.Exists(path))
                throw new PackageException("Choose a new .nervos filename. Existing files are never replaced.");
            var staging = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
            using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                temp = staging;
                output.Write(bytes);
                output.Flush(true);
            }
            File.Move(staging, path, overwrite: false);
            temp = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new PackageException("Could not save the package. Choose a new filename in a writable local folder.");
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
