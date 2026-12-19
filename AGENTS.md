# NervOS Desktop contributor instructions

This repository owns the Windows 11 x64 desktop MVP. The existing self-hosted project is separate. Do not inherit its web stack, migrations, milestone names or deployment assumptions.

## Start here

1. Read [status](docs/status.md) for delivered behavior and [MVP scope](MVP-PLAN.md) for approved requirements. A plan never proves that something shipped.
2. Locate the requested phase in [roadmap](docs/roadmap.md). Follow its milestone brief and test IDs. [Development](docs/development.md) distinguishes planned commands from verified ones.
3. For changes to boundaries read [architecture](docs/architecture.md), [layout](docs/layout.md) and [decisions](docs/decisions/README.md). For flows read [UX](docs/ux.md). Check [data](docs/database.md) and [security](docs/security.md) before touching input, network, credentials or diagnostics.
4. Inspect actual files. If requirements conflict, describe the conflict and seek a decision on the affected behavior. Do not invent missing status, sources, projects or commands.

## Working rules

- Keep one WPF process, MVVM, one sequential worker, SQLite and per-user data. No separate server, service, agent marketplace, executable plugins or unattended scheduling.
- Keep rules in Core, use cases in Application, adapters in Infrastructure and Windows UI in Desktop. Wire implementations at startup. No provider, SQL or permission logic in views.
- State a plan for significant changes. Work on the requested slice. Record boundary changes as decisions. Never implement additional milestones just because they are documented.
- Each task has one reviewed immutable input and at most one model submission. Recheck consent and connection identity before dispatch. Never retry uncertain outcomes or route local requests to cloud.
- Do not read secrets, private inputs, real user data, credential stores or local environment files. Never log payloads, keys, paths or model output. Use isolated storage and fake providers. Real provider tests require explicit authorization.
- Preserve user changes. Do not commit, push, sign, publish, install system software or run destructive installer checks without authorization. Only delegate on request.

## Finish with evidence

Use [testing](docs/testing.md) to select checks. Add regressions for changed behavior. Report actual commands, failures and skips. Keep documentation and [status](docs/status.md) accurate in the same change. Only mark milestones complete when every gate has evidence. Use [release](docs/release.md) for packaging.

See [Codex setup](docs/codex.md) for roles and skills. Keep planning work documentation-only until the user requests scaffolding.
