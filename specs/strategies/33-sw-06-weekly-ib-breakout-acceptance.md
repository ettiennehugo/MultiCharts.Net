# SW-06 · Weekly IB (Mon–Tue range) breakout with acceptance — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `Delta60AtrLong` / `Delta60AtrShort` (0.10) are ATR14(60m) multiples, and `TargetRangeLong` / `TargetRangeShort` (1.0) are multiples of the weekly-IB range; none of them is a percentage. The narrow-IB filter compares a range with the median (50th percentile) of earlier ranges, a rank, not a percentage input.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 11 spec for SW-06 (build-order row 33 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after PS-21), written for Coder's technical review and Ettienne's §14 decisions. The Batch 11 scope (SW-06, VW-08, A2-11, rows 33–35) follows Ettienne's "Yes" of 2026-12-27 to drafting the Batch 11 strategy specs; it is not yet confirmed as a scope. Checked against `origin/main` @ `cd7c8ab` (after PR #272 merged the PS-06 rebuild and PR #271 merged the locked Batch 10 specs, overview rev 1.53): `specs/trading-idea-catalogue.md` (SW-06; §2.1 units and pivots; §2.2 acceptance and HL entry; §2.3 K-RT), `specs/strategies/00-programme-overview.md` rev 1.53, `specs/strategies/22-sw-01-weekly-balance-break.md` (weekly swing conventions: overnight hold, RTH-only sends and fills, 60-minute HL stop entry, GX `RollExit`), `specs/strategies/05-av-01-swing-high-avwap-reclaim.md` (δ60 = max(2 ticks, 0.10 × ATR14(60m))), `specs/strategies/30-sw-05-composite-gap-and-go.md` (unused 60-minute Data2 dropped, daily series on Data2), `/workspace/educator-notes/sandbox-studies/batch-03.md` (SW-06 port review: "Data2 60-minute unused"), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_SW_06_WeeklyIBMon.Strategy.CS`, `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–10 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → `exitBar()` → unfilled-entry / pending-stop handling → setup, with the unfilled-entry disarm before any early return, `sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`; multi-bar and multi-day state reset at the week change and in `StartCalc`; `DailyConfig.dataStream` stated explicitly and re-applied with `NeedsDaily` before `base.StartCalc()`; unused secondary intraday Data2 dropped, daily series on Data2; exact boundary equality; `trigger-passed` on `Bars.Close[0]` for the resting stop; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `GxInvalidate` cleared when flat; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Monday–Tuesday establishes the week's initial balance. An accepted extension mid-week means weekly other-timeframe participants have committed (Cat. SW-06, "Why it might work").
- **Source.** Author idea (Dalton IB logic transposed to the week) (Cat. SW-06).
- **Evidence.** **H** · Lit: Author (Cat. SW-06).
- **Question this host answers:** does buying the next 60-minute HL after two 60-minute closes beyond the Monday–Tuesday RTH range + δ60 on Wednesday or Thursday beat random Wednesday/Thursday entries in the same direction with the same bracket? **Kill:** ≤ K-RT (Cat. SW-06 "Test": K-RT, random Wed/Thu entries same direction).
- **Frequency (est.):** 2–3 per month (Cat. SW-06).
- **Sweep (Cat. SW-06):** narrow-IB filter (≤ 50th percentile) on/off → 2.

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL, GC, ZN; daily, 60m (Cat. SW-06). ES first; the others as replication, each with its own RTH clock from the M-INSTR row (Prog §6 item 8). MiniPC dxFeed has no 2024 1-minute `@CL` or `@GC` history (0 bars, checked 2026-12-06), so CL / GC replication on EttienneMiniPC needs another data source or window.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series as **Data2** for `ThreeCap` and M-DAILY (ATR20d), so the research chart sets `AdvDataStream = 2` (the input default stays 0 = not set, Prog §7.8.1). The port header declares "Data2 = 60-minute" (`:42`), but the port never reads Data2: it only keeps `if (!IsExist(2)) { logMissingData("Data2"); return; }` (`:194`) and builds its 60-minute windows from the Data1 ring (`lbBar`, `requireRing(1, 2000, …)`, `:171`, `:178`, `:196–200`). **PROPOSED (§14 item 3):** as SW-05 (spec 30 §2, locked §14 item 3), the rebuild drops the unused 60-minute Data2 and its guard, builds the 60-minute bars from closed Data1 bars, and puts the daily series on Data2: `DailyConfig.dataStream = 2`, research chart `AdvDataStream = 2`. A missing daily Data2 then fails at startup (`requireDataStream("DailyConfig.dataStream", …)`, `_CustomSignal.Strategy.CS:1509`, and the `ThreeCap` `AdvDataStream` checks, `:6443–6451`), not through a per-bar guard. The header §8 Data lines are rewritten to agree: "Chart: Data1 = 1-minute." and "Data2 = 1-day (daily ATR20d and ADV20)." `d2Hosts` falls by 1 (`:1321`, §12). Drop the Data1 ring.
- **60-minute bars (PROPOSED, §14 item 3).** 60-minute bars are RTH-aligned, built from closed Data1 bars whose ET close is strictly after the RTH start and at or before the RTH value end (09:30–16:00 ET on ES/NQ, early close aware): bar k covers (RTH start + 60·(k−1) min, RTH start + 60·k min], so on ES/NQ they close at 10:30, 11:30, …, 15:30, plus a last half-hour bar 15:30–16:00. A bar is complete when the Data1 bar whose ET close equals its end has closed; a missing Data1 bar does not move the boundary. Only complete RTH 60-minute bars are used for acceptance and the HL. The port checks clock-hour closes (`((int)tod.TotalMinutes) % 60 != 0`, `:195`), so its "60-minute" windows end at 10:00, 11:00, … and the 10:00 window mixes pre-RTH and RTH bars.
- **Signal stream.** Acceptance, HL and the resting stop are evaluated on closed Data1 bars. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`, not 60.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). The weekly IB uses RTH value bars only. The port gates on `IsRth()` (`:187`).
- **Data.** 1m · W-M (Cat. SW-06).

## Current code on `main` (checked on `origin/main` @ `cd7c8ab`)
`sandbox/_SW_06_WeeklyIBMon.Strategy.CS` (class `_SW_06_WeeklyIBMon`, base `_VolumeProfileFuturesBase`, 285 lines) is a 2026-11-15 sandbox port with later shared fixes (the #159 sizer; the 2026-12-20 no-cost-row rule in `widen()`; the Coder 2026-11-22 flat-by cut-off in `entryCutoff()`). It is **not** a full-spec build. Educator review status: **minor gaps** ("Mon–Tue IB, Wed/Thu accepted break, both sides", `batch-03.md`). No file derives from it or names the class outside its own file and the `tests/SandboxCompile/Program.cs` batch lists (`SizerBatch4`, `:523`; `holdWindowExempt`, `:348`). No slot result for it was found in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Weekly IB | Monday and Tuesday RTH value-bar high / low of the current week; the week is skipped unless both days have RTH bars (§14 item 1) | `m_hi` / `m_lo` over `IsRth()` bars on Monday and Tuesday, reset when `GlobexDate` is a Monday (`:186`); Monday and Tuesday `IsRth()` bars (`:187–191`) |
| Acceptance | Two **consecutive** complete RTH 60-minute bars on Wednesday or Thursday closing > IB high + δ60, δ60 = max(2 ticks, `Delta60AtrLong` × ATR14(60m)) (§14 item 2) | two clock-hour closes > `m_hi`, not necessarily consecutive, no δ (`:195–196`) |
| Signal | The next 60-minute HL after acceptance: a complete RTH 60-minute bar whose low is above the previous complete RTH 60-minute bar's low and above the IB high (§14 item 4) | at each clock-hour close, current 60-bar window low > previous 60-bar window low (`:199–201`) |
| Entry | Buy-stop `SW06LE` 1 tick above the HL bar's high, valid `EntryValidBarsLong` = 2 sixty-minute bars; `trigger-passed` (§14 item 5) | market next bar `SW06LE` (`:209`) through `hostGate(true)` |
| Stop | Weekly IB midpoint, widened to the cost floor | same, `widen` (`:205`) |
| Target | Entry + `TargetRangeLong` × weekly-IB range (1.0) (§14 item 6) | `entry + w` (`:206`) |
| Exit | Held overnight; exit at the flat-by of the week's last RTH session (Friday, or the last earlier RTH session of a holiday week) (§14 item 7) | `HoldOvernight`, `MaxHoldDays = 3` (`:208`, `:232–233`) |
| Narrow-IB filter | Input `NarrowIbFilter` (off by default; sweep on/off): weekly IB range ≤ median of the previous `NarrowLookbackWeeks` (20) weekly IB ranges (§14 item 8) | none |
| Short side | Mirror below the IB low, `Side` default `Both` | both sides (`:197`, `:201`) |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); a week whose Monday–Tuesday range or later bars span a splice is skipped; GX flattens a held position before a splice | no roll check in `CalcBar` |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `hostGate` / `entryCutoff()`, exempt as `HoldOvernight` (`:249`) |
| PortfolioFamily | `"SW"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 10)
- Keep the file and class name `sandbox/_SW_06_WeeklyIBMon.Strategy.CS` / `_SW_06_WeeklyIBMon` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern; replace `sandboxBook()` / `RestingEntry` with the direct pending-stop lifecycle of the SW-01 rebuild (spec 22 §5); drop `Gate` (`EEntryGate`, `entryGateNeeds`), `ExitMode` (`EGxPreset`, `honorExit()`) and the Data1 ring.
- Keep the header exit line "// Exit orders: GX. Stop at the midpoint, widened to the cost floor. Target is one weekly-IB range. MaxHoldDays is 3." (`:67`) so the hold stays counted by header (`holds` / `byHeader`, `:1061`).

