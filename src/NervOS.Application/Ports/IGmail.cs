namespace NervOS.Application.Ports;

// A pending sign-in is opaque to the engine. Commit only after rechecking consent.
public interface IGmailLogin
{
    void Save();
}

public interface IGmail
{
    void Configure(string path);
    bool Configured { get; }
    string? Account { get; }
    Task<IGmailLogin> ConnectAsync(CancellationToken token);
    Task<string> SearchAsync(string query, CancellationToken token);
    void Forget();
}

public sealed class GmailQueryException : Exception;
public sealed class GmailAuthorizationException : Exception;
