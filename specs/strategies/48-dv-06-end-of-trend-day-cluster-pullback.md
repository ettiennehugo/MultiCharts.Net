# DV-06 · End-of-trend-day cluster pullback (into the NY close) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `TrendDayFrac` (0.7) is a fraction of the RTH range so far, `StopAtrFracLong` / `StopAtrFracShort` and `TargetAtrFracLong` / `TargetAtrFracShort` (0.15) are fractions of ATR20d; none of them is a percentage.

**Rev 1.1 (draft), Monday 28 Dec 2026 (CT).** First Batch 16 spec for DV-06 (build-order row 48 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after AV-04), written for Coder's technical review and Ettienne's §14 decisions. Ettienne approved drafting the Batch 16 strategy specs on 2026-12-28 at 9:07 PM CT. The Batch 16 scope (DV-06, PS-13, PS-14, rows 48–50) is the next three rows of that queue after row 47 (AV-04); the overview has no separate Batch 16 row. Checked against `origin/main` @ `226c980` (Batch 15 fully merged: code PRs #304 VW-04, #305 AV-03 and #306 AV-04, and spec PR #307, which took spec 46 to Rev 1.3 and the overview to rev 1.69): `specs/trading-idea-catalogue.md` (DV-06, §2.1, §2.3), `specs/strategies/00-programme-overview.md` rev 1.69, `specs/strategies/38-ps-12-trend-cluster-pullback.md` (resting-limit lifecycle, pause and resume, first touch), `specs/strategies/45-vw-04-failed-vwap-defence-reversal.md` (structure, intra-bar order, citation style), `/workspace/educator-notes/sandbox-studies/batch-01.md` (DV-06 port review) and `recheck-vs-stack.md`, and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_DV_06_EndOfTrend.Strategy.CS`, `sandbox/_PS_12_TrendClusterPullback.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–15 review lessons are built in (RTH bars tested by explicit ET close time through `IsRthValueBarEt`, never `IsRth()`; `rollResetOn(1)` checked on every closed Data1 bar before any early return; the intra-bar order roll check → day reset → pending-limit lifecycle → `exitBar()` → setup; `exitDisarm()` on every cancel path and the day reset; a resting limit resent only on RTH value bars inside the entry window, never overnight, because `gxPastFlatCutoff` returns `false` in the evening Globex session (`_CustomSignal.Strategy.CS:7929, :7944`); exact boundary equality; the structural **and** the widened stop checked against the planned entry before `proposeSize` (the AV-07 / VW-04 bug class); explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()`; once-per-run `ensureFloor()` behind `m_floorResolved`; a strategy-nested enum never named like a GX enum; closed bars only; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting; a frequency sanity check of every multi-condition setup and of its entry window). Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14 with a recommended default. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Late in a trend day, after the trend has slowed, the trend cohort defends the last heavy-volume zone it built near the trend extreme; small pullbacks into that zone in the trend direction tend to hold into the close (Cat. DV-06 "Why it might work [Dale]": "late-day calm after a trend day lets the trend cohort defend the last heavy-volume zone").
- **Source.** DV · Trader Dale video (end-of-trend-day cluster pullback), https://www.youtube.com/watch?v=ExX17Jp-uyo (Cat. DV-06).
- **Evidence.** **E** (+ Dale priority 2) · untested · books: neutral (Cat. DV-06; "late-day continuation VW-05 suggests the risk").
- **Rules (Cat. DV-06 [coding]):** *Filter:* trend day = RG-04 day-type trend at 14:00 ET (or close-to-open ≥ 0.7 × day range). *Level:* the HVN of the session profile nearest the trend extreme (the heavy volume near the low in a downtrend), formed in the last 3 hours. *Entry:* limit at its near edge in the trend direction (resistance in a downtrend = short; support in an uptrend = long). *Window:* 14:00–15:55 ET (ES); flat by session end. *Stop / target:* not stated → f × ATR20d, f ∈ {0.10, 0.15}.
- **Sweep (Cat. DV-06):** "f × window ∈ {13:30, 14:30 start} → 4". `StopAtrFracLong` / `StopAtrFracShort` ({0.10, 0.15}) and `WindowStartHHMM` ({1330, 1430}) are the registered sweep axes (§8.1).
- **Frequency (est.):** about 2–4 per month per market (Cat. DV-06). **Fails when:** late trend continuation (MOC flows, TS-03) (Cat. DV-06).
- **Needs:** F-PROF developing, RG-04, F-HVN (Cat. DV-06). This spec uses the range profile `RangeProfileAfter` and its `hvns` list; RG-04 is replaced by the catalogue's own close-to-open rule (§14 item 2). No shared engine is changed.
- **Test (Cat. DV-06):** K-RT within the same window, TS-03 drift control. **Kill:** no lift over K-RT.

**Frequency sanity check (up front).** Multi-condition setup: (a) a trend day at the window start, (b) an HVN whose near edge is on the pullback side of price, (c) a pullback that reaches that edge before the entry cut-off. Plausible rates on @ES: trend days by the 0.7 rule are roughly 1 session in 5–7 (about 3–4 per month); of those, perhaps half to two-thirds offer an HVN edge on the pullback side inside the late window and a pullback to it, giving roughly 2–3 fills per month, inside the catalogue's 2–4. Two design risks are flagged in §14: (i) **item 3**, the level profile — in a full-session profile the HVN nearest the trend extreme is often the morning balance, not the "last" heavy-volume zone, and its near edge can sit far from price, so few pullbacks reach it; the recommended default uses the profile of the last 3 hours, as the catalogue's "formed in the last 3 hours" says; (ii) **item 5**, the window — the catalogue window runs to 15:55 ET, but the entry cut-off (`NoEntryMinutesBeforeFlat` 25 before the 15:55 flat-by) stops new entries at about 15:30 ET, so the usable window is 14:00–15:30 ET (about 90 minutes). The setup itself completes at the window start (the level is fixed at 14:00), so completion time and window do not clash; the window is only shorter than the catalogue's.

## 2. Instruments and timeframes
- **Markets.** ES/NQ (port of 30m forex); 30m signal, 1m fill (Cat. DV-06). ES first; NQ as replication with its own RTH clock from the M-INSTR row (Prog §6 item 8).
- **Chart layout (PROPOSED – owner to confirm, §14 item 1).** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` (ADV20) and M-DAILY ATR20d as **Data2**, so the research chart sets `AdvDataStream = 2` (the input default stays 0 = not set, Prog §7.8.1). The port's header says "Data1 = 1-minute" and "Data2: Not applicable"; it reads no Data2. The 30-minute signal frame is not needed: the level comes from a 1-minute range profile and the trend test from session statistics.
- **Signal stream.** Session statistics (`Session`) and the range profile from closed Data1 bars; the trend test once at the window start; the resting limit managed on every closed Data1 bar. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)` (the port hard-codes 1).
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_VolumeProfileFuturesBase.Strategy.CS:423` → `_CmeSessionClock.Function.CS:373`). The port gates on `IsRth()` (`:191`). The rebuild tests RTH by `IsRthValueBarEt` on the Data1 bar's ET close.
- **Data.** 1m · W-M (agreed split §2.0.1); same-session levels only (no roll exposure) (Cat. DV-06).

## Current code on `main` (checked on `origin/main` @ `226c980`)
`sandbox/_DV_06_EndOfTrend.Strategy.CS` (class `_DV_06_EndOfTrend`, base `_VolumeProfileFuturesBase`, 290 lines) is a sandbox port with later shared fixes (the #159 sizer, the flat-by cut-off, `NoEntryMinutesBeforeFlat`). It uses GX for exits (`GxOrderPrefix = "DV06"; createGxOrders();`, `:174`; `exitBar()`, `:184`; `arm()`, `:226–246`) but enters through the old gate path: `Gate` / `ExitMode` inputs (`:160–161`), `entryGateNeeds`, `hostGate` (`:258–262`), `entryCutoff()` (`:250–256`), `honorExit()` (`:266`) and a resting book `sandboxBook()` (`:190`, `:269–285`) with `m_resting.On = true`. Educator review status: **bug** — "HVN is chosen nearest the *wrong* session extreme" (`batch-01.md` DV-06; `recheck-vs-stack.md` line 82 "STILL PRESENT"). On `226c980` the code reads `up ? Math.Abs(n.peak - s.rthHigh) : Math.Abs(n.peak - s.rthLow)` with the comment "Coder 2026-11-22: the peak nearest the trend extreme", so the inverted choice is fixed on `main`; the rebuild keeps the corrected rule. Further gaps: the trend test and the level are re-evaluated on every bar from 14:00 (`:192–193`), so the level moves during the window; the window is tested on the bar's ET stamp against `m_rthValueEnd`; the profile covers the whole session since the open (`RangeProfileAfter(1, m_open, Bars.Time[0])`, `:195`); the near edge is `pick.high` for a long and `pick.low` for a short (`:204`), with no check that price is on the pullback side; the limit is armed even when price is already at or through the edge; the cost floor is read per call (`optionalCostFloor(1)` in `widen()`, `:216`); `m_restQty = 1` (`:209`). DV-06 is in `SizerBatch4` (`tests/SandboxCompile/Program.cs:525`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Trend day | Once, on the Data1 bar with ET close = `WindowStartHHMM` (14:00): \|close − `Session.rthOpen`\| ≥ `TrendDayFrac` (0.7) × (`Session.rthHigh` − `Session.rthLow`); direction from the sign (§14 item 2) | same rule, re-tested on every bar from RthStart + 270 minutes (`:192–194`) |
| Level profile | Range profile of the last 3 hours of RTH before the window start (`RangeProfileAfter`) (§14 item 3) | whole session since the open (`:195`) |
| HVN | HVN whose `peak` is nearest the trend extreme (high on an up day, low on a down day); ties take the higher peak (§14 item 3) | same rule now (`:197–203`) |
| Near edge | Long: HVN `high`; short: HVN `low`; must be strictly on the pullback side of the window-start close (§14 item 4) | same edges (`:204`), no side check |
| Entry | Resting limit `DV06LE` / `DV06SE` at the near edge from the window start until the cut-off; first touch only (§14 item 4) | limit through `sandboxBook()` (`:209`) |
| Stop | Near edge ∓ `StopAtrFrac` (0.15) × ATR20d, widened to the cost floor (§14 item 6) | 0.15 × ATR20d, `widen()` per call (`:205–206`) |
| Target | Near edge ± `TargetAtrFrac` (0.15) × ATR20d (§14 item 7) | 0.15 × ATR20d (`:207`) |
| Window | Limit armed at 14:00 ET, working on RTH value bars until the entry cut-off (about 15:30 ET) (§14 item 5) | RthStart + 270 to `m_rthValueEnd` (`:192`) |
| Exit | GX flat-by 15:55 ET (§14 item 8) | GX `FlatBy` |
| Rolls | No entry on a roll-window day; state cleared on `rollResetOn(1)` | `rollSkip()` (`:191`) |
| News | Tier-1 `EventBlackout`; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `hostGate` / `entryCutoff()` |
| PortfolioFamily | `"DV"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 11)
- Keep the file and class name `sandbox/_DV_06_EndOfTrend.Strategy.CS` / `_DV_06_EndOfTrend` and rebuild it in place. No derived class depends on it.
- Drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting` and its fields, `sized()` and `widen()` (replaced by the once-per-run floor). Keep limit `DV06LE` / `DV06SE` (`OrderCreator.Limit`, `Contracts.UserSpecified`), sent through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(` and sized with the direct 4-argument `proposeSize`.
- Keep `RangeProfiles.enabled = true;` in `Create()`.