## 3. Engines
- **Weekly IB (strategy-local).** No weekly-profile engine is needed: the IB is the RTH high / low of Monday and Tuesday, accumulated from closed Data1 RTH value bars (ET close strictly after the RTH start, at or before the RTH value end). Week key = the Monday of the trading day's week (`GlobexDate`, `_VolumeProfileFuturesBase.Strategy.CS:273`). `WeeklyProfiles` is not used.
- **60-minute bars (strategy-local).** RTH-aligned 60-minute bars built from Data1 (§2). ATR14(60m) = the mean true range of the last 14 complete RTH 60-minute bars (across sessions, skipping bars that span a roll), `NaN` until 14 exist.
- **M-DAILY (ATR20d, ADV20).** `NeedsDaily = true` and **`DailyConfig.dataStream = 2`** (the daily series is Data2, §2), set in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()` (read inside `base.StartCalc()`, `_CustomSignal.Strategy.CS:1507–1509`), `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false` (owner 2026-11-16). ATR20d is logged, not used by a rule.
- **F-SESS.** `SessionStats Session` (`_VolumeProfileFuturesBase.Strategy.CS:387`, property `:417`), `sessionClock`, `tradingDayKey` (`:374`), `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`). `IsRth()` is not used (§2).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`). `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file, not base APIs.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION, `_TodNormaliser`, `_DvpEngine` and weekly profiles are not used.

## 4. Entry rules (long shown, upside break; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517`).** (0) First the week / day reset (step 1). (1) Update the weekly IB, the 60-minute bar builder and ATR14(60m) on this bar. (2) Set `GxMinutesToNews = minutesToNews()`; if flat, set `GxInvalidate = false` (the host clears it when flat, `_CustomSignal.Strategy.CS:7534–7536`); run `exitBar()`. (3) Then the pending-stop lifecycle (§5): fill check, resend, expiry, `trigger-passed`, cancel — **before** any early return, so GX is never left armed while flat. (4) Then acceptance, HL and the first arm. There is no `IsExist(2)` guard: Data2 is the daily series, checked at startup (§2).

