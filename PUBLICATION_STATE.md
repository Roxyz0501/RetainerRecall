# Publication state

## 2027-01-01 — Retainer Listing Helper 1.2.0.0

- [Stable release](https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.2.0.0) from `b22a9b5bd31771670d468352075c66b761a95f30`. [ZIP](https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.2.0.0/RetainerRecall-1.2.0.0.zip) 595,452 bytes. SHA-256 `6CCBED5E2B30869EDAFA99702B1C4D196525131DF1071724F080015D445FCC75` matched the local package, asset digest and anonymous download. Public repository and icon returned HTTP 200. All nine archive members matched their source files.
- Multiple named AutoRetainer lists with per-list activation, legacy migration to List 1, disabled new lists, ordered deduplication and inventory submenu registration. The submenu registers an item without submitting a sale or changing activation. The three shared UI sources and the trading workflow are unchanged.
- Locked Release rebuild with zero warnings and errors. 432 offline checks passed (216 managed, 55 native and IPC, 38 persistence, 123 UI). Private ImGui tests with read-only game sheets covered creation, activation, rename, deletion confirmation, list choice callbacks and duplicate prevention. Live inventory menu dispatch and actual retainer sales remain unverified. No production configuration or installed DLL was changed.
- [Shared index](https://github.com/Roxyz0501/DalamudPluginRepo/commit/684cfc7df60db2306d29575808ef807826ea9ca7) changed only RetainerRecall, retaining 25 other entries. Tagged source, public ZIP, connector main, pinned and both public main URLs matched version, bilingual descriptions and distribution links after cache refresh.

## 2027-01-01 — Retainer Listing Helper 1.1.0.1

- [Release](https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.1.0.1) published at 04:52:17 JST. [Source](https://github.com/Roxyz0501/RetainerRecall/commit/a9ddff7e4112391ba4c1806cdd581f45447464f7) and tag v1.1.0.1 point to `a9ddff7e4112391ba4c1806cdd581f45447464f7`. The published tree matches the tested tree `cc82288011c7d423caf04d0939820c1e8e672388`. Public repository, PNG and [ZIP](https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.1.0.1/RetainerRecall-1.1.0.1.zip) returned HTTP 200. All nine archive members matched the package inputs. The stable API 15 ZIP is 590,137 bytes and its SHA-256 `984034DDADCA4D11BC2D6CF636912099C9A90949BE947A28FBB8829F35053534` matches the public asset digest and anonymous download.
- Settings → Commands → Information → Language settings → Support. The three shared C# sources match the canonical files byte for byte. Both registered commands, their stop forms, the translated descriptions and 28 exact copies across seven languages were verified in a private ImGui host. No live game or OS clipboard test.
- [Validation](https://github.com/Roxyz0501/RetainerRecall/blob/v1.1.0.1/VALIDATION_COMMANDS.md). Clean Release rebuild with zero warnings or errors. 422 passing checks comprise 216 managed, 55 native and IPC, 35 persistence and 116 UI checks. No installed DLL or production configuration changes.
- The [distribution index](https://github.com/Roxyz0501/DalamudPluginRepo/commit/c42c27957fce2fa70e3575ead9e629902644f1b4) updated only RetainerRecall from the current blob `61153f0717078a7f7abb098b07258fcac6704250` and preserved all 24 other entries. Parsed Japanese and English Punchline and Description values matched the tagged source, public ZIP and index for version 1.1.0.1. The pinned URL and both main URLs returned HTTP 200 with matching text and all three ZIP links after the raw cache refreshed.

## 2027-01-01 — Retainer Listing Helper 1.1.0.0

- Published 03:58:27 JST. [Source](https://github.com/Roxyz0501/RetainerRecall/commit/552ceb8a31cf73ddc964c1bd08a96571b07098a2), [Release](https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.1.0.0) and [ZIP](https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.1.0.0/RetainerRecall-1.1.0.0.zip). Source and tag match the tested tree `5313ac0da723c088f4a6836f59230b8d0f763137`. Stable, Dalamud API 15, 512 × 512 original icon.
- AutoRetainer postprocessing can list registered player-bag items during regular and multi-mode visits. Marketbuddy supplies the price policy. Full retainers are skipped, failed price lookups get up to three attempts, and consecutive stacks share the price within a visit. Normal manual operations remain available separately.
- [Validation](https://github.com/Roxyz0501/RetainerRecall/blob/v1.1.0.0/VALIDATION_PATROL.md). Locked Release rebuild with zero warnings or errors. 350 offline checks passed, including 55 native and IPC checks. UI tests used real game sheets in an isolated host. Live game posting and multi-character unattended visits have not been exercised.
- Public source, PNG and anonymous ZIP returned HTTP 200. All nine archive members matched the build and package sources. ZIP 585,476 bytes, SHA-256 `9D27A245C639974E8FCBF6DCCD046D880E0679865A6549F752804F57AB7200C8` matched GitHub. Packaged DLL SHA-256 `1FA023057F1C6B3E4B0466EED43D6A9CA3CEC5280F6FCBF5F623106E74818368`.
- [Shared index commit](https://github.com/Roxyz0501/DalamudPluginRepo/commit/41e38b4d78e33ef47334074af3945f2ce471258a) changed only RetainerRecall, preserving 24 other entries. Connector main, pinned raw and refs/heads/main returned the verified index blob `97c142fd0f93879b6a8c43177e818f3151da0b4c`, one visible stable 1.1.0.0 entry, matching source metadata and all three ZIP URLs.
- At 04:05:04 JST the ordinary anonymous `/main/repo.json` returned HTTP 200 with the same verified blob. It contained exactly one RetainerRecall entry at 1.1.0.0, API 15 and all three download links to the verified release asset.

## 2026-12-12 — Retainer Listing Helper 1.0.0.5

- Source [7a9ed73](https://github.com/Roxyz0501/RetainerRecall/commit/7a9ed73f3dee0c8c5b0289a09eb456fc4a698a3c) and [stable Release](https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.0.0.5). Public repository and PNG returned HTTP 200. The [ZIP](https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.0.0.5/RetainerRecall-1.0.0.5.zip) downloaded anonymously matched the tested package, 563645 bytes, SHA-256 `D36CD9F42B8F3DD8EF51E15F61292F5C47B4A1DB0C0324A46A026CE3469A7D91`. DLL and manifest both report 1.0.0.5, API 15.
- Shared index [58b0924](https://github.com/Roxyz0501/DalamudPluginRepo/commit/58b09247d704d8015092cbd042d208b0cf4fa582) used the latest blob SHA and retained all 18 other entries. Pinned and current main entries verified for version and all three ZIP links. The ordinary raw URL briefly returned cached 1.0.0.4.
- Empty idle checks use zero player reads after initialization. Saved prices retain the two session checks. With synthetic snapshots, pending recall and listing comparisons dropped from 288 and 272 bytes per tick to zero. The 13 protected files and link targets matched the initial hashes. See [measurement conditions](https://github.com/Roxyz0501/RetainerRecall/blob/7a9ed73f3dee0c8c5b0289a09eb456fc4a698a3c/VALIDATION_PERFORMANCE.md).
- Release rebuild passed with zero warnings or errors. All 261 checks passed. No live-client test, installed DLL replacement or production configuration changes.

## 2026-11-23 version 1.0.0.4 published

- Adopted canonical StandardPluginInfo.cs/StandardPluginTabs.cs and specification unchanged. One optional dependency: Marketbuddy (quantity configuration and pricing lock IPC); no required dependency, no AutoRetainer/runtime library misclassification.
- Settings → Information → Language settings → Support; zero definitions pass a null callback. Cached local status reads and click-only installer/official guide actions. Existing operations and persistence unchanged.
- Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.0.0.4
- Published source commit `1776bf7bd9b3e3caff52322caa536921f78e8404`; non-draft/non-prerelease Release and 562,949-byte ZIP. Anonymous download SHA-256 `03E481D78700159862DAFAE2B5E26079BCD0C18E31C082337C5DF0D2E49C6BDA` matches the tested package. Repository/icon HTTP 200, image/png.
- Shared index commit `e2c913a60e8416f816d69d796eeffde9d18418b2`; conflicts were handled by fresh reads, retaining seventeen other entries. Pinned URL and ordinary main URL (after cache revalidation) returned HTTP 200, version 1.0.0.4 and the correct ZIP.
- Canonical source hashes match; Release rebuild warning/error counts zero. 155 managed, 19 native, 26 persistence, 38 UI checks pass (238 total). Validation: VALIDATION_INFO.md. Actual game/installer integration remains unverified; no production settings or installed DLL changed.

## 2026-10-25 version 1.0.0.3 published

- Full source review and regression fixes documented in REVIEW_2026-10-25.md. Parent AGENTS.md grants continuing update/publication authorization.
- Price learning now validates the exact source decrement and one new offer; manual capture uses its actual inventory scope. Restores v0.1 recall-only configuration compatibility. Native boundary guards and observation-error cleanup hardened.
- Published source commit: `83123ffd90e41e51c501187ef5ec5e5e1f522051`. Non-draft, non-prerelease Release: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.0.0.3
- ZIP: https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.0.0.3/RetainerRecall-1.0.0.3.zip ; 553,111 bytes; SHA-256 `B6E88F19273A07F80B23DE99833EDCE3212B55B71F88F35D34CD3956A4AE2399`. Anonymous public download hash matches; repository/icon HTTP 200, image/png.
- Shared index connector commit `a7843bf2bf3fe040eb871ebab9fc4a4fca858a66` changes only RetainerRecall; thirteen other entries retained. Both anonymous pinned and main URLs returned HTTP 200, fourteen entries and version 1.0.0.3 with the correct ZIP link.
- Release rebuild: zero warnings/errors. 155 managed, 19 native boundary, 26 persistence and 29 UI/lifecycle checks pass (229 total). Full-armoury retrieval stop and actual in-game native behavior remain unverified.

## 2026-10-23 version 1.0.0.2 published

- User explicitly authorized implementation and publication. Configuration-only persistence changes; no game operation or installed DLL replacement.
- Changed-only 60-second saves, logout/unload/Dispose flush, atomic validated replacement, three valid previous generations, corruption recovery and bounded retries. Session prices and transaction handling remain memory-only; no empty HistoryFiles tab. Shared templates/specifications unchanged.
- Synthetic validation results and limitations: PERSISTENCE_VALIDATION.md. Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.0.0.2
- ZIP target: https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.0.0.2/RetainerRecall-1.0.0.2.zip
- Published source commit: `021fe1bd4f75b9ae9c61c47a458c78ca7fcee7cf`. Non-draft, non-prerelease Release contains the 550,308-byte ZIP. Anonymous public download matches SHA-256 `363775253699692D2366B79B43885D4EC252FFA257BDCC8881DF75C8A0F2DF2D`; repository and icon return HTTP 200 (image/png).
- Clean Release build: zero warnings/errors. 25 persistence, 149 managed, 16 native boundary and 29 UI/lifecycle checks passed. 600 synthetic changes: one 434-byte commit; unchanged ten cycles: zero writes; three injected pre-commit failures: zero commits, 1,296 logical temporary bytes. No residual callbacks or background writer after Dispose.
- Shared index connector commit: `a555f2c40e89883b0ee80ae0eeb6f16cd24b3e4c`. Only RetainerRecall changed; twelve other entries preserved. Both anonymous commit-pinned and ordinary main URLs returned HTTP 200, thirteen entries, version 1.0.0.2 and the correct public ZIP URL.
- Actual game lifecycle timing, listing/retrieval, other-plugin interaction and the full-armoury issue remain unverified. No production settings or installed DLL were modified.

## 2026-10-12 version 1.0.0.1 published

- Updates the canonical StandardPluginTabs.cs exactly (SHA-256 062372ECBF0030427BCDFE471592C6691CE3A3D3F8835A7438EA95C7763B25E9). Calls DrawStandardTrailingTabs once after all plugin-specific tabs, producing Listing, Recall, Settings, Language settings, Support.
- Moves editing controls into Settings; existing listing/recall tabs retain status and stop actions. Configuration data, native processing and language persistence are unchanged. No new network/database access; unchanged rendering/navigation writes remain zero.
- New patch release; previously published 1.0.0.0 is not replaced. Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.0.0.1
- ZIP target: https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.0.0.1/RetainerRecall-1.0.0.1.zip

## 2026-10-11 version 1.0.0.0 published

- Copies StandardPluginTabs.cs byte-for-byte from the canonical workspace template (SHA-256 9A3E69FB6C51605E978C70F5786AC72A9F0E6B85DEDB53D8B126B562CC386E7B). Independent LanguageSettings and Support tab IDs, colors, spacing, dimensions and click-only navigation retained.
- Preserves saved languages/migration and all listing/recall settings. Unchanged draws/tab changes/reselection save zero times (UI test); no new DB/HTTP access or polling introduced.
- Host SDK lacks AgentRetainer fields used in 0.3.0.0. RetainerAgentState adapts only read fields from official MIT source commit b1cae2ffcb795c6037f119f49efaeaa0e691175e, keeping Instance resolution, existing cross-checks and UI dispatch; mismatched host structure size fails closed. Four synthetic layout tests added. In-game acceptance remains unverified.
- Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.0.0.0
- ZIP target: https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.0.0.0/RetainerRecall-1.0.0.0.zip
- Published source commit: `179a70665fb70ef5bb71aa030f054defe511ac4e`; public ZIP SHA-256: `50F9BB88BC196E102E9B6523161881026C14FCB21CC1196A623E92C5CB29F0D2`. Non-draft GitHub Release and source push completed.
- Clean Release rebuild has zero warnings/errors; 149 managed, 16 native and 23 font/UI checks passed. Anonymous repository/icon HTTP 200, image/png, downloaded public ZIP hash/manifest and seven embedded language resources verified. Secrets/local paths/generated artifacts/dependencies/notices checked; no host DLLs or fonts bundled.
- Shared index commit `639e23aaf76dd068e8a73084daafd505e83eedf1` updates only RetainerRecall, retaining six other entries from latest main. Commit-pinned public index is verified (HTTP 200, seven entries); ordinary main initially returned cached 0.3.0.0.
- After CDN refresh, the ordinary main URL also returned HTTP 200, seven entries and RetainerRecall 1.0.0.0 with the correct public ZIP URL. Registration verification complete.

## 2026-10-08 version 0.3.0.0 published

- User authorized publishing completed localization work. Scope is the reviewed seven-language implementation and tests; listing/recall dispatch is unchanged. No CSV/data-exchange exporter exists in this plugin.
- Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v0.3.0.0
- ZIP target: https://github.com/Roxyz0501/RetainerRecall/releases/download/v0.3.0.0/RetainerRecall-0.3.0.0.zip
- Shared repository and root publication state are maintained by the coordinating task and are not modified here.
- Source commit: `fcb166c367148e53e55c69ddd7dac3842b1c9ee0`. Published non-draft Release with ZIP asset; source main pushed.
- Fresh clean Release rebuild passed with zero warnings/errors. 149 managed checks, 12 native boundary checks and 20 font/UI checks passed. Reviewed source contains no private settings, secrets or machine paths; generated artifacts excluded. Host libraries/fonts are not bundled and third-party notices are retained.
- Anonymous RepoUrl and IconUrl HTTP 200 verified; icon content type image/png. Downloaded public ZIP matches SHA-256 `D515D0DAC1C3B4835DA699E43EA266620D43210B85C1359E7CE72F7F003A634B`. Manifest version/identity/RepoUrl/IconUrl and seven embedded DLL language resources verified.
- Release notes disclose unverified in-game rendering/operation and unresolved full-armoury retrieval stop. Shared index registration is pending coordination.

## 2026-10-08 version 0.3.0.0 local localization preparation (not published)

- Implemented shared localization specification v1.0: ja/en/de/fr/ko/zh-Hans/zh-Hant, immediate switching and persistence, no Auto option. Existing settings and operation enums retained.
- Initial detection uses public API 15 IClientState.ClientLanguage, then IDalamudPluginInterface.UiLanguage, then English. No public launcher-language API is available in the installed SDK; that stage is omitted. Existing saved selection wins.
- Translated UI, errors/status and command help. Status keys remain live across language changes. Game-provided text is unchanged. Dalamud-provided Noto Sans CJK fonts use the public managed font atlas; all seven resources are embedded in the DLL.
- Clean Release rebuild: zero warnings/errors. 149 managed checks, 12 native ABI checks and 20 isolated ImGui/font/UI checks passed. All resource characters and selector names exist in all four host font faces; representative listing/recall/support layouts and mouse switching checked. Game-host rendering and in-game operations remain unverified.
- Local package: dist/RetainerRecall-0.3.0.0.zip. SHA-256: 4367019DF02E29706EFD6394FDDB140C75EAA8D010FD720A3F7E7E0CEFD1E66D. Seven embedded resources, manifest version/RepoUrl/IconUrl and package contents verified. No font files, host DLLs, generated test artifacts or private settings bundled.
- No push, GitHub release or shared index update performed for this preparation. Public release remains 0.2.0.3. Floating status window remains removed.

## 2026-10-08 version 0.2.0.3 publication

- Removed the floating progress/status window and its settings button at the user's request. Recall buttons remain; settings open via the plugin installer or commands. Status and stop controls remain inside settings, with chat notifications unchanged.
- No changes to listing/recall execution or native dispatch.
- Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v0.2.0.3
- ZIP target: https://github.com/Roxyz0501/RetainerRecall/releases/download/v0.2.0.3/RetainerRecall-0.2.0.3.zip
- Published from source commit `341c6ee`. Clean Release build and five existing UI harness checks passed. Public source/icon HTTP 200, image/png and downloaded ZIP hash/manifest verified. SHA-256 `67D4CAFCDC133732BF42D2A997B7F96C779A672B5CFDA2DD282B75A7F00C1C8E`. Native in-game acceptance remains unverified.
- Shared registration `d5d7d29a19961b54ddd578860fb14fcc076f6f21` verified at the anonymous commit-pinned URL with six entries. Normal main URL still returned cached 0.2.0.2 at verification, including after no-cache revalidation; installer visibility may be delayed by CDN caching.

## 2026-10-08 version 0.2.0.2 publication

- User-reported native crash traced to ListingGamePort.Confirm -> AddonRetainerSell.ReceiveEvent. The fifth argument (AtkEventData) was omitted; native access violation read address 7, consistent with the null input's modifier byte.
- NativeButton now supplies fully initialized input data for the registered ButtonClick event. Button owner null checks precede IsEnabled dereferences.
- Added 12 isolated native ABI boundary checks. An isolated copy with the previous omitted argument fails the new regression test; the corrected implementation passes. Existing 90 managed checks pass.
- No raw crash logs, dumps, item details, machine identifiers or local paths are included in publication.
- Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v0.2.0.2
- ZIP target: https://github.com/Roxyz0501/RetainerRecall/releases/download/v0.2.0.2/RetainerRecall-0.2.0.2.zip
- Corrected in-game operation remains unverified. Full-armoury recall issue remains unresolved. Clean Release build passed with zero warnings/errors. Published from source commit `7706ea0`; public source/icon HTTP 200 and image/png, downloaded ZIP metadata and SHA-256 `2888F4FE1E0F20EF2E8E9FF8C2AC95D428D90C4BA98384E98F34E1CC8229144B` verified.
- Shared index registration `38c2f77f30d0165dd36f56833ed17f5d57884b5b` verified anonymously at both pinned and normal main URLs; six entries with all five others preserved.
- Old 0.2.0.0/0.2.0.1 release descriptions now warn of the known crash and link to the fixed release.

## 2026-10-08 version 0.2.0.1 publication

- Delay range lowered to 0.1–30 seconds for listing and recall; acknowledgement and UI transition waits retained.
- Player-side listing scans bags and all 11 supported armoury equipment compartments, and can start from either. Equipped items and soul crystals remain excluded.
- Shortcut target observation moved from ContextMenu PostSetup to after the original OpenForItemSlot function, following the referenced AutoRetainer entry route; native localized-menu selection remains guarded.
- Recall acknowledgement now includes armoury contents; start failures and stop/completion reasons are printed to chat. The reported full-armoury stop is not reproduced or conclusively diagnosed; resolution is unverified.
- Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v0.2.0.1
- ZIP target: https://github.com/Roxyz0501/RetainerRecall/releases/download/v0.2.0.1/RetainerRecall-0.2.0.1.zip
- Clean Release build (zero warnings/errors), 90 managed checks and five isolated UI/command/persistence checks passed. Native in-game hook/armoury behavior remains unverified.
- Published from source commit `8c70bb1`. Classification, author, optional dependencies, original icon and third-party notices retained. Public repository/icon HTTP 200 and image/png verified; downloaded ZIP matches SHA-256 `7A43B67D03354E02882B22EE527A62F5D397A5FB9CA695AFDB23058469C9273B`.
- Anonymous commit-pinned and normal main shared index verified at registration commit `98d10e097dcd96852f744340d9d9afbef1172f9d`; six entries, with all five other plugins preserved.

## 2026-10-08 version 0.2.0.0 publication

- Display name: Retainer Listing Helper; primary command `/retainerlisting`, legacy `/retainerrecall` retained.
- InternalName, dedicated source/release repository and icon URL remain RetainerRecall for existing updates/configuration.
- Adds session-only, item-ID keyed final listing prices (NQ/HQ shared), configurable modifier + right-click, delayed batch listing and optional Marketbuddy quantity-setting reads/IPC locking.
- Listing and recall now both use ordinary enabled context-menu entries. Direct market movement calls removed.
- Release target: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v0.2.0.0
- ZIP target: https://github.com/Roxyz0501/RetainerRecall/releases/download/v0.2.0.0/RetainerRecall-0.2.0.0.zip
- 81 managed checks passed; isolated settings rendering, new/legacy commands, enable toggle, JSON config roundtrip and command disposal checked. Installed game Addon rows 99/958/976 checked offline.
- Native in-game listing/recall, shortcut triggering, cross-plugin coexistence and wire-level equivalence remain unverified and disclosed.
- Optional Marketbuddy integration only; no required external plugin or bundled third-party runtime DLL.
- GitHub release published from source commit `3f85c4c`; anonymous repository/icon HTTP 200 (image/png) and release ZIP verified. Shared index registration complete.
- ZIP SHA-256: `98E28252C72E2E43F6852C5B7FD5338E129CBB1FB41026D36431D14644D740FA`.
- Shared commit: `df395dcf0697c2069e7788aa3cc35b01a0f40dc4`; anonymous commit-pinned and normal main index verified with new display name/version and four other entries preserved. The normal URL initially returned cached 0.1.0.0; after revalidation, an ordinary request without extra headers also returned 0.2.0.0.

Updated: 2026-10-08 JST

- Classification: new standalone plugin, explicitly selected by the user at task start.
- Author: Roxyz0501.
- Version: 0.1.0.0, initial public preview published on GitHub and registered in the shared index.
- Source: https://github.com/Roxyz0501/RetainerRecall
- Release: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v0.1.0.0
- ZIP: https://github.com/Roxyz0501/RetainerRecall/releases/download/v0.1.0.0/RetainerRecall-0.1.0.0.zip
- Shared index: https://raw.githubusercontent.com/Roxyz0501/DalamudPluginRepo/main/repo.json
- Icon: https://raw.githubusercontent.com/Roxyz0501/RetainerRecall/main/images/icon.png
- Clean Release build: zero warnings/errors; 27 managed state-machine checks passed.
- Native in-game retrieval and UI placement remain unverified, disclosed in README and release notes.
- No additional plugin dependencies; requires Dalamud API 15 and host-provided FFXIVClientStructs.
- Public source excludes generated binaries, caches, local paths and personal data. Release ZIP includes DLL, manifest, deps manifest, original 512x512 icon, README and license/third-party notices only.
- Anonymous repository/icon/ZIP access verified; repository and icon HTTP 200, icon image/png, downloaded release ZIP matches local package.
- ZIP SHA-256: `9A1C65AF1FB8D6AE79A44C3AE24540E51F7AB455F8E0C958A9A218C32C702511`.
- Release source commit: `0d751a0`.
- Shared registration commit: `287dc436531e03fe5751d96091b5f78ef356d175`; anonymous main and commit-pinned index both verified with version 0.1.0.0. All four previous entries retained.


## 2026-10-12 Retainer Listing Helper 1.0.0.1

- Release: https://github.com/Roxyz0501/RetainerRecall/releases/tag/v1.0.0.1
- ZIP: https://github.com/Roxyz0501/RetainerRecall/releases/download/v1.0.0.1/RetainerRecall-1.0.0.1.zip
- Source: `5311e378b7fe332f0c10043921b349c85422b74c`; SHA-256: `A744D1D24D7353E906A542A4EECBE1573B415656F939D5C30B3A559FD0FA0E77`.
- Exact latest shared helper fixes the order: Listing, Recall, Settings, Language settings, Support. Editing controls moved to Settings; saved configuration and native behavior retained. Existing 1.0.0.0 assets untouched.
- Clean Release build (zero warnings/errors), 149 managed, 16 native and 25 order/font/UI checks passed. Anonymous repository/icon HTTP 200 (image/png); public ZIP hash, manifest and embedded languages verified. In-game rendering/operation and full-armoury retrieval remain unverified.
- Shared index commit `523a2dd00cfb292cd7e2f97ee165025b5ead86ec` was published through the GitHub connector after incorporating concurrent updates. Only RetainerRecall changed; six other entries preserved. Connector reads of pinned and main index URLs confirm seven entries, version 1.0.0.1 and correct ZIP.