## 3. Engines
- **Session statistics.** `Session` (`_VolumeProfileFuturesBase.Strategy.CS:417`): `rthOpen`, `rthHigh`, `rthLow` (`:392`) of the current RTH session, read on the window-start bar.
- **Range profile (F-PROF, F-HVN).** `VpExtra RangeProfileAfter(int stream, DateTime t0, DateTime t1)` (`_VolumeProfileBase.Strategy.CS:3353`): profile of the closed bars with t0 < time ≤ t1 (exclusive start). `VpExtra.hvns` (`:195`) is a `List<Node>`; `Node` has `low`, `high`, `peak`, `peakVol`, `strength`, `isPoc` (`:82–89`). `RangeProfiles.enabled = true;` in `Create()` (port `:174`). `RangeStatsOf(e)` (`:3430`) gives `coverage`; a profile with coverage < 0.95 is treated as missing (`no-profile`).
- **M-DAILY (ATR20d).** `NeedsDaily = true; DailyConfig.atrRestartOnRoll = false; DailyConfig.atrLength = 20;` before `base.StartCalc()` (port `:180`); `DailyConfig.dataStream = 2` (the Data2 daily series, §14 item 1). `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`) is `NaN` until warm → `warmup`.
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate` (`:273`), `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`). DV-06 reads no prior or composite profile, so `profileCrossesRoll` is not needed.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`); `EventBlackout` (`_CustomSignal.Strategy.CS:1672`). `newsWindow()`, `minutesToNews()`, `ensureFloor()` and `barMinutes(int ds)` are strategy-private helpers copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:767–800`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION, RG-04, M-AVWAP and M-TOD are not used. No shared engine is changed.

## 4. Entry rules (long shown: trend-up day; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; as PS-12 spec 38 §4).** (00) **Roll reset:** check `rollResetOn(1)` on **every** closed Data1 bar, before any early return; on a hit, cancel any pending limit (`exitDisarm()` when `GxArmed` while flat) and clear the day's setup (`roll-window`). (0) Day reset (step 1). (1) Pending-limit lifecycle (§5): fill check, same-bar fill-and-exit check, pause / resume, touch and cancel checks. The lifecycle runs **before** `exitBar()`, as PS-12 does, so a fill on this bar is seen by GX on the same bar. (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) Window-start evaluation (step 2) on the Data1 bar whose ET close equals `WindowStartHHMM`. (4) First send of a newly armed limit in the same `CalcBar`.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), cancel any pending limit left from the previous day (`exitDisarm()` when `GxArmed` while flat) and clear the attempt flag, the trend direction, the level, the edge and the armed state. `StartCalc` clears all state.
2. **Trend day and level (§14 items 2–4), once per day.** On the closed Data1 bar whose ET close equals `WindowStartHHMM` (14:00 ET): let span = `Session.rthHigh` − `Session.rthLow` and move = close − `Session.rthOpen` of that bar. **Trend-up** when span > 0 and move ≥ `TrendDayFrac` × span (0.7; equality qualifies); **trend-down** when move ≤ −0.7 × span; otherwise `no-trend` (once per day). ATR20d `NaN` → `warmup`. Then build the level profile: `RangeProfileAfter(1, t0, t1)` with t1 = this bar's time and t0 = t1 − `LevelLookbackMinutes` (180) (exclusive start, so the bars closing in (11:00, 14:00]); missing profile, coverage < 0.95 or no HVN → `no-profile`. **Pick** the HVN whose `peak` is nearest the trend extreme: up day → smallest \|peak − `Session.rthHigh`\|; down day → smallest \|peak − `Session.rthLow`\|; ties take the HVN with the higher `peak`. **Near edge** (long) = the picked HVN's `high`. The edge must be strictly below this bar's close (price must pull back down to it); otherwise `edge-not-below` (no setup). If this bar's low is already at or below the edge (`Bars.Low[0] <= edge`), price is already at the level: `edge-touched` (no setup, first touch spent).
3. **Arm (§14 item 4).** Planned entry = edge. Structural stop = edge − `StopAtrFracLong` × ATR20d; widened stop = the structural stop moved down to edge − `m_floorTicks` × tick when closer; target = edge + `TargetAtrFracLong` × ATR20d. **Stop check (AV-07 / VW-04 bug class):** `StopOk(side, edge, structural)` **and** `StopOk(side, edge, widened)` — each stop at least 1 tick below the edge — otherwise skip `stop-beyond-entry` (attempt used); both checks run **before** `proposeSize`. Then `no-target` if the target is not at least 1 tick above the edge, the gates of step 4, and the sizer (q ≥ 1). Then `exitPlan` and the first `Send` of buy limit `DV06LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(edge, m_q)` in the same `CalcBar`; set `m_armed = true`.
4. **Gates.** No arm or send on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open (`position-open`), when the day's attempt is used (`attempt-used`), or when `Side` blocks the side (`side-off`). An `event-blackout` or `news` block at the window start keeps the attempt: the setup stays pending and is armed on the next closed Data1 bar on which the block has cleared, if the edge has not been touched meanwhile (`touch-while-blocked` spends it) and the entry window is still open.
5. **Attempts (§14 item 9).** One attempt per trading day, both sides together (the trend direction sets the side). Consumed when the limit fills, or by a `size-0` / `stop-beyond-entry` / `no-target` / `side-off` skip at the arm. `no-trend`, `no-profile`, `edge-not-below`, `edge-touched` and roll clears do not use the attempt. A cancelled or expired limit does not give a used attempt back.
6. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`). A signal on a side that `Side` blocks is skipped `side-off` at the arm and uses the day's attempt.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Pending-limit lifecycle** | Direct lifecycle, no `sandboxBook()`. On each closed Data1 bar while the limit is pending (`m_armed`): (a) fill check — position open → filled; the attempt is used; **same-bar fill and exit:** while flat, `m_armed && !GxArmed` means the limit filled and GX closed the trade on the same bar (`gxNoteEmbeddedFillStop`, `_CustomSignal.Strategy.CS:8108–8116`): the attempt stays used, clear the pending limit and never resend; (b) first touch — if `Bars.Low[0] <= edge` and the position is still flat after the fill check, the touch is consumed whether or not the limit filled (a limit needs a trade-through to fill, Prog §7.9 item 4): cancel `touch-unfilled` (level spent); (c) cancel at the entry cut-off (`entry-expired`), on a roll-window day or `rollResetOn(1)` (`roll-window`), and at the day reset; (d) while `EventBlackout` or `newsWindow()` holds, outside RTH value bars, or while `entryOpen()` is false, do not resend (paused); a touch while paused spends the level (`touch-while-paused`); (e) otherwise, only on an RTH value bar (`IsRthValueBarEt`) inside the entry window, resend through `(entryOpen() ? m_le : null)?.Send(edge, m_q)`; `exitPlan` again only when `q != m_restQty \|\| !GxArmed`. **Cancel paths:** every cancel clears the pending limit, `m_armed` and `m_restQty`, and calls `exitDisarm()` (`_CustomSignal.Strategy.CS:8119`) when `GxArmed` while flat. The edge, stop and target are frozen at the arm; q is recomputed on each send. The limit is never carried overnight. | PS-12 spec 38 §5 |
| **Initial stop** | Edge − `StopAtrFracLong` × ATR20d (0.15), ATR20d read at the window start, frozen; widened to `m_floorTicks` ticks below the edge when closer. `DV06LS`. `StopOk` on both the structural and the widened stop before `proposeSize` (§4 step 3). | Cat. DV-06 "f × ATR20d, f ∈ {0.10, 0.15}" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` into `m_floorTicks` behind `m_floorResolved`, with `m_floorResolved = false` in `StartCalc` / `resetRun` (as `sandbox/_PS_19_PoorHighRun.Strategy.CS:767`); never per call as the port's `widen()` (`:216`). @ES floor 14 ticks. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Edge + `TargetAtrFracLong` × ATR20d (0.15), frozen at the arm. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − edge`. | Cat. DV-06 (1:1 bracket in the port, `:207`) |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Cat. DV-06 "flat by session end" |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | §14 item 8 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly (the port's `hold ? … : …` branches are dropped). `GxOrderPrefix = "DV06"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: buy limit `DV06LE` (`m_le`) / sell limit `DV06SE` (`m_se`), `OrderCreator.Limit`, `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`): `DV06LS` / `DV06SS`, `DV06LT` / `DV06ST`, `DV06LX` / `DV06SX`, `DV06LF` / `DV06SF`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. A limit filled on a bar whose low also reaches the stop is resolved by GX's same-bar precedence. | Prog §7.4 |

### 5a. Short side, rule by rule (trend-down day; mirror)
| Item | Short rule |
|---|---|
| Trend day | At the window start: close − `Session.rthOpen` ≤ −`TrendDayFrac` × span. |
| HVN | HVN whose `peak` is nearest `Session.rthLow`; ties take the higher peak. |
| Near edge | The picked HVN's `low`; must be strictly above the window-start close, else `edge-not-above`; `Bars.High[0] >= edge` on the window-start bar → `edge-touched`. |
| Entry | Sell limit `DV06SE` at the edge. |
| Touch | `Bars.High[0] >= edge`. |
| Stop | Edge + `StopAtrFracShort` × ATR20d, cost-floored; `StopOk` on the structural and the widened stop (each at least 1 tick above the edge). `DV06SS`. |
| Target | Edge − `TargetAtrFracShort` × ATR20d. `DV06ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. The stop always exists, so `_PortSize.Propose`'s missing-stop rejection (`_PortMM.Function.CS:817–818`) does not arise.
- **Size** q = `proposeSize(side, edge, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at the arm and on each pending bar, replacing the port's 3-argument `sized()` helper (`:225`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule (§9).
- **M-PORT.** `protected override string PortfolioFamily { get { return "DV"; } }`. DV-06 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Trend test and level once at the `WindowStartHHMM` close (14:00 ET); the limit works on RTH value bars from then until the entry cut-off; it is never resent outside RTH value bars, so it cannot rest or fill in the evening Globex session.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the arm and pauses a pending limit; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`. Late-day releases (for example 14:00 ET) are usually tier 2 and do not block.
- **Holidays.** A no-RTH day has no window-start bar and no setup. An early close at or before 14:00 ET has no window-start bar; an early close after 14:00 moves the flat-by and the entry cut-off, and the limit is cancelled at that cut-off.
- **Rolls.** `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement (`Off` on a non-futures symbol); no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); `rollResetOn(1)` on any closed Data1 bar cancels a pending limit and clears the setup (`roll-window`). Levels are same-session only.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `WindowStartHHMM` | int | 1400 | ET HHMM | 1200–1500 | Sweep axis {1330, 1430} (Cat. DV-06) | Trend test, level and first limit send |
| `TrendDayFrac` | double | 0.7 | fraction of RTH range so far | (0, 1] | Fixed (Cat. DV-06) | Trend-day threshold |
| `LevelLookbackMinutes` | int | 180 | minutes | 30–390 | Fixed (Cat. DV-06 "last 3 hours") | Level profile window before the window start |
| `StopAtrFracLong` / `StopAtrFracShort` | double | 0.15 | × ATR20d | (0, 1] | Sweep axis {0.10, 0.15} | Stop distance beyond the edge |
| `TargetAtrFracLong` / `TargetAtrFracShort` | double | 0.15 | × ATR20d | (0, 1] | Fixed | Target distance beyond the edge |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

The profile coverage minimum (0.95) and the ATR20d length (20) are constants.

```csharp
public enum ESide { Both, LongOnly, ShortOnly }   // default Both
```

`Gate` and `ExitMode` are dropped.

**Input validation.** `StartCalc` checks `WindowStartHHMM` is a valid HHMM between 1200 and 1500, `0 < TrendDayFrac <= 1`, `30 <= LevelLookbackMinutes <= 390`, `0 < StopAtrFracLong / StopAtrFracShort <= 1`, `0 < TargetAtrFracLong / TargetAtrFracShort <= 1`, `0 <= NewsExitMinutes <= 120` and `NoEntryMinutesBeforeFlat >= 0`; any value outside its range logs an `Error` naming the input and throws `ArgumentException`. Enum inputs are typed; no `Enum.Parse` or reflection.

### 8.2 Long / Short input pairs
`StopAtrFracLong` / `StopAtrFracShort` and `TargetAtrFracLong` / `TargetAtrFracShort` are paired; the defaults are equal on both sides.

## 9. Logging
Prog §8, prefix `DV-06`. Per-line `File.AppendAllText` through the base trace.
- `DV-06 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `WindowStart`, `TrendDayFrac`, `LevelLookback`, `StopAtrFrac`, `TargetAtrFrac`, `Side`, `daily(Data2)`, `family(DV)`.
- `DV-06 DAY time() move() span() frac() dir() atr20d()` once per day at the window start (Info); `DV-06 LEVEL hvns() peak() low() high() edge() close()` (Journal); `DV-06 ARM side() edge() stop() target() q()`.
- **Skip reasons** through `logSkip(reason, detail)` (`_CustomSignal.Strategy.CS:6140`; Info, rate-limited per reason per trading day), each with the reason, risk$ (when a stop exists) and the binding cap or rule:

| Reason | When | Attempt |
|---|---|---|
| `warmup` | ATR20d `NaN` | — |
| `no-trend` | not a trend day at the window start | — |
| `no-profile` | level profile missing, coverage < 0.95 or no HVN | — |
| `edge-not-below` / `edge-not-above` | near edge not on the pullback side of the window-start close | — |
| `edge-touched` | window-start bar already at or through the edge | — |
| `stop-beyond-entry` | structural or widened stop not ≥ 1 tick beyond the edge | used |
| `no-target` | target not ≥ 1 tick beyond the edge | used |
| `size-0` | sizer q < 1 at the arm or while pending | used |
| `side-off` | `Side` blocks the side | used |
| `touch-unfilled` | first touch while working, limit not filled | used (level spent) |
| `touch-while-paused` / `touch-while-blocked` | edge touched while paused or blocked | kept (level spent) |
| `entry-expired` | pending limit cancelled at the entry cut-off | used |
| `roll-window` | roll-window day or `rollResetOn(1)` | kept |
| `event-blackout` / `news` | tier-1 blackout / `NewsExitMinutes` window at the arm | kept |
| `entry-cutoff` | `entryOpen()` false at the arm | kept |
| `position-open` | a position is open | kept |
| `attempt-used` | the day's attempt is used | — |

- `DV-06 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)`.
- Journal-level lines written from `CalcBar` are guarded once per day or on change. Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()` (port `:180`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. DV-06).** K-RT within the same window (random-time entries in 14:00–15:30 ET on trend days, same bracket) and the TS-03 drift control. **Kill:** no lift over K-RT. Report longs and shorts separately (K-DR) and the 4 sweep cells separately.
- **Frequency check (native trace).** Count `DV-06 DAY` trend days, `LEVEL`, `ARM`, fills and each skip reason on the @ES 2024 smoke run; compare with the §1 estimate (about 2–3 fills per month). Zero arms with many trend days points to the level rule (item 3) or the edge-side rule (item 4).
- **Off-MC tests** (new `tests/Dv06Tests`, PS-12 / VW-04 layout): pure `internal static class _Dv06Rules` outside `#if !DV06_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: trend test with move equal to 0.7 × span qualifies, just below fails; trend-down mirror; evaluated once at the window start (later bars do not re-evaluate); level profile covers (11:00, 14:00]; HVN nearest the trend extreme (up day → high, down day → low), tie → higher peak; near edge = HVN high (long) / low (short); edge not strictly below the close → `edge-not-below`; window-start bar low at the edge → `edge-touched`; limit at the edge; first touch consumes the level, filled or not; touch while paused → `touch-while-paused`; limit not resent outside RTH value bars or in the evening session; cancel at the cut-off; `StopOk` on the structural and the widened stop before `proposeSize` (a structural stop on the edge with floor 14 and with floor 0 → `stop-beyond-entry`); floor widening from the stored `m_floorTicks`; target edge + 0.15 × ATR20d; same-bar fill and exit while flat never resends; every cancel path disarms GX while flat; `rollResetOn(1)` before any early return; blackout at the window start keeps the setup pending; `side-off` uses the attempt; invalid inputs → Error + throw; short mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, data through 2024-12-31 only, `AllocationPct = 0.50`, `TraceLevel = Journal`; re-insert the signal after the compile. ATR20d needs about 20 sessions of warm-up.

## 11. Acceptance criteria
Prog §6 plus the catalogue §2.3 controls. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_DV_06_EndOfTrend.Strategy.CS` in place (§14 item 11); keep `[IOGMode(IOGMode.Disabled)]`, `RangeProfiles.enabled = true;` and the GX exits; drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()` and `widen()`; entries `DV06LE` / `DV06SE`, `OrderCreator.Limit`, `Contracts.UserSpecified`. **Never add the file to `PLStudies.csproj`.**
- [ ] RTH tested by ET close time through `IsRthValueBarEt`, never `IsRth()`; header §8: "Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."; `NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20;`.
- [ ] Window-start evaluation once per day; last-3-hour level profile; HVN nearest the trend extreme; near edge; resting-limit lifecycle before `exitBar()` with the same-bar fill-and-exit check; `exitDisarm()` on every cancel path and the day reset; stop; target; short mirror (§3–§5a).
- [ ] `StopOk` on both the structural and the widened stop before `proposeSize`; once-per-run `ensureFloor()` with `m_floorResolved = false` in `StartCalc` / `resetRun`; event calendar in `Create()`; `newsWindow()`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `rollResetOn(1)` on every closed Data1 bar before any early return; RTH-only resend gate.
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`, `BreakEven = EBreakEven.Off`, `TrailMode = ETrailMode.None`, `MaxHoldDays = 0`, `mkt.BarMinutes = barMinutes(1)`.
- [ ] Nested `ESide`; Long/Short pairs; `PortfolioFamily` = `"DV"`; roll gate `IsRollWindow(day) || rollOn(1)`; `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement, the non-futures `Off` line and the header roll line kept.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; the 4-argument `proposeSize` on the entry path; `Contracts.UserSpecified`; `optionalCostFloor(1)`. `NoEntryMinutesBeforeFlat` (constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `226c980` (counting run, 7064 checks passed): `:203` gate hosts 56 (`>= 56`), `:233` wired 63 (`>= 63`), `:256` `books` 23 (`>= 23`), `:389` `cutHosts` / `cutOwn` 51 / 65 (`>= 51` / `>= 49`), `:453` `sandboxBook` windows 59 (`>= 59`), `:990–991` `flatBy` / `gx` == 140, `:992` owner holds 19, `:994` `mf` 8 (`>= 8`), `:1063` `maxHold1` 3, `:1066` `holds == 36 && byHeader == 12`, `:1241` `table` 214 (`>= 213`), `:1326` `gateHosts` 63, `cutHosts` 51, `d2Hosts` 95 (`>= 95`), `:1361` `sideWired` / `sideHosts` 7 / 9. **DV-06 effect:** the port carries `Gate` / `hostGate` / `entryCutoff()` and a `sandboxBook()` with `m_resting.On = true`. Moving to the own-entry `entryOpen()` pattern lowers `:203`, `:233`, `:389` `cutHosts`, `:1326` `gateHosts` and `cutHosts` by 1 each and raises `cutOwn` by 1; dropping `sandboxBook()` lowers `:256` `books` and `:453` by 1 each; `d2Hosts` is unchanged (the port has no Data2 guard). The port already selects `ESessionExit.FlatBy` with `exitBar()`, so `flatBy` / `gx` stay 140; `holds`, `mf`, `table` and `sideWired` / `sideHosts` unchanged. **Exactly at their floors on `226c980`:** `:203` (56), `:233` (63), `:256` (23), `:389` `cutHosts` (51), `:453` (59), `:1326` `gateHosts` (63) and `cutHosts` (51), `d2Hosts` (95). The PR that takes a count below its floor lowers it, naming DV-06.
- [ ] Add a dedicated DV-06 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, limit entries on both sides, no `hostGate`, no `sandboxBook`, `StopOk` on structural and widened stop before `proposeSize`, RTH-only resend, `exitDisarm()` in the cancel helper, event calendar enabled, RTH test not `IsRth()`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: trend day at 14:00 ET (\|close − RTH open\| ≥ 0.7 × RTH range so far). Level: HVN of the last-3-hour range profile nearest the trend extreme; near edge (HVN high for longs, low for shorts). Entry: resting limit at the near edge from 14:00 ET until the entry cut-off, first touch only. Stop: edge ∓ 0.15 × ATR20d, ≥ floor. Target: edge ± 0.15 × ATR20d. Flat 15:55 ET. Short mirror on a trend-down day.

## 14. Open decisions (PROPOSED – owner to confirm)

**12 open questions**, each with a recommended default, for Ettienne to lock in one pass after Coder's review. Items 3 (level profile) and 5 (window) carry design-risk flags from the frequency sanity check.
1. **Data layout — Recommended default: Data1 = 1-minute, Data2 = 1-day (ADV20 and M-DAILY ATR20d, `DailyConfig.dataStream = 2`), `AdvDataStream = 2`; no 30-minute series.** Alternative: ATR20d aggregated from Data1 (`DailyConfig.dataStream = 0`). (§2, §3.)
2. **Trend day — Recommended default: evaluated once on the Data1 bar with ET close = `WindowStartHHMM` (14:00): \|close − RTH open\| ≥ 0.7 × (RTH high − RTH low so far), equality qualifies; direction from the sign.** Alternative: RG-04 day-type trend at 14:00. (§4 step 2.)
3. **Level profile (design-risk flag) — Recommended default: the range profile of the last 3 hours before the window start ((11:00, 14:00] ET), matching the catalogue's "formed in the last 3 hours"; the HVN whose `peak` is nearest the trend extreme (ties → higher peak).** Alternative: the whole-session profile since the RTH open (the port), whose HVN nearest the extreme is often the morning balance and can sit far from price. (§4 step 2.)
4. **Entry — Recommended default: resting limit at the picked HVN's near edge (HVN `high` for a long, `low` for a short), armed at the window start, first touch only; the edge must be strictly on the pullback side of the window-start close, and a window-start bar already at the edge gives no setup.** Alternative: the HVN peak as the level; or a market entry on the first rejection close at the edge. (§4 steps 2–3, §5.)
5. **Window (design-risk flag) — Recommended default: limit armed at 14:00 ET and working on RTH value bars until the entry cut-off (about 15:30 ET); sweep `WindowStartHHMM` ∈ {1330, 1430}; the limit is never resent outside RTH.** Alternative: extend entries toward 15:55 by lowering `NoEntryMinutesBeforeFlat` for this study only. (§4, §7.)
6. **Stop — Recommended default: edge ∓ `StopAtrFrac` (0.15) × ATR20d, widened once to the cost floor; `StopOk` on both the structural and the widened stop before `proposeSize`.** Alternative: 0.10 × ATR20d (the other sweep value). (§5.)
7. **Target — Recommended default: edge ± `TargetAtrFrac` (0.15) × ATR20d (1:1 with the default stop).** Alternative: the session extreme (trend high / low). (§5.)
8. **Exit — Recommended default: single target, GX flat-by 15:55 ET, no break-even, no trail, no time stop.** (§5.)
9. **Attempts — Recommended default: one attempt per trading day, both sides together; a fill or a `size-0` / `stop-beyond-entry` / `no-target` / `side-off` skip at the arm uses it.** (§4 step 5.)
10. **Sides — Recommended default: both sides (trend-up → long, trend-down → short), nested `ESide` default `Both`.** Alternative: one side only. (§5a.)
11. **File — Recommended default: rebuild in place**, keeping `sandbox/_DV_06_EndOfTrend.Strategy.CS` and the class name. (Current code.)
12. **Frequency sanity check — Recommended default: accept the §1 estimate (about 2–3 fills per month on @ES) and verify it on the native smoke trace before any performance read; if the last-3-hour profile yields no HVN on most trend days, run the whole-session profile (item 3 alternative) as a registered variant.** (§1, §10.)

## 15. Sources
Cat. DV-06, §2.1, §2.3; `specs/strategies/00-programme-overview.md` rev 1.69 §3–§8, §7.6a, §7.9; `specs/strategies/38-ps-12-trend-cluster-pullback.md`; `specs/strategies/45-vw-04-failed-vwap-defence-reversal.md`; `/workspace/educator-notes/sandbox-studies/batch-01.md` (DV-06); `/workspace/educator-notes/sandbox-studies/recheck-vs-stack.md`; the *Strategy-planning phase* Page queue row 48; code on `origin/main` @ `226c980`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_DV_06_EndOfTrend.Strategy.CS`, `sandbox/_PS_12_TrendClusterPullback.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Trend day at 14:00 | §4 step 2; §14 item 2 |
| HVN nearest the trend extreme, last 3 hours | §4 step 2; §14 item 3 |
| Limit at the near edge, first touch | §4 steps 3–4; §5; §14 item 4 |
| Window 14:00 to the cut-off | §7; §14 item 5 |
| Stop / target 0.15 × ATR20d | §5; §14 items 6–7 |
| Structural and widened stop check | §4 step 3; §5; §12 |
| Frequency sanity check | §1; §10; §14 item 12 |
| `SandboxCompile` counts | §12 |
