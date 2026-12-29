# PS-13 · Volume-accumulation breakout: first-touch retest (merged DV-03) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `BoxAtrFrac` (1.5) and `BreakoutAtrFrac` (1.5) are multiples of ATR15m, `FollowThroughFrac` (1.0) is a multiple of the box width, and `StopAtrFracLong` / `StopAtrFracShort` (0.10) are fractions of ATR200d; none of them is a percentage.

**Rev 1.1 (draft), Monday 28 Dec 2026 (CT).** First Batch 16 spec for PS-13 (build-order row 49 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after DV-06), written for Coder's technical review and Ettienne's §14 decisions. Ettienne approved drafting the Batch 16 strategy specs on 2026-12-28 at 9:07 PM CT. The Batch 16 scope (DV-06, PS-13, PS-14, rows 48–50) is the next three rows of that queue after row 47 (AV-04); the overview has no separate Batch 16 row. Checked against `origin/main` @ `226c980` (Batch 15 fully merged: code PRs #304 VW-04, #305 AV-03 and #306 AV-04, and spec PR #307, which took spec 46 to Rev 1.3 and the overview to rev 1.69): `specs/trading-idea-catalogue.md` (PS-13 and its merged DV-03, §2.1, §2.3), `specs/strategies/00-programme-overview.md` rev 1.69, `specs/strategies/38-ps-12-trend-cluster-pullback.md` (resting-limit lifecycle, pause and resume, first touch, RTH-only resend), `specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md` (Batch 16 format), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-13 port review: minor gaps), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_13_RotationVolumeLevel.Strategy.CS`, `sandbox/_PS_12_TrendClusterPullback.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_VW_04_FailedVWAPDefence.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–15 review lessons are built in (RTH bars tested by explicit ET close time through `IsRthValueBarEt`, never `IsRth()`; `rollResetOn(1)` checked on every closed Data1 bar before any early return; the intra-bar order roll check → session reset → pending-limit lifecycle → `exitBar()` → setup; `exitDisarm()` on every cancel path; a resting limit resent only on RTH value bars inside the entry window, never overnight, because `gxPastFlatCutoff` returns `false` in the evening Globex session (`_CustomSignal.Strategy.CS:7929, :7944`); exact boundary equality; the structural **and** the widened stop checked against the planned entry before `proposeSize` (the AV-07 / VW-04 bug class); explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()`; once-per-run `ensureFloor()` behind `m_floorResolved`; a strategy-nested enum never named like a GX enum; closed bars only; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting; a frequency sanity check of every multi-condition setup and of its entry window). Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14 with a recommended default. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A rotation with a heavy-volume price that is then left with a strong move marks where the move's sponsors built positions. They defend the first retest (Cat. PS-13).
- **Source.** PS · Dale VP setup "volume accumulation"; merged DV-03 · Trader Dale video (rotation → trend, first retest) (Cat. PS-13).
- **Evidence.** **E** · untested · Lit: Book (Cat. PS-13). Merged DV-03: E, Dale priority 4.
- **Rules (Cat. PS-13):** *Filter:* a rotation of ≥ 6 bars on 15m with range ≤ 1.5 × ATR15m, then a breakout bar closing outside with range ≥ 1.5 × ATR15m. *Level:* the highest-volume price in the rotation. *Entry:* first touch (limit) or first 5m HL after touch; first touch only (Dale discard rule; level valid 30–40 days on daily, 5 sessions intraday). *Stop:* 10–20% of the 200-day daily ATR (Dale), floored. *Target:* before the next cluster.
- **Merged DV-03 adds:** follow-through — price reaches ≥ 1 × box width beyond the box before any retest; level variant A = rotation POC, variant B = near edge of the HVN containing the POC; rotation length R ∈ {6, 12}; bracket f × ATR20d or DV-24.
- **Sweep (Cat. PS-13):** "stop ∈ {10%, 20%} of ATR200d; entry ∈ {limit, HL} → 4". `StopAtrFracLong` / `StopAtrFracShort` ({0.10, 0.20}) and `EntryMode` ({Limit, Hl}) are the registered sweep axes (§8.1). The DV-03 sweep (R ∈ {6, 12}; level ∈ {POC, near HVN edge}; exit ∈ {fixed, DV-24} → 8) is not run (§14 item 11).
- **Frequency (est.):** 2–6 per month (Cat. PS-13); DV-03: ES 30m about 3–6 per month. **Fails when:** the breakout fails (then the level is resistance, not support).
- **Needs:** F-HVN, F-PROF; ✓ M-DAILY (`DailyConfig.atrLength` = 200). This spec uses `RangeProfileAfter` for the rotation profile and M-DAILY with `atrLength = 200` for ATR200d. No shared engine is changed.
- **Test (Cat. PS-13):** K-FL, K-ST (touches after a level has already been tested; Dale says these should be worse; testable). **Kill:** first touches ≤ stale touches.

**Frequency sanity check (up front).** Multi-condition setup: (a) a 6-bar 15m rotation with range ≤ 1.5 × ATR15m, (b) a breakout bar closing outside with range ≥ 1.5 × ATR15m, (c) a first retest of the rotation POC within 5 sessions, inside the RTH entry window. Tight 6-bar rotations are common on @ES 15m (several per week), and wide breakout bars are less common, so qualifying breakouts are plausibly a few per week. The binding question is (c): the level sits inside the rotation, so price must come back through the breakout edge to reach it, and a touch at any time — including overnight — spends it. If overnight and evening touches spend levels, a large share of levels is spent before the RTH window opens, and fills could fall toward or below the low end of 2–6 per month. Recommended default (§14 item 6): only touches on RTH value bars spend the level, and the count of levels touched only outside RTH is logged so the effect can be read. With that rule, roughly 3–5 fills per month is plausible, inside 2–6. **Entry-window clash:** the setup completes on a 15m breakout close at any hour, including overnight; the limit is only sent from 09:45 ET to the entry cut-off (about 15:30 ET). A level armed overnight is therefore not lost: it waits for the next RTH window while it stays valid (5 sessions), so completion time and window do not clash, but a level armed late in RTH has little of that session left and relies on the following sessions. The DV-03 follow-through (≥ 1 × box width beyond the box before any retest) is not required by default (§14 item 4): it removes levels that are retested early, which lowers frequency further.

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL; 15m/30m (Cat. PS-13). ES first; NQ and CL as replication with their own RTH clocks from the M-INSTR row (Prog §6 item 8). MiniPC dxFeed has no 2024 1-minute `@CL` history (0 bars, checked 2026-12-06).
- **Chart layout (PROPOSED – owner to confirm, §14 item 1).** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 15-minute** (rotation, breakout, ATR15m), plus a separate **1-day** series for `ThreeCap` (ADV20) and M-DAILY ATR200d as **Data3**, dxFeed continuous unadjusted, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port's header already says "Data1 = @ES 1m, Data2 = @ES 15m"; it has no daily series and builds its own ATR200d from Data1 Globex days.
- **Signal streams.** Rotation and breakout on closed Data2 15-minute bars (`HtfClosedBar(2, …)`, `_CustomSignal.Strategy.CS:4037`), detected on the Data1 bar that closes with them; the rotation profile from Data1 1-minute bars; the resting limit managed on every closed Data1 bar. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_VolumeProfileFuturesBase.Strategy.CS:423` → `_CmeSessionClock.Function.CS:373`). The rebuild tests RTH by `IsRthValueBarEt` on the Data1 bar's ET close. The rotation itself may span overnight 15m bars (the port reads the 24h Data2 series).
- **Data.** 1m · W-M (Jun 2016 → Oct 2026) + daily · W-D (200-day ATR on a roll-gap-removed daily series); multi-day levels reset at rolls (Cat. PS-13).

## Current code on `main` (checked on `origin/main` @ `226c980`)
`sandbox/_PS_13_RotationVolumeLevel.Strategy.CS` (class `_PS_13_RotationVolumeLevel`, base `_VolumeProfileFuturesBase`, 375 lines) is the engines-manual worked example (example 7), ported 2026-11-15, with later shared fixes (the #159 sizer, `NoEntryMinutesBeforeFlat`). It does **not** use GX: exits are its own `sendExits()` (`:243–249`) with stop `PS13LS` / `PS13SS`, target `PS13LT` / `PS13ST` and flat-by market `PS13LX` / `PS13SX`. It already sends entries through the own-entry pattern (`entryOpen()`, `:228`, `:264`, `:365`, `:369`). It has a `sandboxBook()` (`:355–372`) whose `m_resting.On` is never set true, and `if (sandboxBook()) return;` (`:233`) runs before the level logic. Educator review: **minor gaps** — "2R is a stand-in for 'before the next cluster'" (`batch-02.md` PS-13). Further gaps: the target is `targetR = 2.0` × risk (`:168`, `:303`); ATR200d is the port's own per-Globex-day average (`stepDailyAtr`, `:308–329`), not M-DAILY; the level is spent by a touch on any bar, including overnight (`:257–260`); the limit is sent only when `tod >= 09:45 && tod < 15:30` (`:263`); a new breakout overwrites a live level (`:302`); `sizeEntry` calls the 3-argument `proposeSize` (`:184`); the cost floor is read per call (`:301`); no news calendar; no `PortfolioFamily` override; the Data2 guard `logMissingData("Data2")` (`:234`) is read and stays. PS-13 is in `SizerBatch2` (`tests/SandboxCompile/Program.cs:496`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Rotation | The `RotationBars` (6) closed Data2 15m bars before the breakout bar; box high − box low ≤ `BoxAtrFrac` (1.5) × ATR15m of the bars before the breakout (§14 item 2) | same (`:278–290`) |
| Breakout | Closed Data2 bar closing above the box high (long) or below the box low (short), range ≥ `BreakoutAtrFrac` (1.5) × ATR15m (§14 item 2) | same (`:291–292`) |
| Follow-through | Not required by default; `FollowThroughFrac` variant (§14 item 4) | none |
| Level | POC of the Data1 range profile over the rotation box (`RangeProfileAfter(1, boxStart, boxEnd)`); variant near HVN edge (§14 item 3) | POC (`:294`, `:302`) |
| Entry | Resting limit `PS13LE` / `PS13SE` at the level on RTH value bars from 09:45 ET to the entry cut-off; first touch only; `EntryMode = Hl` variant (§14 item 5) | limit in the same window (`:263–264`) |
| Touch | First touch on an RTH value bar spends the level, filled or not; touches outside RTH do not spend it (§14 item 6) | any touch spends it (`:259–260`) |
| Validity | 5 sessions after the arming session; cleared at rolls (§14 item 7) | `validSessions = 5` (`:251`), roll clears (`:239`) |
| Stop | Level ∓ `StopAtrFrac` (0.10) × ATR200d, widened to the cost floor (§14 item 8) | 0.10 × own ATR200d, floor per call (`:301`) |
| Target | Level ± `TargetR` (2.0) × risk (§14 item 9) | 2.0 × risk (`:303`) |
| Exit | GX flat-by 15:55 ET (§14 item 10) | own `sendExits()`, flat at 15:55 (`:246`) |
| ATR200d | M-DAILY `DailyConfig.atrLength = 200`, `atrRestartOnRoll = false`, `DailyConfig.dataStream = 3` (§14 item 1) | own Data1 aggregation |
| News | Tier-1 `EventBlackout`; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 12)
- Keep the file and class name `sandbox/_PS_13_RotationVolumeLevel.Strategy.CS` / `_PS_13_RotationVolumeLevel` and rebuild it in place. No derived class depends on it.
- Move exits to the embedded `_GenericExit` (`GxOrderPrefix = "PS13"; createGxOrders();`), and drop `sendExits()`, the host exit orders `PS13LS` / `PS13SS`, `PS13LT` / `PS13ST`, `PS13LX` / `PS13SX`, `flatAt()` and `sandboxBook()` with `m_resting`. Keep limit `PS13LE` / `PS13SE` (`OrderCreator.Limit`, `Contracts.UserSpecified`), sent through `(entryOpen() ? m_leLmt : null)?.Send(` / `(entryOpen() ? m_seLmt : null)?.Send(` and sized with the direct 4-argument `proposeSize`.
- Drop the own daily ATR (`stepDailyAtr`, `atrDaily`, `m_tr`) and use M-DAILY. Keep `RangeProfiles.enabled = true;` and the Data2 guard.

## 3. Engines
- **15-minute bars.** Closed Data2 bars through `HtfClosedBar(2, ago, …)` (`_CustomSignal.Strategy.CS:4037`); `HtfStreams = new[] { 2 }` (port `:219`). A new closed Data2 bar is detected when its time differs from the last processed one (port `:276`).
- **ATR15m.** Simple mean true range of the `Atr15Length` (14) closed Data2 bars before the breakout bar (port `atrClosed`, `:331–342`).
- **Range profile (F-PROF).** `VpExtra RangeProfileAfter(int stream, DateTime t0, DateTime t1)` (`_VolumeProfileBase.Strategy.CS:3353`): closed bars with t0 < time ≤ t1. `VpExtra.poc` (`:138`) is the highest-volume price; `VpExtra.hvns` (`:195`) lists nodes with `low`, `high`, `peak` (`:82–89`). `RangeStatsOf(e)` (`:3430`) gives `coverage`; coverage < 0.95 → `no-profile`. The range ring holds two days of 1-minute bars (port `:202`), enough for a 6-bar rotation.
- **M-DAILY (ATR200d).** `NeedsDaily = true; DailyConfig.atrLength = 200; DailyConfig.atrRestartOnRoll = false; DailyConfig.dataStream = 3;` before `base.StartCalc()`. `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`) returns the Wilder ATR of length `atrLength`, so with 200 it is ATR200d; with `atrRestartOnRoll = false` the ATR carries over rolls and the splice-day TR is skipped (`:322–324`), the roll-gap-removed series the catalogue asks for. `NaN` until warm (about 200 sessions) → `warmup`.
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate` (`:273`), `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `EventBlackout` (`_CustomSignal.Strategy.CS:1672`). `newsWindow()`, `minutesToNews()`, `ensureFloor()` and `barMinutes(int ds)` are strategy-private helpers copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:767–800`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION, M-AVWAP and M-TOD are not used. No shared engine is changed.

## 4. Entry rules (long shown: upward breakout; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar).** (00) **Roll reset:** check `rollResetOn(1)` on **every** closed Data1 bar, before any early return; on a hit, cancel any pending limit (`exitDisarm()` when `GxArmed` while flat) and clear the level (`roll-window`). (0) Session reset (step 1). (1) Pending-limit lifecycle (§5): fill check, same-bar fill-and-exit check, pause / resume, touch and cancel checks, before `exitBar()`. (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) On the Data1 bar that closes with a new closed Data2 15m bar: rotation and breakout detection (step 2). (4) First send of a newly armed limit in the same `CalcBar` when the entry window is open.

1. **Session reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), count one session against a live level; when the count exceeds `ValidSessions` (5), clear the level (`level-expired`). Cancel any pending limit left from the previous session (`exitDisarm()` when `GxArmed` while flat). A filled level is spent. `StartCalc` clears all state.
2. **Rotation and breakout (§14 item 2), on each new closed Data2 bar.** Box = the `RotationBars` (6) closed Data2 bars before this one; box high / low = their highest high / lowest low. ATR15m = mean true range of the 14 Data2 bars before this one. **Rotation** when ATR15m > 0 and box high − box low ≤ `BoxAtrFrac` × ATR15m (1.5; equality qualifies). **Upward breakout** when this bar's close > box high and its high − low ≥ `BreakoutAtrFrac` × ATR15m (1.5; equality qualifies); downward mirror in §5a. Otherwise nothing.
3. **Level (§14 item 3).** `RangeProfileAfter(1, boxStart, boxEnd)` over the rotation only: boxStart = time of the Data2 bar before the box (exclusive start), boxEnd = time of the last box bar (port `:289`, `:294`). Missing profile, coverage < 0.95 or `poc` ≤ 0 → `no-profile`. Level = `e.poc` (variant B: the near edge of the HVN containing the POC, §14 item 3). ATR200d `NaN` → `warmup`. A new qualifying breakout while a level is live **replaces** it (cancel any pending limit of the old level, `exitDisarm()` while flat; log `level-replaced`).
4. **Arm.** Planned entry = level. Structural stop = level − `StopAtrFracLong` × ATR200d; widened stop = the structural stop moved down to level − `m_floorTicks` × tick when closer; target = level + `TargetR` × (level − structural stop). **Stop check (AV-07 / VW-04 bug class):** `StopOk(side, level, structural)` **and** `StopOk(side, level, widened)` — each stop at least 1 tick below the level — otherwise skip `stop-beyond-entry` (level spent); both checks run **before** `proposeSize`. Then `no-target` if the target is not at least 1 tick above the level. The level is armed even outside the entry window; the limit is first sent on the first closed Data1 bar in the entry window (step 5), provided the level has not been touched meanwhile.
5. **Send (§14 item 5).** On a closed Data1 bar that is an RTH value bar with ET close ≥ 09:45 and before the entry cut-off (`entryOpen()`), with a live, untouched level, flat, not a roll-window day (`IsRollWindow(day) || rollOn(1)`), not in `EventBlackout`, not in the `NewsExitMinutes` window, and `Side` allowing the side: size q = `proposeSize(side, level, structural, widened)`; q < 1 → `size-0` (level kept, retried on later bars). Then `exitPlan` and buy limit `PS13LE` at the level through `(entryOpen() ? m_leLmt : null)?.Send(level, m_q)`.
6. **First touch (§14 item 6).** On each closed Data1 RTH value bar after the arming bar, if `Bars.Low[0] <= level` and the position is still flat after the fill check, the level is spent whether or not the limit filled (`touch-unfilled` when not filled). The arming Data1 bar belongs to the breakout and never counts as a touch (port `justArmed`, `:267–269`). Touches on bars outside RTH value bars (evening, overnight, pre-open) are logged `touch-outside-rth` and do not spend the level.
7. **EntryMode = Hl (§14 item 5, sweep variant).** No resting limit. After the first RTH touch of the level, wait for the first completed RTH 5-minute bar (built from closed Data1 bars by ET clock buckets) whose low is above the previous 5-minute bar's low and whose close is above the level; buy stop 1 tick above that bar's high, valid for the rest of the session; the stop-entry is cancelled at the entry cut-off. The structural stop, target and checks are unchanged, with the planned entry = the buy-stop price for the `StopOk` checks and `proposeSize`.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`). A level on a side that `Side` blocks is skipped `side-off` and spent.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Pending-limit lifecycle** | Direct lifecycle, no `sandboxBook()`. On each closed Data1 bar while the limit is pending: (a) fill check — position open → filled; the level is spent; **same-bar fill and exit:** while flat, pending and `!GxArmed` means the limit filled and GX closed the trade on the same bar (`gxNoteEmbeddedFillStop`, `_CustomSignal.Strategy.CS:8108–8116`): the level stays spent, clear the pending limit and never resend; (b) first touch unfilled → cancel, level spent (`touch-unfilled`); (c) cancel at the entry cut-off (`entry-paused`; the level stays live for the next session), on a roll-window day or `rollResetOn(1)` (`roll-window`), when the level expires or is replaced, and at the session reset; (d) while `EventBlackout` or `newsWindow()` holds, outside RTH value bars, or while `entryOpen()` is false, do not resend (paused); (e) otherwise, only on an RTH value bar (`IsRthValueBarEt`) inside the entry window, resend through `(entryOpen() ? m_leLmt : null)?.Send(level, m_q)`; `exitPlan` again only when `q != m_restQty \|\| !GxArmed`. **Cancel paths:** every cancel clears the pending limit and `m_restQty`, and calls `exitDisarm()` (`_CustomSignal.Strategy.CS:8119`) when `GxArmed` while flat. The level, stop and target are frozen at the arm; q is recomputed on each send. The limit is never carried overnight. | PS-12 spec 38 §5 |
| **Initial stop** | Level − `StopAtrFracLong` × ATR200d (0.10), ATR200d read at the arm, frozen; widened to `m_floorTicks` ticks below the level when closer. `PS13LS`. `StopOk` on both the structural and the widened stop before `proposeSize` (§4 step 4). | Cat. PS-13 "10–20% of the 200-day daily ATR (Dale), floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` into `m_floorTicks` behind `m_floorResolved`, with `m_floorResolved = false` in `StartCalc` / `resetRun`; never per call as the port (`:301`). @ES floor 14 ticks. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Level + `TargetR` (2.0) × (level − structural stop), frozen at the arm. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − level`. | Cat. PS-13 "before the next cluster"; §14 item 9 |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). The level itself lives across sessions; the position does not. | Cat. §2.1 intraday |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | §14 item 10 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS13"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: buy limit `PS13LE` / sell limit `PS13SE` (`EntryMode = Hl`: buy stop `PS13LE` / sell stop `PS13SE`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`): `PS13LS` / `PS13SS`, `PS13LT` / `PS13ST`, `PS13LX` / `PS13SX`, `PS13LF` / `PS13SF`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (downward breakout; mirror)
| Item | Short rule |
|---|---|
| Breakout | Closed Data2 bar closing below the box low, range ≥ `BreakoutAtrFrac` × ATR15m. |
| Level | Rotation POC (same). |
| Entry | Sell limit `PS13SE` at the level; `EntryMode = Hl`: after the first RTH touch, the first completed RTH 5m lower high closing below the level, sell stop 1 tick below its low. |
| Touch | `Bars.High[0] >= level` on an RTH value bar. |
| Stop | Level + `StopAtrFracShort` × ATR200d, cost-floored; `StopOk` on the structural and the widened stop (each at least 1 tick above the level). `PS13SS`. |
| Target | Level − `TargetR` × (structural stop − level). `PS13ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`.
- **Size** q = `proposeSize(side, level, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at each send, replacing the port's 3-argument `sizeEntry` (`:184`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule (§9).
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-13 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Rotation and breakout on any closed 15m bar, including overnight; the limit is sent only on RTH value bars from 09:45 ET until the entry cut-off (about 15:30 ET), and never resent outside RTH value bars, so it cannot rest or fill in the evening Globex session.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_leLmt : null)?.Send(` / `(entryOpen() ? m_seLmt : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min pauses a pending limit; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** A no-RTH day sends no limit; it counts as a session for validity only if it has RTH value bars. An early close moves the flat-by and the entry cut-off.
- **Rolls.** `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement (`Off` on a non-futures symbol); no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); `rollResetOn(1)` on any closed Data1 bar cancels a pending limit and clears the level (`roll-window`), because multi-day levels reset at rolls (Cat. PS-13).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `EntryMode` | enum `EEntryMode { Limit, Hl }` | Limit | — | Limit, Hl | Sweep axis (Cat. PS-13) | Limit at the first touch, or first 5m HL after the touch |
| `LevelMode` | enum `ELevelMode { Poc, HvnNearEdge }` | Poc | — | Poc, HvnNearEdge | Fixed (DV-03 variant B registered) | Level in the rotation |
| `RotationBars` | int | 6 | 15m bars | 3–24 | Fixed (DV-03 sweep {6, 12} not run) | Rotation length |
| `BoxAtrFrac` | double | 1.5 | × ATR15m | (0, 5] | Fixed | Maximum rotation range |
| `BreakoutAtrFrac` | double | 1.5 | × ATR15m | (0, 5] | Fixed | Minimum breakout-bar range |
| `FollowThroughFrac` | double | 0 | × box width | [0, 3] | Fixed | 0 = no follow-through requirement (DV-03 variant 1.0) |
| `ValidSessions` | int | 5 | sessions | 1–20 | Fixed (Cat. PS-13) | Level validity |
| `StopAtrFracLong` / `StopAtrFracShort` | double | 0.10 | × ATR200d | (0, 1] | Sweep axis {0.10, 0.20} | Stop distance beyond the level |
| `TargetR` | double | 2.0 | × risk | (0, 10] | Fixed | Target distance |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

