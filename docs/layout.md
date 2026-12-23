# Repository map

The first tree exists in Phase 2. The second describes planned ownership. Add source folders with the first real file in each. Empty feature directories would give a false impression of delivered features.

~~~text
NervOS-2.0/
  README.md  AGENTS.md  MVP-PLAN.md
  .gitignore  .gitattributes
  .codex/
    config.toml
    agents/
      architecture-reviewer.toml  desktop-reviewer.toml
      security-reviewer.toml      test-reviewer.toml
  .agents/skills/
    nervos-feature/   nervos-review/   nervos-test/   nervos-release/
      (each contains SKILL.md and agents/openai.yaml)
  docs/
    status.md  roadmap.md  layout.md  architecture.md
    development.md  codex.md  database.md  providers.md
    security.md  ux.md  testing.md  release.md
    decisions/
      README.md  0001-platform.md  0002-execution.md  0003-data.md
    milestones/
      M1.md  M2.md  M3.md  M4.md  M5.md  M6.md
~~~

## Planned solution

~~~text
NervOS-2.0/
  NervOS.Desktop.slnx
  Directory.Build.props             shared compiler rules
  Directory.Packages.props          central package versions
  .editorconfig                     formatting and diagnostics
  src/
    NervOS.Core/                    net10.0
      Agents/  Tasks/  Policies/
    NervOS.Application/             net10.0
      Engine/                       agent, model and task managers, native host, lifecycle events
      Settings/                     appearance preferences
      Ports/                        storage, dispatch, extraction, credential interfaces
    NervOS.Infrastructure/          net10.0-windows
      Persistence/                  EF Core mappings, DbContext, migrations
      Providers/                    OpenAI, Gemini and loopback Ollama adapters
      Documents/                    bounded local text extraction and export
      Security/                     Windows user protection
      Diagnostics/                  allowed metadata only
    NervOS.Desktop/                 net10.0-windows, WPF WinExe
      App.xaml  App.xaml.cs         startup, dependency wiring and shutdown
      Shell/                        main window, navigation, single instance
      Features/
        Onboarding/  Home/  Agents/  NewTask/  Activity/  Results/  Settings/
      Shared/                       shared controls, styles and themes
      WindowsIntegration/           tray, notifications, activation, pickers
      Assets/                       icons and synthetic demo content
  tests/
    NervOS.UnitTests/               core rules and use cases with fakes
    NervOS.IntegrationTests/        temporary SQLite, providers and Windows adapters
    NervOS.DesktopTests/            Windows UI journeys when automation is introduced
  installer/
    NervOS.iss                      planned Inno Setup entry
  artifacts/                        ignored build, publish and installer outputs
~~~

Every project uses a matching .csproj name. Keep view, code-behind and view model together by feature. Code-behind handles view concerns such as focus and drag/drop. Keep business rules testable outside WPF. Create test fixtures in the consuming test project. Add a shared fixture project only if duplication warrants it.

Phase 3 initializes the four production projects, UnitTests and IntegrationTests. DesktopTests and installer assets arrive with their first executable checks. Never commit .vs, outputs, developer data, signing material or installer caches. See [storage](database.md) for the separate runtime data tree.

## E4 Python integration

[`sdk/python`](../sdk/python/README.md) contains the installable package, protocol checker, standalone example and Python tests. The opt-in PythonSdkTests.cs journey is the only Desktop integration test that starts the example. Normal builds do not need Python.

## E5 local discovery

See [local discovery](local-discovery.md). LocalDiscovery in Application consumes ILocalRegistrations. Infrastructure implements Windows read-only slots. ConnectedApp handles selection. SDK discovery and adapters live under `sdk/python/nervos_agent`. The optional HTTPS handler and tests live under `sdk/javascript`. No SDK ships inside the WPF process.

## E6 agent packages

Core/Agents/AgentPackage defines the manifest. Application/Engine/AgentManager handles installation. Application/Ports/IPackageFiles is implemented by Infrastructure/Documents/PackageFiles. Desktop/Shell/Packages handles review and sharing. See [the sample](../samples/reading-notes.nervos), [package tests](../tests/NervOS.IntegrationTests/PackageTests.cs) and [migration tests](../tests/NervOS.IntegrationTests/PreferencesTests.cs).

## E7 template catalog

[Packaged templates](../src/NervOS.Application/Catalog) are named embedded resources. Application/Engine/TemplateCatalog reads them. Core/Agents/PackageChange calculates update defaults and permission differences. AgentManager coordinates installation, update, rollback and ITemplateStore. WritingStore persists the definitions. Desktop/Shell/TemplateLibrary and MainWindow expose the [user flow](catalog.md).

## E8 guided workflows

Core owns Agents/PatchSummary and StepPlan. Application uses ToolManager, IDocuments and StepRunner. Infrastructure implements ReadPatch in LocalDocuments. Desktop uses Shell/Workflows, GuidedRun and the existing task and Approval Center panels. See [WorkflowTests](../tests/NervOS.IntegrationTests/WorkflowTests.cs).

## E9 remote agents

Core CompanionAddress validates the distinct remote format. CompanionGateway in Application controls approval, expiry and revocation. Infrastructure CompanionClient owns the pinned TLS transport. Desktop ConnectedApp and MonitorViewModel show remote identity, scope and cost boundaries. See [RemoteAgentTests](../tests/NervOS.IntegrationTests/RemoteAgentTests.cs) and the loopback-only fixture.

## E10 plugins

Core GmailSearch defines query limits. Application PluginManager and IGmail govern connection lifetime and access. Infrastructure GoogleSignIn and GmailClient own browser OAuth, protected storage and bounded Gmail requests. Desktop Shell/Plugins and MainWindow provide the sixth tab. See PluginTests and GmailTests.
