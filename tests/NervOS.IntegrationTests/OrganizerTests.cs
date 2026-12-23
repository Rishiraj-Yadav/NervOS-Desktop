using NervOS.Application.Engine;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Infrastructure.Documents;
using NervOS.Infrastructure.Persistence;
using NervOS.Infrastructure.Security;
using Xunit;

namespace NervOS.IntegrationTests;

[Collection("Windows lifecycle")]
public sealed partial class OrganizerTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-organizer-").FullName;
    private readonly ControlledCloud cloud = new();
    private readonly AgentEngine engine;
    private IToolManager Tools => engine.Tools;
    private string At(string name) => Path.Combine(root, name);

    public OrganizerTests()
    {
        new SqlitePreferences(root).Open();
        var documents = new LocalDocuments(root);
        engine = new AgentEngine(new WritingStore(root), new WindowsCredentials(root), cloud, documents: documents, organizer: documents);
        engine.Restore();
    }

    private string Fixture(string name, string text = "synthetic")
    {
        File.WriteAllText(At(name), text);
        return At(name);
    }

    public void Dispose()
    {
        Directory.Delete(root, true);
        Assert.Equal(0, cloud.Checks + cloud.Submissions);
    }

    [Fact]
    public void ExactBatchAndReviewedUndoPreserveOtherFiles()
    {
        var note = Fixture("agenda.txt");
        var photo = Fixture("Lake ①.JPG", "image fixture");
        var other = Fixture("unselected.txt");
        Directory.CreateDirectory(At("Pictures"));
        var input = new[] { note, photo };
        Assert.Equal(ToolOutcome.Pending, Tools.Organize(input).Outcome);
        var review = Tools.Pending!;
        input[0] = other;
        Assert.Contains(@"Documents\agenda.txt", review.Preview);
        Assert.Contains("Create folder   Documents", review.Preview);
        Assert.DoesNotContain("unselected", review.Preview);
        Assert.False(Directory.Exists(At("Documents")));
        Assert.Equal(ToolOutcome.Busy, Tools.Request(new(NervOS.Core.Agents.Template.Study), ToolRegistry.Statistics, "text").Outcome);
        var result = Tools.Decide(review.Id, true);
        Assert.True(result.Outcome == ToolOutcome.Completed, result.Output);
        Assert.Equal("synthetic", File.ReadAllText(At(@"Documents\agenda.txt")));
        Assert.Equal("image fixture", File.ReadAllText(At(@"Pictures\Lake ①.JPG")));
        Assert.False(File.Exists(note));
        Assert.True(File.Exists(other));
        Assert.Equal(ToolOutcome.Stale, Tools.Decide(review.Id, true).Outcome);
        Assert.True(Tools.CanUndo);
        Assert.Equal(ToolOutcome.Pending, Tools.RequestUndo().Outcome);
        Assert.Equal(ToolOutcome.Denied, Tools.Decide(Tools.Pending!.Id, false).Outcome);
        Assert.False(File.Exists(note));
        Assert.Equal(ToolOutcome.Pending, Tools.RequestUndo().Outcome);
        var undo = Tools.Decide(Tools.Pending!.Id, true);
        Assert.True(undo.Outcome == ToolOutcome.Completed, undo.Output);
        Assert.True(File.Exists(note) && File.Exists(photo));
        Assert.False(Tools.CanUndo);
        Assert.Empty(engine.History());
        Assert.All(Tools.Decisions, d => Assert.DoesNotContain("agenda", d.ToString()));
    }

    [Fact]
    public void DenialRevocationSleepAndBypassCannotMoveFiles()
    {
        var path = Fixture("a.pdf");
        var owner = ToolAgent.Organizer;
        const string id = ToolRegistry.Organize;
        Assert.False(Tools.SetPermission(owner, id, ToolPermission.Allowed));
        Assert.False(Tools.SetPermission(new(Template.Study), id, ToolPermission.Ask));
        Assert.Equal(ToolOutcome.Blocked, Tools.Request(owner, id, path).Outcome);
        Tools.Organize([path]);
        Assert.Equal(ToolOutcome.Denied, Tools.Decide(Tools.Pending!.Id, false).Outcome);
        Tools.Organize([path]);
        var request = Tools.Pending!;
        Assert.True(Tools.SetPermission(owner, id, ToolPermission.Denied));
        Assert.Equal(ToolOutcome.Blocked, Tools.Organize([path]).Outcome);
        Assert.True(Tools.SetPermission(owner, id, ToolPermission.Ask));
        Assert.Equal(ToolOutcome.Stale, Tools.Decide(request.Id, true).Outcome);
        Tools.Organize([path]);
        request = Tools.Pending!;
        engine.Tasks.Suspend();
        Assert.Equal(ToolOutcome.Stale, Tools.Decide(request.Id, true).Outcome);
        Assert.True(File.Exists(path));
        Assert.False(Directory.Exists(At("Documents")));
    }

    [Theory]
    [InlineData("edit")]
    [InlineData("replace")]
    [InlineData("conflict")]
    [InlineData("lock")]
    [InlineData("folder")]
    public void PreflightRejectsChangedBatchBeforeFirstMove(string kind)
    {
        var first = Fixture("first.txt");
        var last = Fixture("last.txt");
        if (kind == "conflict") Directory.CreateDirectory(At("Documents"));
        Tools.Organize([first, last]);
        if (kind == "edit") File.AppendAllText(last, " change");
        if (kind == "replace")
        {
            File.Move(last, At("saved.txt"));
            Fixture("last.txt");
        }
        if (kind == "conflict") Fixture(@"Documents\last.txt", "keep");
        if (kind == "folder") Directory.CreateDirectory(At("Documents"));
        using var hold = kind == "lock" ? File.Open(last, FileMode.Open, FileAccess.Read, FileShare.None) : null;
        Assert.Equal(ToolOutcome.Failed, Tools.Decide(Tools.Pending!.Id, true).Outcome);
        Assert.True(File.Exists(first) && File.Exists(last));
        if (kind == "conflict") Assert.Equal("keep", File.ReadAllText(At(@"Documents\last.txt")));
        Assert.Null(Tools.Pending);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool CreateHardLink(string link, string target, IntPtr reserved);

    [Fact]
    public void AliasesAndExistingTargetsAreRefusedAtPreview()
    {
        var file = Fixture("original.pdf");
        Assert.True(CreateHardLink(At("copy.pdf"), file, IntPtr.Zero));
        Assert.Throws<DocumentException>(() => Tools.Organize([At("copy.pdf")]));
        Directory.CreateDirectory(At("Pictures"));
        Fixture(@"Pictures\photo.png");
        Assert.Throws<DocumentException>(() => Tools.Organize([Fixture("photo.png")]));
        Assert.Throws<DocumentException>(() => Tools.Organize([Fixture("unsafe\u202e.txt")]));
        Assert.Null(Tools.Pending);
    }

    [Fact]
    public void InterruptedBatchExplainsWhatMovedAndRestoresOnlyThoseFiles()
    {
        var adapter = new LocalDocuments(root);
        Directory.CreateDirectory(At("Documents"));
        var first = Fixture("first.pdf");
        var second = Fixture("second.pdf");
        var plan = adapter.Prepare([first, second]);
        var report = plan.Apply(() => File.Exists(first));
        Assert.Equal(1, report.Moved);
        Assert.Contains(@"Moved   Documents\first.pdf", report.Message);
        Assert.Contains("Not moved   second.pdf", report.Message);
        Assert.True(File.Exists(second));
        Assert.NotNull(report.Undo);
        Assert.DoesNotContain("second.pdf", report.Undo.Preview);
        Assert.Equal(1, report.Undo.Apply(() => true).Moved);
        Assert.True(File.Exists(first));
    }

    [Fact]
    public void ScopeAndUndoRefuseUnexpectedFiles()
    {
        var path = Fixture("note.txt");
        Directory.CreateDirectory(At("other"));
        Assert.Throws<DocumentException>(() => Tools.Organize([path, Fixture(@"other\item.txt")]));
        Assert.Throws<DocumentException>(() => Tools.Organize([path, path]));
        Assert.Throws<DocumentException>(() => Tools.Organize([Fixture("program.exe")]));
        Assert.Throws<DocumentException>(() => Tools.Organize([At(@"..\outside.pdf")]));
        Assert.Equal(ToolOutcome.Blocked, Tools.Organize(Enumerable.Repeat(path, 26).ToArray()).Outcome);
        Assert.Null(Tools.Pending);
        Tools.Organize([path]);
        Assert.Equal(ToolOutcome.Completed, Tools.Decide(Tools.Pending!.Id, true).Outcome);
        Tools.RequestUndo();
        Fixture("note.txt", "new");
        Assert.Equal(ToolOutcome.Failed, Tools.Decide(Tools.Pending!.Id, true).Outcome);
        Assert.Equal("new", File.ReadAllText(path));
        Assert.Equal("synthetic", File.ReadAllText(At(@"Documents\note.txt")));
    }
}
