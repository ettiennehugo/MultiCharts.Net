# SW-01 · Weekly balance break (3–6-week composite) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, and `OverlapMinPct` 0.60 (the catalogue's "weekly VAs overlap ≥ 60%", measured against the narrower of the two value areas). No 0–100 values and no /100 formulas. `AcceptAtrLong` / `AcceptAtrShort` (0.10) is an ATR20d multiple, and `StopWidthLong` / `StopWidthShort` (0.25) and `TargetWidthLong` / `TargetWidthShort` (1.0) are multiples of the composite width W; none of them is a percentage.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 7 spec for SW-01 (build-order row 22 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `f6c6296` (after PR #260 merged the locked Batch 6 specs and PR #261 merged the PS-19 rebuild): `specs/trading-idea-catalogue.md` (SW-01, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.40, `specs/strategies/18-ps-06-defeated-adjustment-continuation.md` rev 1.2 (5-minute / higher-timeframe HL stop entry, format and Batch 6 review fixes), `/workspace/educator-notes/sandbox-studies/batch-03.md` (SW-01 port review), `results/sandbox/slot-results.csv` (SW-01 native runs), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_WeeklyProfiles.Function.CS`, `_DailyContext.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `_PriceActionEngine.Function.CS`, `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–6 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()` on the 09:30 bar; `DailyConfig.dataStream` stated explicitly and re-applied with `NeedsDaily` in `StartCalc` before `base.StartCalc()`; pivots anchored strictly after the triggering event; exact boundary equality and tick rounding; `trigger-passed` for resting orders; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()` with `newsWindow()`; the `SandboxCompile` invariants `:348–349`, `:404`, `:690–706`, `:959`; invariant `HH:mm` log formatting; and `SandboxCompile` counts read from the live file). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Multi-week balance means longer-term participants agree on value. An accepted break forces the range's responsive traders to rethink, and these flows play out over days (Cat. SW-01, "Why it might work").
- **Source.** Keller B4 §8.4 transposed to weekly; Dalton (Cat. SW-01).
- **Evidence.** **C (+)** family by analogy (K4 balance-break travel) · untested on weekly CME · Lit: Book (Cat. SW-01).
- **Question this host answers:** pooled across markets, does buying the first 60-minute HL after two accepted daily closes above a 3–6-week composite beat the controls (K-FL, K-DR), and is it better than the weekly 80% rotation control twin (Cat. SW-01 "Test")?
- **Frequency (est.):** 0.5–1.5 per month per market (≈ 30–80 events across 5 markets over the W-M dev window, fewer after roll resets: a thin sample, so pool markets) (Cat. SW-01).
- **Contract span.** 3–6-week composites must sit inside one contract (on ES only weeks ≈ 6–13 of a quarter qualify) (Cat. SW-01); the weekly engine returns null for a composite that crosses a roll (§3).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL, GC, ZN; weekly composites, daily signal, 60m entry (Cat. SW-01). ES first; the others pooled for the test.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 60-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` and M-DAILY as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port's header declares "Data2 = 60-minute" (`sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS:42`) but never reads Data2: it builds 60-minute windows from the Data1 ring (`lbBar`, `requireRing(1, 2000, …)`, `:171,178,218–219`). The rebuild reads closed 60-minute Data2 bars with `HtfClosedBar(2, …)` and takes the 60-minute pivots from PRICEACTION on Data2, so Data2 is required and read. Keep the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard, placed **after** `exitBar()`, so a missing Data2 never leaves an open trade without GX; `d2Hosts` is unchanged (§12). Drop the Data1 ring.
- **60-minute alignment (PROPOSED, §14 item 4).** The port checks RTH hour closes at 10:30, 11:30, … ET (`(tod − m_rthStart)` ≥ 60 and a multiple of 60, `:215–216`). MultiCharts 60-minute bars follow the chart session and its bar-building setting, so Data2 stamps may fall on the clock hour (10:00, 11:00) instead. The rebuild uses whatever closed 60-minute Data2 bars exist and does not require :30 stamps; the native check records the Data2 60-minute stamps it sees. The daily acceptance is unaffected.
- **Signal stream.** `PriceActionConfig.dataStream = 2` for the 60-minute HL / LH pivots. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`, not 60.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`).
- **Data.** 1m · W-M + daily · W-D (Cat. SW-01). The W-D decades are outside this rebuild's native check, which uses data through 2024 only.

## Current code on `main` (checked on `origin/main` @ `f6c6296`)
`sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS` (class `_SW_01_WeeklyBalanceBreak`, base `_VolumeProfileFuturesBase`, 334 lines) is a 2026-11-15 sandbox port with later shared fixes (#159 sizer, the frozen balance, the daily checks line). It is **not** a full-spec build. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it in `SizerBatch4`, `:518`, and in `holdWindowExempt`, `:344`). Native runs (`results/sandbox/slot-results.csv`, @ES 2023–2024) show 1 long trade; the acceptance count kept advancing after the second close (up to `accept105`) because a risk skip did not end the break.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Balance | The last `Weeks` (3; sweep {3, 6}) completed weekly profiles, each consecutive pair overlapping by ≥ `OverlapMinPct` (0.60) of the narrower VA; composite `WeeklyComposite(Weeks)` (PROPOSED, §14 item 1) | three weeks, adjacent pairs (`overlap(a, b)`, `overlap(b, c)`, `:240`), `WeeklyComposite(3)` |
| Daily close | `Session.rthClose` of the completed RTH session, read once on the first Data1 bar at or after that day's RTH value end (`rthComplete`, 16:00 ET bar on ES) (PROPOSED, §14 item 2) | `Bars.Close[0]` on the first bar of the flat window (15:55 ET) (`:196`) |
| Acceptance | `AcceptDays` (2; sweep {1, 2}) **consecutive** daily closes > frozen composite VAH + `AcceptAtrLong` × ATR20d (0.10) (PROPOSED, §14 item 3) | two consecutive closes > edge; a non-accepting close resets `m_out` (`:208–209`) |
| Freeze | Balance and composite edges frozen at the first acceptance close, as the port's 2026-11-22 fix | same (`:193–195`) |
| Entry day | From the trading day after the last acceptance close | `day <= m_readyAfter` returns (`:214`) |
| Signal | The first PA layer-0 pivot low labelled `EPivotLabel.HL` on the 60-minute Data2 whose extreme time is on a trading day after the last acceptance close and inside RTH, and whose pivot price is > frozen VAH (PROPOSED, §14 item 4) | 60-bar Data1 window compare (`lo > prev`) at RTH hour closes (`:218–220`) |
| Entry | Buy-stop `SW01LE` 1 tick above the confirming 60-minute bar's high, valid `EntryValidBarsLong` = 2 sixty-minute bars from the first send; `trigger-passed` (PROPOSED, §14 item 5) | market next bar `SW01LE` (`entry = hi + tick` computed but only used for sizing) through `hostGate(true)` |
| Stop | Frozen VAH − `StopWidthLong` × W (0.25), widened to `optionalCostFloor(1)` | same, `widen(…)` |
| Target | Frozen VAH + `TargetWidthLong` × W (1.0) | `entry + w` (`:228`) |
| Hold | Overnight, `MaxHoldDays = 15` (time stop 15 sessions) | `HoldOvernight`, `MaxHoldDays = 15` |
| Break end | One trade per break; a break also ends when a daily close is back inside the composite (≤ VAH) before the entry fills, or after `BreakValidDays` (10) trading days without an entry (PROPOSED, §14 item 6) | `m_out = 0` only when the entry is sent (`:227`); the break otherwise stays armed indefinitely |
| Long / short | Both; short = mirror below the composite VAL (§5a) (PROPOSED, §14 item 7) | long only |
| Side | `Side` input, nested `ESide`, default `Both` | none |
| Rolls | No entry on a roll-window day; composite across a roll gives no setup; GX `RollExit = FlattenBeforeSplice` closes a held position before a splice | composite null → `compositeMissing(roll)` |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"SW"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (PROPOSED, §14 item 9)
- Keep the file and class name `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS` / `_SW_01_WeeklyBalanceBreak` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern, replace `sandboxBook()` / `RestingEntry` with the direct pending-stop lifecycle of the PS-24 / PS-07 rebuilds (§5), drop `Gate`, `ExitMode` (`EGxPreset`, `honorExit()`) and `entryGateNeeds`, and drop the Data1 ring.

## 3. Engines
- **VP-2 weekly profiles.** `WeeklyProfiles.enabled = true` (set in `StartCalc` before `base.StartCalc()`, as the port `:178`), defaults otherwise (`source = EWeeklySource.RthSessions`, `keepWeeks = 8` ≥ 6, `rollPolicy = Reset`, `_WeeklyProfiles.Function.CS:22–31`). `Week(k)` (`_VolumeProfileBase.Strategy.CS:3617`) is the completed week k weeks ago; `WeeklyComposite(n)` (`:3641`) merges the last n completed weeks and returns **null** when the span crosses a roll (`_WeeklyProfiles.Function.CS:205`); `CompletedWeeks` (`:3647`). Weeks are Monday-start (`WeekKeyOf`, `_WeeklyProfiles.Function.CS:116`).
- **M-DAILY.** `NeedsDaily = true`, **`DailyConfig.dataStream = 3`** (set in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()`, together with `NeedsDaily = true`, because `_CustomSignal.Strategy.CS:1507–1509` reads them inside `base.StartCalc()`; the port sets `NeedsDaily = true` in `StartCalc` but leaves `DailyConfig.dataStream` at its default 0, which builds daily bars from Data1, `_DailyContext.Function.CS:22`), `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false` (owner 2026-11-16); `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`, NaN until warm).
- **F-SESS.** `Session.rthClose`, `Session.rthComplete` (`_VolumeProfileFuturesBase.Strategy.CS:392,479`), `sessionClock`, `tradingDayKey`, `GlobexDate`. `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is true on the 09:30 bar; the rebuild does not use it to find the open.
- **M-PA.** PRICEACTION engine on Data2 (`PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 2`), layer-0 `NewPivotLow` / `NewPivotHigh` and `LastLow(0)` / `LastHigh(0)` with `label` and `extremeTime` (`_PriceActionEngine.Function.CS:196,296,145`), set in `Create()` and again in `StartCalc` after `sizerNeeds`. A pivot is used only from its confirmation bar. `PriceAction` is not changed.
- **Data2 closes.** Each new closed 60-minute bar is read once per Data1 bar with `HtfClosedBar(2, 0, …)` (`_CustomSignal.Strategy.CS:4037`), M-MTF closed-bar rule (`htfBarZeroClosed`, `:4024`; `HtfClosedIndex`, `:4033`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`: `Create()` enables the calendar as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown, upside break; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`); the 60-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar).** (1) Detect whether a new 60-minute Data2 bar has closed and keep that result in one new-bar flag. (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) Then the Data2 guard (`logMissingData("Data2")`). (4) Then the daily acceptance count (once per completed RTH session), the setup, the pending-stop logic and the entry.

1. **Daily close (PROPOSED, §14 item 2).** Once per trading day, on the first Data1 bar whose ET time is at or after that day's RTH value end (`Session.rthComplete`, `_VolumeProfileFuturesBase.Strategy.CS:479`; 16:00 ET on ES, earlier on an early-close day), read `dc = Session.rthClose` (the close of the last RTH value bar) and `atr = DailyContext.Atr20d`. A day with no RTH session never becomes `rthComplete` and is not counted. The count runs even while a position is open (the port returns early while in position, `:190`), but no new break is armed while a position is open.
2. **Balance and first acceptance (long; PROPOSED, §14 item 1).** When no break is armed: if `CompletedWeeks < Weeks` skip (`weeks-lt-n`); read `Week(1) … Week(Weeks)` and `comp = WeeklyComposite(Weeks)`; if `comp == null` skip (`composite-crosses-roll`). Balance holds when every consecutive pair (`Week(k)`, `Week(k+1)`) satisfies `min(vah − val of each) > 0` and `overlap ≥ OverlapMinPct × narrower width` (0.60), overlap = `min(vah) − max(val)`, inclusive at equality (as the port's `>=`, `:258`). If balance holds and `dc > comp.vah + AcceptAtrLong × atr` (0.10, strict), freeze `eVah = comp.vah`, `eVal = comp.val`, `W = eVah − eVal`, set `accepted = 1`. Otherwise log the failing gate (`no-overlap`, `balance-no-close`, `warmup`).
3. **Further acceptance (PROPOSED, §14 item 3).** On each following counted day, if `dc > eVah + AcceptAtrLong × atr`, `accepted++`; otherwise the break fails (`accept-failed`) and the state resets. When `accepted == AcceptDays` (2), the break is confirmed on that day; entries may start on the next trading day.
4. **Signal (PROPOSED, §14 item 4).** From the trading day after confirmation, the first new layer-0 pivot low on Data2 (`NewPivotLow`) with `LastLow(0).label == EPivotLabel.HL`, whose `extremeTime` falls on a trading day **strictly after** the confirmation day and whose extreme is inside RTH (ET close of the extreme bar in (09:30, 16:00]), and whose pivot price is `> eVah` (the break still holds at the HL). Data2 pivots run 24 h, so an overnight pivot or a pivot from before confirmation can carry the `HL` label; the time filter rejects them. Confirmation of the pivot may be on a later bar; the signal bar is the confirmation bar.
5. **Entry (PROPOSED, §14 item 5).** Buy-stop `SW01LE` (`m_leStp`) 1 tick above the confirming 60-minute bar's high, valid `EntryValidBarsLong` = 2 new closed 60-minute bars counted from the Data1 bar on which the stop is first sent. Re-sent on every closed Data1 bar while pending (§5). **Trigger already passed:** at the first send, if the Data1 close is already at or above the trigger (short: at or below), no stop is sent and that HL is skipped with `trigger-passed`; the break stays armed for a later HL. On a resend, if the Data1 close is at or beyond the locked trigger while the stop is still unfilled, the stop is cancelled with `trigger-passed` (`exitDisarm()` when `GxArmed`), never chased at market.
6. **Break end (PROPOSED, §14 item 6).** The break ends, and any pending stop is cancelled, when (a) the entry fills (one trade per break), (b) a counted daily close is `<= eVah` before the fill (`break-failed`), or (c) `BreakValidDays` (10) trading days pass after confirmation without a fill (`break-expired`). A `trigger-passed`, `expired`, `size-0` or gate skip of one HL does not end the break.
7. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day = tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_24_OvernightBreak.Strategy.CS:763`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open, or when `Side` blocks the side (`side-off`). The shared 09:30–09:45 block applies to the first send.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | `eVah − StopWidthLong × W` (0.25) (short: `eVal + StopWidthShort × W`), widened to `optionalCostFloor(1)` ticks from the planned entry when shorter. `SW01LS` / `SW01SS`. | Cat. SW-01 "back inside by 0.25 W, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `SW01LT` at `eVah + TargetWidthLong × W` (1.0); `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. If the target is not at least 1 tick beyond the planned entry, skip `no-target` (the break stays armed). | Cat. SW-01 "1.0 W" |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Coder Batch 3 review B3 |
| **Time stop** | `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = 15`: exit at the flat-by cutoff of the 15th open trading date after the entry session (`_GenericExit.Strategy.CS:1238–1241`). `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`. | Cat. SW-01 "time stop 15 sessions" |
| **Roll while held** | GX default `RollExit = ERollExit.FlattenBeforeSplice` (`_GenericExit.Strategy.CS:79`) closes a held position before a contract splice. | GX default |
| **Pending stop-entry lifecycle** | On each pending bar, first the fill check: while flat, `armed && !GxArmed` means the resting stop filled and was stopped out on the same bar (`sandbox/_PS_07_OpenDrive.Strategy.CS:638`): the break is used. `exitPlan` is called with the first stop `Send`, and on a pending resend again whenever `q != m_restQty \|\| !GxArmed` (`sandbox/_PS_24_OvernightBreak.Strategy.CS:918`). Re-send through `(entryOpen() ? m_leStp : null)?.Send(trigger, q)`. Cancel when `EntryValidBarsLong` sixty-minute bars pass unfilled (`expired`), on `trigger-passed` (§4 step 5), when the break ends (§4 step 6), or when a gate blocks the resend: stop re-sending and call `exitDisarm()` when `GxArmed` (`PS-24:937`). The trigger is locked at the first send. | Coder Batch 3 review I4 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = 15`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "SW01"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: buy-stop `SW01LE` (`m_leStp`) / sell-stop `SW01SE` (`m_seStp`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `SW01LS` / `SW01SS`, `SW01LT` / `SW01ST`, `SW01LX` / `SW01SX`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (mechanical mirror below the composite VAL; PROPOSED, §14 item 7)
| Item | Short rule |
|---|---|
| Acceptance | `AcceptDays` consecutive daily closes `< eVal − AcceptAtrShort × atr`. |
| Signal | First Data2 layer-0 pivot high labelled `EPivotLabel.LH` with `extremeTime` on a later trading day, inside RTH, and pivot price `< eVal`. |
| Entry | Sell-stop `SW01SE` 1 tick below the confirming 60-minute bar's low, valid `EntryValidBarsShort` = 2 sixty-minute bars from the first send; `trigger-passed` when the Data1 close is at or below the trigger. |
| Stop | `eVal + StopWidthShort × W`, cost-floored. `SW01SS`. |
| Target | `eVal − TargetWidthShort × W`. `SW01ST`. |
| Break end | A counted daily close `>= eVal` before the fill, `BreakValidDays`, or the fill. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5). The native port logged many "risk exceeds 1 percent" skips because 0.25 W is a wide stop; with $100,000 and `ThreeCap` the sizer returns q 0 when even one contract exceeds the risk cap, logged at Info.
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`, on the arming bar and every pending bar.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule; q is never forced to 1. The port's `ETraceLevel.Error` size skip (`:224`) is replaced by the shared Info skip.
- **M-PORT.** `protected override string PortfolioFamily { get { return "SW"; } }`. SW-01 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Daily count at the RTH value end; entries on later trading days at 60-minute HL confirmations; entries end each day at the flat-by cut-off (`entryOpen()`). The port is exempt from `NoEntryMinutesBeforeFlat` only while it uses `hostGate` (`holdWindowExempt`, `tests/SandboxCompile/Program.cs:344`); once it uses `entryOpen()`, `SW_01` is not in `ownWindowExempt` (`:345`), so it must pass `NoEntryMinutesBeforeFlat` and declare the input with default 25 (`:348–349`, `:372–375`).
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **Hold.** Overnight across sessions up to 15 trading sessions (§5).
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries; `NewsExitMinutes` (default 0 = off).
- **Holidays.** A no-RTH day is not counted and does not break the consecutive-acceptance chain; the next RTH day's close is the next counted close. Early-close days are counted at their own RTH end.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day; a composite across a roll is null (`composite-crosses-roll`); a held position is flattened before a splice by GX (§5).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with the seven fields Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both (PROPOSED) | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `Weeks` | int | 3 | completed weeks | 3–6 | Sweep axis {3, 6} | Composite length and overlap window |
| `OverlapMinPct` | double | 0.60 | fraction of the narrower VA (0–1) | (0, 1] | Fixed (Cat. SW-01) | Balance overlap |
| `AcceptDays` | int | 2 | daily closes | 1–3 | Sweep axis {1, 2} | Consecutive acceptance closes |
| `AcceptAtrLong` / `AcceptAtrShort` | double | 0.10 | × ATR20d | ≥ 0 | Fixed (Cat. SW-01) | Distance beyond the composite edge |
| `StopWidthLong` / `StopWidthShort` | double | 0.25 | × W | > 0 | Fixed (Cat. SW-01) | Stop back inside |
| `TargetWidthLong` / `TargetWidthShort` | double | 1.0 | × W | > 0 | Fixed (Cat. SW-01) | Target beyond the edge |
| `EntryValidBarsLong` / `EntryValidBarsShort` | int | 2 | 60-minute bars | 1–12 | Fixed | Life of the pending stop |
| `BreakValidDays` | int | 10 (PROPOSED) | trading days | 1–30 | Fixed | Break expiry without an entry |
| `MaxHoldSessions` | int | 15 | trading sessions | 1–30 | Fixed (Cat. SW-01) | GX `MaxHoldDays` |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }      // default Both (PROPOSED)
```

Registered sweep = `Weeks` ∈ {3, 6} × `AcceptDays` ∈ {1, 2} → 4 cells (Cat. SW-01).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `Weeks`, `OverlapMinPct`, `AcceptDays`, `BreakValidDays`, `MaxHoldSessions` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `SW-01`. Per-line `File.AppendAllText` through the base trace.
- `SW-01 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `Weeks`, `AcceptDays`, `Side`.
- `SW-01 DAY day() close() atr20d() state() accepted() eVah() eVal() W()` once per counted day (the port's daily checks line, `:248–252`, kept and extended).
- `SW-01 SIGNAL side() pivotTime() confirmTime() trigger() stop() target()`; `journalArm` / `logSignal("SW-01", …)` for every armed signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day, with risk$ and the binding cap for sizer skips): `warmup`, `weeks-lt-n`, `composite-crosses-roll`, `no-overlap`, `balance-no-close`, `accept-failed`, `break-failed`, `break-expired`, `trigger-passed`, `expired`, `no-target`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `entry-cutoff`.
- `SW-01 EXIT reason() px() R() mfe() mae() sessionsHeld()`.
- **Time formatting.** `pivotTime()` and `confirmTime()` print ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)` (or `DateTime.ToString("HH:mm", CultureInfo.InvariantCulture)`), never culture-dependent formatting; dates as `yyyy-MM-dd` invariant.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:404`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2) pooled across ES/NQ, CL, GC, ZN; holdout from 2025-01-01 unseen.
- **Test (Cat. SW-01).** Pool across markets; K-FL; K-DR; the weekly 80% rotation control twin (expected null) reported. **Kill:** pooled ≤ 0 R.
- **Off-MC tests** (new `tests/Sw01Tests`, PS-25 layout; pure `internal static class _Sw01Rules` outside `#if !SW01_OFFMC`): overlap at exactly 0.60 (inclusive) and for 3 and 6 weeks; composite null across a roll; daily close read at the RTH value end, not 15:55; consecutive acceptance and reset; freeze at the first acceptance close; entry only from the next trading day; HL extreme on a later trading day, inside RTH, above VAH; overnight and pre-confirmation pivots rejected; entry life 2 sixty-minute bars from the first send; `trigger-passed` at first send and on resend; break end on a close back inside, after `BreakValidDays`, and on the fill; stop and target from frozen edges; `MaxHoldDays = 15`; short mirror; count continues while in position without arming a new break. `PortfolioFamily = "SW"`, the no-cost-row Warning-once, the header hold line and the order names are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 60-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only; record the Data2 60-minute bar stamps (§2).

