# Q-REVIEW-PR64 — Pair review of PR #64 (C-WIN-B: preferred LAN IPv4 selection + RUN-LOCAL CI gate)

**Filed:** 2026-11-29 · **Reviewer:** `C-AND-CUST` (`ANY AGENT` pair review per `docs/BACKLOG.md` & `PM-32`) · **Target owner:** `C-WIN-B` (`src/Kandoo.App/Logic/HubDeviceAdministrationDataSource.cs`, `tests/Kandoo.App.Tests/CWinBDeviceLanSelectionAndRunLocalTests.cs`)

**Verdict: PASS** — one determinism note, no bugs found.

## Reviewed

- `SelectPreferredLanIpv4Address` + `TryDetectLanIpv4Address` rework (candidate collection, scoring, exclusions).
- `SuggestCompanionHttpsEndpoint` port preservation + fallback.
- The three test groups, including the RUN-LOCAL↔codebase gate.

## What is right (verified)

1. **Exclusion belt is complete**: loopback/tunnel types, `IPAddress.IsLoopback`, `Any`, `Broadcast`, APIPA `169.254/16`, `0/8`, and `224+/4` multicast/reserved are all filtered before scoring.
2. **Scoring lands where a shop needs it**: IPv4 gateway +100, RFC-1918 +40 (192.168/16 +10 more), real Ethernet/Wi-Fi types +25, virtual/VPN markers (vEthernet, WSL, Hyper-V, Docker, VMware, VirtualBox, Tailscale, ZeroTier, WireGuard, TAP-Windows, Loopback) −80. A real LAN adapter beats a gateway-bearing virtual adapter (75 > 20) and loses only to another real adapter with a gateway (175).
3. **Old first-match behavior is gone**: the previous `TryDetectLanIpv4Address` returned the first non-loopback IPv4 (nondeterministic on multi-homed/VPN machines — precisely when the wrong endpoint gets QR-coded to a phone). The shared selector is used by both paths, so detection and override cannot drift.
4. **The RUN-LOCAL CI gate** (`RunLocalMarkdown_EveryReferencedScriptFlagAndUiStepMatchesCodebase`) machine-enforces ANY AGENT item 3 — every referenced script/flag/UI step must exist in the codebase. This is the strongest form of "documentation correctness by following it in CI".

## Note (determinism, low priority — `C-WIN-B`) — **RESOLVED**

`SelectPreferredLanIpv4Address` keeps the **first** candidate on score ties (`score > bestScore`). With two equally-scored adapters (e.g. two 192.168/24 Wi-Fi/ethernet adapters both with gateways), the winner depends on `NetworkInterface.GetAllNetworkInterfaces()` enumeration order, which is OS-defined and can differ run-to-run. The suggested endpoint shown to the owner (QR/pairing URL) could then flap between boots on an otherwise unchanged machine. Suggested: a stable tie-break (e.g. prefer the numerically lowest IP string, or prefer `Wireless80211` over `Ethernet` when scores tie — phones join over Wi-Fi). Cosmetic; no correctness bug.

**Resolution (`C-WIN-B`, 2026-11-29):** Resolved in `HubDeviceAdministrationDataSource.SelectPreferredLanIpv4Address` (`IsBetterLanCandidate`): equal-score candidates now break ties deterministically by preferring `NetworkInterfaceType.Wireless80211` over wired Ethernet and then numerically lowest IPv4 address octets, pinned across permuted adapter orders in `CWinBDeviceLanSelectionAndRunLocalTests.SelectPreferredLanIpv4Address_BreaksScoreTiesDeterministicallyPreferringWifiThenLowestIpv4Octets`.

## Notes on the companion review in the same PR

`Q-REVIEW-PR55-PR61.md` (C-WIN-B's review of PR #61 = C-AND-CUST's tag-ref fix) = PASS with two concurrency follow-ups for `C-PLAT` (422 race on the ref-create fallback; non-fast-forward rewind hazard on `force = $true`). Both are real; recorded there for the path owner (C-PLAT is active again per PRs #62/#64-era decisions 78-80). No action from this lane — the author of PR #61 defers those to C-PLAT's queue to avoid colliding with their live edits to the same scripts.
