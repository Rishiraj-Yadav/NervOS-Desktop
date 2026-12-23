# 0013 | AI Agent Task Manager and usage controls

**Context.** The user requested agent management, resource monitoring and spending controls before further integration work. The desktop has one sequential model worker, user-approved tools and no independently hosted agents.

**Decision.** Add Task Manager, profile, chat and System Monitor to the existing WPF navigation. Use stable profile IDs and built-in template names. File Organizer has tool decisions instead of model tasks. MCP connections supply tools only. Show machine CPU, physical memory and busiest GPU engine when Windows exposes valid samples. Do not infer remote, shared or per-agent utilization. Use the Windows full-screen Direct3D notification state and AC status for optional queue holds. No process inventory or window titles are needed.

Keep concurrency at one. Let users reduce the four active slots, set a cancellation deadline, cap daily model dispatches and gate cloud dispatch on daily and monthly estimates. Skip held agents in FIFO order among eligible tasks. Recheck authority after waiting. A running provider must return before the worker advances. A timeout cannot retract a request.

Migration 20261220150819_AgentUsage adds settings and local daily aggregates. Record an attempt with unknown counts as the task enters Running. Fill only reported counts on completion. Capture the rate pair at dispatch. If a relevant cloud cost is unknown, an enabled budget blocks further cloud requests for that period. A local model has no cloud charge. Estimated allowance uses UTF-8 bytes of instructions and input plus 256 for framing and the output token limit. This is a planning estimate and may differ from a provider invoice.

**Alternatives and consequences.** Deriving totals from visible history would let deletion reset budgets. Live price and invoice lookups would introduce new network and credential requirements. Instead, rates are user-entered USD per million tokens, shared across cloud models. Historical estimates stay fixed. The local clock determines day and month. Changing the clock or editing local storage can affect enforcement. Controls are personal guardrails. Older clients reject the new schema. No additional package or background service.

**Evidence.** TM-01 through TM-06 in [testing](../testing.md). This extends queue selection for explicitly held work. No prior decision is superseded.