## 11. Acceptance criteria
Prog §6 plus the Cat. SW-01 kill (pooled ≤ 0 R). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS` in place (§14 item 9); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `entryGateNeeds`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry` / `sandboxBook()`, `lbBar` / `requireRing`. Never add the file to `PLStudies.csproj`.
- [ ] Data2 = 60-minute read through `HtfClosedBar(2, …)`; keep the `IsExist(2)` / `logMissingData("Data2")` guard after `exitBar()`; daily series on Data3 (`AdvDataStream = 3`); `NeedsDaily = true`, `DailyConfig.dataStream = 3` in both `Create()` and `StartCalc`, re-applied in `StartCalc` before `base.StartCalc()`; `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false`; `WeeklyProfiles.enabled = true` before `base.StartCalc()`; PA on Data2; event calendar in `Create()` as `PS-24:650`; `newsWindow()` as `PS-25:1069`.
- [ ] Balance, daily close at the RTH value end, consecutive acceptance, freeze, HL signal, break end, short mirror (§4, §5a).
- [ ] Stop entries `SW01LE` / `SW01SE`; pending-stop lifecycle per §5; stop VAH − 0.25 W with `optionalCostFloor(1)`; target with `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = MaxHoldSessions` (15); keep the header line `// Exit orders: GX. … MaxHoldDays is 15.` (`:67`), which is what makes the hold approved (`tests/SandboxCompile/Program.cs:1015,1041–1044`); `GxMinutesToNews = minutesToNews()` before `exitBar()`; `mkt.BarMinutes = barMinutes(1)`.
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"SW"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the `SizerBatch4` requirements (`:518`): `sizerNeeds(...)` first in `StartCalc`; all six sizer `[Input]`s with the `_PortSize` defaults; `proposeSize` on the entry path; no `[Obsolete]` or `ESandbox` members; entry orders `Contracts.UserSpecified` with the quantity in `Send`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; add `[Input] public int NoEntryMinutesBeforeFlat` with constructor default 25 and the header §17 lines (the port has none, `:168`). SW-01 moves from `cutHosts` to `cutOwn` (`:380`; 76 / 38 on `f6c6296`).
- [ ] `SandboxCompile` counts in the SW-01 PR (live values on `main` @ `f6c6296`, from a counting run: `:203` 82 (`>= 82`), `:232` 89 (`>= 89`), `:255` 35 (`>= 35`), `:380` `cutHosts` / `cutOwn` 76 / 38, `:444` 84 (`>= 84`), `:981` / `:982` `flatBy` / `gx` == 137, `:983` hold 19, `:985` `mf` 12 (`>= 12`), `:1315` `gateHosts` 89 (`>= 89`), `cutHosts` 76 (`>= 76`), `d2Hosts` 103 (`>= 100`), `:1350` 12 / 14; recompute at PR time). Dropping `Gate` / `hostGate` / `entryCutoff()` removes SW-01 from `:203`, `:232`, `:1315` `gateHosts` and `cutHosts`; dropping `sandboxBook()` removes it from `:255` and `:444`. **HoldOvernight and `flatBy` / `gx`:** the port contains the literal `ESessionExit.FlatBy` in its ternary (`:281`), so it is counted in `flatBy` (`:952`) and `gx` (`:961–963`). If the rebuild always sets `HoldOvernight` and no longer contains `ESessionExit.FlatBy`, `flatBy` and `gx` each fall by 1 (137 → 136) and the PR lowers `:981` / `:982` together (they must stay equal, `:983`); if `exitBar()` stays, `gx` counts only files that contain `ESessionExit.FlatBy`. **Threshold arithmetic:** `:203`, `:232`, `:255`, `:444` and `:1315` `gateHosts` / `cutHosts` are exactly at threshold on `f6c6296`, so the first rebuild that leaves each lowers it. Unchanged: `mf`, `d2Hosts`, `:1350`, `:983` hold (SW-01 is not in `HoldOvernightByOwner`).
- [ ] Add a dedicated SW-01 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, Data2 = 60-minute header line, no host exit orders, event calendar enabled, `DailyConfig.dataStream = 3` in `Create()` and `StartCalc` before `base.StartCalc()`, `HoldOvernight` with `MaxHoldDays`, `trigger-passed` present, `NoEntryMinutesBeforeFlat` declared).
- [ ] Existing `SandboxCompile` invariants the rebuild must keep: `:348–349` `NoEntryMinutesBeforeFlat` input, constructor default 25 and header §17 lines; `:959` `exitBar()` before any `arm(` / entry or GX arm call in `CalcBar`; `:404` Journal-level lines in `CalcBar` guarded once per day or on change; `:690–706` the sizer probe with `AdvDataStream = 2` must not throw `"SIZE …"`.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: the last 3 (sweep 6) weekly VAs overlap ≥ 60% of the narrower. Acceptance: 2 (sweep 1) consecutive daily closes beyond the composite edge + 0.1 × ATR20d. Entry: from the next day, buy-stop 1 tick above the confirming bar of the first 60-minute HL above the edge. Stop: edge − 0.25 W, floored. Target: edge + 1.0 W. Hold up to 15 sessions. Short mirror below the composite VAL.

