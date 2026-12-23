namespace NervOS.Application.Ports;

public interface IFileOrganizer
{
    IFilePlan Prepare(string[] paths);
}

// These capabilities stay inside the engine. The desktop receives only the preview and approval ID.
public interface IFilePlan
{
    string Scope { get; }
    string Preview { get; }
    bool Restoring { get; }
    MoveReport Apply(Func<bool> authorized);
}

public sealed class MoveReport(string message, int moved, int total, IFilePlan? undo)
{
    public string Message => message;
    public int Moved => moved;
    public int Total => total;
    public IFilePlan? Undo => undo;
}
