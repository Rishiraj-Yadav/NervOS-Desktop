using System.Security.Cryptography;
using System.Text;
using NervOS.Application.Ports;
using NervOS.Core.Writing;

namespace NervOS.Infrastructure.Security;

public sealed class WindowsCredentials(string root) : ICredentials
{
    private readonly Dictionary<Connection, string> session = [];
    private readonly string directory = Path.Combine(root, "Credentials");

    private string FileFor(Connection connection) => Path.Combine(directory, $"{connection.Revision:N}.bin");
    private static byte[] Binding(Connection c) =>
        Encoding.UTF8.GetBytes($"NervOS/{c.Revision:N}/{c.Target.Provider}/{c.Target.Model}");

    private static T Guard<T>(Func<T> action)
    {
        try { return action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or ArgumentException)
        {
            throw new CredentialException();
        }
    }

    public void Put(Connection connection, string key)
    {
        if (!connection.Remember)
        {
            session[connection] = key;
            return;
        }

        Guard(() =>
        {
            Directory.CreateDirectory(directory);
            var clear = Encoding.UTF8.GetBytes(key);
            try
            {
                var encrypted = ProtectedData.Protect(clear, Binding(connection), DataProtectionScope.CurrentUser);
                using var file = File.Open(FileFor(connection), FileMode.CreateNew, FileAccess.Write, FileShare.None);
                file.Write(encrypted);
                file.Flush(true);
                return true;
            }
            finally { CryptographicOperations.ZeroMemory(clear); }
        });
    }

    public string? Read(Connection connection)
    {
        if (!connection.Remember) return session.GetValueOrDefault(connection);
        return Guard(() =>
        {
            var path = FileFor(connection);
            if (new FileInfo(path).Length is 0 or > 16384) throw new CredentialException();
            var clear = ProtectedData.Unprotect(File.ReadAllBytes(path), Binding(connection), DataProtectionScope.CurrentUser);
            try { return Encoding.UTF8.GetString(clear); }
            finally { CryptographicOperations.ZeroMemory(clear); }
        });
    }

    public void Forget(Connection connection)
    {
        session.Remove(connection);
        if (connection.Remember && Directory.Exists(directory))
            Guard(() => { File.Delete(FileFor(connection)); return true; });
    }
}
