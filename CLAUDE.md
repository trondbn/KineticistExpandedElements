# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A Unity Mod Manager (UMM) mod for *Pathfinder: Wrath of the Righteous* that adds the Aether, Void and Wood elements to the Kineticist class (blasts, composites, infusions, wild talents, elemental defenses, kinetic blades). It builds on **CodexLib** (from Truinto's DarkCodex) and **WW-Blueprint-Core**. There are no automated tests. The only way to verify a change is to build it, deploy it and load the game.

## Build

```sh
dotnet build KineticistElementsExpanded.sln              # Debug: build, merge, deploy
dotnet build KineticistElementsExpanded.sln -c Release   # Release: also writes bin\KineticistElementsExpanded_<version>.zip
dotnet clean KineticistElementsExpanded.sln              # also re-downloads CodexLib.dll
```

Building the `.csproj` directly works too: `Directory.Build.props` falls back to the repo root for `$(SolutionDir)`.

Environment setup:
- Paths come from `Directory.Build.props.user` if it exists, otherwise from `Directory.Build.props.default`. The default file holds the original author's machine paths, so create a `.user` file locally rather than editing the default.
  - `WrathManaged`: the game's `Wrath_Data\Managed` folder. Every game DLL is referenced from here.
  - `WrathPath`: the game folder. Builds deploy to `$(WrathPath)\Mods\KineticistElementsExpanded`.
  - `ModRepo` and `Zip7` are no longer used.
- `lib/` is gitignored and holds only `CodexLib.dll`. The `EnsureCodexLib` target runs `update_codexlib.bat` when the DLL is missing, and `UpdateCodexLib` runs it on every Clean. The script downloads the latest `CodexLib.dll` from DarkCodex master on GitHub.

Dependency versions:
- **Runtime pins, tied to the game. Don't bump without reason:**
  - `net481`
  - `WW-Blueprint-Core` 2.8.0, which is merged into the mod DLL
  - Harmony: compiled against the game's own `$(WrathManaged)\UnityModManager\0Harmony.dll`, so it always matches what UnityModManager loads
- **Build-time tools, which never ship with the mod:**
  - `ILRepack.Lib.MSBuild.Task` 2.0.43. Version 2.0.18.2 couldn't load under `dotnet build`.
  - `BepInEx.AssemblyPublicizer.MSBuild` 0.4.3. It publicizes `Assembly-CSharp` and `Owlcat.Runtime.UI` at build time (`Publicize="true"` on the reference).
  - These are the same versions DarkCodex uses.

