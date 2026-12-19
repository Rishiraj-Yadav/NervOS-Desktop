# Codex project setup

Open **NervOS-2.0** as a separate project and start a new thread there. Check the workspace path first. The current self-hosting chat may retain its own instructions. Git is local to this directory. No remote or account setup is required for the documentation.

## How context is loaded

- [Root instructions](../AGENTS.md) identify the reading order. Codex checks applicable instruction files from the repository root toward the working directory. Keep shared invariants here. Add nested instructions only for real exceptions.
- [Project settings](../.codex/config.toml) limit the depth of requested reviews to one. The user's model, permissions and approval settings remain inherited. Project configuration requires a trusted workspace. Do not change global configuration to compensate for a missing role.
- The documentation map is in the [README](../README.md). Ask Codex to read relevant documents. Arbitrary Markdown files are not guaranteed to be loaded automatically.
- The four reviewer files specify review-only behavior through instructions. They inherit the parent permissions. They provide no independent operating-system security boundary. Use them only when delegation is requested and available.

| Reviewer | Review question |
|---|---|
| [architecture-reviewer](../.codex/agents/architecture-reviewer.toml) | Does the change preserve dependency and execution boundaries? |
| [desktop-reviewer](../.codex/agents/desktop-reviewer.toml) | Can a user complete and recover from the flow with keyboard or mouse? |
| [security-reviewer](../.codex/agents/security-reviewer.toml) | Where can content leave the device or authority outlive consent? |
| [test-reviewer](../.codex/agents/test-reviewer.toml) | Which acceptance claim lacks evidence? |

## Repository skills

| Invocation | Use |
|---|---|
| [$nervos-feature](../.agents/skills/nervos-feature/SKILL.md) | Deliver an authorized feature with its acceptance evidence |
| [$nervos-review](../.agents/skills/nervos-review/SKILL.md) | Review boundaries, privacy and failure cases |
| [$nervos-test](../.agents/skills/nervos-test/SKILL.md) | Select isolated tests for a change |
| [$nervos-release](../.agents/skills/nervos-release/SKILL.md) | Assess a candidate without publishing |

## First-session check

> Read AGENTS.md, docs/status.md and MVP-PLAN.md. State the current phase, next permitted scope, three execution invariants and checks still pending. Do not edit files.

The answer should distinguish approved plans from implemented features. Check skill availability in a fresh session. If a role is unavailable, review the project root, trust state and client support. An ordinary review can still use the named document as a checklist. Do not claim a role ran without evidence.

When ready to initialize, a separate request could be “Start Phase 3 as described in docs/development.md. Verify the solution, document results and stop before M1.”

References: [instruction discovery](https://developers.openai.com/codex/guides/agents-md/), [configuration](https://developers.openai.com/codex/config-basic/), [skills](https://developers.openai.com/codex/skills/) and [custom agents](https://learn.chatgpt.com/docs/agent-configuration/subagents.md).
