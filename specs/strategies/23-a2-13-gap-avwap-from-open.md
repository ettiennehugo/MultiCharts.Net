# A2-13 · Gap-day AVWAP-from-open: hold → go-with, fail → fade-to-value — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `GapMinAtrLong` / `GapMinAtrShort` (0.50) is an ATR20d multiple; `PullbackAtrLong` / `PullbackAtrShort` (0.10) and `StopAtrLong` / `StopAtrShort` (0.30) are ATR5 multiples; none of them is a percentage.

**Rev 1.2 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.2 locks the Batch 7 scope and all nine §14 recommended defaults with Ettienne's confirmation of 2026-12-27 ("These defaults look good", given on the Rev 1.0 summary): every §14 item is marked **Locked (Ettienne, 2026-12-27)** with the confirmed default, and the body's former PROPOSED markers for those items now read locked; **0 open questions remain.** It also applies Coder's optional Rev 1.1 re-check clarification R2: the two `fail-deadline` cases are distinguished in the log detail, `no confirmation by FailDeadlineHHMM` (no two consecutive 5-minute closes through AVWAP_open by the 10:30 deadline) and `no trigger by cut-off` (confirmed, but no qualifying Data1 close at or after 09:45 by the `entryOpen()` cut-off) (§4 step 4, §9). Rev 1.2 is a normal commit on Draft PR #262 on top of Rev 1.1 (`1c1a0a0`). Docs only.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Folds in Coder's technical review of Draft PR #262 (4 blockers, 9 implementation gaps, 8 nits across the three Batch 7 specs), same base `origin/main` @ `f6c6296`. A2-13 changes: B1, ATR5 is PS-19's closed-bar `atr5()` loop over `HtfClosedBar(2, k)` / `(2, k + 1)`, `NaN` in warm-up (§3, current-code table, §12); B2, intra-bar order is `exitBar()` → `!IsExist(2)` guard → new-bar detection → `AvwapTrail` `GxInvalidate` check → setup, as `_PS_19:509–517` (§4); B4, the 09:45 opening block binds for Fail: Fail waits for the first qualifying Data1 close at or after 09:45 ET, earlier bars do not consume the day's attempt, and no qualifying close by the deadline skips `fail-deadline` (§4 steps 4–5); I4, the 24-hour ATR5 including pre-open Globex bars is intended (§3); I7, the Long/Short pairs are keyed by gap direction while `Side` filters trade direction, with the pair each branch reads listed (§4 step 8, §5a, §8.2); I8, Hold `stop-beyond-entry` skip, Fail trigger deadline at the `entryOpen()` cut-off (`fail-deadline`), and 1 R for `AvwapTrail` measured from the fill `StrategyInfo.AvgEntryPrice` to the frozen stop (§4 step 4, §5); N1, the GX order list matches `createGxOrders` (§5); N4, `StartCalc` `ArgumentException` validation of `HoldCheckHHMM` and `FailDeadlineHHMM` (§8.1, §12); N6, once-per-run `ensureFloor()` (§5); N7, overview references updated to rev 1.42; N8, `_TodNormaliser` and `_DvpEngine` noted as unused (§3). The §14 recommended defaults are unchanged (9 items). Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 7 spec for A2-13 (build-order row 23 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `f6c6296` (after PR #260 merged the locked Batch 6 specs and PR #261 merged the PS-19 rebuild): `specs/trading-idea-catalogue.md` (A2-13, PS-05, PS-06, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.42, `specs/strategies/12-a2-12-vwap-twap-divergence.md` rev 1.4 (RTH accumulator, `GxInvalidate` exit), `specs/strategies/18-ps-06-defeated-adjustment-continuation.md` rev 1.2 (gap filter, format and Batch 6 review fixes), `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-13 port review), `results/sandbox/slot-results.csv` (A2-13 native run), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_DailyContext.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `_AvwapManager.Function.CS`, `sandbox/_A2_13_GapAvwapOpen.Strategy.CS`, `sandbox/_PS_05_RejectedRepricingOpen.Strategy.CS`, `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–6 review lessons are built in (RTH open read only when `Session.rthOpen > 0`, never on the 09:30 bar; `DailyConfig.dataStream` stated explicitly and re-applied with `NeedsDaily` in `StartCalc` before `base.StartCalc()`; exact boundary equality; `trigger-passed` for resting orders; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()`; the `SandboxCompile` invariants `:348–349`, `:404`, `:690–706`, `:854`, `:959`; invariant `HH:mm` log formatting; and `SandboxCompile` counts read from the live file). Rules the sources did not settle were marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** The AVWAP from the RTH open is the gap-day cohort's cost. If it holds, the gap is accepted; if price is accepted below it, the gap buyers become supply. It is the same mechanism as RRO/IX-2, with an AVWAP location instead of the prior VA (Cat. A2-13, "Why it might work").
- **Source.** Shannon gap chapter (via A2); complements Keller IX-2/IX-3 (PS-05/06) (Cat. A2-13).
- **Evidence.** **E** · untested · Lit: Practitioner · original A2 grade **C** (Cat. A2-13).
- **Question this host answers:** on gap days, does trading with the gap while the AVWAP from the open holds (branch Hold), or against it after two 5-minute closes through that AVWAP (branch Fail), beat the P1/P2 placebos, and how much does it overlap RRO/IX-2 (Cat. A2-13 "Test")?
- **Frequency (est.):** 2–5 per month (Cat. A2-13).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5m/1m (Cat. A2-13). ES first; NQ as correlated replication.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` and M-DAILY as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port declares "Data2 = 5-minute" (`sandbox/_A2_13_GapAvwapOpen.Strategy.CS:42`) and checks `IsExist(2)` (`:226`) but builds its 5-minute closes from Data1 bar-end times (`step5`, `:319–335`). The rebuild reads closed 5-minute Data2 bars with `HtfClosedBar(2, …)`. **The port's Data2 guard returns before its own exits run** (`:226` is before `sendExits()`, `:238–250`); the rebuild moves exits to GX and places the `logMissingData("Data2")` guard **after** `exitBar()` and **before** any `HtfClosedBar(2, …)` call, new-bar detection included, so a missing Data2 logs `logMissingData` instead of throwing (Coder Batch 7 review B2; §4 intra-bar order); `d2Hosts` is unchanged (§12).
- **Signal streams.** 5-minute closes from Data2; the pullback, the 1-minute triggers and the AVWAP accumulator on Data1. GX `ExitMarket.BarMinutes` = `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows use ET close times.
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is true on the 09:30 bar, where `Session.rthOpen` is still 0 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`; `_VolumeProfileFuturesBase.Strategy.CS:457–461`). The port already waits for `s.rthOpen > 0` (`:266`) but adds the 09:30 bar to its AVWAP (`if (IsRth())`, `:232`). The rebuild starts AVWAP_open on the first Data1 bar with ET close **strictly after 09:30** and `Session.rthOpen > 0` (normally 09:31).
- **Data.** 1m · W-M; skip roll-splice sessions (Cat. A2-13).

## Current code on `main` (checked on `origin/main` @ `f6c6296`)
`sandbox/_A2_13_GapAvwapOpen.Strategy.CS` (class `_A2_13_GapAvwapOpen`, base `_VolumeProfileFuturesBase`, 337 lines) is a 2026-11-15 sandbox port with later shared fixes (#159 sizer, `entryOpen()`, Side via `sideAllows`). It is **not** a full-spec build and does **not** use GX: it sends its own stop, limit and market exits (`:196–203,238–249`). No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it in the sizer batch at `:479` and checks its Side calls at `:1351–1352`). The native run (`results/sandbox/slot-results.csv` line 20, @ES 2023–2024) shows 7 trades (3 long, 4 short), all intraday.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Gap filter | \|RTH open − prior RTH close\| ≥ `GapMinAtrLong` × ATR20d (0.50) and the open outside the prior VA on the gap side; gap sign must agree with the side of value (locked, §14 item 1) | \|Session.Gap\| ≥ 0.5 × atr and open > VAH or < VAL (`:270`); `Session.Gap` is 0 when either price is missing |
| AVWAP_open | Local accumulator from the first bar with ET close > 09:30, typical price, through 16:00 ET | local accumulator on `IsRth()` bars, including the 09:30 bar (`:232`) |
| 5-minute closes | Closed Data2 bars via `HtfClosedBar(2, …)` | built from Data1 (`step5`) |
| ATR5 | PS-19's closed-bar `atr5()` loop over `HtfClosedBar(2, k)` / `(2, k + 1)`, `NaN` in warm-up (`_PS_19:558–572`) | `averageTrueRange(Bars, 14)` on Data1: 1-minute ATR (`:279`) |
| Hold | No 5-minute close through AVWAP_open up to and including the 10:15 close; from 10:15, first pullback within `PullbackAtrLong` × ATR5 (0.10) of AVWAP_open, then a 1-minute close above the previous 1-minute high → market long (locked, §14 items 2–3) | same shape; `m_holdDead` on an against close ≤ 10:15 (`:332`); `near` and `bos` required on the same 1-minute bar (`:281–283`) |
| Hold stop | AVWAP_open − `StopAtrLong` × ATR5 (0.30) at the signal, frozen, cost-floored | same (`:285`) |
| Hold exit | `HoldExit = OneR`: full exit at 1 R; `HoldExit = AvwapTrail`: no target, exit on a 1-minute close through AVWAP_open after +1 R has been reached (locked, §14 item 4) | 1 R limit on the full size, plus a close through AVWAP after 1 R (`:241–247`), which can never act once the full size is out at 1 R |
| Fail | 2 consecutive 5-minute closes through AVWAP_open, the second with ET close ≤ 10:30; then a 1-minute close below the second bar's low → market against the gap | same (`:330–331`, `:301`) |
| Fail stop | Extreme since the **first** of the two closes + 1 tick (catalogue "high since the first close below") (locked, §14 item 5) | extreme starts at the **second** 5-minute bar (`:331`) |
| Fail target | Prior VAH (gap up) ; if not ahead of the entry, the prior RTH close; else `no-target` (locked, §14 item 6) | prior VAH only (`:308`) |
| Exits | GX | own orders; `mustFlatten() \|\| flatByEarlyCloseDue(-1)` |
| Branches | `Branch` nested enum `EBranch { Hold, Fail }`, default `Hold`; the two branches are the 2 sweep cells | same (`:166`) |
| Side | `Side` nested `ESide`, default `Both` | `[Input] public ETradeSide Side`, checked by `sideAllows` (`:177,311`) |
| Daily | `NeedsDaily = true`, `DailyConfig.dataStream = 3` | `NeedsDaily = true`, `DailyConfig.dataStream` default 0 |
| PortfolioFamily | `"AV"` (locked, §14 item 8) | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 9)
- Keep the file and class name `sandbox/_A2_13_GapAvwapOpen.Strategy.CS` / `_A2_13_GapAvwapOpen` and rebuild it in place. No derived class depends on it.
- Move the exits to embedded GX (`createGxOrders`, `exitPlan`, `exitBar()`), drop the host exit orders `m_lx`, `m_sx`, `m_lxStp`, `m_sxStp`, `m_lxLmt`, `m_sxLmt`, `sendExits`, `mustFlatten()` and `flatByEarlyCloseDue`, and replace `ETradeSide Side` with the nested `ESide`.

## 3. Engines
- **F-PROF.** `PriorRthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:551`): `vah`, `val`, `crossesRoll`. Keep `DevelopingSource = EDevelopingSource.Own` and `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()` (`tests/SandboxCompile/Program.cs:854`; the port does this, `:193,215`).
- **F-SESS.** `Session.rthOpen`, `Session.priorRthClose` (`_VolumeProfileFuturesBase.Strategy.CS:392,396`), `sessionClock`, `tradingDayKey`. The gap is `Session.rthOpen − Session.priorRthClose`, both `> 0`.
- **M-DAILY.** `NeedsDaily = true`, **`DailyConfig.dataStream = 3`** (set in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()`, together with `NeedsDaily = true`, because `_CustomSignal.Strategy.CS:1507–1509` reads them there), `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false`; `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`).
- **AVWAP_open.** A local accumulator in the strategy (the `EAvwapAnchor` set, `_AvwapManager.Function.CS:15–28`, has no RTH-open anchor; `GapOpen` is a gap-bar anchor, not the open), Σ(p × v) / Σ v over Data1 bars with ET close in (09:30, 16:00], p = (H + L + C) / 3, v = `max(1, Volume)`. The catalogue's "F-VWAP session slot starting at 09:30" is not available on a Globex chart, where the `Session` slot resets at 18:00 ET.
- **ATR5.** A private closed-bar `atr5()` loop copied from PS-19 (`sandbox/_PS_19_PoorHighRun.Strategy.CS:558–572`): for k = 0 … 13, true range of the k-th closed Data2 bar from `HtfClosedBar(2, k, …)` against the close of `HtfClosedBar(2, k + 1, …)`, simple mean, **`NaN` in warm-up** (`BarsOfData(2).CurrentBar < 16`). Not `averageTrueRange(BarsOfData(2), 14)` (`_CustomSignal.Strategy.CS:6865–6877`), which reads the possibly still-forming Data2 bar 0 and returns `0.0` (not `NaN`) in warm-up (Coder Batch 7 review B1). The 14 closed Data2 bars are 24-hour bars, so pre-open Globex bars are included; this is intended and matches PS-19 (I4). A `NaN` ATR5 at a Hold signal is a `warmup` skip.
- **Data2 closes.** `HtfClosedBar(2, 0, …)` (`_CustomSignal.Strategy.CS:4037`), once per new closed 5-minute bar.
- **M-EVENT.** `Create()` enables the calendar as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`.
- **M-INSTR**, embedded `_GenericExit` (not changed), `[IOGMode(IOGMode.Disabled)]`. `PriceAction` is not used and not changed. `_TodNormaliser` and `_DvpEngine` are not used (N8).

## 4. Entry rules (gap up shown; the gap-down mirror is written out in §5a)
All checks run on a closed Data1 bar; the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar; Coder Batch 7 review B2, matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:509–517`).** (1) Update AVWAP_open on bars with ET close in (09:30, 16:00] (Data1 only). (2) Set `GxMinutesToNews = minutesToNews()`; set `GxInvalidate = false` when flat; run `exitBar()`. (3) Then the Data2 guard: `if (!IsExist(2)) { logMissingData("Data2"); return; }`, before any `HtfClosedBar(2, …)` call. (4) Then detect a new closed 5-minute Data2 bar (one flag). (5) Then the `AvwapTrail` check, which sets `GxInvalidate` for the next `exitBar()` (§5). (6) Then the gap check, branch logic and entry, reusing the same new-bar flag.