## 14. Open questions / recommended defaults
1. **Balance — recommended: `Weeks` = 3 (sweep 6), every consecutive pair of weekly VAs overlaps ≥ `OverlapMinPct` 0.60 of the narrower**, as the port's adjacent-pair test extended to 6 weeks. Alternative: every pair, including non-adjacent weeks. (§4 step 2.)
2. **Daily close — recommended: `Session.rthClose` at the RTH value end** (16:00 ET bar on ES). Alternative: the port's 15:55 ET flat-window close. (§4 step 1.)
3. **Acceptance — recommended: `AcceptDays` = 2 consecutive closes (sweep {1, 2}), strict beyond edge + 0.10 × ATR20d.** Alternative: non-consecutive closes within a window. (§4 step 3.)
4. **60-minute HL — recommended: the first PA layer-0 pivot low labelled `HL` on the 60-minute Data2, extreme on a later trading day, inside RTH, pivot price above the frozen VAH;** Data2 bar alignment recorded in the native check. Alternative: the port's 60-bar Data1 window compare at RTH hour closes. (§2, §4 step 4.)
5. **Entry order — recommended: buy-stop 1 tick above the confirming 60-minute bar, valid 2 sixty-minute bars from the first send, `trigger-passed` skip / cancel.** Alternative: the port's market order next bar, or the catalogue's "day-3 open" entry as a separate cell. (§4 step 5.)
6. **Break end — recommended: one trade per break; the break also ends on a daily close back inside the composite before the fill, or after `BreakValidDays` = 10 trading days.** Alternative: the port, which keeps the break armed indefinitely. (§4 step 6.)
7. **Short side — recommended: mechanical mirror below the composite VAL, `Side` default `Both`,** flagged "short side unconfirmed". Alternative: long only, as the port. (§5a.)
8. **Hold — recommended: overnight, `MaxHoldDays = 15`**, as the catalogue and the port; GX flattens before a splice. (§5.)
9. **File — recommended: rebuild in place.** Rebuild `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS` in place, keeping the file and class name. (Current code.)

