# Core Integration Guide

> ملخص بالعربي: إزاي تضيف محاكي جديد للبرنامج. محوّل واحد + تسجيل + اختبارات، ومن غير أي لمس للواجهة.

## 1. What an adapter is

An adapter is the only code allowed to know how one engine works. It implements
`ICoreAdapter` (`ZamanGames.Core.Contracts`, contract version `1.0`) and lives in
`src/ZamanGames.Emulation.Adapters/<EngineName>/`.

```csharp
public sealed class ExampleAdapter : ICoreAdapter
{
    public CoreDescriptor Descriptor { get; } = new(
        CoreId: "example",
        DisplayName: "Example Engine",
        Version: "1.0.0",
        Kind: CoreIntegrationKind.ProcessAdapter,
        SystemIds: new[] { "ps1" },
        FileExtensions: new[] { ".chd", ".cue" },
        LicenseName: "GPL-2.0",
        SourceUrl: "https://example.invalid/engine");

    public Task<CoreHealth> CheckHealthAsync(CancellationToken ct = default) { ... }
    public Task<ILaunchSession> LaunchAsync(LaunchRequest request, CancellationToken ct = default) { ... }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
```

## 2. Non-negotiable rules

1. `LaunchAsync` returns a session; `LaunchState.Running` is set only when the engine
   itself confirms it is running (a started process is not a running game).
2. Every failure maps to a `LaunchFailure` value and carries a corrective detail. No
   free-text-only errors, no empty catch blocks.
3. The adapter never writes into the install directory of another component, never
   downloads anything by itself (downloads go through the Downloads and Components screen),
   and never touches files outside the paths in `LaunchRequest`.
4. Saves and states are written under `SaveDirectory` and `StateDirectory` only.
5. Health checks are cheap, side-effect free, and safe to run from the Core Manager screen.
6. The adapter reports its license and source URL in the descriptor. An engine without a
   verified license does not get an adapter.
7. No adapter is added without tests: healthy path, unhealthy path, missing dependency path,
   and unexpected-exit path.

## 3. Integration kinds, in practice

| Kind | Adapter shape | Example use |
|---|---|---|
| `ProcessAdapter` | Start the engine executable with the game path and the profile's arguments, supervise the process, map exit codes | Engines that are full applications |
| `LibretroNative` | Ask the Zaman native host to load a core, stream video and audio, route input, save state | libretro cores |
| `InProcessManaged` | Managed implementation inside Zaman Core | Original ZamanGames components |
| `TestAdapter` | Simulated session | Development and CI only, always labelled |

A new integration kind requires a contract version bump and a migration note.

## 4. Registering an adapter

Adapters are registered with `ICoreRegistry.Register`. Selection is by system id and health,
and `TestAdapter` entries always sort last. Per-game mapping overrides the default for one
game through `GameEngineMappings`.

## 5. Checklist before an engine is called Supported

- [ ] License verified and recorded in `THIRD_PARTY_LICENSES.md`
- [ ] Redistribution reviewed: may the build be packaged, and what source offer is required?
- [ ] Windows compatibility and dependencies confirmed
- [ ] Adapter implemented, health check meaningful
- [ ] Real game launched on real Windows through the pipeline
- [ ] Save and state paths verified
- [ ] Controller input verified where the engine supports it
- [ ] Failure paths tested (missing file, missing firmware, engine crash)
- [ ] `EMULATOR_INTEGRATION.md` updated with the real status
