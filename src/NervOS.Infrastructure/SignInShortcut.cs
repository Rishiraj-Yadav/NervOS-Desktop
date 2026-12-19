using NervOS.Application.Ports;

namespace NervOS.Infrastructure;

public sealed class SignInShortcut(string folder, string executable) : ISignIn
{
    private readonly string path = Path.Combine(folder, "NervOS Desktop.lnk");

    private dynamic Shortcut()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        return shell.CreateShortcut(path);
    }

    public bool Enabled
    {
        get
        {
            if (!File.Exists(path)) return false;
            try
            {
                var link = Shortcut();
                return executable.Equals((string)link.TargetPath, StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrEmpty((string)link.Arguments);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { return false; }
        }
    }

    public bool TrySet(bool enabled)
    {
        try
        {
            if (!Path.IsPathFullyQualified(folder) || !Path.IsPathFullyQualified(executable)) return false;
            if (!enabled)
            {
                if (!Enabled) return !File.Exists(path);
                File.Delete(path);
                return !Enabled;
            }
            if (File.Exists(path)) return Enabled;
            Directory.CreateDirectory(folder);
            var link = Shortcut();
            link.TargetPath = executable;
            link.WorkingDirectory = Path.GetDirectoryName(executable);
            link.Save();
            return Enabled;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
    }
}
