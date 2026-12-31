# Retainer Listing Helper 1.1.0.1 — 2027-01-01

The locked restore and Release rebuild for Windows x64, .NET 10 and Dalamud API 15
completed with zero warnings or errors. The four offline suites passed 422 checks.

| Suite | Passed | Coverage |
| --- | ---: | --- |
| Managed | 216 | Listing, retrieval, patrol decisions and localization |
| Native and IPC | 55 | UI event boundaries, price queries and retainer visits |
| Persistence | 35 | Compatibility, backup recovery, failed writes, logout and disposal |
| UI | 116 | Rendered tabs, commands, clipboard, item registration, status and lifecycle |

The UI host used a private ImGui context at 1440 × 900, read-only game sheets,
temporary configuration and a private clipboard callback. The initial window is now
900 × 640 to accommodate eight tabs. Saved window sizes are respected.

In each of the seven languages, the rendered Commands tab followed Settings and
preceded Information, Language settings and Support. The four columns showed
the command, one subcommand level, description and copy button. The test clicked
all four buttons in each language and compared the resulting strings exactly.
All 28 clicks copied the intended input without dispatching commands or requesting
a stop. The system clipboard was left alone.

| Input | Effect |
| --- | --- |
| `/retainerlisting` | Open settings |
| `/retainerlisting stop` | Stop the current listing or retrieval |
| `/retainerrecall` | Open settings |
| `/retainerrecall stop` | Stop the current listing or retrieval |

Both registered handlers were also invoked directly with no argument, `stop`,
padded mixed-case `StOp` and an unmatched `stop now`. Only an exact trimmed
case-insensitive match requests a stop. The existing patrol test fixture now passes
one pending price result explicitly so its array cannot be null.

The three shared C# files matched the workspace originals byte for byte.

| File | SHA-256 |
| --- | --- |
| StandardPluginCommands.cs | `3339C3BEE35F22C92D726CA451B51CE017DAA791BD574DB41C0ADC2B070600D6` |
| StandardPluginTabs.cs | `A723FD1DBA7C198B5FED8CD382168991BE7EFB18BC8FE783F3ED4AE80C636E09` |
| StandardPluginInfo.cs | `4EFA3FE6F45B282105C24D83B9B18F8B10FD44EEE1B4BB9705941B46D55B68D7` |

The Japanese and English listing text was checked against the actual command handlers
and localized buttons. All nine ZIP entries matched their inputs. The source and ZIP
manifests agreed on version, identity, URLs, tags, Punchline and Description.
See PUBLICATION_STATE.md for public download and distribution index checks.

No production settings or installed plugin DLL were changed. The live Dalamud list,
OS clipboard integration and in-game trading were not exercised.