What the build does:
- **`PostBuild`:** ILRepack merges `BlueprintCore.dll` into the mod DLL, in both Debug and Release. The output goes to `bin\<Configuration>\KineticistElementsExpanded\net481\`. The merged DLL is about 8.6 MB; the unmerged one in `obj\` is about 260 KB.
- **`DeployMod`:** copies these into the deploy folder:
  - the merged DLL
  - `Info.json`
  - `lib\CodexLib.dll`
  - `KineticistElementsExpanded\blueprints.txt`
  - `Media\Icons\*` into `Icons\`
  - `Media\Localization\*` into `l8n\`

  In Release it also stages the same files under `obj\` and zips them to `bin\KineticistElementsExpanded_<Info.json version with underscores>.zip`, overwriting any zip of the same version.
- **`blueprints.txt` is the GUID registry and is committed** at `KineticistElementsExpanded\blueprints.txt`. Release builds throw for any blueprint whose name isn't in it. DEBUG builds append newly generated GUIDs to the *deployed* copy while the game runs. On the next build, `DeployMod` copies the deployed file back into the repo if it is newer than the repo copy. Commit it after adding blueprints.
- Three compiler warnings (CS0219, CS0649) are normal.

Releasing: bump the mod version in `Info.json` (the csproj `<Version>` isn't used), add a changelog entry to `README.md`, then build Release. Past release zips are committed under `packaged_releases\`.

## Architecture

**Load sequence** ([Main.cs](KineticistElementsExpanded/Main.cs)):
- `Main.Load` is the UMM entry point named in `Info.json`. It calls `EnsureCodexLib`, which loads the newest `CodexLib.dll` found anywhere under the Mods folder if no CodexLib is loaded yet, then runs `harmony.PatchAll()`.
- All content is created inside two Harmony postfixes on `StartGameLoader.LoadAllJson`. Their ordering matters for DarkCodex interop:
  1. A `Priority.First` postfix runs `DarkCodexCompatibility.PrepareSharedTree`. It sets `KineticistTree.Instance.EnabledElementsExpanded` and the `BaseBasic`/`BaseComposite`/`BaseAll` arrays before DarkCodex snapshots the shared tree in its normal-priority postfix.
  2. A `Priority.Low` postfix (after DarkCodex creates its optional features, before its late integration) opens a CodexLib `Scope`. It then loads the localization packs and calls `Aether.Configure`, `Void.Configure`, `Wood.Configure`, `Wood.CreateDarkCodexImpaleVariants` and `General.Configure`, each wrapped in `LoadSafe` so that one failure doesn't abort the rest.
- `allowGuidGeneration` is `true` only in DEBUG builds. Release builds must not create blueprints whose GUIDs are missing from CodexLib's GUID registry. Existing GUIDs must never change because save games reference them. Some code calls `Helper.ForceOverwriteGuid(...)` deliberately "for not breaking GUID references".

**The shared tree:**
- `KineticistTree` (defined in CodexLib, not in this repo) is the central registry of elements, focuses, infusions and boosts. Examples: `Tree.Telekinetic`, `Tree.Composite_Force`, `Tree.FocusAether`, `Tree.Boost_Aetheric`.
- Each element exposes `BaseAbility`, `BlastFeature`, `Blade.Feature`/`Blade.Burn`, `Parent1`/`Parent2`, and so on.
- This mod fills in the expanded-element entries, and DarkCodex reads the same instance. So for DarkCodex compatibility, wire new blasts into the tree rather than only into vanilla blueprints.

**Element files:**
- `ElementAether/`, `ElementVoid/` and `ElementWood/` each hold one large static class (2–3k lines). Their `Configure()` method reads as the table of contents: class skills, gather-power FX, infusions, basic and composite blasts, elemental defense, focus progressions (base kineticist, Kinetic Knight, second and third element) and wild talents.
- The three files are deliberately parallel in structure. Mirror the existing pattern in a sibling element when adding or fixing something.
- `ElementGeneral/General.cs` handles cross-element integration that runs after all elements exist.

**Shared helpers** ([KineticLib/Kineticist.cs](KineticistElementsExpanded/KineticLib/Kineticist.cs)):
- Integration helpers: registering blasts with burn and metakinesis, adding elements to vanilla infusions and to Kinetic Whirlwind, composite and admixture buffs, wild-talent selection.
- `Kineticist.Blast.*`: component factories for damage, rank configs, burn cost, projectiles and the like.
- `Kineticist.Blade.*`: kinetic blade creation.
- Blueprint creation otherwise goes through CodexLib's `Helper` (`Helper.CreateBlueprintFeature`, `ToRef<T>()`, `AppendAndReplace`, …).
- Vanilla blueprints are referenced by GUID string with a trailing `// BlueprintName` comment.

**Custom game logic** (`Components/`): custom `BlueprintComponent`/ability classes for mechanics vanilla can't express, such as Foe Throw, Many Throw multi-attack, the Disintegrate infusion, Singularity, Force Ward temp-HP regeneration and Void components (including a Harmony patch on `PromoteSpellDices`).

**Localization:**
- All player-facing text lives in `Media/Localization/{General,Aether,Void,Wood}Localized.json`. Each entry has a `Key` plus `enGB`/`ruRU`/`zhCN` fields.
- Code reads it with `LocalizationTool.GetString("Aether.Skills.Name")`.
- New strings need an entry there; don't hardcode text in C#.
- Icons are PNGs in `Media/Icons/`, loaded by filename at runtime from the deployed `Icons/` folder.

`Resources.cs` is a mostly legacy cache and string helper adapted from DarkCodex.
