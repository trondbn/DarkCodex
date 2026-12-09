# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

**DarkCodex** is a Unity Mod Manager (UMM) mod for *Pathfinder: Wrath of the Righteous* by Truinto. It adds feats, spells, mythic abilities, "limitless" resources and many fixes. Each feature can be toggled in the mod menu.

The repo also holds **CodexLib**, a shared library that DarkCodex and other mods use, for example KineticistElementsExpanded (`../KineticistExpandedElements`). CodexLib provides:
- blueprint creation helpers (`Helper`)
- custom components and patches
- the GUID registry
- `KineticistTree`, the shared registry of kineticist elements

There are no automated tests. The only way to verify a change is to build it, deploy it and load the game.

## Layout

- `DarkCodex/`: the mod itself (`DarkCodex.csproj`, `info.json`, `changelog.md`, `Settings/`).
- `CodexLib/`: the shared library. The committed `CodexLib/CodexLib.dll` and `CodexLib.xml` are the **merged, published build**. Other mods download them straight from GitHub master (see `CodexLib/update_codexlib.bat`). Committing a rebuilt DLL therefore ships it to every downstream mod.
- `@Shared/`: a git submodule (Truinto/Shared). It holds:
  - `Directory.Build.props.shared`, which defines the NuGet build tasks (versioning, ILRepack, publicizer, zip)
  - the `UnityMod` helper library, both as source and as a prebuilt `UnityMod.dll`
  - shared source files linked into DarkCodex
- `BlueprintLoader/` and `LocalizationApp/`: side projects, not in `DarkCodex.sln`.
- `publish/DarkCodex.zip`: the release zip that Release builds write.

## Build

Paths come from `Directory.Build.props`. It imports:
1. `@Shared/Directory.Build.props.shared`
2. `Directory.Build.props.default` (`ProgramFolder`, `GameManaged`, `ModFolder`)
3. `Directory.Build.props.user` if it exists (gitignored via `*.user`)

Override machine paths in the `.user` file. `GameManaged` must point at the game's `Wrath_Data/Managed`.

```sh
dotnet build DarkCodex.sln                             # Debug: builds CodexLib, then DarkCodex, and deploys
dotnet build DarkCodex/DarkCodex.csproj                # DarkCodex only, against the committed CodexLib.dll
dotnet build DarkCodex/DarkCodex.csproj -c Release     # also writes publish/DarkCodex.zip
```

- `Directory.Build.props` falls back to the repo root when `$(SolutionDir)` isn't set, so a single csproj builds on its own.
- **DarkCodex compiles against `$(SolutionDir)CodexLib\CodexLib.dll`, not against the CodexLib source.** A CodexLib change only reaches DarkCodex after CodexLib has been rebuilt; the `.sln` build does that first.
- `@Shared/UnityMod` is in the solution for browsing, but **it isn't built**: the solution has no `Build.0` entries for it. CodexLib and DarkCodex use the prebuilt `@Shared/UnityMod.dll` from the submodule. Rebuilding UnityMod would overwrite that DLL inside the submodule.
- UnityMod's references normally come from `@Shared/non-public/lib/`, which isn't part of the submodule. When that folder is missing, `Directory.Build.props` points `$(Lib)` at `$(GameManaged)/`, so UnityMod still builds if you build it explicitly.
- Harmony is pinned to `Lib.Harmony` 2.0.4 on purpose, because newer versions broke in game (see changelog 1.9.3–1.9.5). Keep the game-facing pins.
- **Assembly publicizing** happens at build time (`Publicize="true"` on the `Assembly-CSharp` and `Owlcat.Runtime.UI` references, via BepInEx.AssemblyPublicizer). There's no separate `lib/` step.
- **Building has side effects on tracked files. Check `git status` afterwards:**
  - The `Versioning` target reads the top `## [x.y.z]` heading of `changelog.md` and writes that version into the csproj and `info.json` (and into `Settings/Repository.json` for DarkCodex). CodexLib's version **auto-increments** on every CodexLib build (that includes every `.sln` build). This is the original author's publishing flow: revert `CodexLib/CodexLib.csproj`, `CodexLib.dll` and `CodexLib.xml` unless you mean to publish a new CodexLib.
  - DarkCodex's `PostBuild` copies `blueprints.txt`, `blueprints_dynamic.txt`, `enGB.json`, `enchantenGB.json` and the zhCN files from `$(ModFolder)/DarkCodex/` **back into** `DarkCodex/Settings/`. A build against a stale or test mod folder can overwrite the committed versions, even if only with line-ending churn. Revert anything you didn't mean to change.
  - DarkCodex's `PostBuild` also downloads the zhCN translations from GitHub (`GitRemoteTask`, at most twice a day). It then copies the build output plus `CodexLib.dll` into `$(ModFolder)/DarkCodex/`.
  - CodexLib's `PostBuild` ILRepack-merges `UnityMod.dll` into `CodexLib.dll` and copies the result (with its XML docs) into `CodexLib/`, overwriting the committed published DLL.
