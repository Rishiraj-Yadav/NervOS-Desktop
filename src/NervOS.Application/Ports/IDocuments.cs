namespace NervOS.Application.Ports;

public sealed record DocumentInput(string Name, long Bytes, string Text);

public sealed class DocumentException(string guidance) : Exception(guidance);

public enum ExportState { Saved, Confirm, NewFileRequired, Failed, Cancelled }

public interface IDocuments
{
    bool RevealExport(string path) => false;
    DocumentInput Read(string path);
    DocumentInput ReadPatch(string path) => throw new DocumentException("Patch import unavailable.");
    DocumentInput Metadata(string path);
    ExportState Export(string path, string output, bool confirmed, bool requireNew);
}
