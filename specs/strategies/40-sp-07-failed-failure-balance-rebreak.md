# SP-07 · Failed-failure balance re-break — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `DeltaAtrLong` / `DeltaAtrShort` (0.10) are ATR multiples and `TargetWidthLong` / `TargetWidthShort` (1.0) are multiples of the prior value-area width; none of them is a percentage.

**Rev 1.0 (draft), Monday 28 Dec 2026 (CT).** First Batch 13 spec for SP-07 (build-order row 40 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after PS-23), written for Coder's technical review and Ettienne's §14 decisions. The Batch 13 scope (PS-23, SP-07, A2-14, rows 39–41) follows Ettienne's "275 is merged, continue with batch 13" of 2026-12-28; its scope confirmation is pending. Checked against `origin/main` @ `f5d56ca` (PR #275 merged the locked Batch 12 specs, overview rev 1.60): `specs/trading-idea-catalogue.md` (SP-07; PS-03), `specs/strategies/00-programme-overview.md` rev 1.60, `specs/strategies/29-ps-03-confirmed-failed-break-rotation.md` (the PS-03-qualifying failure), `specs/strategies/39-ps-23-profile-shape-next-session-tilt.md`, `specs/strategies/38-ps-12-trend-cluster-pullback.md` and `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md` (structure, citation style, `SandboxCompile` checklist), `/workspace/educator-notes/sandbox-studies/batch-03.md` (SP-07 port review) and `recheck-vs-stack.md`, and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_SP_07_FailedFailureRe.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–12 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → pending-stop lifecycle → `exitBar()` → new-bar detection → setup, with the day reset before `exitBar()` and any pending-stop resend; multi-session state reset in `StartCalc`; `DailyConfig.dataStream` stated explicitly and re-applied with `NeedsDaily` before `base.StartCalc()`; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; roll exclusion through `profileCrossesRoll(prior)` / `ResetBars` with `Bars.FullSymbolData.Current`; the event calendar enabled in `Create()`; once-per-run `ensureFloor()`; an explicit RTH / ≥ 09:45 ET resend gate for a pending stop, because `entryOpen()` turns true again at 18:00 ET; the `trigger-passed` check on the first resend after a pause; closed higher-timeframe bars only; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A balance break fails (back inside), shorts pile in for the rotation, then price re-breaks the same edge. Both the failed-break faders and the original breakout's stopped-out longs re-enter or cover (Cat. SP-07 "Why it might work").
- **Source.** SP · final-synthesis Spec 4; R1 P5 (Cat. SP-07).
- **Evidence.** **D** · untested · Lit: Report. Trapped-trader flavour (Cat. SP-07).
- **Rules (Cat. SP-07):** as final-synthesis Spec 4: after a PS-03-qualifying failure, a second accepted break of the same edge within 2 sessions; enter on the first HL; stop below the failure low; target 1.0 W.
- **Frequency (est.):** 1–2 per month (Cat. SP-07).
- **Sweep (Cat. SP-07):** window ∈ {same session, 2 sessions} → 2. `RebreakWindow` is the registered sweep axis (§8.1).
- **Needs:** as PS-01 + PS-03 (Cat. SP-07). **Test:** deferred to the trapped-trader round; listed for completeness (Cat. SP-07). The catalogue's Gate 0 section holds trapped-trader entries for a later round; PS-03 (row 29) was specified anyway, so SP-07 is specified now in its Page row (**PROPOSED – owner to confirm**, §14 item 1).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5-minute (Cat. SP-07). ES first; NQ as replication.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` (ADV20) as **Data2**, so the research chart sets `AdvDataStream = 2` (the input default stays 0 = not set, Prog §7.8.1). **PROPOSED – owner to confirm (§14 item 8):** the port's header says "Chart: Data1 = 1-minute. Data2 = 5-minute." (`:42`), but the port never reads Data2: it only checks `IsExist(2)` (`:193`) and works on 1-minute bars at `% 5 == 0` with the Data1 ring (`lbBar`, `:176`, `:197–198`). The rebuild builds the RTH 5-minute bars from closed Data1 bars, drops the unused 5-minute Data2 and its `logMissingData("Data2")` guard, and puts the daily series on Data2. Alternative: keep Data2 = 5-minute, read closed Data2 bars with `HtfClosedBar(2, …)`, and put the daily series on Data3 (`AdvDataStream = 3`).
- **Signal stream.** Prior RTH value area from the Own RTH profiles on Data1; 5-minute failure, re-break and HL bars built from closed Data1 bars. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373–378`). The port gates on `IsRth()` (`:191`). A built 5-minute bar counts only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end. A bar cut short by an early close is not complete and is not counted.
- **Data.** 1m · W-M; composites multi-day levels reset at rolls (Cat. SP-07).

## Current code on `main` (checked on `origin/main` @ `f5d56ca`)
`sandbox/_SP_07_FailedFailureRe.Strategy.CS` (class `_SP_07_FailedFailureRe`, base `_VolumeProfileFuturesBase`, 282 lines) is a sandbox port with later shared fixes (the #159 sizer, the flat-by cut-off, `NoEntryMinutesBeforeFlat`). It uses GX for exits (`GxOrderPrefix = "SP07"; createGxOrders();`, `:174`; `exitBar()`, `:188`) but enters through the old gate path: `Gate` / `ExitMode` inputs (`:160–161`), `hostGate` (`:251–255`), `entryCutoff()` (`:243–250`) and the resting book `sandboxBook()` (`:190`, `:263–280`). Educator review status: **major gaps** (`batch-03.md`): long only, Data2 unused, the failure is not PS-03 quality, and `m_failed` is cleared every Globex day (`:189`), so the two-session re-break cannot happen (`recheck-vs-stack.md:113`, still present). SP-07 is in `SizerBatch4` (`tests/SandboxCompile/Program.cs:524`). The port does not set `NeedsDaily`; `ThreeCap` still needs the daily series through `AdvDataStream`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Failure | PS-03-qualifying failure of the prior RTH VA edge: poke ≥ δ beyond, ≤ 1 close beyond, then 2 consecutive closes back inside (§14 item 2) | 5-minute bar with `High > prior.vah && Close < prior.vah` (`:195`) |
| Re-break | Second accepted break of the same edge: 2 consecutive RTH 5-minute closes strictly beyond edge + δ, within `RebreakWindow` (§14 item 3) | later `Close > prior.vah` on a 5-minute mark, same session only (`:196`) |
| Window | Failure session and the next RTH session (sweep same session) (§14 item 4) | failure cleared each day (`:189`) |
| Entry | First HL after the accepted re-break; buy-stop 1 tick above the HL bar high (§14 item 5) | 5-minute HL on the re-break bar itself (`:197–200`), buy-stop |
| Stop | Failure low − 1 tick, widened to the cost floor (§14 item 6) | `widen(true, entry, m_failLow)` (`:201`), failure low = the failure bar's low (`:195`) |
| Target | Entry + 1.0 × prior VA width W (§14 item 6) | `entry + (prior.vah - prior.val)` (`:202`) |
| Exit | Flat-by 15:55 ET | GX `FlatBy` (`:227`) |
| Short side | Mirror below VAL, `Side` default `Both` (§14 item 7) | long only |
| Rolls | No entry on a roll-window day; levels across a splice cleared | no roll check |
| News | Tier-1 `EventBlackout`; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `hostGate` / `entryCutoff()` (`:243–255`) |
| PortfolioFamily | `"SP"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present (`:156`) |