The ATR15m length (14), the ATR200d length (200), the profile coverage minimum (0.95) and the entry start (09:45 ET) are constants.

```csharp
public enum ESide { Both, LongOnly, ShortOnly }        // default Both
public enum EEntryMode { Limit, Hl }                   // default Limit
public enum ELevelMode { Poc, HvnNearEdge }            // default Poc
```

**Input validation.** `StartCalc` checks `3 <= RotationBars <= 24`, `0 < BoxAtrFrac <= 5`, `0 < BreakoutAtrFrac <= 5`, `0 <= FollowThroughFrac <= 3`, `1 <= ValidSessions <= 20`, `0 < StopAtrFracLong / StopAtrFracShort <= 1`, `0 < TargetR <= 10`, `0 <= NewsExitMinutes <= 120` and `NoEntryMinutesBeforeFlat >= 0`; any value outside its range logs an `Error` naming the input and throws `ArgumentException`. Enum inputs are typed; no `Enum.Parse` or reflection.

### 8.2 Long / Short input pairs
`StopAtrFracLong` / `StopAtrFracShort` is paired; the defaults are equal on both sides.

## 9. Logging
Prog §8, prefix `PS-13`. Per-line `File.AppendAllText` through the base trace.
- `PS-13 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `RotationBars`, `BoxAtrFrac`, `BreakoutAtrFrac`, `ValidSessions`, `StopAtrFrac`, `TargetR`, `EntryMode`, `LevelMode`, `Side`, `daily(Data3)`, `family(PS)`.
- `PS-13 BOX time() boxH() boxL() atr15() side() poc() level() atr200d() stop() target()` on each armed level (Journal).
- **Skip reasons** through `logSkip(reason, detail)` (`_CustomSignal.Strategy.CS:6140`; Info, rate-limited per reason per trading day), each with the reason, risk$ (when a stop exists) and the binding cap or rule:

| Reason | When | Level |
|---|---|---|
| `warmup` | ATR200d `NaN` or ATR15m not warm | — |
| `no-profile` | rotation profile missing, coverage < 0.95 or no POC | — |
| `stop-beyond-entry` | structural or widened stop not ≥ 1 tick beyond the level | spent |
| `no-target` | target not ≥ 1 tick beyond the level | spent |
| `size-0` | sizer q < 1 at a send | kept |
| `side-off` | `Side` blocks the side | spent |
| `touch-unfilled` | first RTH touch, limit not filled | spent |
| `touch-outside-rth` | level touched outside RTH value bars | kept (logged for the frequency read) |
| `entry-paused` | pending limit cancelled at the entry cut-off | kept |
| `level-expired` | more than `ValidSessions` sessions | cleared |
| `level-replaced` | a new qualifying breakout replaces a live level | replaced |
| `roll-window` | roll-window day or `rollResetOn(1)` | cleared on `rollResetOn(1)` |
| `event-blackout` / `news` | tier-1 blackout / `NewsExitMinutes` window | kept |
| `entry-cutoff` | `entryOpen()` false | kept |
| `position-open` | a position is open | kept |

- `PS-13 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)`.
- Journal-level lines written from `CalcBar` are guarded once per level or on change. Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen. ATR200d needs about 200 sessions of warm-up, so the first part of W-M logs `warmup`.
- **Test (Cat. PS-13).** K-FL, K-ST (stale touches: levels already tested once, entered as if fresh, offline). **Kill:** first touches ≤ stale touches. Report longs and shorts separately (K-DR) and the 4 sweep cells separately.
- **Frequency check (native trace).** Count armed levels, `touch-outside-rth`, `touch-unfilled`, fills and each skip reason on the @ES 2024 smoke run; compare with the §1 estimate (about 3–5 fills per month). If levels touched only outside RTH are numerous, report both touch rules.
- **Off-MC tests** (new `tests/Ps13Tests`, PS-12 layout): pure `internal static class _Ps13Rules`. Cases: rotation range equal to 1.5 × ATR15m qualifies; breakout close equal to the box high does not qualify; breakout range equal to 1.5 × ATR15m qualifies; POC level; HVN near-edge variant; level replaced by a newer breakout; arming bar not a touch; RTH touch spends, overnight touch does not; limit sent only on RTH value bars from 09:45 to the cut-off, never in the evening session; validity 5 sessions, expiry on the 6th; roll reset clears; `StopOk` on the structural and the widened stop before `proposeSize` (structural stop on the level with floor 14 and with floor 0 → `stop-beyond-entry`); floor widening from the stored `m_floorTicks`; target 2 × risk; same-bar fill and exit never resends; every cancel path disarms GX while flat; `rollResetOn(1)` before any early return; HL variant; `side-off`; invalid inputs → Error + throw; short mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 15-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024-12-31 only, `AllocationPct = 0.50`, `TraceLevel = Journal`; re-insert the signal after the compile.

## 11. Acceptance criteria
Prog §6 plus the catalogue §2.3 controls. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_13_RotationVolumeLevel.Strategy.CS` in place (§14 item 12); keep `[IOGMode(IOGMode.Disabled)]`, `RangeProfiles.enabled = true;`, `HtfStreams = new[] { 2 }` and the Data2 guard; move exits to GX; drop `sendExits()`, the host exit orders, `flatAt()`, `sandboxBook()`, `m_resting` and the own daily ATR; entries `PS13LE` / `PS13SE`, `Contracts.UserSpecified`. **Never add the file to `PLStudies.csproj`.**
- [ ] RTH tested by ET close time through `IsRthValueBarEt`, never `IsRth()`; header §8: "Chart: Data1 = 1-minute. Data2 = 15-minute. Data3 = 1-day (ADV20, AdvDataStream)."; `NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 200; DailyConfig.atrRestartOnRoll = false;`.
- [ ] Rotation, breakout, level, arm, RTH-only send and touch rules, validity, replacement, HL variant, short mirror (§3–§5a).
- [ ] `StopOk` on both the structural and the widened stop before `proposeSize`; once-per-run `ensureFloor()` with `m_floorResolved = false` in `StartCalc` / `resetRun`; event calendar in `Create()`; `newsWindow()`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `rollResetOn(1)` on every closed Data1 bar before any early return; `exitDisarm()` on every cancel path.
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`, `BreakEven = EBreakEven.Off`, `TrailMode = ETrailMode.None`, `MaxHoldDays = 0`, `mkt.BarMinutes = barMinutes(1)`.
- [ ] Nested `ESide`, `EEntryMode`, `ELevelMode`; Long/Short pair; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`; `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement, the non-futures `Off` line and the header roll line kept.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; the 4-argument `proposeSize` on the entry path; `Contracts.UserSpecified`; `optionalCostFloor(1)`. `NoEntryMinutesBeforeFlat` (constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; every entry through `(entryOpen() ? m_leLmt : null)?.Send(` / `(entryOpen() ? m_seLmt : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `226c980` (counting run, 7064 checks passed): `:203` gate hosts 56 (`>= 56`), `:233` wired 63 (`>= 63`), `:256` `books` 23 (`>= 23`), `:389` `cutHosts` / `cutOwn` 51 / 65 (`>= 51` / `>= 49`), `:453` `sandboxBook` windows 59 (`>= 59`), `:990–991` `flatBy` / `gx` == 140, `:992` owner holds 19, `:994` `mf` 8 (`>= 8`), `:1063` `maxHold1` 3, `:1066` `holds == 36 && byHeader == 12`, `:1241` `table` 214 (`>= 213`), `:1326` `gateHosts` 63, `cutHosts` 51, `d2Hosts` 95 (`>= 95`), `:1361` `sideWired` / `sideHosts` 7 / 9. **PS-13 effect:** the port has no `Gate` / `hostGate` and already uses `entryOpen()`, so `:203`, `:233`, `:389` and `:1326` do not move. Its `sandboxBook()` never sets `m_resting.On = true`, so it is not in `:256` `books` (unchanged), but its `sandboxBook` window uses `gxPastFlatCutoff(-1`, so dropping it lowers `:453` by 1 (59 → 58, below the floor 59: that PR lowers the floor, naming PS-13). Moving the host exits to GX `ESessionExit.FlatBy` with `exitBar()` raises `flatBy` / `gx` 140 → 141 (equality checks, updated in that PR, naming PS-13). `d2Hosts` unchanged (Data2 is read). `holds`, `mf`, `table` and `sideWired` / `sideHosts` unchanged. Recompute at PR time.
- [ ] Add a dedicated PS-13 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, GX exits, limit entries on both sides, no `sandboxBook`, `StopOk` on structural and widened stop before `proposeSize`, RTH-only resend, `exitDisarm()` in the cancel helper, event calendar enabled, M-DAILY `atrLength = 200`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: 6-bar 15m rotation with range ≤ 1.5 × ATR15m, then a 15m breakout bar closing outside with range ≥ 1.5 × ATR15m. Level: rotation POC. Entry: resting limit at the level on RTH value bars from 09:45 ET to the entry cut-off, first RTH touch only, valid 5 sessions (sweep: first 5m HL after the touch). Stop: level ∓ 0.10 × ATR200d, ≥ floor. Target: 2 R. Flat 15:55 ET. Short mirror.

## 14. Open decisions (PROPOSED – owner to confirm)

**13 open questions**, each with a recommended default, for Ettienne to lock in one pass after Coder's review. Items 6 (overnight touches) and 9 (target) carry design-risk flags from the frequency sanity check and the port review.
1. **Data layout — Recommended default: Data1 = 1-minute, Data2 = 15-minute (rotation and breakout), Data3 = 1-day (ADV20 and M-DAILY ATR200d, `DailyConfig.dataStream = 3`, `atrLength = 200`, `atrRestartOnRoll = false`), `AdvDataStream = 3`.** Alternative: build the 15m bars from Data1 and use Data2 = daily. (§2, §3.)
2. **Rotation and breakout — Recommended default: the 6 closed 15m bars before the breakout bar, box range ≤ 1.5 × ATR15m(14) of the bars before it; breakout bar closes strictly outside the box with range ≥ 1.5 × ATR15m; equality qualifies for both range tests; 15m bars from the 24h series.** Alternative: RTH-only 15m bars. (§4 step 2.)
3. **Level — Recommended default: the rotation POC from the Data1 range profile over the rotation box; `LevelMode = HvnNearEdge` (DV-03 variant B) registered, not default.** (§4 step 3.)
4. **Follow-through (DV-03) — Recommended default: not required (`FollowThroughFrac = 0`); the DV-03 rule (price reaches ≥ 1 × box width beyond the box before any retest) is a registered variant.** Alternative: require it by default, which removes early retests and lowers frequency. (§1, §4.)
5. **Entry — Recommended default: resting limit at the level, first touch only (`EntryMode = Limit`); the `Hl` variant (first RTH 5m HL after the touch, stop entry 1 tick beyond it) is built as the sweep axis.** (§4 steps 5–7.)
6. **Touches outside RTH (design-risk flag) — Recommended default: only a touch on an RTH value bar spends the level; touches outside RTH are logged `touch-outside-rth` and do not spend it, so a level is not used up overnight while no limit can rest.** Alternative: the port's rule, any touch spends the level, which can spend many levels before the RTH window opens. (§4 step 6, §1.)
7. **Validity and replacement — Recommended default: valid for 5 sessions after the arming session; a new qualifying breakout replaces a live level; rolls clear it.** (§4 steps 1, 3; §7.)
8. **Stop — Recommended default: level ∓ `StopAtrFrac` (0.10) × ATR200d, widened once to the cost floor; `StopOk` on both the structural and the widened stop before `proposeSize`.** Alternative: 0.20 × ATR200d (the other sweep value). (§5.)
9. **Target (design-risk flag) — Recommended default: 2 R from the level (`TargetR = 2.0`), the port's stand-in, because "before the next cluster" names no cluster definition.** Alternative: the nearest HVN of the prior completed RTH profile beyond the entry in the trade direction, with 2 R when none exists. (§5.)
10. **Exit — Recommended default: single target, GX flat-by 15:55 ET, no break-even, no trail, no time stop; the level lives across sessions, the position does not.** (§5.)
11. **Scope — Recommended default: PS-13 rules as the primary build, both sides; the DV-03 sweep (R ∈ {6, 12}, level variant, DV-24 exit) is not run.** (§1.)
12. **File — Recommended default: rebuild in place**, keeping `sandbox/_PS_13_RotationVolumeLevel.Strategy.CS` and the class name. (Current code.)
13. **Frequency sanity check — Recommended default: accept the §1 estimate (about 3–5 fills per month on @ES with item 6) and verify it on the native smoke trace before any performance read; report the count of levels touched only outside RTH.** (§1, §10.)

## 15. Sources
Cat. PS-13, merged DV-03, §2.1, §2.3; `specs/strategies/00-programme-overview.md` rev 1.69 §3–§8, §7.6a, §7.9; `specs/strategies/38-ps-12-trend-cluster-pullback.md`; `specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-13); the *Strategy-planning phase* Page queue row 49; code on `origin/main` @ `226c980`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_13_RotationVolumeLevel.Strategy.CS`, `sandbox/_PS_12_TrendClusterPullback.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_VW_04_FailedVWAPDefence.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Rotation and breakout | §4 step 2; §14 item 2 |
| Level = rotation POC | §4 step 3; §14 item 3 |
| First touch, limit or HL | §4 steps 5–7; §5; §14 item 5 |
| Touches outside RTH | §4 step 6; §14 item 6 |
| Valid 5 sessions, rolls | §4 step 1; §7; §14 item 7 |
| Stop 10–20% of ATR200d | §5; §14 item 8 |
| Target before the next cluster | §5; §14 item 9 |
| Structural and widened stop check | §4 step 4; §5; §12 |
| Frequency sanity check | §1; §10; §14 item 13 |
| `SandboxCompile` counts | §12 |
