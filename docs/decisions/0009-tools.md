# 0009 | Local tools and approval

**Context.** Phase 13 adds a user-operated tool registry, permission manager and Approval Center within the desktop engine. A model response remains inert. A tool decision cannot authorize a model submission.

**Decision.** Ship a closed [registry](../../src/NervOS.Core/Agents/ToolRegistry.cs). The [tool manager](../../src/NervOS.Application/Engine/ToolManager.cs) resolves a built-in template or a current enabled profile ID and version. It checks document access and the tool-specific session setting before import. Every supported operation defaults to asking. Only text statistics and file details support a session allowance. An unknown operation or invalid subject fails closed.

The user chooses a single input. Local import runs outside the engine gate. File details read only name, extension and size. Text extraction uses the existing bounded parser before approval so the user can examine the exact snapshot. Recheck the revision after import. Keep at most one pending approval per engine. A decision takes its ID and a yes or no, with no replacement arguments. Check current authority and consume the request under the engine gate. Run only a bounded in-memory projection there. No file is reopened at approval.

**Alternatives.** Reopening the path would permit content substitution. Saving standing allowances in SQLite would outlive the session and need a migration. A second execution queue adds no benefit for these bounded operations.

**Consequences.** Profile changes retire that version’s permissions. A changed permission revokes its pending request. Suspend and shutdown clear all settings and pending authority. The most recent 20 outcomes retain time, agent key, tool ID and outcome in memory. Displayed output is transient. Tool requests never enter model history or Results. There are no directory scans, file mutations, commands, externally supplied implementations, provider calls or scheduled actions.

**Checks.** See [Phase 13 checks](../testing.md#phase-13-tool-checks). Extends decisions 0006 and 0008. No prior decision is superseded.
