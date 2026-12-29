# RimPalette 1.0.2 release report

**Candidate status** · Compiled, packaged and checked against the installed macOS assemblies. Gameplay verification is pending. No Workshop publication.

## Feature matrix

| Area | Implementation | Verification |
| --- | --- | --- |
| Window and input | Native window, scoped input, configurable chord, search field, highlighted results, keyboard and mouse, nested navigation, preview, favorites | Platform defaults and chord logic tested with Waylith events. Live focus, event priority, scaling, selection and speed restoration pending |
| Search and settings | Eight scopes, ranked names, synonyms, word prefixes, abbreviations, spelling corrections, numeric and status queries, bounded history | Ranking, malformed input, all named regressions and a native Verse Scribe settings round-trip passed |
| Architect | Resolved categories, grouped floors, direct materials, research locks, costs | Native terrain classification and menu command identity passed. Synthetic direct searches, incompatible materials and stale choices passed. Placement pending |
| Colony | Visible colonists, ground and held goods, status groups, inventory holders, location pages, selection, inspection and camera actions | Visibility gates checked against native code. Colony behavior pending |
| Research | Project status, cost, prerequisites, facilities, tree navigation and native start flow | Native confirmation delegate bound successfully. Gameplay pending |
| Production | Compatible player worktables using the Bills tab, repetitions, expected yield, confirmations and configuration | Native methods resolved. Creation and cancellation pending |
| Navigation and actions | Main buttons, inspect tabs, menus, time, camera, overlays, active mod settings and single-selection gizmos | Compiled. In-game menu, targeting and overlay checks pending |
| Dashboard | 35 reports covering electricity, supplies, wealth, health, threats, equipment, roofs, beds and fire | Compiled. Totals and drill-downs pending |
| Extensions | Versioned API, provider isolation, duplicate rejection, live validation, removal | Registration and removal tested on the shipped assembly. Deferred failures, stale and disabled actions tested in the shared registry |
| Release | One self-contained mod DLL, XML, original PNGs, docs and MIT license in a single-root ZIP | Archive and assembly checks passed. Installer safeguards were exercised in the 1.0.0 release cycle |

## Environment and results

- RimWorld 1.7.5041 rev1065 on macOS 26.4 ARM64, Waylith, .NET runtime 10.0.16, SDK 10.0.405, ILSpy CLI 11.3.0.10298.
- Release build completed with zero warnings and zero errors. All 85 checks passed, including seven resolved assembly references. The assembly loaded in a separate test context without running the game or loading a colony.
- The installer extracts the verified archive to a unique stage in the destination Mods folder. It checks the old package identity and moves it aside before swapping in the staged copy. It restores the old directory if that swap fails.
- The output archive is `dist/RimPalette-1.0.2.zip`. The installation root on macOS is `RimWorld.app/Mods/RimPalette`. The scripts do not activate or reorder mods.

## Search and placement

- A scoped search checks exact names, aliases, matching words and abbreviations. A second pass handles spelling errors and inferred consonant shortcuts only when the first pass returns no hits.
- An offline check against 918 raw Core definition labels ranked Electric stove and Fueled stove first for `oven`. The query `pwc` returned only Power conduit. This sample includes non-buildable definitions and excludes live map materials.
- The Floor menu uses the original placement commands for terrain tagged Floor or assigned to the Floors category. Other tools such as Remove floor remain individually searchable. Specific material queries use the same child IDs, costs, restrictions and placement callback as the material menu.

## Performance measured on 1.0.1

The Release benchmark used 10,000 deterministic documents, 12 warm-ups per query, then 100 measured calls for each of 15 queries. Cold normalization and indexing took **32.659 ms** and allocated 9,652,320 bytes. Across 1,500 warm searches the median was **0.151 ms**, p95 **2.870 ms**, p99 **3.524 ms**, with a mean of **466 bytes per call**. The previous 1.0.0 run measured 2.421 ms at p99. These measurements exclude game data discovery, material resolution, rendering and highlight creation.

| Query | Median ms | p95 ms | p99 ms |
| --- | ---: | ---: | ---: |
| `solgen` | 0.292 | 0.365 | 0.758 |
| `pwc` | 0.840 | 1.137 | 1.715 |
| `rbench` | 0.248 | 0.390 | 0.545 |
| `geoth` | 0.256 | 0.365 | 0.565 |
| `@ shooting >= 12` | 0.137 | 0.175 | 0.349 |
| `# steel` | 0.111 | 0.177 | 0.271 |
| `! power` | 0.093 | 0.114 | 0.195 |
| `/ research` | 0.083 | 0.094 | 0.159 |

The synthetic warm p99 met the 16 ms target. Live colony performance remains unmeasured. The optional search timing log records discovery, filter latency and allocations when a palette closes. It omits queries and names.

## Compatibility and remaining checks

| Configuration | Evidence |
| --- | --- |
| Core 1.7.5041 plus RimPalette | Build and managed assembly checks passed. No live run |
| Harmony 3.0.5.0, Core and RimPalette | Harmony library 3.0.0.0-rc.11 recorded in the pre-installation log. No live 1.0.2 verification. No Harmony dependency or patches |
| Harmony, Core, Fluffy’s Command Palette and RimPalette | The pre-installation Player.log already marked Fluffy.CommandPalette incompatible. Coexistence and shortcut conflicts are unverified |
| Expansions and other third-party mods | No compatibility claims. Installed configuration listed no active expansions |
| Windows and Linux | Launchers and Steam discovery supplied. Builds and gameplay untested on these platforms |

The build and verification did not launch or restart RimWorld. An isolated launch with `-savedatafolder`, gameplay checks for all providers, UI scale tests, fresh startup log inspection and a disposable save reload after removal remain outstanding. [Testing.md](Testing.md) describes the procedure.

## Scope and limitations

- The palette operates on the current colony map, including in god mode. It stays unavailable in tutorials, during targeting or while the player lacks control. Input uses the native Play scene lifecycle. No custom game or map components are serialized.
- In god mode, Architect follows native placement rules for research and stock. Material discovery and visibility checks still apply. Selection actions stay hidden while developer gizmos are enabled.
- Command actions are restricted to standard native action, toggle, target and verb-target types on one owned selection. Custom gizmos can expose a command through API v1. Active mod discovery covers loaded content.
- The four additional scopes are `>` for Architect, `?` for research, `+` for bills and `.` for selection. Shift+Enter toggles favorites because Waylith dispatches Enter while the search field has text focus.
- Wealth estimates exclude hidden goods, forbidden and rotten loose items, held inventory and pawn values. Power figures combine visible player devices across grids. Ground counts distinguish status and quality, while held goods are grouped by definition and holder. Fires and missing roofs point to visible affected cells.
- Bills use the native default style. Presets count repetitions, with custom quantities available through the native configuration dialog after adding a bill. Selecting 20 or more objects requires confirmation. Selection pages follow the 200-object limit.
