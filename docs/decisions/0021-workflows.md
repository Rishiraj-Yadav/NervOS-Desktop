# 0021 | Local change review and guided workflows

**Context.** The user requested E8 from the ecosystem plan. Decision 0011 provides three fixed steps and 0009 binds each local tool to a reviewed snapshot.

**Decision.** Use a local unified text diff as the first change-review integration. A built-in text agent can request one imported snapshot. After one approval, Core counts changed lines. File headers have no path authority. Only the user can transfer that copy to the editable task draft. Custom workflows accept two through five instructions from the user. Freeze a copy at preview, append the data treatment rule and require a new review ID and consent for every step. The existing sequential worker saves successful results. A failure or interruption ends progression.

**Alternatives.** A hosted pull request connector would need new credentials, network scope and repository consent. Persisting templates would retain possibly sensitive instructions. Neither is needed for this first local workflow.

**Consequences.** Up to five model requests may be billed. The model can see paths embedded in reviewed text. Task history stores generic step labels, while source names and outputs follow existing Results retention. No schema change, new dependency, executable tool, repository access, posting or unattended execution. Any future posting action needs a separate destination and exact-text preview and fresh approval.

**Checks.** [E8-01–05](../testing.md#e8-guided-workflows). Extends 0009 and 0011. No superseded decisions.