1. **Week reset.** On the first Data1 bar of a new week (week key changes), store the finished week's IB range in the narrow-IB history (if the week had a valid IB), clear the IB, the acceptance state, the HL state, the week's attempt flag and any pending stop (`exitDisarm()` when `GxArmed` while flat). A position still open from the previous week is not touched (it should have exited on Friday, §5). `StartCalc` clears the same state and the narrow-IB history, so a recalc starts clean.
2. **Weekly IB.** Accumulate RTH value-bar highs / lows on the week's Monday and Tuesday trading days. After Tuesday's RTH value end, the IB is valid only if both Monday and Tuesday had RTH value bars; otherwise skip the week (`no-weekly-ib`, once). `mid = (ibHigh + ibLow) / 2`, `W = ibHigh − ibLow`. **Narrow-IB filter (§14 item 8):** when `NarrowIbFilter` is on, the week qualifies only if `W` ≤ the median of the previous `NarrowLookbackWeeks` stored weekly IB ranges (fewer than `NarrowLookbackWeeks` stored → `warmup`); otherwise skip the week (`ib-not-narrow`, once).
3. **Acceptance (long).** On Wednesday or Thursday, count complete RTH 60-minute bars. A bar is an acceptance bar when its close `c > ibHigh + δ60`, δ60 = max(2 ticks, `Delta60AtrLong` × ATR14(60m)) at that bar. Two consecutive acceptance bars set the upside acceptance; a bar that is not an acceptance bar resets the count. Acceptance is latched for the week once set (a later close back inside does not undo it; the pending-stop cancel rules are in §5). Skip `warmup` while ATR14(60m) is `NaN`.
4. **HL signal (long).** After acceptance, the first later complete RTH 60-minute bar on Wednesday or Thursday whose low is strictly above the previous complete RTH 60-minute bar's low **and** strictly above `ibHigh` is the HL bar (§14 item 4). The previous bar may be the acceptance bar itself or an earlier bar of the same week; it must be in the same week.
5. **Arm.** Planned entry = HL bar high + 1 tick. **Trigger already passed:** before arming, if the current Data1 close `Bars.Close[0] >= trigger`, do not arm; skip `trigger-passed` (Info, consumes the week's attempt). Compute the stop and target (§5), check every gate of step 6, the sizer (q ≥ 1), `stop-beyond-entry` and `no-target`, then `exitPlan` and the first `Send` of buy-stop `SW06LE` (`m_leStp`) through `(entryOpen() ? m_leStp : null)?.Send(trigger, q)` on the HL bar's last Data1 bar.
6. **Gates.** No arm or resend on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), when `entryOpen()` is false, outside RTH (ET close strictly after 09:30 and at or before the RTH value end), while a position is open, when the week's attempt is used, or when `Side` blocks the side (`side-off`). The shared 09:30–09:45 block (Prog §7.6a) applies to sends.
7. **Attempts.** One attempt per week, both sides together. Consumed when the stop is first armed, or by a `size-0` / `no-target` / `stop-beyond-entry` / `trigger-passed` / `side-off` / gate skip at the arm; a cancelled or expired stop does not give it back.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`). If both sides accept in the same week, the first HL / LH to arm wins; the other side is ignored for that week.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `mid`, the weekly IB midpoint, frozen at the arm; widened to `m_floorTicks` ticks from the planned entry when the distance is shorter. `SW06LS`. If the stop is not at least 1 tick below the planned entry, skip `stop-beyond-entry`. | Cat. SW-06 "the weekly IB midpoint, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every `widen()` as the port does (`:214`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `SW06LT` at planned entry + `TargetRangeLong` × W (1.0); `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. If the target is not at least 1 tick beyond the planned entry, skip `no-target`. **PROPOSED** (§14 item 6). | Cat. SW-06 "1 × weekly-IB range" |
| **Time exit** | Held overnight. `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays` = the number of trading sessions from the entry session to the week's last RTH session (Friday normally): Wednesday entry → 2, Thursday entry → 1, so the exit is at that session's flat-by (session end − 5 min, early-close aware; `_GenericExit.Strategy.CS:1238–1241`). **PROPOSED** (§14 item 7). | Cat. SW-06 "Friday 15:55" |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. SW-06 |
| **Roll while held** | GX default `RollExit = ERollExit.FlattenBeforeSplice` (`_GenericExit.Strategy.CS:79`) closes a held position before a contract splice. | GX default; SW-01 §5 |
| **Pending stop-entry lifecycle** | On each pending bar, first the fill check: while flat, `armed && !GxArmed` means the resting stop filled and was stopped out on the same bar: the week is used. `exitPlan` is called with the first stop `Send`, and on a pending resend again whenever `q != m_restQty \|\| !GxArmed`. Re-send through `(entryOpen() ? m_leStp : null)?.Send(trigger, q)`. Cancel when `EntryValidBarsLong` complete RTH 60-minute bars pass unfilled (`expired`), on `trigger-passed` (a Data1 close at or above the trigger while the stop is not yet resting is not possible after the first send; a gap through the trigger fills at the open), when the week ends, on a roll (`break-roll`: `rollOn(1)` or `IsRollWindow(day)` while pending), or when a gate blocks the resend: stop re-sending and call `exitDisarm()` when `GxArmed`. The trigger is locked at the first send. Sends, resends and fills only on RTH Data1 bars while `entryOpen()` is true; a 60-minute bar decrements `EntryValidBars` only when its close is detected on an RTH Data1 bar. | SW-01 §5 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays` as above, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "SW06"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: buy-stop `SW06LE` (`m_leStp`) / sell-stop `SW06SE` (`m_seStp`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `SW06LS` / `SW06SS`, `SW06LT1` / `SW06ST1` (unused), `SW06LT` / `SW06ST`, `SW06LX` / `SW06SX`, `SW06LF` / `SW06SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (downside break; mirror)
| Item | Short rule |
|---|---|
| Acceptance | Two consecutive complete RTH 60-minute bars on Wednesday or Thursday closing `< ibLow − δ60`, δ60 = max(2 ticks, `Delta60AtrShort` × ATR14(60m)). |
| Signal | The first later complete RTH 60-minute bar on Wednesday or Thursday whose high is strictly below the previous complete RTH 60-minute bar's high and strictly below `ibLow` (LH). |
| Entry | Sell-stop `SW06SE` 1 tick below the LH bar's low, valid `EntryValidBarsShort` = 2 sixty-minute bars; `trigger-passed` when `Bars.Close[0] <= trigger` before arming. |
| Stop | `mid`, cost-floored. `SW06SS`. |
| Target | Planned entry − `TargetRangeShort` × W. `SW06ST`. |
| Exit | As §5. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, the daily series on Data2, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at the arm.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "SW"; } }`. SW-06 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** IB on Monday–Tuesday; acceptance and HL on Wednesday–Thursday; exit by the week's last RTH session flat-by.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **Overnight entry policy (PROPOSED, §14 item 9).** Sends, resends and fills only on RTH Data1 bars, so no Globex entry is possible; the position is held overnight between sessions.
- **Holidays.** A Monday or Tuesday with no RTH bars makes the IB invalid (`no-weekly-ib`). If Friday has no RTH session, the week's last RTH session (normally Thursday) is the exit session. Early closes move the flat-by (GX, early-close aware).
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks sends; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); no entry on a roll-window day; a week in which a roll splice falls between the Monday RTH start and the current bar is skipped (`week-crosses-roll`), because the IB levels would be compared with new-contract unadjusted prices; a pending stop is cancelled on a roll (`break-roll`); a held position is flattened before a splice by GX.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `NarrowIbFilter` | bool | false | — | true, false | Sweep axis (Cat. SW-06) | Trade only weeks whose IB range ≤ median of earlier weeks |
| `NarrowLookbackWeeks` | int | 20 | weeks | 4–52 | Fixed | Weeks in the narrow-IB median |
| `Delta60AtrLong` / `Delta60AtrShort` | double | 0.10 | × ATR14(60m) | ≥ 0 | Fixed | δ60 multiple (δ60 = max(2 ticks, this × ATR14(60m))) |
| `EntryValidBarsLong` / `EntryValidBarsShort` | int | 2 | 60-minute bars | 1–6 | Fixed | Resting stop validity |
| `TargetRangeLong` / `TargetRangeShort` | double | 1.0 | × weekly-IB range | > 0 | Fixed (Cat. SW-06) | Target distance from the planned entry |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
```