### Rebuild in place (§14 item 9)
- Keep the file and class name `sandbox/_SP_07_FailedFailureRe.Strategy.CS` / `_SP_07_FailedFailureRe` and rebuild it in place. No derived class depends on it.
- Drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting` and the `sized()` helper; send the entry stop through `(entryOpen() ? m_le : null)?.Send(` and size with the direct 4-argument `proposeSize`. Keep the entry as a stop order `SP07LE`, `Contracts.UserSpecified` (`:174`), and add the short sell-stop `SP07SE`, `Contracts.UserSpecified`.

## 3. Engines
- **F-PROF (prior RTH value area).** `DevelopingSource = EDevelopingSource.Own`, `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and re-applied in `StartCalc` (port `:174`, `:183`). `PriorRthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:551–555`) gives `vah`, `val`; W = `vah − val`. `profileCrossesRoll(prior)` (`_VolumeProfileFuturesBase.Strategy.CS:619–626`, `ResetBars`) skips a prior profile that spans a splice.
- **ATR5 (for δ).** ATR(14) of the completed RTH 5-minute bars built from Data1, simple mean of true ranges, as the A2-30 ATR(14, 30m) rule (spec 36 §3): `warmup` below 14 bars; the first RTH 5-minute bar of a session uses the prior session's last complete RTH 5-minute close; early-close truncated bars and bars spanning a splice are excluded.
- **M-DAILY (ADV20).** `NeedsDaily = true` and **`DailyConfig.dataStream = 2`** (the daily series is Data2, §2), `atrRestartOnRoll = false`, set in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()`. `ThreeCap` reads ADV20 from that daily series (`AdvDataStream = 2`).
- **5-minute bars.** Built from closed Data1 bars by ET clock buckets, completed when the Data1 bar that ends the bucket closes. Only complete RTH bars are used (§2).
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate` (`:273`), `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`), `ResetBars` (`:4518`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION is not used.

## 4. Entry rules (long shown: upside failure and re-break of VAH; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517`).** (0) Day reset and prior-profile read (step 1), **before** `exitBar()` and the pending-stop lifecycle. (1) Pending-stop lifecycle (§5). (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) New completed RTH 5-minute bar built from Data1 (once per Data1 bar). (4) Failure, re-break, HL and arm.

1. **Day reset and prior profile.** On the first Data1 bar of a new trading day (`tradingDayKey`), cancel any pending stop left from the previous day (`exitDisarm()` when `GxArmed` while flat), clear the day's attempt flag and the built-bar state. A failure or accepted re-break from the previous RTH session is **kept** while it is inside `RebreakWindow` (step 4); it is cleared on `rollResetOn(1)`. On the first closed Data1 bar with ET close strictly after 09:30, read `prior = PriorRthProfile()`; skip the day once when `prior == null` or `!(prior.vah > prior.val)` (`warmup`), or `profileCrossesRoll(prior)` (`prior-crosses-roll`). `StartCalc` clears all state, including carried failures.
2. **Failure (PS-03-qualifying; §14 item 2).** As PS-03 (spec 29 §4 steps 2–4), for the upside edge VAH of the prior RTH profile of the failure session: a poke is a completed RTH 5-minute bar with `h >= VAH + δ`, δ = max(`DeltaMinTicksLong` × tick, `DeltaAtrLong` × ATR5) = max(2 ticks, 0.10 × ATR5); a gap open above VAH makes the first RTH 5-minute bar the poke. On later bars, count closes strictly `> VAH` (`beyond`) and consecutive closes strictly `< VAH` (`inside`); a close equal to VAH resets `inside`. If `beyond > 1`, the poke was accepted: no failure, and that side waits for a close strictly back inside value before a new poke (PS-03 item 11). The failure **qualifies** when `inside >= 2` with `beyond <= 1`. The **failure low** is the lowest low from the poke bar through the bar that completed the inside count. One failure per side is tracked; a new qualifying failure of the same edge replaces an older one.
3. **Second accepted break (§14 item 3).** After a qualifying failure, on later completed RTH 5-minute bars inside the window (step 4), count consecutive closes strictly `> VAH + δ` (the same δ as the failure, ATR5 at that bar); a close `<= VAH + δ` resets the count. When the count reaches 2, the re-break is accepted. VAH is the edge of the failure: the failure session's prior VAH. On the next session the prior profile is the failure session's own profile, so the stored edge and failure low are carried, not re-read.
4. **Window (§14 item 4).** `RebreakWindow = TwoSessions` (default): the accepted re-break may complete in the failure session or the next RTH session. `SameSession`: only in the failure session. A no-RTH date does not count as a session. When the window expires, the failure is cleared (`window-expired`, Verbose).
5. **HL and arm (§14 item 5).** After the accepted re-break, on each later completed RTH 5-minute bar in the same session, the first bar whose low is strictly above the previous completed RTH 5-minute bar's low **and** strictly above VAH is the HL bar (A2-11 definition, spec 35 §4 step 4). Trigger = HL bar high + 1 tick. If `Bars.Close[0] >= trigger`, skip `trigger-passed` (consumes the attempt). Compute the stop and target (§5); check every gate of step 6, the sizer (q ≥ 1), `stop-beyond-entry` and `no-target`; then `exitPlan` and the first `Send` of buy-stop `SP07LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(trigger, m_q)` in the same `CalcBar`.
6. **Gates.** No arm or send on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), before 09:45 ET (Prog §7.6a), after the entry cut-off (`entryOpen()` false), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
7. **Attempts.** One attempt per trading day, both sides together. Consumed when the stop is first armed, or by a `size-0` / `stop-beyond-entry` / `no-target` / `trigger-passed` / `side-off` skip at the arm. An `event-blackout`, `news` or `entry-cutoff` block at the arm does **not** consume the attempt. A cancelled or expired stop does not give the attempt back. After an entry (filled or not) the failure is consumed.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`). `RebreakWindow` (nested `ERebreakWindow { SameSession, TwoSessions }`, default `TwoSessions`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Pending-stop lifecycle** | Direct lifecycle, no `sandboxBook()`. On each closed Data1 bar while the buy-stop is pending: (a) fill check — position open → filled; (b) cancel if a completed RTH 5-minute bar makes a low strictly below the HL bar's low (`hl-broken`), if a completed RTH 5-minute bar closes strictly below VAH (`back-inside`), on a roll-window day (`roll-window`), or at the entry cut-off (`entry-expired`); (c) while `EventBlackout` or `newsWindow()` holds, do not resend (paused), and on the first resend after the pause cancel `trigger-passed` if `Bars.Close[0] >= trigger`; (d) otherwise resend through `(entryOpen() ? m_le : null)?.Send(trigger, m_q)`; `exitPlan` again whenever `q != m_restQty || !GxArmed`. The stop, failure low and target are frozen at the arm; q is recomputed on each send. **PROPOSED – owner to confirm (§14 item 5):** the pending stop and the HL search stay inside the session of the accepted re-break and are never carried overnight, so the 18:00 ET reopening of `entryOpen()` cannot resend the stop. | Batch 11 NB2; PS-12 §5 |
| **Initial stop** | Failure low − 1 tick, widened to `m_floorTicks` ticks from the trigger when shorter. `SP07LS`. If the stop is not at least 1 tick below the trigger, skip `stop-beyond-entry`. | Cat. SP-07 "stop below the failure low" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every bar as the port does (`:209`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Trigger + `TargetWidthLong` × W (1.0), W = the failure session's prior VAH − VAL. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − trigger`. | Cat. SP-07 "target 1.0 W" |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Prog §7.6 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. SP-07 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "SP07"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: buy-stop `SP07LE` (`m_le`) / sell-stop `SP07SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `SP07LS` / `SP07SS`, `SP07LT` / `SP07ST`, `SP07LX` / `SP07SX`, `SP07LF` / `SP07SF`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (downside failure and re-break of VAL; mirror)
| Item | Short rule |
|---|---|
| Failure | Poke `l <= VAL − δ`; ≤ 1 close strictly below VAL; 2 consecutive closes strictly above VAL. Failure high = highest high from the poke through the confirming bar. |
| Re-break | 2 consecutive RTH 5-minute closes strictly `< VAL − δ` inside the window. |
| LH | First later completed RTH 5-minute bar whose high is strictly below the previous bar's high and strictly below VAL. |
| Entry | Sell-stop `SP07SE` 1 tick below the LH bar low; `trigger-passed` if `Bars.Close[0] <= trigger`. |
| Stop | Failure high + 1 tick, cost-floored. `SP07SS`. |
| Target | Trigger − `TargetWidthShort` × W. `SP07ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5). The stop always exists, so `_PortSize.Propose`'s missing-stop rejection (`_PortMM.Function.CS:818`) does not arise.
- **Size** q = `proposeSize(side, trigger, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at the arm and on each pending bar. SP-07 is in `SizerBatch4` (`tests/SandboxCompile/Program.cs:524`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "SP"; } }`. SP-07 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Failures, re-breaks, HL and entries in RTH; entries from 09:45 ET until the entry cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the arm and pauses a pending stop; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** A no-RTH date does not count toward `RebreakWindow`. Early closes move the RTH value end, the flat-by and the entry cut-off; a 5-minute bar cut short by an early close is not counted.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); a prior profile across a splice is skipped (`prior-crosses-roll`); a carried failure, re-break or pending stop is cleared on `rollResetOn(1)` (`roll-window`).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `RebreakWindow` | enum `ERebreakWindow { SameSession, TwoSessions }` | TwoSessions | RTH sessions | SameSession, TwoSessions; sweep both | Sweep axis (Cat. SP-07) | How long after the failure the accepted re-break may complete |
| `DeltaMinTicksLong` / `DeltaMinTicksShort` | int | 2 | ticks | ≥ 0 | Fixed (Cat. §2.1) | Minimum δ beyond the edge |
| `DeltaAtrLong` / `DeltaAtrShort` | double | 0.10 | × ATR5 | ≥ 0 | Fixed (Cat. §2.1) | ATR part of δ |
| `TargetWidthLong` / `TargetWidthShort` | double | 1.0 | × prior VA width W | > 0 | Fixed (Cat. SP-07) | Target distance from the trigger |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                          // default Both
public enum ERebreakWindow { SameSession, TwoSessions }                  // default TwoSessions
```

`Gate` and `ExitMode` are dropped.

### 8.2 Long / Short input pairs
Every numeric input that shapes a level, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `RebreakWindow` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `SP-07`. Per-line `File.AppendAllText` through the base trace.
- `SP-07 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `RebreakWindow`, `Side`.
- `SP-07 FAIL side() time() edge() failLow() beyond()` on a qualifying failure; `SP-07 REBREAK side() time() edge()` on the accepted re-break; `SP-07 HL time() low() high() trigger()` (Journal, on change).
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `prior-crosses-roll`, `window-expired`, `hl-broken`, `back-inside`, `trigger-passed`, `stop-beyond-entry`, `no-target`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `position-open`, `entry-cutoff`, `entry-expired`.
- `SP-07 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`). Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()` (port `:183`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. SP-07).** Deferred to the trapped-trader round (Cat. SP-07). When run: compare with PS-03 (the failure traded as a rotation) and with the PS-01 acceptance pullback on the same edges; K-FL at fake edges. Report longs and shorts separately (K-DR).
- **Off-MC tests** (new `tests/SP07Tests`, PS-25 / PS-07 layout): pure `internal static class _Sp07Rules` outside `#if !SP07_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: poke ≥ VAH + δ; poke high equal to VAH + δ counts; 2 closes beyond → accepted, no failure; failure after exactly 1 close beyond and 2 inside; close equal to VAH resets inside; failure low over the episode; re-break needs 2 consecutive closes above VAH + δ; close equal to VAH + δ resets; re-break next session carried with the stored edge; re-break two sessions later ignored; `SameSession` ignores next-session re-break; no-RTH date not counted; HL after re-break only; HL low at or below VAH → not HL; buy-stop 1 tick above HL high; `trigger-passed` at arm; HL broken cancels; close back below VAH cancels; stop failure low − 1 tick and floor widening; target trigger + 1.0 W; pending stop cancelled at the cut-off and not resent at 18:00; blackout pause and `trigger-passed` on resume; carried failure cleared on `rollResetOn(1)`; prior profile across a roll; event-blackout / news block keeps the attempt; day reset keeps carried failure, `StartCalc` clears it; short mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the catalogue §2.3 controls. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_SP_07_FailedFailureRe.Strategy.CS` in place (§14 item 9); keep `[IOGMode(IOGMode.Disabled)]` and the GX exits; drop `Gate`, `ExitMode`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()`; add `SP07SE`. Never add the file to `PLStudies.csproj`.
- [ ] `NeedsDaily = true`, `DailyConfig.dataStream = 2`, `atrRestartOnRoll = false` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; build 5-minute RTH bars from Data1; drop the unused Data2 guard; header §8: "Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).", replacing "Data2 = 5-minute" (`:42`) and "Further series: Not applicable" (`:45`); RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`.
- [ ] PS-03-qualifying failure, accepted re-break, window across sessions, HL, buy-stop entry, pending-stop lifecycle, stop, target, short mirror (§3–§5a).
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`.
- [ ] `Side` (nested `ESide`), `RebreakWindow` (nested `ERebreakWindow`); Long/Short pairs; `PortfolioFamily` = `"SP"`; roll gate `IsRollWindow(day) || rollOn(1)`; `prior-crosses-roll` via `profileCrossesRoll(prior)`; carried state cleared on `rollResetOn(1)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Add `NoEntryMinutesBeforeFlat` (input, constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `f5d56ca` (counting run, 6073 checks passed): `:203` 78 (`>= 78`), `:233` 85 (`>= 85`), `:256` `books` 32 (`>= 32`), `:384` `cutHosts` / `cutOwn` 72 / 42, `:448` `sandboxBook` windows 80 (`>= 80`), `:985–986` `flatBy` / `gx` == 138, `:989` `mf` 11 (`>= 11`), `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85, `cutHosts` 72, `d2Hosts` 103 (`>= 100`). Recompute at PR time. **SP-07 effect:** the port carries `hostGate` / `entryCutoff()`, `sandboxBook()` (with `m_resting.On = true`, `:204`) and `logMissingData("Data2")` (`:193`). Moving to the own-entry `entryOpen()` pattern lowers `:203`, `:233`, `:384` `cutHosts`, `:1321` `gateHosts` and `cutHosts` by 1 each and raises `cutOwn` by 1. Dropping `sandboxBook()` lowers `:256` and `:448` by 1 each. Dropping the unused Data2 guard (§14 item 8) lowers `d2Hosts` by 1. The port already selects `ESessionExit.FlatBy` (`:227`), so `flatBy` / `gx` stay 138; `mf` and `holds` unchanged. **Exactly at their floors on `f5d56ca`:** `:203` (78), `:233` (85), `:256` (32), `:448` (80), `:989` `mf` (11), `:1321` `gateHosts` (85) and `cutHosts` (72). The SP-07 rebuild PR lowers each floor it crosses, naming SP-07. If PS-23 is rebuilt first, its shifts apply too.
- [ ] Add a dedicated SP-07 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, `DailyConfig.dataStream = 2`, no `hostGate`, no `sandboxBook`, failure carried across sessions, pending stop cancelled at the cut-off, event calendar enabled, RTH test not `IsRth()`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Failure: PS-03-qualifying failed break of the prior RTH VAH (poke ≥ δ beyond, ≤ 1 close beyond, 2 closes back inside). Re-break: 2 consecutive RTH 5-minute closes above VAH + δ within 2 sessions. Entry: first HL after the re-break; buy-stop 1 tick above the HL bar high. Stop: failure low − 1 tick, ≥ floor. Target: trigger + 1.0 × W. Flat 15:55 ET. Short mirror below VAL.