- About 60 nullable and other warnings are normal.

### Releasing

Add a new `## [x.y.z]` entry at the top of `DarkCodex/changelog.md`. The version is taken from there; don't hand-edit `info.json` or the csproj `<Version>`. Commits by the original author are titled `[x.y.z] - <changelog lines>`.

## Architecture

**Entry and load sequence** ([Main.cs](DarkCodex/Main.cs)):
- The class is `Shared.Main`, a partial class shared with `@Shared` code. UMM's entry point is `Shared.Main.Load`.
- `OnLoad` runs CodexLib's `MasterPatch` early and registers the save-extension patch.
- Content is created from two Harmony postfixes on `StartGameLoader.LoadAllJson`:
  1. `OnBlueprintsLoaded` (`Priority.Normal`) creates most content. Mods that need to run first use `Priority.First`. KineticistElementsExpanded does this to fill `KineticistTree` before DarkCodex snapshots it.
  2. `OnBlueprintsLoadedLast` (`Priority.Last - 5`) runs late integration, for example `Kineticist.CreateExpandedElement` and the unlocks. It also sorts the patch list for the GUI. In DEBUG builds it exports content and strings and validates `KineticistTree`.
- Each step is wrapped:
  - `LoadSafe(Class.Method)` for blueprint creation
  - `PatchSafe(typeof(Patch_X))` for Harmony patch classes
  - `SubscribeSafe(typeof(Event_X))` for event subscribers

  Each wrapper checks the user's settings first, so a disabled feature is skipped. It then catches and logs exceptions, so one failure doesn't abort the rest. **A new feature must be registered here, or it never runs.**

**Feature metadata:**
- Every feature method or patch class carries `[PatchInfo(Severity, DisplayName, Description, Homebrew, Priority)]` ([PatchInfoAttribute.cs](DarkCodex/PatchInfoAttribute.cs)). This drives the settings GUI and the enable/disable checks.
- `Severity` flags:
  - `Create`: adds blueprints, so saves depend on it and it can't be disabled mid-playthrough
  - `Fix` and `Extend`: low-risk changes
  - `Harmony`: patch-only
  - `Event`: event subscriber
  - modifiers: `WIP`, `Faulty`, `Hidden`, `DefaultOff`
- Settings are disabled by name: `Class.Method` for `LoadSafe`, `Patch.<TypeName>` for patches and events.

**Content files:**
- `DarkCodex/*.cs` are static classes grouped by theme: `Kineticist`, `Mythic`, `General`, `Spells`, `Spellcasters`, `MartialArt`, `Items`, `Monk`, `Witch`, `Magus`, `Rogue`, `Ranger`, `Unlock`.
- Each holds `Create*`, `Patch*` and `Fix*` methods.
- Harmony patch classes live in `DarkCodex/Patches/` as `Patch_*` (Harmony) and `Event_*` (event subscribers).
- `DEBUG.cs` and `Patch_Prebuilds` only run in DEBUG builds.

**GUIDs:**
- `Helper.GetGuid(name)` resolves a blueprint name to a GUID through `blueprints.txt` and `blueprints_dynamic.txt` in the mod folder. The tab-separated format is `Name<TAB>guid<TAB>Type`. The committed copies are in `DarkCodex/Settings/`.
- `AllowGuidGeneration` is `true` only in DEBUG builds. In DEBUG, a name it doesn't know gets a new GUID appended to `blueprints.txt`. In Release it **throws**.
- After adding a blueprint, run a DEBUG build in game once so the GUID is generated. Then commit the updated `blueprints.txt`.
- Never change existing GUIDs: save games reference them.
- Vanilla blueprints are referenced by GUID string with a trailing `// BlueprintName` comment.

**Localization:**
- Strings are created in code with `Helper.CreateString(text)`. The key is the SHA1 of the English text.
- `Settings/enGB.json` (`enchantenGB.json` for enchantments) maps key to text, and `zhCN.json` holds Chinese.
- **Changing an English string changes its key**, so the existing translation no longer matches.

**CodexLib** (the `CodexLib/` folder):
- `Helper.cs` (partial, plus `Helper/`): blueprint creation and lookup (`CreateBlueprintFeature`, `ToRef<T>()`, `Get<T>`, `AppendAndReplace`, …), GUID and string maps, and a patch helper.
- `Components/`: reusable `BlueprintComponent`s.
- `Patches/`: patches CodexLib always applies, run through `MasterPatch`.
- `Scope.cs`: `new Scope(modPath, logger, harmony, allowGuidGeneration)` sets the ambient mod context that `GetGuid`, `CreateString` and similar calls use. Every load entry point opens one.
- `BpCache.cs`: the blueprint cache, seeded from the embedded `Resources/Blueprints.bin`.
- `Classes/KineticistTree.cs`: the shared kineticist registry that DarkCodex and KineticistElementsExpanded both fill and read.
- Public API changes affect downstream mods that load the newest `CodexLib.dll` at runtime (`EnsureCodexLib`, see `CodexLib/README.md`). Keep the API backwards compatible.
