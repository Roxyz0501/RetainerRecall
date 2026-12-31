# AutoRetainer listing validation for 1.1.0.0

Locked Release rebuild against the installed Dalamud API 15 SDK completed with zero warnings and zero errors. The existing icon is 512 × 512. The two shared UI sources match the workspace templates byte for byte.

| Suite | Passed | Coverage |
| --- | ---: | --- |
| Managed | 216 | Existing listing and recall rules, four-bag registration, consecutive item pricing, retries, timeout, next item, last slot, new retainer, source and offer acknowledgements, formula parity and seven languages |
| Native and IPC | 55 | 26 AutoRetainer visit checks, 10 market quote lifecycle checks, 19 existing UI event and ABI checks |
| Persistence | 35 | Old configuration migration, opt-in defaults, item registration, change-only saves, backup recovery, logout and disposal |
| UI | 44 | Isolated ImGui host, seven languages, real item-sheet ID entry, duplicate prevention, disabled editing during a visit, status and shutdown |

The test host observed no native reads or postprocessing requests with automatic listing disabled. A full retainer caused no bag scan, price query or listing. The two-item run made two comparisons for four listings across multiple stacks and qualities. A failed price lookup was retried at most twice. Unacknowledged submissions were issued once. Thirty passive frames of the registration screen made no additional item-sheet requests. The idle service microbenchmark without saved prices measured zero allocations and zero player-state reads per framework tick. These are synthetic measurements. Posting uses the game's price comparison UI and market notifications. It makes no independent HTTP requests.

The installed AutoRetainer postprocessing channels and Marketbuddy lock interfaces were checked. Addon sheet entry 2380 resolves to the menu option for selling from player inventory in the installed game data. Quote tests exercise source identity, delayed responses, complete row counts, a single matching offer, comparison-window closure and stale event rejection. The active player bag, market container and occupied-slot count must agree before listing starts.

Validation used simulated visits and transactions, a private rendering context and read-only game sheets. No production configuration or installed plugin DLL was changed. Actual in-game menu transitions, asynchronous market responses and unattended character switching remain unverified. Unloading the plugin while its request is queued can leave AutoRetainer waiting. The in-plugin stop operation remains subscribed to acknowledge a late grant.
