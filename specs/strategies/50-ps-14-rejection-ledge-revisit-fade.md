# PS-14 · Rejection-ledge revisit fade (merged DV-05) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `CloseFrac` (0.3) is a fraction of the ledge bar's range and `SlowRangeFrac` (1.2) is a fraction of ATR5; neither is a percentage.

**Rev 1.3 (draft), Tuesday 29 Dec 2026 (CT).** Rev 1.3 is a docs-only logging and frequency note for the PS-14 implementation (PR #310, `45a5098`), approved for drafting by Ettienne on 2026-12-29 at 1:22 PM ET (12:22 PM CT). §9 adds the three skip keys the PR #310 code logs but Rev 1.2 did not list, worded from the code: `before-0945` (a rejection before 09:45 ET; ledge kept), `unfilled` (a market entry sent on the previous bar did not fill; the GX arm is dropped while flat and the day's entry stays used) and `plan-rejected` (GX `exitPlan` rejected the plan; ledge spent). `unfilled` carries no risk$, and `logSkip` details show only the first occurrence per reason per trading day. §1 and §10 note the native 2024 @ES run: 7 entries, about 0.6 a month. No rule, §14 decision or default changes; all 14 §14 items stay **Locked (Ettienne, 2026-12-29)**. Docs only; no code change.

**Rev 1.2 (locked, ready for implementation), Tuesday 29 Dec 2026 (CT).** Rev 1.2 locks all 14 PS-14 §14 defaults with Ettienne's decisions of 2026-12-29 at 10:30 AM CT, which cover all 39 Batch 16 §14 items (12 / 13 / 14); every §14 item is marked **Locked (Ettienne, 2026-12-29)**, the body's chart-layout PROPOSED marker now reads locked, and **0 open §14 questions remain**. The rules are unchanged from Rev 1.1 (Coder's review of #308, `6f28dc1`, and re-check, `722cf10`, folded in). PS-14 §14 item 6 changes: Ettienne set the default `SlowRangeFrac` to 1.2 (it was 0.8); the input default, §1, §4 step 5, §8.1, §10, §13 and §14 items 6 and 14 are updated, and the §1 frequency is restated as the 1.2 with-run-through synthetic replay: about 0.72, 0.56 and 1.14 entries per month (random walk / trending / mean-reverting). The spec is ready for implementation. Docs only.

**Rev 1.1 (draft), Monday 28 Dec 2026 (CT). Review note (re-check):** Rev 1.1 also folds in Coder's re-check of Batch 16 (Draft PR #308, `31333c3`), which found no blockers. Minor clarification: in the RTH-only ATR5, the true range of the first RTH 5m bar of a session uses the close of the immediately preceding 5m bar (the 09:25 ET Globex bar), not yesterday's 16:00 close, so the overnight gap is left out; if that bar is missing, the true range is high − low (§3, §10). No §14 default is changed; §14 stays at 14 items. Docs only.

**Rev 1.1 (draft), Monday 28 Dec 2026 (CT). Review note:** Rev 1.1 also folds in Coder's technical review of Batch 16 (Draft PR #308, `6f28dc1`). All specs: §10 says every futures series must use Build Volume On = Trade Volume (this spec cites no evening-session line, so the corrected citation `_CustomSignal.Strategy.CS:7931` / `:7944` does not arise here). PS-14 blockers: (1) run-through — a completed 5m close through the level (beyond level ± δ) on any bar after the departure confirmation and before a rejection spends the ledge as `run-through` (Info), including the bars before the revisit window opens (§4 step 4, §5a, §9, §14 item 5); (2) speed-filter default — the default stays `SlowRangeFrac` 0.8, and §14 item 6 now gives the re-measured grid with the run-through rule and recommends 1.2 or `SpeedFilter = Off` for Ettienne to decide. Clarifications: ATR5 is the RTH-only mean true range of the 14 completed RTH 5m bars before the bar in question, so overnight bars do not enter it, and the departure test uses the value at the candidate bar (§3, §4 steps 3 and 5, §14 item 3); the departure test is not the strictest ledge condition, so §1 is restated; a new candidate on either side while a confirmed ledge is live is ignored (§4 step 2, §14 item 2); `size-0` spends the ledge on purpose (§4 step 7, §14 item 9). The §1 frequency is re-measured with the run-through rule. §14 stays at 14 items. Docs only.

**Rev 1.1 (draft), Monday 28 Dec 2026 (CT).** First Batch 16 spec for PS-14 (build-order row 50 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after PS-13), written for Coder's technical review and Ettienne's §14 decisions. Ettienne approved drafting the Batch 16 strategy specs on 2026-12-28 at 9:07 PM CT. The Batch 16 scope (DV-06, PS-13, PS-14, rows 48–50) is the next three rows of that queue after row 47 (AV-04); the overview has no separate Batch 16 row. Checked against `origin/main` @ `226c980` (Batch 15 fully merged: code PRs #304 VW-04, #305 AV-03 and #306 AV-04, and spec PR #307, which took spec 46 to Rev 1.3 and the overview to rev 1.69): `specs/trading-idea-catalogue.md` (PS-14 and its merged DV-05, §2.1, §2.3), `specs/strategies/00-programme-overview.md` rev 1.69, `specs/strategies/44-av-07-climax-volume-bar-avwap.md` (same-slot volume z, 5-minute bars built from Data1), `specs/strategies/43-ps-11-unratified-new-extreme-fade.md` (developing Own RTH POC target), `specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md` (Batch 16 format), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-14 port review: major gaps), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS`, `sandbox/_AV_07_ClimaxVolumeBar.Strategy.CS`, `sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_VW_04_FailedVWAPDefence.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–15 review lessons are built in (RTH bars tested by explicit ET close time through `IsRthValueBarEt`, never `IsRth()`; `rollResetOn(1)` checked on every closed Data1 bar before any early return; the intra-bar order roll check → day reset → `exitBar()` → setup; exact boundary equality; the structural **and** the widened stop checked against the planned entry before `proposeSize` (the AV-07 / VW-04 bug class); explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()`; once-per-run `ensureFloor()` behind `m_floorResolved`; a strategy-nested enum never named like a GX enum; closed bars only; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting; a frequency sanity check of every multi-condition setup and of its entry window). Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14 with a recommended default. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A high-volume spike at an extreme that reverses fast shows a large responsive participant. On a *slow* revisit the same participant may still be there (Cat. PS-14).
- **Source.** PS · Keller B1 card 3.2; Dale VP "rejection"; Dale OF #1 (rejection cluster); merged DV-05 · Trader Dale video (rejection HV-zone retest with the 4-point checklist) (Cat. PS-14).
- **Evidence.** **D/E** · untested · fade family (−) by default · Lit: Book (Cat. PS-14).
- **Rules (Cat. PS-14):** *Level:* a bar at a session or swing extreme whose volume z ≥ 2 (clock-minute normalised), whose close is in the opposite 30% of its range, and whose next 3 bars move ≥ 1 ATR5 away. *Revisit:* only after ≥ 12 bars, approaching with falling range (the last 3 bars' average range < 0.8 × ATR5). *Entry:* fade on the first rejection close at the level ± δ. *Stop:* level + floor. *Target:* developing POC / 1 R.
- **Merged DV-05:** a 4-point checklist (≥ 3 of 4: market rotating, strong rejection, volumes distributed well, FVG in the departure), level at the beginning of the heavy-volume cluster, limit at the level, first touch. Not built here (§14 item 12).
- **Sweep (Cat. PS-14):** "volume z ∈ {2, 3}; revisit speed filter on/off → 4". `LedgeZ` ({2, 3}) and `SpeedFilter` ({On, Off}) are the registered sweep axes (§8.1).
- **Frequency (est.):** 2–5 per month (Cat. PS-14). **Fails when:** the revisit is a breakout run (Telonics: run-throughs dominate at real levels).
- **Needs:** F-DEV, ✓ M-TOD (volume z). This spec builds the same-slot volume z in the host as AV-07 does (spec 44) and reads the developing Own RTH profile (`RthProfile()`) for the target. No shared engine is changed.
- **Test (Cat. PS-14):** K-FL, K-RT; record run-through rate vs fake levels (the expected failure). **Kill:** run-through rate higher at real than at fake levels → reverse the idea into a continuation (as a new, budgeted config).

**Frequency sanity check (up front).** Multi-condition setup: (a) a 5m bar at a session extreme with same-slot volume z ≥ 2, (b) its close in the opposite 30% of its range, (c) the next 3 bars move ≥ 1 ATR5 away, (d) a revisit only after ≥ 12 bars, (e) the last 3 bars' average range < 1.2 × ATR5, (f) a rejection close at the level ± δ. **Synthetic replay (Coder's review harness, `/workspace/b16-diag`, re-run for this fold with the run-through rule; three synthetic regimes × 3 seeds, 2024 counted, per month = count / 36), entries per month:**

| `SlowRangeFrac` | Without the early run-through spend (draft) | With the run-through rule (review default) |
|---|---|---|
| 0.8 (former default) | 0.33 / 0.31 / 0.28 | **0.22 / 0.14 / 0.22** |
| 1.0 | 0.69 / 0.75 / 1.00 | 0.47 / 0.42 / 0.81 |
| 1.2 (locked default, Ettienne 2026-12-29) | 0.97 / 0.92 / 1.42 | **0.72 / 0.56 / 1.14** |
| off (`SpeedFilter = Off`) | 1.08 / 0.94 / 1.58 | 0.81 / 0.56 / 1.28 |

Each cell lists random walk / trending / mean-reverting. The draft column matches Coder's review (0.2–0.33, 0.7–1.0, 0.9–1.4 and 0.9–1.6). **Locked default (Ettienne, 2026-12-29): `SlowRangeFrac` 1.2 with the run-through rule.** Synthetic replay: about **0.72, 0.56 and 1.14 entries per month** for random walk, trending and mean-reverting, below the catalogue's 2–5 and the draft's 1–3. With the former default 0.8 and the run-through rule, the estimate was about 0.1–0.2 entries per month. About 5–6 ledges are confirmed per month, and early run-throughs spend about 1.3–3.4 of them. Using RTH-only ATR5 changes the entries by at most 0.03 per month, and letting a new candidate replace a confirmed ledge changes them by at most 0.03. **Design-risk flags:** (i) **item 3**, the departure test — the port omits it entirely, but it is **not** the strictest ledge condition: `no-departure` drops only about 0.03–0.08 candidates per month, while `ledge-broken` drops about 0.5–2.2; (ii) **item 6**, the speed filter — at the former 0.8 it was the binding filter after the run-throughs (rejections skipped as `not-slow`: about 0.8–2.6 per month); Ettienne locked 1.2 on 2026-12-29, where about 0.06–0.25 rejections per month are skipped as `not-slow`, and a slow approach and a rejection close are partly opposed, because a rejection bar that trades into the level and closes back away from it often has a wide range; the locked default measures the speed filter on the 3 bars **before** the rejection bar, and §14 item 6 is locked at 1.2; (iii) **item 8**, the target — the developing POC can sit on the wrong side of a fade entry near a session extreme, which would give `no-target` skips; (iv) **item 5**, run-throughs between confirmation and the revisit. **Entry-window clash:** the earliest eligible revisit is 12 five-minute bars (60 minutes) after the ledge bar, and the ledge itself needs the departure confirmation 3 bars later, so a ledge formed after about 14:30 ET cannot produce an entry before the entry cut-off (about 15:30 ET); ledges formed in the first half of the session have time. The ledge is same-session only (§14 item 9), so late ledges are lost; the frequency estimate above already allows for that. **Native run (Rev 1.3):** the native MultiCharts 2024 @ES run of the PS-14 implementation (PR #310, `45a5098`) gave 7 entries, about 0.6 a month, just under the 0.6–1.1 band; left for backtesting, no default change.

## 2. Instruments and timeframes
- **Markets.** ES/NQ, GC; 5m/30m (Cat. PS-14). ES first; NQ and GC as replication with their own RTH clocks from the M-INSTR row (Prog §6 item 8). MiniPC dxFeed has no 2024 1-minute `@GC` history (0 bars, checked 2026-12-06).
- **Chart layout (Locked (Ettienne, 2026-12-29), §14 item 1).** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` (ADV20) as **Data2**, so the research chart sets `AdvDataStream = 2`. The port requires a Data2 series but never reads it (`logMissingData("Data2")`, `:192`); the rebuild drops that guard and uses Data2 as the daily series.
- **Signal stream.** RTH 5-minute bars built from closed Data1 bars by ET clock buckets (as AV-07, spec 44); ledge, departure, revisit, speed filter and rejection close on completed 5-minute bars. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. A built 5-minute bar is complete on the Data1 bar whose ET close equals the bucket end.
- **RTH bars (Batch 6 B1 lesson).** A built 5-minute bar counts only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end (`IsRthValueBarEt`, `_VolumeProfileFuturesBase.Strategy.CS:423` → `_CmeSessionClock.Function.CS:373`). The port gates on `IsRth()` (`:191`) and marks 5-minute steps by `(int)tod.TotalMinutes % 5 == 0` (`:193`). The rebuild uses `IsRthValueBarEt` and ET clock buckets.
- **Volume.** Volume z uses total bar volume (`Bars.Volume` / the engine ring), not bid/ask footprint. Every futures series on the chart must still use Build Volume On = Trade Volume (§10).
- **Data.** 1m · W-M (Jun 2016 → Oct 2026) (Cat. PS-14).

## Current code on `main` (checked on `origin/main` @ `226c980`)
`sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS` (class `_PS_14_RejectionLedgeRevisit`, base `_VolumeProfileFuturesBase`, 308 lines) is a sandbox port with later shared fixes. It uses GX for exits (`GxOrderPrefix = "PS14"; createGxOrders();`, `:174`; `exitBar()`, `:188`) and enters at market through the old gate path: `Gate` / `ExitMode` inputs (`:160–161`), `entryGateNeeds`, `hostGate` (`:278–282`), `entryCutoff()` (`:270–277`), `honorExit()` and an unused `sandboxBook()` (`:290–306`). Educator review: **major gaps** — "Missing 'next 3 bars ≥ 1 ATR away'; vol z is not clock-minute; 1R not POC" (`batch-02.md` PS-14). Further gaps: the volume z compares the current 5-minute block with the prior 20 blocks (`volZ`, `:224–232`), not the same clock slot across sessions; the falling-range test averages three 1-minute ranges 5 bars apart (`:206`); the rejection is tested on the 1-minute bar (`Bars.Low[0]`, `Bars.Close[0]`, `:208–209`); the level is the ledge extreme (`:203`); the stop is level ∓ 1 tick, widened per call (`:212`, `:234–241`); the target is 1 R (`:213`); the level resets each Globex day (`:190`); `sized()` calls the 3-argument `proposeSize` (`:245`). PS-14 is in `SizerBatch2` (`tests/SandboxCompile/Program.cs:496`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Ledge bar | Completed RTH 5m bar at the session extreme (high = session high so far, or low = session low so far) (§14 item 2) | same, on `% 5` marks (`:201–203`) |
| Volume z | Same-slot z against the same 5m clock slot of the last 20 full RTH sessions, ≥ `LedgeZ` (2) (§14 item 2) | prior 20 blocks (`:224–232`) |
| Close | Close in the opposite `CloseFrac` (0.3) of the bar's range (§14 item 2) | same (`:201–202`) |
| Departure | The next 3 completed 5m bars move ≥ `DepartureAtr` (1.0) × ATR5 away from the ledge extreme (§14 item 3) | missing |
| Level | The ledge extreme (high for a high ledge, low for a low ledge) (§14 item 4) | same (`:203`) |
| Revisit | A completed 5m bar at least `RevisitBars` (12) bars after the ledge bar whose range reaches the level ± `LevelTolTicks` (§14 item 5) | `m_since >= 12` (`:205`) |
| Speed filter | Average range of the 3 completed 5m bars before the candidate bar < `SlowRangeFrac` (1.2) × ATR5; sweep on/off (§14 item 6) | three 1m ranges (`:206–207`) |
| Entry | Market at the next bar after the first rejection close: candidate bar trades into level ± δ and closes back on the approach side (§14 item 7) | 1m rejection close, market (`:208–216`) |
| Stop | Level beyond by max(1 tick, cost floor) (§14 item 8) | level ∓ 1 tick, floor per call (`:212`) |
| Target | Developing Own RTH POC at the signal bar if at least 1 tick beyond the entry on the profit side, else 1 R (§14 item 8) | 1 R (`:213`) |
| Exit | GX flat-by 15:55 ET (§14 item 10) | GX `FlatBy` |
| Session | Same RTH session only (§14 item 9) | daily reset (`:190`) |
| News | Tier-1 `EventBlackout`; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 13)
- Keep the file and class name `sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS` / `_PS_14_RejectionLedgeRevisit` and rebuild it in place. No derived class depends on it.
- Drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()`, `widen()`, `volZ()`, `blockVolume()` and the unread Data2 guard. Keep market `PS14LE` / `PS14SE` (`OrderCreator.MarketNextBar`, `Contracts.UserSpecified`), sent through `(entryOpen() ? m_le : null)?.Send(m_q)` / `(entryOpen() ? m_se : null)?.Send(m_q)` and sized with the direct 4-argument `proposeSize`.
- Keep the GX exits.

## 3. Engines
- **5-minute bars.** Built from closed Data1 bars by ET clock buckets, kept in member lists (no deep `Bars[k]` reads), as AV-07 (spec 44).
- **Same-slot volume z.** Slot key = the 5m bar's ET close time as HHmm (as `_Av07Rules.SlotKey`, `sandbox/_AV_07_ClimaxVolumeBar.Strategy.CS:251`). Pool = the volume of the same slot in the last 20 full RTH sessions; at least 10 sessions before a z exists, else `warmup`. z = (volume − pool mean) / pool population σ; σ = 0 → z = 0. The current session never enters its own pool; half days are not committed (as AV-07). Pools are kept across rolls.
- **ATR5.** Simple mean true range of the last 14 completed **RTH** 5-minute bars before the bar in question, taken across sessions, so overnight and evening bars never enter it (early-RTH candidates would otherwise be measured against quiet overnight bars). For the first RTH 5m bar of a session, the true range uses the close of the immediately preceding 5m bar (the 09:25 ET Globex bar, the bar closing at 09:30), not yesterday's 16:00 close, so the overnight gap is left out; if that preceding bar is missing, its true range is high − low. Every other RTH 5m bar uses the previous RTH 5m bar's close. `NaN` until 14 RTH 5m bars exist → `warmup`. The departure test uses ATR5 at the candidate bar, frozen for that ledge; the speed filter uses ATR5 at the revisit bar.
- **Developing profile (F-DEV).** `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` in `Create()` and again in `StartCalc()` (the chart's saved value replaces the `Create()` value, as `sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS:801`, `:813`); `RthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:527`) gives the developing Own RTH profile; `poc` (`_VolumeProfileBase.Strategy.CS:138`).
- **Session extremes.** `Session.rthHigh` / `Session.rthLow` (`_VolumeProfileFuturesBase.Strategy.CS:392`), or the host's own running RTH extremes from built 5m bars.
- **F-SESS.** `sessionClock`, `tradingDayKey`, `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `EventBlackout` (`_CustomSignal.Strategy.CS:1672`). `newsWindow()`, `minutesToNews()`, `ensureFloor()` and `barMinutes(int ds)` are strategy-private helpers copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:767–800`. A ledge bar inside a tier-1 blackout is not recorded (`event-blackout`).
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION and M-AVWAP are not used. No shared engine is changed.

## 4. Entry rules (short shown: ledge at a session high; the long side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`) that completes an RTH 5-minute bar.

**Intra-bar order (on each closed Data1 bar).** (00) **Roll reset:** check `rollResetOn(1)` on **every** closed Data1 bar, before any early return; on a hit, clear the ledge (`roll-window`). (0) Day reset (step 1). (1) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (2) If this bar completes an RTH 5m bar: ledge detection (step 2), departure confirmation (step 3), revisit and entry (steps 4–6).

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), commit the finished session's slot volumes (full sessions only) and clear the ledge, the candidate and the attempt flag. `StartCalc` clears all state, including the slot pools.
2. **Ledge candidate (§14 item 2).** A completed RTH 5m bar is a **high-ledge candidate** when its high ≥ the session high so far (including itself), its same-slot z ≥ `LedgeZ` (2; equality qualifies), its range > 0 and its close ≤ low + `CloseFrac` × range (0.3; equality qualifies), and it is not inside a tier-1 blackout. Record the candidate extreme as the level and start counting bars. A newer candidate, on either side, replaces an unconfirmed one. While a **confirmed** ledge is live, a new candidate on either side is ignored (logged `candidate-ignored`); the confirmed ledge keeps its level until it is spent or the session ends (§14 item 2).
3. **Departure (§14 item 3).** Over the next `DepartureBars` (3) completed 5m bars, the lowest low ≤ level − `DepartureAtr` (1.0) × ATR5 (ATR5 = the RTH-only ATR5 at the candidate bar, frozen for the ledge; equality qualifies) confirms the ledge. If any of those bars trades above the level, the candidate is dropped (`ledge-broken`). If the departure is not reached within 3 bars, the candidate is dropped (`no-departure`).
4. **Revisit (§14 item 5).** From the completed 5m bar `RevisitBars` (12) bars after the ledge bar onward, a completed 5m bar whose high ≥ level − `LevelTolTicks` × tick (δ) is a **revisit bar**. **Run-through (review rule):** on every completed 5m bar after the departure confirmation, including the bars before the revisit window opens (bars 4–11 after the ledge bar) and revisit bars that do not reject, a close above level + δ spends the ledge (`run-through`, Info, logged for the kill test).
5. **Speed filter (§14 item 6).** When `SpeedFilter = On`, the average range of the 3 completed 5m bars **before** the revisit bar must be < `SlowRangeFrac` × ATR5 (1.2; equality fails; ATR5 = the RTH-only ATR5 at the revisit bar); otherwise the revisit bar is skipped (`not-slow`) and the ledge stays live for a later revisit bar. `SpeedFilter = Off` skips this test (sweep).
6. **Rejection close and entry (§14 item 7).** The revisit bar is a **rejection** when it closes below the level − δ and closes in the lower half of its own range (close ≤ low + 0.5 × range). Planned entry = the rejection bar's close (market at the next bar). Structural stop = level + 1 tick; widened stop = level + max(1 tick, `m_floorTicks` ticks). **Stop check (AV-07 / VW-04 bug class):** `StopOk(side, entry, structural)` **and** `StopOk(side, entry, widened)` — each stop at least 1 tick above the planned entry — otherwise skip `stop-beyond-entry` (attempt used); both checks run **before** `proposeSize`. Target per §5; `no-target` if it is not at least 1 tick below the entry. Gates: no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window, after the entry cut-off (`entryOpen()` false), while a position is open, or when `Side` blocks the side (`side-off`). Then q = `proposeSize(-1, entry, structural, widened)`; q < 1 → `size-0`. Then `exitPlan` and sell market `PS14SE` through `(entryOpen() ? m_se : null)?.Send(m_q)`.
7. **Attempts (§14 item 9).** One attempt per ledge and one entry per trading day. A ledge is spent by an entry, a `stop-beyond-entry` / `no-target` / `side-off` / `size-0` skip, a run-through, or the session end. `size-0` spends the ledge **on purpose**: the entry is a market order at the rejection close, so a later retry would be a different bar and a different setup. This differs from PS-13, whose resting limit keeps its level after `size-0` and retries on later bars, and from DV-06, whose pending `size-0` cancels the limit and never resends it.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Level + max(1 tick, `m_floorTicks` ticks) (structural = level + 1 tick), frozen at the signal. `PS14SS`. `StopOk` on both the structural and the widened stop before `proposeSize` (§4 step 6). | Cat. PS-14 "Stop: level + floor" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` into `m_floorTicks` behind `m_floorResolved`, with `m_floorResolved = false` in `StartCalc` / `resetRun`; never per call as the port (`:236`). @ES floor 14 ticks. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Developing Own RTH POC (`RthProfile().poc`) read at the rejection bar, if it is at least 1 tick below the planned entry; otherwise entry − 1 × (widened stop − entry) (1 R). Frozen at the signal. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = entry − target`. | Cat. PS-14 "developing POC / 1 R"; §14 item 8 |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Cat. §2.1 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | §14 item 10 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS14"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: sell market `PS14SE` (`m_se`) / buy market `PS14LE` (`m_le`), `OrderCreator.MarketNextBar`, `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`): `PS14LS` / `PS14SS`, `PS14LT` / `PS14ST`, `PS14LX` / `PS14SX`, `PS14LF` / `PS14SF`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Long side, rule by rule (ledge at a session low; mirror)
| Item | Long rule |
|---|---|
| Ledge candidate | Completed RTH 5m bar whose low ≤ the session low so far, same-slot z ≥ `LedgeZ`, close ≥ high − `CloseFrac` × range. |
| Departure | Highest high of the next 3 bars ≥ level + `DepartureAtr` × ATR5; a trade below the level drops the candidate. |
| Revisit | Completed 5m bar at least 12 bars after the ledge with low ≤ level + δ; a close below level − δ on any completed 5m bar after the departure confirmation, before a rejection → `run-through`. |
| Rejection | Revisit bar closes above level + δ and in the upper half of its range. |
| Entry | Buy market `PS14LE` at the next bar. |
| Stop | Level − max(1 tick, floor); `StopOk` on the structural (level − 1 tick) and the widened stop against the planned entry. `PS14LS`. |
| Target | Developing POC if at least 1 tick above the entry, else 1 R. `PS14LT`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`.
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`), replacing the port's 3-argument `sized()` (`:245`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule (§9).
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-14 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Ledges and revisits on completed RTH 5m bars only; entries from 09:45 ET (Prog §7.6a) until the entry cut-off (about 15:30 ET).
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- **News.** A ledge bar inside a tier-1 `EventBlackout` is not recorded; a blackout or `NewsExitMinutes` window at the rejection skips the entry (`event-blackout` / `news`, ledge kept). `NewsExitMinutes` default 0 = off.
- **Holidays.** Half days are not committed to the slot pools; an early close moves the flat-by and the entry cut-off.
- **Rolls.** `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement (`Off` on a non-futures symbol); no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); `rollResetOn(1)` clears the ledge. Ledges are same-session only.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `SpeedFilter` | enum `ESpeedFilter { On, Off }` | On | — | On, Off | Sweep axis (Cat. PS-14) | Slow-approach requirement |
| `TargetMode` | enum `EPs14Target { PocElseR, OneR }` | PocElseR | — | PocElseR, OneR | Fixed | Developing POC, else 1 R; or always 1 R |
| `LedgeZ` | double | 2.0 | same-slot z | 0–10 | Sweep axis {2, 3} | Minimum ledge volume z |
| `CloseFrac` | double | 0.3 | fraction of bar range | (0, 0.5] | Fixed | Opposite-close requirement |
| `DepartureBars` | int | 3 | 5m bars | 1–10 | Fixed | Departure window |
| `DepartureAtr` | double | 1.0 | × ATR5 | (0, 5] | Fixed | Minimum departure |
| `RevisitBars` | int | 12 | 5m bars | 4–60 | Fixed | Minimum bars before a revisit |
| `SlowRangeFrac` | double | 1.2 | × ATR5 | (0, 3] | Fixed | Slow-approach threshold |
| `LevelTolTicks` | int | 2 | ticks | 0–20 | Fixed | δ around the level |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

The slot pool length (20 sessions, at least 10), the ATR5 length (14) and the entry start (09:45 ET) are constants. `EPs14Target` is named so it does not clash with GX `ETargetMode`.

```csharp
public enum ESide { Both, LongOnly, ShortOnly }     // default Both
public enum ESpeedFilter { On, Off }               // default On
public enum EPs14Target { PocElseR, OneR }         // default PocElseR
```

`Gate` and `ExitMode` are dropped.

**Input validation.** `StartCalc` checks `0 <= LedgeZ <= 10`, `0 < CloseFrac <= 0.5`, `1 <= DepartureBars <= 10`, `0 < DepartureAtr <= 5`, `4 <= RevisitBars <= 60`, `0 < SlowRangeFrac <= 3`, `0 <= LevelTolTicks <= 20`, `0 <= NewsExitMinutes <= 120` and `NoEntryMinutesBeforeFlat >= 0`; any value outside its range logs an `Error` naming the input and throws `ArgumentException`. Enum inputs are typed; no `Enum.Parse` or reflection.

### 8.2 Long / Short input pairs
No Long/Short pairs: the ledge, departure, revisit and speed rules are symmetric, and `Side` selects the sides.

## 9. Logging
Prog §8, prefix `PS-14`. Per-line `File.AppendAllText` through the base trace.
- `PS-14 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `LedgeZ`, `CloseFrac`, `DepartureAtr`, `RevisitBars`, `SlowRangeFrac`, `SpeedFilter`, `LevelTolTicks`, `TargetMode`, `Side`, `daily(Data2)`, `family(PS)`.
- `PS-14 LEDGE time() side() level() z() closeFrac()` on each candidate; `PS-14 CONFIRM time() departure()`; `PS-14 SIGNAL time() side() entry() stop() target() targetSrc()`.
- **Skip reasons** through `logSkip(reason, detail)` (`_CustomSignal.Strategy.CS:6140`; Info, rate-limited per reason per trading day), each with the reason, risk$ (when a stop exists) and the binding cap or rule:

| Reason | When | Ledge |
|---|---|---|
| `warmup` | slot pool < 10 sessions or ATR5 `NaN` | — |
| `ledge-broken` | a departure-window bar trades beyond the level | dropped |
| `no-departure` | departure not reached within 3 bars | dropped |
| `not-slow` | speed filter fails on a revisit bar | kept |
| `run-through` | 5m close beyond level ± δ on any bar after the departure confirmation, before a rejection | spent |
| `candidate-ignored` | new candidate on either side while a confirmed ledge is live | confirmed ledge kept |
| `stop-beyond-entry` | structural or widened stop not ≥ 1 tick beyond the planned entry | spent |
| `no-target` | target not ≥ 1 tick beyond the entry | spent |
| `size-0` | sizer q < 1 | spent (on purpose) |
| `side-off` | `Side` blocks the side | spent |
| `roll-window` | roll-window day or `rollResetOn(1)` | cleared on `rollResetOn(1)` |
| `event-blackout` / `news` | tier-1 blackout / `NewsExitMinutes` window | kept (ledge bar in blackout: not recorded) |
| `entry-cutoff` | `entryOpen()` false | kept |
| `position-open` | a position is open | kept |
| `attempt-used` | the day's entry is used | — |
| `before-0945` | a rejection whose bar closes before 09:45 ET (entries start at 09:45 ET, Prog §7.6a) | kept |
| `unfilled` | a market entry sent on the previous bar did not fill: the GX arm is dropped while flat; the day's entry stays used | spent (by the entry) |
| `plan-rejected` | GX `exitPlan` rejected the plan | spent |

- **Rev 1.3 logging notes.** `before-0945`, `unfilled` and `plan-rejected` are added above, as logged by the PS-14 implementation (PR #310). The skip lines written at the signal (`before-0945`, `plan-rejected` and the other gate and check skips) carry risk$/ct; `unfilled` is written on the bar after the send and carries no risk$. `logSkip` writes the detail of a reason only on its first occurrence per trading day (later occurrences of the same reason that day are counted in the summaries only).
- `PS-14 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)`.
- Journal-level lines written from `CalcBar` are guarded once per ledge or on change. Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Chart volume setting.** Every futures series on the chart (Data1 and the daily Data2) must use Build Volume On = Trade Volume.
- **Test (Cat. PS-14).** K-FL, K-RT; record the run-through rate at real ledges vs fake levels (levels mirrored at the same distance from the session extreme without the ledge conditions). **Kill:** run-through rate higher at real than at fake levels → reverse the idea into a continuation (as a new, budgeted config). Report longs and shorts separately (K-DR) and the 4 sweep cells separately.
- **Frequency check (native trace).** Count ledge candidates, confirmed ledges, `no-departure`, revisits, `not-slow`, rejections, entries and each skip reason on the @ES 2024 smoke run; compare with the §1 synthetic-replay estimate (about 0.6–1.1 entries per month at the locked default `SlowRangeFrac` 1.2 with the run-through rule (synthetic replay: 0.72 / 0.56 / 1.14)). Report the grid of §14 item 6. Count ledges formed after 14:30 ET to measure the window clash. **Native run (Rev 1.3):** the 2024 @ES run gave 7 entries, about 0.6 a month.
- **Off-MC tests** (new `tests/Ps14Tests`, AV-07 layout): pure `internal static class _Ps14Rules`. Cases: same-slot z equal to 2 qualifies; close equal to low + 0.3 × range qualifies; departure equal to 1 × ATR5 qualifies; departure-window break drops the candidate; revisit at bar 11 not eligible, bar 12 eligible; speed filter on the 3 bars before the revisit bar, average equal to 1.2 × ATR5 fails; `SpeedFilter = Off`; rejection close below level − δ and in the lower half; run-through on a revisit bar; run-through on a bar before the revisit window opens; ATR5 from RTH 5m bars only, frozen at the candidate bar; first RTH 5m bar true range from the 09:25 ET bar's close, high − low if that bar is missing; new candidate ignored while a confirmed ledge is live; `size-0` spends the ledge; market entry next bar; `StopOk` on the structural and the widened stop before `proposeSize`; target POC when on the profit side, else 1 R; `rollResetOn(1)` before any early return; blackout ledge not recorded; `side-off`; invalid inputs → Error + throw; long mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, data through 2024-12-31 only, `AllocationPct = 0.50`, `TraceLevel = Journal`; re-insert the signal after the compile.

## 11. Acceptance criteria
Prog §6 plus the catalogue §2.3 controls. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS` in place (§14 item 13); keep `[IOGMode(IOGMode.Disabled)]` and the GX exits; drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()`, `widen()` and the unread Data2 guard; entries `PS14LE` / `PS14SE`, `OrderCreator.MarketNextBar`, `Contracts.UserSpecified`. **Never add the file to `PLStudies.csproj`.**
- [ ] RTH 5m bars by ET clock buckets, tested through `IsRthValueBarEt`, never `IsRth()`; header §8: "Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."; `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` in `Create()` and `StartCalc()`.
- [ ] Same-slot z, ledge, departure, revisit, speed filter, rejection, entry, stop, target, short mirror (§3–§5a).
- [ ] `StopOk` on both the structural and the widened stop before `proposeSize`; once-per-run `ensureFloor()` with `m_floorResolved = false` in `StartCalc` / `resetRun`; event calendar in `Create()`; `newsWindow()`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `rollResetOn(1)` on every closed Data1 bar before any early return.
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`, `BreakEven = EBreakEven.Off`, `TrailMode = ETrailMode.None`, `MaxHoldDays = 0`, `mkt.BarMinutes = barMinutes(1)`.
- [ ] Nested `ESide`, `ESpeedFilter`, `EPs14Target`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`; `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement, the non-futures `Off` line and the header roll line kept.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; the 4-argument `proposeSize` on the entry path; `Contracts.UserSpecified`; `optionalCostFloor(1)`. `NoEntryMinutesBeforeFlat` (constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `226c980` (counting run, 7064 checks passed): `:203` gate hosts 56 (`>= 56`), `:233` wired 63 (`>= 63`), `:256` `books` 23 (`>= 23`), `:389` `cutHosts` / `cutOwn` 51 / 65 (`>= 51` / `>= 49`), `:453` `sandboxBook` windows 59 (`>= 59`), `:990–991` `flatBy` / `gx` == 140, `:992` owner holds 19, `:994` `mf` 8 (`>= 8`), `:1063` `maxHold1` 3, `:1066` `holds == 36 && byHeader == 12`, `:1241` `table` 214 (`>= 213`), `:1326` `gateHosts` 63, `cutHosts` 51, `d2Hosts` 95 (`>= 95`), `:1361` `sideWired` / `sideHosts` 7 / 9. **PS-14 effect:** the port carries `Gate` / `hostGate` / `entryCutoff()`. Moving to the own-entry `entryOpen()` pattern lowers `:203`, `:233`, `:389` `cutHosts`, `:1326` `gateHosts` and `cutHosts` by 1 each and raises `cutOwn` by 1. Its `sandboxBook()` never sets `m_resting.On = true`, so `:256` `books` is unchanged, but dropping the `sandboxBook` lowers `:453` by 1. Dropping the unread Data2 guard lowers `d2Hosts` by 1 (95 → 94, below the floor 95: that PR lowers the floor, naming PS-14). The port already selects `ESessionExit.FlatBy` with `exitBar()`, so `flatBy` / `gx` stay 140; `holds`, `mf`, `table` and `sideWired` / `sideHosts` unchanged. Exactly at their floors on `226c980`: `:203` (56), `:233` (63), `:389` `cutHosts` (51), `:453` (59), `:1326` `gateHosts` (63) and `cutHosts` (51), `d2Hosts` (95). The PR that takes a count below its floor lowers it, naming PS-14. Recompute at PR time.
- [ ] Add a dedicated PS-14 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, market entries on both sides, no `hostGate`, no `sandboxBook`, `StopOk` on structural and widened stop before `proposeSize`, event calendar enabled, RTH test not `IsRth()`, developing Own RTH profile).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Level: completed RTH 5m bar at a session extreme, same-slot volume z ≥ 2, close in the opposite 30% of its range, next 3 bars move ≥ 1 ATR5 away. Revisit: only after ≥ 12 bars, last 3 bars before it average range < 1.2 × ATR5. Entry: fade at market after the first rejection close at the level ± δ. Stop: level beyond by max(1 tick, floor). Target: developing POC, else 1 R. Flat 15:55 ET. Long mirror at a session low.

## 14. Locked decisions (Ettienne, 2026-12-29)

**0 open questions remain.** All 14 items are **Locked (Ettienne, 2026-12-29)**, by Ettienne's decisions of 2026-12-29 at 10:30 AM CT, which cover all 39 Batch 16 §14 items (12 / 13 / 14). Items 3 (departure), 6 (speed filter) and 8 (target) carry design-risk flags from the frequency sanity check.
1. **Data layout — Locked (Ettienne, 2026-12-29): Data1 = 1-minute, Data2 = 1-day (ADV20), `AdvDataStream = 2`; 5-minute bars built from Data1; the port's unread Data2 guard is dropped.** (§2.)
2. **Ledge bar — Locked (Ettienne, 2026-12-29): completed RTH 5m bar at the session extreme (session or swing extreme read as the session extreme), same-slot volume z ≥ `LedgeZ` (2) against the same clock slot of the last 20 full RTH sessions, close in the opposite 30% of its range; a newer candidate replaces an unconfirmed one, and a new candidate on either side is ignored while a confirmed ledge is live (`candidate-ignored`).** Alternative: also allow swing extremes inside the session. (§4 step 2.)
3. **Departure (design-risk flag) — Locked (Ettienne, 2026-12-29): within the next 3 completed 5m bars, price moves ≥ 1.0 × ATR5 away from the ledge extreme, with ATR5 = the RTH-only mean true range of the 14 completed RTH 5m bars before the candidate bar, frozen for the ledge; a trade beyond the level in that window drops the candidate.** The synthetic replay shows the departure test is not the strictest ledge condition (`no-departure` about 0.03–0.08 per month). Alternative: drop the departure test (the port), which admits ledges that never reversed. (§4 step 3.)
4. **Level — Locked (Ettienne, 2026-12-29): the ledge extreme (the high of a high ledge, the low of a low ledge).** Alternative: DV-05's beginning of the heavy-volume cluster. (§4 step 2.)
5. **Revisit and run-through (BLOCKER) — Locked (Ettienne, 2026-12-29): a completed 5m bar at least 12 bars after the ledge bar whose range reaches level ± δ, δ = `LevelTolTicks` (2); a completed 5m close beyond level ± δ on any bar after the departure confirmation and before a rejection, including bars 4–11, spends the ledge (`run-through`, Info).** Alternative: check run-throughs only from the revisit window onward (the draft reading), which gives about 0.3 entries per month at 0.8 instead of about 0.1–0.2. (§4 step 4.)
6. **Speed filter default (BLOCKER, design-risk flag) — Locked (Ettienne, 2026-12-29): `SpeedFilter = On`, average range of the 3 completed 5m bars before the revisit bar < `SlowRangeFrac` (1.2) × ATR5 (RTH-only ATR5 at the revisit bar); sweep on/off. Ettienne chose 1.2 on 2026-12-29 (the Rev 1.1 default was 0.8).** Synthetic replay with the run-through rule, entries per month (random walk / trending / mean-reverting): 0.8 → 0.22 / 0.14 / 0.22; 1.0 → 0.47 / 0.42 / 0.81; 1.2 → 0.72 / 0.56 / 1.14; off → 0.81 / 0.56 / 1.28. At 0.8 the filter removes most rejections, and 1.2 is close to off. The locked default is 1.2 (Ettienne, 2026-12-29). Alternative measurement: include the revisit bar itself, which can reject the very rejection bar that trades the setup. (§4 step 5, §1.)
7. **Entry — Locked (Ettienne, 2026-12-29): market at the next bar after the first rejection close (revisit bar closes back beyond level ∓ δ and in the far half of its range).** Alternative: DV-05 limit at the level, first touch. (§4 step 6.)
8. **Stop and target (design-risk flag) — Locked (Ettienne, 2026-12-29): stop level beyond by max(1 tick, cost floor); `StopOk` on both the structural and the widened stop before `proposeSize`; target developing Own RTH POC if at least 1 tick on the profit side of the entry, else 1 R.** Alternative: always 1 R (`TargetMode = OneR`). (§5.)
9. **Session and attempts — Locked (Ettienne, 2026-12-29): ledges are same-session only; one entry per trading day; `size-0` spends the ledge on purpose, because the entry is a market order at the rejection close and a later retry would be a different bar.** Alternative: carry a ledge into the next session. (§4 step 7.)
10. **Exit — Locked (Ettienne, 2026-12-29): single target, GX flat-by 15:55 ET, no break-even, no trail, no time stop.** (§5.)
11. **Sides — Locked (Ettienne, 2026-12-29): both sides, the long side as the written mirror.** (§5a.)
12. **Scope — Locked (Ettienne, 2026-12-29): PS-14 rules as the primary build; the merged DV-05 4-point checklist is not built.** (§1.)
13. **File — Locked (Ettienne, 2026-12-29): rebuild in place**, keeping `sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS` and the class name. (Current code.)
14. **Frequency sanity check — Locked (Ettienne, 2026-12-29): accept the §1 synthetic-replay estimate (about 0.6–1.1 entries per month on @ES at the locked `SlowRangeFrac` 1.2 with the run-through rule (synthetic replay: 0.72 / 0.56 / 1.14, item 6)) and verify it on the native smoke trace before any performance read; if confirmed ledges are common but entries are near zero, check items 5 and 6 first.** (§1, §10.)

## 15. Sources
Cat. PS-14, merged DV-05, §2.1, §2.3; `specs/strategies/00-programme-overview.md` rev 1.69 §3–§8, §7.6a, §7.9; `specs/strategies/44-av-07-climax-volume-bar-avwap.md`; `specs/strategies/43-ps-11-unratified-new-extreme-fade.md`; `specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-14); the *Strategy-planning phase* Page queue row 50; code on `origin/main` @ `226c980`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS`, `sandbox/_AV_07_ClimaxVolumeBar.Strategy.CS`, `sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_VW_04_FailedVWAPDefence.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Ledge bar, clock-slot z, opposite close | §4 step 2; §14 item 2 |
| Departure ≥ 1 ATR5 in 3 bars | §4 step 3; §14 item 3 |
| Revisit after ≥ 12 bars | §4 step 4; §14 item 5 |
| Slow approach | §4 step 5; §14 item 6 |
| Rejection close entry | §4 step 6; §14 item 7 |
| Stop level + floor; target POC / 1 R | §5; §14 item 8 |
| Structural and widened stop check | §4 step 6; §5; §12 |
| Frequency sanity check and window clash | §1; §10; §14 item 14 |
| `SandboxCompile` counts | §12 |
