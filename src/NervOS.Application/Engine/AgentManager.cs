using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Application.Engine;

internal sealed class AgentManager(ExecutionState state, IWritingStore store, IModelManager models,
    Action<Guid> revoke) : IAgentManager
{
    public IReadOnlyList<AgentProfile> Profiles { get; private set; } = [];

    public AgentProfile SaveProfile(AgentProfile? original, string name, string description, string instructions, Destination target, bool allowDocuments = false, AgentOptions? options = null) =>
        Save(original, name, description, instructions, target, allowDocuments, options, original?.Package);

    public AgentProfile Install(AgentPackage package, bool reviewed, string name, string description, string instructions,
        Destination target, bool documents, AgentOptions options)
    {
        if (!reviewed || package == null) throw new PackageException("Review the instructions and access before installing.");
        return Save(null, name, description, instructions, target, documents, options, package);
    }

    public IReadOnlyList<CatalogItem> Catalog { get; private set; } = TemplateCatalog.Bundled;

    internal void LoadCatalog()
    {
        var local = (store as ITemplateStore)?.Templates() ?? [];
        Catalog = TemplateCatalog.Bundled.Concat(local.Select(package => new CatalogItem("Saved", package, false)))
            .ToList().AsReadOnly();
    }

    public IReadOnlyList<string> Dependents(AgentPackage package)
    {
        lock (state.Gate)
            return Profiles.Where(p => p.Package == package || p.Previous?.Package == package).Select(p => p.Name).ToArray();
    }

    public void KeepTemplate(AgentProfile profile)
    {
        lock (state.Gate)
        {
            if (!Profiles.Contains(profile) || profile.Package is not { } package || store is not ITemplateStore library)
                throw new PackageException("Reopen this installed agent and try again.");
            if (Catalog.Any(item => item.Package == package)) throw new PackageException("Already in the library.");
            CheckIdentity(package);
            library.AddTemplate(package);
            LoadCatalog();
        }
    }

    public void RemoveTemplate(AgentPackage package)
    {
        lock (state.Gate)
        {
            if (!Catalog.Any(item => !item.Bundled && item.Package == package) || store is not ITemplateStore library)
                throw new PackageException("Only saved templates can be removed.");
            if (Dependents(package).Count != 0)
                throw new PackageException("An installed agent still uses this version or needs it for rollback.");
            library.RemoveTemplate(package);
            LoadCatalog();
        }
    }

    private void CheckIdentity(AgentPackage package)
    {
        var definitions = Profiles.SelectMany(p => new[] { p.Package, p.Previous?.Package })
            .Concat(Catalog.Select(item => item.Package));
        if (definitions.Any(prior => prior != null && PackageChange.SameFamily(package, prior) &&
            prior.Version == package.Version && prior != package))
            throw new PackageException("A different template already uses this publisher, ID and version. Ask for a new version.");
    }

    public AgentProfile ApplyChange(PackageChange change, bool reviewed, string name, string description, string instructions,
        Destination target, bool documents, AgentOptions options)
    {
        if (!reviewed) throw new PackageException("Review the new instructions and access before applying this change.");
        change.Validate();
        return Save(change.Original, name, description, instructions, target, documents, options, change.Candidate, change);
    }

    private AgentProfile Save(AgentProfile? original, string name, string description, string instructions, Destination target,
        bool allowDocuments, AgentOptions? options, AgentPackage? package, PackageChange? change = null)
    {
        lock (state.Gate)
        {
            var error = AgentProfile.Validate(name, description, instructions, target);
            if (error != null) throw new ArgumentException(error);
            if (Profiles.Any(a => a.Id != original?.Id && a.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("An assistant already uses that name.");
            if (target.Local && target != original?.Target && !models.LocalModels.Contains(target))
                throw new ArgumentException("Check Ollama and choose an installed local model.");
            if (original != null && !Profiles.Contains(original)) throw new StorageException();

            var settings = options ?? original?.Options ?? default;
            if (!settings.Valid) throw new ArgumentException("Check the icon, tools and limits in Advanced.");
            if (package != null)
            {
                package.Validate();
                if (!package.Permits(allowDocuments, settings))
                    throw new PackageException("Choose only access listed by this package.");
                if ((change != null || original == null) && models.LocalOnly && !target.Local)
                    throw new PackageException("Choose a local model while local-only mode is on.");
                if (change != null || original == null) CheckIdentity(package);
            }
            var previous = change == null ? original?.Previous : change.Rollback ? null :
                new PackageBackup(change.Original.Package!, change.Original.Description, change.Original.Instructions);
            var now = DateTime.UtcNow;
            var saved = new AgentProfile(original?.Id ?? Guid.NewGuid(), name.Trim(), description.Trim(),
                instructions, target, original?.Enabled ?? true, (original?.Version ?? 0) + 1,
                original?.CreatedUtc ?? now, now, allowDocuments, settings, package, previous);
            store.SaveProfile(saved);
            ReloadProfiles();
            return saved;
        }
    }

    public void SetEnabled(AgentProfile agent, bool enabled)
    {
        lock (state.Gate)
        {
            if (!Profiles.Contains(agent)) throw new StorageException();
            if (!enabled) revoke(agent.Id);
            store.SaveProfile(agent with { Enabled = enabled, Version = agent.Version + 1, UpdatedUtc = DateTime.UtcNow });
            ReloadProfiles();
        }
    }

    public void Remove(AgentProfile agent)
    {
        lock (state.Gate)
        {
            if (!Profiles.Contains(agent)) throw new StorageException();
            revoke(agent.Id);
            store.RemoveProfile(agent.Id, agent.Version);
            ReloadProfiles();
        }
    }

    internal void ReloadProfiles()
    {
        state.Pending = null;
        Profiles = store.Profiles().AsReadOnly();
        state.RevalidateTools(false);
    }
}
