namespace NervOS.Application.Ports;

public sealed record DocumentInput(string Name, long Bytes, string Text);

public sealed class DocumentException(string guidance) : Exception(guidance);

public enum ExportState { Saved, Confirm, NewFileRequired, Failed, Cancelled }

public interface IDocuments
{
    DocumentInput Read(string path);
    ExportState Export(string path, string output, bool confirmed, bool requireNew);
}