## 14. Open decisions (owner to confirm)

**9 open questions.** Each item has a recommended default; none is locked yet.
1. **Scope — PROPOSED – owner to confirm: specify SP-07 now in Page build-order row 40**, although the catalogue defers its test to the trapped-trader round (PS-03 was specified on the same basis). (§1.)
2. **Failure — PROPOSED – owner to confirm: the PS-03-qualifying failure (spec 29): poke ≥ δ beyond the prior RTH VA edge, δ = max(2 ticks, 0.10 × ATR5), ≤ 1 close beyond, then 2 consecutive closes back inside; failure low = lowest low of the episode.** Alternative: the port's single 5-minute poke-and-close-back bar. (§4 step 2.)
3. **Second accepted break — PROPOSED – owner to confirm: 2 consecutive RTH 5-minute closes strictly beyond the same edge + δ (PS-02 acceptance count).** Alternative: one close beyond. (§4 step 3.)
4. **Window — PROPOSED – owner to confirm: `RebreakWindow = TwoSessions` (failure session and the next RTH session), sweep `SameSession`; the failure's edge and low are carried to the next session.** (§4 step 4.)
5. **Entry — PROPOSED – owner to confirm: first HL after the accepted re-break (5-minute low strictly above the previous 5-minute low and above the edge); buy-stop 1 tick above the HL bar high; valid until the session's entry cut-off, never carried overnight; `trigger-passed` at the arm and on the first resend after a pause.** Alternative: market on the HL bar's close. (§4 step 5, §5.)
6. **Stop and target — PROPOSED – owner to confirm: stop failure low − 1 tick, widened to the cost floor; target trigger + 1.0 × W; flat 15:55 ET.** (§5.)
7. **Short side — PROPOSED – owner to confirm: mechanical mirror below VAL, `Side` default `Both`.** Alternative: long only, as the port. (§5a.)
8. **Data layout — PROPOSED – owner to confirm: build the 5-minute bars from Data1, drop the unused 5-minute Data2, daily series on Data2, `AdvDataStream = 2`.** Alternative: keep Data2 = 5-minute and put the daily series on Data3. (§2.)
9. **File — PROPOSED – owner to confirm: rebuild in place**, keeping `sandbox/_SP_07_FailedFailureRe.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. SP-07, PS-03; `specs/strategies/00-programme-overview.md` rev 1.60 §3–§8, §7.6a, §7.9; `specs/strategies/29-ps-03-confirmed-failed-break-rotation.md`; `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md`; `specs/strategies/38-ps-12-trend-cluster-pullback.md`; `/workspace/educator-notes/sandbox-studies/batch-03.md` (SP-07); `/workspace/educator-notes/sandbox-studies/recheck-vs-stack.md`; the *Strategy-planning phase* Page queue row 40; code on `origin/main` @ `f5d56ca`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_SP_07_FailedFailureRe.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| PS-03-qualifying failure | §4 step 2; §14 item 2 |
| Second accepted break within 2 sessions | §4 steps 3–4; §14 items 3–4 |
| First HL; buy-stop | §4 step 5; §14 item 5 |
| Stop below failure low; target 1.0 W | §5; §14 item 6 |
| `SandboxCompile` counts | §12 |