## 15. Sources
Cat. SW-01, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.40 §3–§8, §7.6a; `specs/strategies/18-ps-06-defeated-adjustment-continuation.md` rev 1.2; `specs/m-port-spec.md`; `/workspace/educator-notes/sandbox-studies/batch-03.md` (SW-01); `results/sandbox/slot-results.csv`; code on `origin/main` @ `f6c6296`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_WeeklyProfiles.Function.CS`, `_DailyContext.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `_PriceActionEngine.Function.CS`, `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| 3–6 weekly VAs overlap ≥ 60% | §4 step 2; §14 item 1 |
| Daily close definition | §4 step 1; §14 item 2 |
| 2 daily closes beyond edge + 0.1 × ATR20d | §4 steps 2–3; §14 item 3 |
| Next day's first 60m HL | §4 step 4; §14 item 4 |
| Stop entry, life, `trigger-passed` | §4 step 5; §5; §14 item 5 |
| Break end | §4 step 6; §14 item 6 |
| Stop back inside by 0.25 W, floored | §5 |
| Target 1.0 W; time stop 15 sessions | §5; §14 item 8 |
| Short mirror | §5a; §14 item 7 |
| Pooled test, K-FL, K-DR, kill | §10; §11 |
| `SandboxCompile` counts, hold header | §12 |