1. **Day open.** On the first Data1 bar of the trading day with ET close strictly after 09:30 and `Session.rthOpen > 0`, read `prior = PriorRthProfile()`, `atr = DailyContext.Atr20d`, `o = Session.rthOpen`, `pc = Session.priorRthClose`. Skip the day once when `prior == null`, `atr` not `> 0` or `o` / `pc` not `> 0` (`warmup`), or `prior.crossesRoll` (`prior-crosses-roll`). The 09:30 bar is never the open bar.
2. **Gap filter (gap up; locked, §14 item 1).** `gap = o − pc`; \|gap\| ≥ `GapMinAtrLong` × `atr` (0.50); `o > prior.vah` (strict, as the port); `gap > 0`. Otherwise skip once: `no-gap`, `open-inside-value`, `gap-against-value` (open above prior VAH but gap ≤ 0, or the mirror).
3. **Branch Hold (locked, §14 items 2–3).** On each new closed 5-minute bar with ET close ≤ 10:15, a close `< AVWAP_open` (strict) kills Hold for the day (`hold-lost`). From the 10:15 close on, the first Data1 bar whose `Low[0] <= AVWAP_open + PullbackAtrLong × ATR5` (0.10) arms the pullback (it may trade below AVWAP_open); then the first later or same Data1 bar with `Close[0] > High[1]` ("a 1m close in the gap direction") is the signal. Market `A213LE` next bar. After 10:15 a 5-minute close below AVWAP_open also kills Hold (`hold-lost`) if no entry has filled (locked, §14 item 2). Signals only while `entryOpen()`.
4. **Branch Fail (locked, §14 item 5).** Two consecutive closed 5-minute bars with close `< AVWAP_open`, the second with ET close ≤ 10:30, confirm the failure. Track `failExtreme` = the highest high from the first of those two 5-minute bars (its five Data1 bars) onward. `failTrigger` = the low of the second 5-minute bar. The first later Data1 bar with `Close[0] < failTrigger` is the signal (short, against the gap); market `A213SE` next bar. No confirmation by the 10:30 close ends the day (`fail-deadline`, detail `no confirmation by FailDeadlineHHMM`; R2). **Opening block (Coder Batch 7 review B4):** Fail can confirm on the 09:40 Data2 close (the 09:35 and 09:40 bars) and its trigger can come from 09:41, so the shared 09:30–09:45 block binds: a qualifying trigger close on a Data1 bar with ET close before 09:45 is ignored and does **not** consume the day's attempt; Fail waits for the first qualifying Data1 close (`Close[0] < failTrigger`) at or after 09:45 ET. **Trigger deadline (I8):** after confirmation the trigger may come until the `entryOpen()` cut-off (15:30 ET on a normal day); if no qualifying close at or after 09:45 occurs by then, the day is skipped as `fail-deadline`, detail `no trigger by cut-off` (R2).
5. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside `newsWindow()`, after the entry cut-off, while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`). The shared 09:30–09:45 block applies. Hold signals only from the 10:15 close, so the block never binds for Hold; it **does** bind for Fail, which waits for the first qualifying Data1 close at or after 09:45 ET (step 4, B4).
6. **Attempts.** One attempt per trading day per run, both branches and both gap directions together. A `Side` block at the signal consumes the day's attempt (as PS-19's audit note), so `LongOnly` trades the exact long subset.
7. **Market entries.** Both branches enter at market next bar, so `trigger-passed` does not apply.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`), applied to the trade direction (Hold long on a gap up, Fail short on a gap up). **Pair keying (Coder Batch 7 review I7):** the `XLong` / `XShort` parameter pairs are keyed by **gap direction**, not trade direction: a gap up reads the `…Long` inputs and a gap down the `…Short` inputs, in both branches. So Fail on a gap up is a short trade that reads `GapMinAtrLong`, and Fail on a gap down is a long trade that reads `GapMinAtrShort`. `Side` filters **trade direction**. Pairs read: gap up, Hold (long) `GapMinAtrLong`, `PullbackAtrLong`, `StopAtrLong`; gap up, Fail (short) `GapMinAtrLong`; gap down, Hold (short) `GapMinAtrShort`, `PullbackAtrShort`, `StopAtrShort`; gap down, Fail (long) `GapMinAtrShort`. Fail has no pullback or ATR5 stop, so it reads only the gap pair.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Hold stop** | AVWAP_open − `StopAtrLong` × ATR5 (0.30) at the signal, frozen, widened to `optionalCostFloor(1)` ticks from the planned entry (signal close) when shorter. `A213LS`. If the frozen stop is at or above the signal close (the pullback dipped below AVWAP_open, or ATR5 is small), skip `stop-beyond-entry`, which consumes the day's attempt, as VW-03 (Coder Batch 7 review I8); gap-down Hold mirror: skip if the stop is at or below the signal close. | Cat. A2-13 |
| **Fail stop** | `failExtreme` + 1 tick (short trade on a gap up), cost-floored. `A213SS`. | Cat. A2-13 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved **once per run** by a private `ensureFloor()` helper as PS-19 (`sandbox/_PS_19_PoorHighRun.Strategy.CS:767–770`: `if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }`), called in `StartCalc` after `base.StartCalc()` and again on the first closed bar for the CFG line; the stop widening uses the stored `m_floorTicks` and never calls `optionalCostFloor(1)` on every `widen()` as the port does (Coder Batch 7 review N6). No row in `InstrumentConfig.costs`: **one startup `Warning`**, keep running with the stop unchanged. | Ettienne 2026-12-20 |
| **Hold exit (locked, §14 item 4)** | `HoldExit = OneR` (primary): `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple`, `GxConfig.FinalTargetValue = 1.0`. `HoldExit = AvwapTrail`: `GxConfig.TargetMode = ETargetMode.None`; once the trade has traded at or beyond +1 R from the fill, where **1 R = \|`StrategyInfo.AvgEntryPrice` − frozen stop\|** (the fill price, not the planned entry; I8), a Data1 close through AVWAP_open (long: `Close[0] < AVWAP_open`) sets `GxInvalidate = true` before the next `exitBar()`; GX exits at market next bar, reason `INVALIDATE` (`_GenericExit.Strategy.CS:1506–1509`). | Cat. A2-13 "1 R then trail on AVWAP_open" |
| **Fail target (locked, §14 item 6)** | Prior VAH (gap up; prior VAL on a gap down) as a points distance from the planned entry: `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. If prior VAH is not at least 1 tick below the planned short entry, use `Session.priorRthClose`; if that is also not ahead, skip `no-target`. | Cat. A2-13 "target prior VAH, then the prior close" |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Coder Batch 3 review B3 |
| **Time stop** | None beyond the session flatten. | Cat. A2-13 |
| **Session flatten** | 15:55 ET, GX `FlatBy`, `GxConfig.FlatByHHMM = -1`. | Cat. A2-13 "flat 15:55" |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`; `GxConfig.InitialStop = EInitialStop.EntryProvided`; target per branch; `GxConfig.BreakEven = EBreakEven.Off`; `GxConfig.TrailMode = ETrailMode.None`; `GxConfig.SessionExit = ESessionExit.FlatBy`; `GxConfig.FlatByHHMM = -1`; `GxConfig.TimeStopBars = 0`, `TimeStopMinutes = 0`, `MaxHoldDays = 0`; `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`; `GxConfig.NewsExitMinutes = NewsExitMinutes`. `GxOrderPrefix = "A213"`. `GxMinutesToNews = minutesToNews()` before every `exitBar()`. | Prog §7.1 |
| **Orders** | Market entries `A213LE` (`m_le`) / `A213SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`, through `entryOpen()`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7572`, which always creates all ten): `A213LS` / `A213SS`, `A213LT1` / `A213ST1` (unused), `A213LT` / `A213ST`, `A213LX` / `A213SX`, `A213LF` / `A213SF` (N1). | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Gap-down mirror, rule by rule (pairs keyed by gap direction; `Side` filters trade direction, I7)
| Item | Gap down |
|---|---|
| Filter | \|gap\| ≥ `GapMinAtrShort` × ATR20d, `o < prior.val`, `gap < 0`. |
| Hold | No 5-minute close `> AVWAP_open` by 10:15; pullback `High[0] >= AVWAP_open − PullbackAtrShort × ATR5`; signal `Close[0] < Low[1]`; market short. Stop AVWAP_open + `StopAtrShort` × ATR5. Reads `GapMinAtrShort`, `PullbackAtrShort`, `StopAtrShort` (gap direction, I7). |
| Fail | Two consecutive 5-minute closes `> AVWAP_open` by 10:30; long on a 1-minute close above the second bar's high; stop lowest low since the first close above − 1 tick; target prior VAL, then prior close. Reads `GapMinAtrShort` (gap direction), although the trade is long. Trigger only on a Data1 close at or after 09:45 ET, until the `entryOpen()` cut-off (B4, I8). |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1), six inputs, `sizerNeeds(...)` first in `StartCalc`; research chart `AdvDataStream = 3`; $100,000 capital, `AllocationPct` 0.50.
- q = `proposeSize(side, entry, structuralStop, widenedStop)` on the signal bar. Skipped entries logged at Info with reason, risk$ and binding cap.
- **M-PORT.** `protected override string PortfolioFamily { get { return "AV"; } }` (locked, §14 item 8). Never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Hold from 10:15; Fail confirmation by 10:30; entries end at the flat-by cut-off.
- **Entry cut-off.** Keep `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`:221`).
- **Flatten.** 15:55 ET through GX (the port's own `FlatBy = new TimeSpan(15, 55, 0)`, `:195`, is dropped).
- **News.** Tier-1 `EventBlackout`; `NewsExitMinutes`.
- **Holidays.** `Session.priorRthClose` carries forward over no-RTH days (`_VolumeProfileFuturesBase.Strategy.CS:441–444`); the first RTH day after a holiday uses the carried-forward prior close and the last completed RTH value area. `warmup` only at the start of history.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day; `prior-crosses-roll` gives no setup.

## 8. Native inputs (header §17)
Individual native `[Input]`s; typed nested enums; defaults in the constructor; header §17 with the seven fields per input.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Branch` | enum `EBranch { Hold, Fail }` | Hold | — | Hold, Fail | Sweep axis (Cat. A2-13) | Which branch trades |
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Trade-direction filter |
| `HoldExit` | enum `EA213HoldExit { OneR, AvwapTrail }` | OneR (locked) | — | OneR, AvwapTrail | Variant | Hold exit (§5) |
| `GapMinAtrLong` / `GapMinAtrShort` | double | 0.50 | × ATR20d | ≥ 0 | Fixed (Cat. A2-13) | Minimum gap |
| `PullbackAtrLong` / `PullbackAtrShort` | double | 0.10 | × ATR5 | ≥ 0 | Fixed (Cat. A2-13) | Pullback proximity to AVWAP_open |
| `StopAtrLong` / `StopAtrShort` | double | 0.30 | × ATR5 | > 0 | Fixed (Cat. A2-13) | Hold stop beyond AVWAP_open |
| `HoldCheckHHMM` | int | 1015 | ET HHMM | valid HHMM, after 09:30 and before the flat-by time | Fixed (Cat. A2-13) | End of the Hold test; `StartCalc` throws `ArgumentException` if it is not a valid HHMM (N4) |
| `FailDeadlineHHMM` | int | 1030 | ET HHMM | valid HHMM, after 09:30 and before the flat-by time | Fixed (Cat. A2-13) | Fail confirmation deadline; `StartCalc` throws `ArgumentException` if it is not a valid HHMM (N4) |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | — | as Prog §7.8.1 | Fixed | #159 sizer |

```csharp
public enum EBranch { Hold, Fail }                   // default Hold
public enum ESide { Both, LongOnly, ShortOnly }      // default Both
public enum EA213HoldExit { OneR, AvwapTrail }       // default OneR (locked)
```

Registered sweep = `Branch` ∈ {Hold, Fail} → 2 cells (Cat. A2-13).

### 8.2 Long / Short input pairs
Numeric filter and stop inputs are `XLong` / `XShort` pairs with equal defaults, **keyed by gap direction** (gap up → `…Long`, gap down → `…Short`) in both branches, while `Side` filters trade direction (I7; §4 step 8 lists the pairs each branch reads). `Branch`, `Side`, `HoldExit`, the HHMM inputs and session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `A2-13`. Per-line `File.AppendAllText`.
- `A2-13 CFG …` (`Branch`, `Side`, `HoldExit`, `floorTicks`, `roll(Table)`).
- `A2-13 GAP day() open() priorClose() gap() priorVal() priorVah() atr20d() tradable()` once per session at the day open.
- `A2-13 SIGNAL branch() side() time() avwap() atr5() stop() target()`; `journalArm` / `logSignal("A2-13", …)`.
- Skips via `logSkip`: `warmup` (including ATR5 `NaN`), `prior-crosses-roll`, `no-gap`, `open-inside-value`, `gap-against-value`, `hold-lost`, `fail-deadline`, `stop-beyond-entry`, `no-target`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `entry-cutoff`.
- **`fail-deadline` detail (Coder Rev 1.1 re-check R2).** The two cases share the reason `fail-deadline` but are told apart in the `detail` of `logSkip("fail-deadline", detail)`: `no confirmation by FailDeadlineHHMM` when Fail has no two consecutive 5-minute closes through AVWAP_open by the `FailDeadlineHHMM` close (10:30), and `no trigger by cut-off` when Fail confirmed but no qualifying Data1 close at or after 09:45 came by the `entryOpen()` cut-off (§4 step 4).
- `A2-13 EXIT reason() px() R()`.
- **Time formatting.** `time()` in ET `HH:mm`, `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)` or `DateTime.ToString("HH:mm", CultureInfo.InvariantCulture)`.
- Journal-level lines in `CalcBar` guarded once per day or on change (`:404`). The port's per-day gap line (`:272`) stays once per day.

## 10. Test plan
- **Windows.** W-M; holdout unseen.
- **Test (Cat. A2-13).** PS-05/06 slot; each branch separately; overlap with RRO/IX-2 reported; P1/P2 placebos. **Kill:** generic criteria per branch (Cat. §2.3).
- **Off-MC tests** (new `tests/A213Tests`, pure `_A213Rules` outside `#if !A213_OFFMC`): day open on the 09:31 bar; AVWAP excludes the 09:30 bar; gap filter and `gap-against-value`; Hold killed by a close below AVWAP at or before 10:15, equality not below; pullback arming and later trigger; Fail two consecutive closes, deadline at 10:30 inclusive; Fail trigger before 09:45 ignored without consuming the attempt, first qualifying close at or after 09:45 taken, `fail-deadline` when none by the `entryOpen()` cut-off; Hold `stop-beyond-entry`; `AvwapTrail` 1 R from the fill; gap-direction pair keying; `failExtreme` from the first close; Fail target fallback to prior close; `OneR` and `AvwapTrail`; gap-down mirror; Side consuming the attempt; post-holiday prior close. Source checks in `SandboxCompile`: PortfolioFamily, no-cost-row Warning once, order names, no host exit orders, `DailyConfig.dataStream = 3`.
- **Native.** MultiCharts .NET64 on EttienneMiniPC, @ES 1-minute + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, through 2024 only; both branches.

