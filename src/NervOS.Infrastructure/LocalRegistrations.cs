using System.IO.MemoryMappedFiles;
using System.Text;
using NervOS.Application.Engine;

namespace NervOS.Infrastructure;

public sealed class LocalRegistrations : ILocalRegistrations
{
    private const string Prefix = @"Local\NervOS.Apps.v1.";
    private readonly string prefix;
    public LocalRegistrations() : this(Prefix) { }
    internal LocalRegistrations(string isolatedPrefix) => prefix = isolatedPrefix;

    public IEnumerable<string> ReadSlots()
    {
        for (var slot = 0; slot < 16; slot++)
        {
            if (Read(prefix + slot) is string registration) yield return registration;
        }
    }

    private static string? Read(string name)
    {
        try
        {
            using var mapping = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read);
            using var stream = mapping.CreateViewStream(0, 512, MemoryMappedFileAccess.Read);
            var bytes = new byte[512];
            stream.ReadExactly(bytes);
            var end = Array.IndexOf(bytes, (byte)0);
            if (end <= 0 || bytes.AsSpan(end).ContainsAnyExcept((byte)0)) return null;
            return new UTF8Encoding(false, true).GetString(bytes, 0, end);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
