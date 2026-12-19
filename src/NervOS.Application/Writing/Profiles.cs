using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Writing;

public sealed partial class WritingSession
{
    private CancellationTokenSource? testing;
    private Guid localRevision;
    private long discovery;

    public bool LocalOnly { get; private set; }
    public IReadOnlyList<Destination> LocalModels { get; private set; } = [];
    public IReadOnlyList<AgentProfile> Profiles { get; private set; } = [];

    public Failure SetLocalOnly(bool enabled)
    {
        lock (gate)
        {
            ++change;
            pending = null;
            if (enabled)
            {
                LocalOnly = true;
                Connected = false;
                testing?.Cancel();
                RevokeWhere(w => !w.Review.Connection.Target.Local);
            }
            // If saving fails, the current session remains restricted.
            store.SetLocalOnly(enabled);
            LocalOnly = enabled;
            return RestoreCloudAccess();
        }
    }

    public async Task<Failure> DiscoverAsync(CancellationToken token)
    {
        long attempt;
        lock (gate)
        {
            attempt = ++discovery;
            pending = null;
            LocalModels = [];
        }
        if (local == null) return Failure.LocalUnavailable;
        var catalog = await local.DiscoverAsync(token).ConfigureAwait(false);
        lock (gate)
        {
            if (attempt != discovery || token.IsCancellationRequested) return Failure.Cancelled;
            if (catalog.Failure != Failure.None) return catalog.Failure;
            LocalModels = catalog.Models.Where(m => m.Local && m.IsSupported).Distinct().ToList().AsReadOnly();
            localRevision = Guid.NewGuid();
            return LocalModels.Count == 0 ? Failure.NoModels : Failure.None;
        }
    }

    public bool CanUse(Destination target) => target.Local
        ? LocalModels.Contains(target)
        : !LocalOnly && Connected && Connection?.Target == target;

    public AgentProfile SaveProfile(AgentProfile? original, string name, string description, string instructions, Destination target, bool allowDocuments = false)
    {
        lock (gate)
        {
            var error = AgentProfile.Validate(name, description, instructions, target);
            if (error != null) throw new ArgumentException(error);
            if (Profiles.Any(a => a.Id != original?.Id && a.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("An assistant already uses that name.");
            if (target.Local && target != original?.Target && !LocalModels.Contains(target))
                throw new ArgumentException("Check Ollama and choose an installed local model.");
            if (original != null && !Profiles.Contains(original)) throw new StorageException();

            var now = DateTime.UtcNow;
            var saved = new AgentProfile(original?.Id ?? Guid.NewGuid(), name.Trim(), description.Trim(),
                instructions, target, original?.Enabled ?? true, (original?.Version ?? 0) + 1,
                original?.CreatedUtc ?? now, now, allowDocuments);
            store.SaveProfile(saved);
            ReloadProfiles();
            return saved;
        }
    }

    public void SetEnabled(AgentProfile agent, bool enabled)
    {
        lock (gate)
        {
            if (!Profiles.Contains(agent)) throw new StorageException();
            if (!enabled) Revoke(agent.Id);
            store.SaveProfile(agent with { Enabled = enabled, Version = agent.Version + 1, UpdatedUtc = DateTime.UtcNow });
            ReloadProfiles();
        }
    }

    public void Remove(AgentProfile agent)
    {
        lock (gate)
        {
            Revoke(agent.Id);
            store.RemoveProfile(agent.Id, agent.Version);
            ReloadProfiles();
        }
    }

    private void ReloadProfiles()
    {
        pending = null;
        Profiles = store.Profiles().AsReadOnly();
    }

    private void Revoke(Guid id)
    {
        if (pending?.Agent?.Id == id) pending = null;
        RevokeWhere(w => w.Review.Agent?.Id == id);
    }
}