## 11. Acceptance criteria
Prog §6 plus the Cat. A2-13 kill per branch. `catalogue-default`. Per-side reporting.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_A2_13_GapAvwapOpen.Strategy.CS` in place; keep `[IOGMode(IOGMode.Disabled)]`; move exits to GX; drop host exit orders, `sendExits`, `mustFlatten()`, `flatByEarlyCloseDue`. Never add the file to `PLStudies.csproj`.
- [ ] Data2 = 5-minute via `HtfClosedBar(2, …)`; Data2 guard after `exitBar()` and before any Data2 read (B2); ATR5 = the closed-bar `atr5()` loop, never `averageTrueRange(BarsOfData(2), 14)` (B1); once-per-run `ensureFloor()` (N6); `StartCalc` `ArgumentException` for invalid `HoldCheckHHMM` / `FailDeadlineHHMM` (N4); `NeedsDaily = true`, `DailyConfig.dataStream = 3` in `Create()` and `StartCalc` before `base.StartCalc()`; `DevelopingSource = Own` / `OwnProfileWindow = Rth` kept before `base.StartCalc()` (`:854`); ATR5 on Data2; event calendar in `Create()`.
- [ ] Replace `ETradeSide Side` with nested `ESide`; `PortfolioFamily` = `"AV"`.
- [ ] Keep `entryOpen()` exactly as `:221`; entries through `(entryOpen() ? m_le : null)?.Send(`.
- [ ] `SandboxCompile` counts (live on `f6c6296`): `:203` 82 (`>= 82`), `:232` 89 (`>= 89`), `:255` 35 (`>= 35`), `:380` `cutHosts` / `cutOwn` 76 / 38, `:444` 84 (`>= 84`), `:981` / `:982` `flatBy` / `gx` == 137, `:985` `mf` 12 (`>= 12`), `:1315` `gateHosts` 89, `cutHosts` 76, `d2Hosts` 103, `:1350` `sideWired` / `sideHosts` 12 / 14. A2-13 is already own-entry, has no `Gate` and no `sandboxBook()`, so `:203`, `:232`, `:255`, `:380`, `:444` and `:1315` do not change. **Changes:** moving to GX `FlatBy` with `exitBar()` raises `flatBy` / `gx` by 1 (137 → 138; thresholds are exact `==`, so raise `:981` / `:982`); dropping `mustFlatten()` lowers `mf` by 1 (12 → 11, below `>= 12`, so lower `:985` to `>= 11`); replacing `ETradeSide Side` with nested `ESide` lowers `sideWired` / `sideHosts` by 1 (11 / 13, below `>= 12` / `>= 14`, so lower `:1350`), and the `:1352` check that counts two `sideAllows(Side, side > 0)` calls must be replaced by a nested-`ESide` `side-off` check. Recompute at PR time.
- [ ] Invariants to keep: `:348–349`, `:404`, `:690–706`, `:854`, `:959` (`exitBar()` before any entry or `exitPlan` arm).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: gap ≥ 0.5 × ATR20d and open outside prior VA. Hold: no 5m close through AVWAP_open by 10:15, first pullback within 0.1 × ATR5, 1m close in the gap direction, market; stop AVWAP_open − 0.3 × ATR5; 1 R or AVWAP trail. Fail: 2 consecutive 5m closes through AVWAP_open before 10:30, 1m close beyond the second bar's extreme, market against the gap; stop extreme since the first close + 1 tick; target prior VAH, then prior close. Flat 15:55 ET.

## 14. Locked decisions (Ettienne, 2026-12-27)

**0 open questions remain.** All nine items are **Locked (Ettienne, 2026-12-27)** with the recommended default, by Ettienne's confirmation of 2026-12-27 of all recommended Batch 7 §14 defaults, which also confirmed the Batch 7 scope (VW-03, SW-01, A2-13, build-order rows 21–23).
1. **Gap filter — Locked (Ettienne, 2026-12-27): \|RTH open − prior RTH close\| ≥ 0.50 × ATR20d, open strictly outside prior VA on the gap side, and the gap sign agreeing with that side (`gap-against-value` otherwise).** Alternative: the port's test without the sign check. (§4 step 2.)
2. **Hold loss after 10:15 — Locked (Ettienne, 2026-12-27): a 5-minute close through AVWAP_open before the fill kills Hold at any time;** before 10:15 it is the catalogue test. Alternative: after 10:15 only the stop decides. (§4 step 3.)
3. **Hold trigger — Locked (Ettienne, 2026-12-27): pullback armed when a 1-minute low is within 0.10 × ATR5 of AVWAP_open (may dip below), then a 1-minute close above the previous 1-minute high, on the same or a later bar.** Alternative: the port, both on the same bar. (§4 step 3.)
4. **Hold exit — Locked (Ettienne, 2026-12-27): `HoldExit = OneR` (full exit at 1 R) primary; `AvwapTrail` (after +1 R, exit on a 1-minute close through AVWAP_open) as a labelled variant.** (§5.)
5. **Fail stop extreme — Locked (Ettienne, 2026-12-27): highest high since the first of the two closes through AVWAP_open + 1 tick.** Alternative: the port, from the second bar. (§4 step 4, §5.)
6. **Fail target — Locked (Ettienne, 2026-12-27): prior VAH; if not ahead of the entry, the prior RTH close; otherwise `no-target`.** Alternative: prior VAH only, as the port. (§5.)
7. **Branches and side — Locked (Ettienne, 2026-12-27): `Branch` default `Hold`, the two branches as the 2 sweep cells; `Side` nested `ESide`, default `Both`; gap-down mirror.** (§4, §5a.)
8. **PortfolioFamily — Locked (Ettienne, 2026-12-27): `"AV"`** (AVWAP family). Alternative: `"PS"`, the PS-05/06 slot family. (§6.)
9. **File — Locked (Ettienne, 2026-12-27): rebuild in place** `sandbox/_A2_13_GapAvwapOpen.Strategy.CS`, moving exits to GX. (Current code.)

## 15. Sources
Cat. A2-13, PS-05, PS-06, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.42; `specs/strategies/12-a2-12-vwap-twap-divergence.md` rev 1.4; `specs/strategies/18-ps-06-defeated-adjustment-continuation.md` rev 1.2; `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-13); `results/sandbox/slot-results.csv`; code on `origin/main` @ `f6c6296` as listed in the Rev 1.0 note.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Gap ≥ 0.5 × ATRd, open outside prior VA | §4 step 2; §14 item 1 |
| AVWAP from the RTH open, after 09:30 | §2; §3 |
| Hold by 10:15, pullback, 1m trigger | §4 step 3; §14 items 2–3 |
| Hold stop, 1 R / AVWAP trail | §5; §14 item 4 |
| Fail two closes by 10:30, trigger, stop | §4 step 4; §5; §14 item 5 |
| Fail target prior VAH then prior close | §5; §14 item 6 |
| GX move, `SandboxCompile` counts | §12 |