Registered sweep = `NarrowIbFilter` ∈ {false, true} → 2 cells (Cat. SW-06), per side (Prog §7.9 item 12).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `NarrowIbFilter`, `NarrowLookbackWeeks` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `SW-06`. Per-line `File.AppendAllText` through the base trace.
- `SW-06 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `NarrowIbFilter`, `Delta60Atr`, `Side`.
- `SW-06 IB week() ibHigh() ibLow() mid() W() narrowMedian() mondayRth() tuesdayRth()` once per week after Tuesday's RTH value end.
- `SW-06 ACCEPT side() time() close() edge() delta60()` on the second acceptance bar.
- `SW-06 SIGNAL side() time() trigger() stop() target() holdDays()` and `journalArm` / `logSignal("SW-06", …)` for every arm, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-weekly-ib`, `ib-not-narrow`, `week-crosses-roll`, `trigger-passed`, `stop-beyond-entry`, `no-target`, `roll-window`, `break-roll`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `position-open`, `expired`, `entry-cutoff`.
- `SW-06 EXIT reason() px() R() mfe() mae() sessionsHeld()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. SW-06).** K-RT (random Wednesday/Thursday entries, same direction, same bracket and hold). **Kill:** ≤ K-RT. Report longs and shorts separately (K-DR).
- **Off-MC tests** (new `tests/Sw06Tests`, PS-25 / PS-07 layout): pure `internal static class _Sw06Rules` outside `#if !SW06_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: Monday holiday → `no-weekly-ib`; IB from RTH value bars only (09:30 bar excluded); RTH-aligned 60-minute bars ending 10:30 … 15:30 and 16:00; two consecutive acceptance closes, non-consecutive not accepted; close exactly at IB high + δ60 not accepted (strict); δ60 floor of 2 ticks; HL requires low above previous low and above IB high; buy-stop 1 tick above HL high; `trigger-passed`; stop at midpoint and floor widening; target entry + W; Wednesday entry `MaxHoldDays` 2, Thursday entry 1; holiday Friday → Thursday exit; narrow-IB median; one attempt per week; pending stop cancelled on roll; week reset and `StartCalc` reset; short mirror. Source checks in `tests/SandboxCompile/Program.cs`: `PortfolioFamily`, no-cost-row Warning once, order names.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. SW-06 kill (≤ K-RT). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_SW_06_WeeklyIBMon.Strategy.CS` in place (§14 item 10); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `entryGateNeeds`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry` / `sandboxBook()`, `hostGate`, `entryCutoff()` and the Data1 ring. Never add the file to `PLStudies.csproj`.
- [ ] `NeedsDaily = true`, `DailyConfig.dataStream = 2`, `atrLength = 20`, `atrRestartOnRoll = false` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; drop the unused 60-minute Data2 and the `IsExist(2)` / `logMissingData("Data2")` guard; header §8 Data lines rewritten (§2); pending-stop lifecycle right after `exitBar()` and before any early return; RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`; week state and narrow-IB history cleared in `StartCalc`.
- [ ] Weekly IB, acceptance, HL, buy-stop arm, pending-stop lifecycle, stop at midpoint, target, Friday-week exit, narrow-IB filter, short mirror (§4, §5, §5a).
- [ ] `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays` per entry day, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxInvalidate = false` when flat; `GxConfig.FlatByHHMM = -1`.
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"SW"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Add `NoEntryMinutesBeforeFlat` (input, constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_leStp : null)?.Send(` / `(entryOpen() ? m_seStp : null)?.Send(`. SW-06 moves from `cutHosts` to `cutOwn` at `:384`. `SW_06` is in `holdWindowExempt` (`tests/SandboxCompile/Program.cs:348`), which applies only to `hostGate` hosts; as an own-entry study it is not in `ownWindowExempt` (`:349`), so it must pass `NoEntryMinutesBeforeFlat`. Once rebuilt, remove `SW_06` from `holdWindowExempt` (`:348`).
- [ ] `SandboxCompile` counts on `main` @ `cd7c8ab` (counting run, 6073 checks passed): `:203` gate hosts found 78 (`>= 78`), `:233` gate hosts wired 85 (`>= 85`), `:256` resting-book `books` 32 (`>= 32`), `:384` `cutHosts` / `cutOwn` 72 / 42 (`>= 70` / `>= 35`), `:448` `sandboxBook` windows 80 (`>= 80`), `:985–986` `flatBy` / `gx` == 138, `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85 (`>= 85`), `cutHosts` 72 (`>= 72`), `d2Hosts` 103 (`>= 100`). Recompute at PR time. **SW-06 effect:** dropping `Gate` / `hostGate` / `entryCutoff()` removes SW-06 from `:203` (78 → 77), `:233` (85 → 84), `:1321` `gateHosts` (85 → 84) and `cutHosts` (72 → 71), and moves it from `cutHosts` to `cutOwn` at `:384` (`cutOwn` 42 → 43). Dropping `sandboxBook()` removes it from `:448` (80 → 79); `:256` is unchanged (the port never sets `m_resting.On = true`, only `false` at `:186`). Dropping the `logMissingData("Data2")` guard lowers `d2Hosts` by 1 (103 → 102, still `>= 100`). **`flatBy` / `gx`:** the port's `arm()` contains the literal `ESessionExit.FlatBy` in its ternary (`:232`), so it is counted; the rebuild writes only `HoldOvernight`, so both counts fall from 138 to 137 and the equality thresholds at `:985–986` must be lowered to 137, naming SW-06. `holds` / `byHeader` unchanged if the header exit line "MaxHoldDays is 3" is kept. **Exactly at their floors on `cd7c8ab`:** `:203` (78), `:233` (85), `:256` (32), `:448` (80), `:1321` `gateHosts` (85) and `cutHosts` (72). The SW-06 rebuild takes `:203`, `:233`, `:448`, `:1321` `gateHosts` and `cutHosts` below their floors. The PR that takes a count below its floor lowers it, naming the strategy. The Batch 6 rebuilds still to land (PS-09, PS-20) and the Batch 10 rebuilds will shift these counts, so recompute on the `main` of the day.
- [ ] Add a dedicated SW-06 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, `DailyConfig.dataStream = 2`, no `logMissingData(` call, RTH test not `IsRth()`, pending-stop lifecycle after `exitBar()`, `GxInvalidate` cleared when flat, `ensureFloor` once, `HoldOvernight`, no host exit orders, event calendar enabled).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: Monday–Tuesday RTH high/low = weekly IB; optional narrow-IB filter. Signal: Wednesday/Thursday, two consecutive RTH 60-minute closes beyond the IB + δ60, then the next 60-minute HL (LH short). Entry: buy-stop 1 tick above the HL bar high. Stop: weekly IB midpoint, ≥ floor. Target: entry ± 1 × weekly-IB range. Exit: flat-by of the week's last RTH session. Held overnight.

## 14. Open decisions (recommended defaults)
1. **Weekly IB — PROPOSED: Monday and Tuesday RTH value-bar high / low; week skipped (`no-weekly-ib`) unless both days have RTH bars.** Alternative: use whatever RTH days exist early in the week. (§4 step 2, §7.)
2. **Acceptance — PROPOSED: two consecutive complete RTH 60-minute closes strictly beyond the IB edge + δ60, δ60 = max(2 ticks, 0.10 × ATR14(60m)) as AV-01; latched for the week.** Alternative: no δ (port); non-consecutive closes (port). (§4 step 3.)
3. **60-minute bars and Data2 — PROPOSED: RTH-aligned 60-minute bars built from Data1 (closing 10:30, 11:30, … ET); the unused 60-minute Data2 is dropped and the daily series becomes Data2.** Alternative: clock-hour bars as the port; native 60-minute Data2. (§2.)
4. **HL — PROPOSED: the first later complete RTH 60-minute bar on Wednesday or Thursday whose low is strictly above the previous complete RTH 60-minute bar's low and strictly above the IB high.** Alternative: PRICEACTION fractal pivots (N = 3 on 60m, Cat. §2.1), which would need a 60-minute Data2. (§4 step 4.)
5. **Entry — PROPOSED: buy-stop 1 tick above the HL bar's high (Cat. §2.2 HL entry), valid 2 sixty-minute bars, `trigger-passed` guard.** Alternative: market at the HL bar close (port). (§4 step 5.)
6. **Target — PROPOSED: planned entry ± 1.0 × weekly-IB range.** Alternative: broken edge ± 1.0 × range. (§5.)
7. **Exit — PROPOSED: `MaxHoldDays` set per entry day so the trade exits at the flat-by of the week's last RTH session (Friday).** Alternative: fixed `MaxHoldDays = 3` (port), which can hold a Wednesday entry into Monday. (§5.)
8. **Narrow-IB filter — PROPOSED: `NarrowIbFilter` default off (primary = unfiltered), on = IB range ≤ median of the previous 20 weekly IB ranges.** Alternative: on by default. (§4 step 2.)
9. **Overnight entry policy — PROPOSED: RTH bars only** for sends, resends and fills. (§7.)
10. **File — PROPOSED: rebuild in place**, keeping `sandbox/_SW_06_WeeklyIBMon.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. SW-06, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.53 §3–§8, §7.6a, §7.9; `specs/strategies/22-sw-01-weekly-balance-break.md`; `specs/strategies/05-av-01-swing-high-avwap-reclaim.md`; `specs/strategies/30-sw-05-composite-gap-and-go.md`; `/workspace/educator-notes/sandbox-studies/batch-03.md` (SW-06); the *Strategy-planning phase* Page queue row 33; code on `origin/main` @ `cd7c8ab`: `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_SW_06_WeeklyIBMon.Strategy.CS`, `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Monday–Tuesday RTH high/low | §4 step 2; §14 item 1 |
| Wednesday/Thursday, 2 × 60m closes beyond + δ60 | §4 step 3; §14 items 2–3 |
| Next 60m HL | §4 steps 4–5; §14 items 4–5 |
| Stop weekly IB midpoint, floored | §5 |
| Exit Friday 15:55, or 1 × weekly-IB range | §5; §14 items 6–7 |
| Narrow-IB filter sweep on/off | §4 step 2; §8.1; §14 item 8 |
| K-RT, kill ≤ K-RT | §10; §11 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
