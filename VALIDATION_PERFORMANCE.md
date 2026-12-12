# Retainer Listing Helper 1.0.0.5 — 2026-12-12

## Offline measurements

The same Tests/UI/FrameChecks.cs harness ran against the clean 1.0.0.4 implementation at
`cfb33ae87e6cc888a96770b5904a3e195f701df2` and the 1.0.0.5 Release build.
Windows x64, .NET 10, SDK 10.0.401, DOTNET_TieredCompilation=0.
Run `dotnet run --project Tests/UI -c Release -- --frames`.
Each case warms up for 20,000 calls, then measures seven batches of 20,000.
Time is the median per call from Stopwatch. Managed bytes are the mean per call from
GC.GetAllocatedBytesForCurrentThread. The time measurements include local machine noise.

| Case | ns before | ns after | bytes before | bytes after |
|---|---:|---:|---:|---:|
| ListingService.Tick, logged out | 42.5 | 2.0 | 80 | 0 |
| Logged in, no prices or work | 46.8 | 2.0 | 96 | 0 |
| Logged in, one saved price | 41.3 | 47.5 | 96 | 96 |
| RecallRun pending, 20 offers | 291.1 | 40.0 | 288 | 0 |
| ListingRun pending, 140 stocks and 19 offers | 2432.0 | 323.4 | 272 | 0 |
| Price check, unchanged market and source at slot 140 of 140 | 294.8 | 2.7 | 0 | 0 |

Idle cases include DispatchProxy service overhead and boxing. After the initial session
check, the player property read counts went from one to zero logged out and two to zero
logged in with no prices. With a saved price both reads remain on every tick to detect
character changes. That case showed no gain. Its measured time increased by 6.2 ns.
The pending tests use prebuilt distinct equal records, frozen simulated time and
synthetic ports. They measure comparison and state handling only. Reading native
containers, building snapshots, rendering and server response time are excluded.

## Scan boundaries and safety

- With price tracking and an active listing in the same scope, two independent reads
  previously occurred in the service and run. The counting test observed one scoped read
  and zero additional run reads. Retainer and player data stay separate. A failed read
  stays failed that frame. The following tick performs a new read.
- The shortcut now keeps its initial observation for request matching, saving one
  synchronous full read. Request processing validates again on the next update.
  Start takes a fresh snapshot after IPC and menu dismissal. Native action guards
  retain their own checks. Item sheet acquisition occurs at most once per scan,
  with all occupied item rows still checked. These are source-level call counts.
- Before opening and selecting the recall menu, separate space and item counts
  previously repeated ordinary bag traversal. Tests observed two combined inspections
  for those two stages and zero separate queries. Only ordinary bags supply free space.
  The count includes crystals and, for players, armoury equipment. A final live space
  check remains in SelectRecall. The synthetic tests do not measure native slot calls.
- The first listing remains the sole recall target. Acknowledgment requires an exact
  ordered suffix and destination increase. Listing requires both a matching addition
  and exact source change. Tests cover both arrival orders, changed flags, unrelated
  slots, unreadable data, reentrant stop during menu or input, and no double submission.

## Regression checks

Locked restore and clean Release rebuild succeeded with zero warnings and errors.
Managed 178, native boundary 19, persistence 26, UI and lifecycle 38. All 261 passed.
Ten unchanged intervals wrote zero bytes. Six hundred edits produced one 434-byte
logical commit. Three injected failures wrote 1,296 logical bytes and committed zero.
Three backups, midnight, recovery, logout, final flush and shutdown cleanup passed.
The 13 initial protected SHA-256 hashes and link targets matched after testing, including
the shared templates, local shared files, Plugin.cs, configuration, language and font code.

No installed DLL or production settings were replaced. Live game timings, market updates,
full-armoury fallback, Marketbuddy concurrency and actual UI input remain unverified.
The plugin continues to use the existing UI actions. No packet comparison was performed.
