using System.IO.MemoryMappedFiles;
using System.Text;
using NervOS.Application.Engine;
using NervOS.Desktop.Shell;
using NervOS.Infrastructure;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed partial class QueueTests
{
    private sealed class Listings(params string[] messages) : ILocalRegistrations
    {
        public int Reads;
        public IEnumerable<string> ReadSlots() { Reads++; return messages; }
    }

    [Fact]
    public void DiscoveryRejectsAmbiguousOrUnsupportedRegistrations()
    {
        var address = new Peer().Address;
        var source = new Listings($"2|Wrong version|{address}", $"1|Hidden\u202e|{address}",
            "1|Tool|http://127.0.0.1:7000/mcp", "1|Model|http://127.0.0.1:11434",
            $"1|Remote|{address.Replace("127.0.0.1", "127.0.0.2")}", $"1|Valid|{address}|command",
            $"1|Only valid|{address}");
        Assert.Empty(LocalDiscovery.Refresh(source, true));
        Assert.Equal(0, source.Reads);
        Assert.Equal("Only valid", Assert.Single(LocalDiscovery.Refresh(source, false)).Name);
        Assert.Empty(LocalDiscovery.Refresh(new Listings($"1|First|{address}", $"1|Other|{address}"), false));
    }

    [Fact]
    public void DiscoveryReadsOnlyLiveBoundedSlots()
    {
        var prefix = @"Local\NervOS.Tests." + Guid.NewGuid() + ".";
        var source = new LocalRegistrations(prefix);
        using (var slot = MemoryMappedFile.CreateNew(prefix + "0", 512))
        using (var writer = slot.CreateViewStream())
        {
            writer.Write(Encoding.UTF8.GetBytes("1|Example|" + new Peer().Address));
            Assert.Single(LocalDiscovery.Refresh(source, false));
            writer.Position = 511;
            writer.WriteByte(1);
            Assert.Empty(LocalDiscovery.Refresh(source, false));
        }
        Assert.Empty(LocalDiscovery.Refresh(source, false));
    }

    [Fact]
    public async Task DiscoveryDoesNotGrantContactAndRejectsStaleNames()
    {
        var peer = new Peer();
        var source = new Listings("1|Listed name|" + peer.Address);
        var engine = Linked(peer);
        var vm = new WritingViewModel(engine, registrations: source);
        await vm.InitializeAsync();
        Assert.Equal(0, source.Reads);
        vm.FindApps();
        var old = Assert.Single(vm.NearbyApps);
        vm.FindApps();
        Assert.False(vm.ChooseListing(old));
        Assert.True(vm.ChooseListing(Assert.Single(vm.NearbyApps)));
        Assert.Equal(peer.Address, vm.AppAddress);
        Assert.Equal(0, peer.Opens);
        Assert.Null(engine.Companion.Prepare("no grant"));
        await vm.TestAppAsync();
        Assert.False(vm.Pairing);
        Assert.Contains("name changed", vm.AppMessage);
        Assert.Equal(0, peer.Submissions);
        vm.FindApps();
        await vm.TogglePrivacyAsync();
        vm.FindApps();
        Assert.Empty(vm.NearbyApps);
        Assert.Equal(3, source.Reads);
        Assert.Empty(vm.AppAddress);
    }
}
