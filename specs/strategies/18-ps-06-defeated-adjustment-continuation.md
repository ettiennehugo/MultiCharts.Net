# PS-06 · Defeated adjustment → continuation (Keller IX-2) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `RetracePctLong` / `RetracePctShort` 0.50 (the share of the gap that the adjustment must retrace; sweep {0.38, 0.50}). No 0–100 values and no /100 formulas. `GapMinAtrLong` / `GapMinAtrShort` (0.25) and `GapMaxAtrLong` / `GapMaxAtrShort` (1.5) are ATR20d multiples, and `TargetGapLong` / `TargetGapShort` (1.0) is a gap multiple; none of them is a percentage.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 6 spec for PS-06 (build-order row 18 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `53e2424` (after PR #255 merged the Batch 5 specs and PR #256 merged the PS-07 rebuild): `specs/trading-idea-catalogue.md` (PS-06, PS-05, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.37, `specs/strategies/10-ps-07-open-drive-first-pullback.md` rev 1.4 and `11-ps-08-narrow-ib-extension.md` rev 1.4 (5-minute HL stop entry, EX-05 trail wiring), `specs/strategies/17-ts-06-overnight-inventory-correction.md` rev 1.3 (format), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PriceActionEngine.Function.CS`, `_DailyContext.Function.CS`, `sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS`, `sandbox/_PS_05_RejectedRepricingOpen.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–5 review lessons are built in (explicit `FinalTargetUnit`, `BreakEven = Off`, `GxMinutesToNews = minutesToNews()`, `barMinutes(1)`, `XLong` / `XShort` pairs, explicit GX fields, the own-entry `entryOpen()` pattern, `IsRollWindow(day) || rollOn(1)`, the event calendar enabled in `Create()` with `newsWindow()`, the pending-stop lifecycle with the `armed && !GxArmed` fill check, and `SandboxCompile` counts read from the live file). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** An open outside prior value first *tests back* toward the prior value area (the "adjustment"). If the test fails to get inside, the responsive participants are defeated and the repricing is ratified, so the move continues in the gap direction (Cat. PS-06, "Why it might work").
- **Source.** Keller B3 IX-2; final-synthesis Spec 3 (mirror of PS-05) (Cat. PS-06).
- **Evidence.** **D** · untested · Lit: Book. Adjacent: open-drive continuation 62.5% (B) (Cat. PS-06).
- **Question this host answers:** on gap days whose 50% adjustment fails to close back inside prior value, does a buy-stop above the first confirmed 5-minute higher low beat a random-time entry on the same days (K-RT), and does PS-06 add to PS-05 rather than duplicate it (Cat. PS-06 "Test")?
- **Frequency (est.):** 2–4 per month (Cat. PS-06).
- **Sibling.** PS-05 (rejected repricing open, `sandbox/_PS_05_RejectedRepricingOpen.Strategy.CS`) is the mirror on the same gap filter. PS-05 is not part of Batch 6 and is not changed; PS-06 copies PS-05's gap filter (§4 step 2) so the two legs can share one slot later.

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5m (Cat. PS-06). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template, so the prior RTH close and the overnight bars exist; Cat. PS-06 "needs ETH bars"), **Data2 = @ES 5-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` and M-DAILY as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port's header declares "Data2 = 60-minute" (`sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS` §8) but never reads Data2; it builds 5-minute lows from the Data1 ring (`lbBar`, `requireRing(1, 2000, …)`). The rebuild reads the 5-minute pivots and 5-minute closes from Data2, so Data2 is required and read. Keep the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard, placed **after** `exitBar()` in the entry path, as the port already does, so a missing Data2 never leaves an open trade without GX; `d2Hosts` is unchanged (§12). Update the header §8 line to "Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)".
- **Signal stream `ds`.** `ds = 2` for the HL / LH pivots (`PriceActionConfig.dataStream = 2`, as `sandbox/_PS_07_OpenDrive.Strategy.CS:588`) and for the 5-minute value-area closes. The retrace touch is read on Data1 1-minute lows / highs (finer than 5 minutes; same result at 5-minute close times). GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)` (a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099` / `sandbox/_PS_07_OpenDrive.Strategy.CS:982`), not 5.
- **Bar time.** MultiCharts stamps a bar with its **end** time, so the 5-minute bar stamped 09:35 covers 09:30–09:35. Windows are tested on ET close times (`sessionClock`, which the futures base overrides to ET).
- **Data.** 1m · W-M + ETH bars; skip roll-splice sessions (Cat. PS-06).

## Current code on `main` (checked on `origin/main` @ `53e2424`)
`sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS` (class `_PS_06_DefeatedAdjustmentContinuation`, base `_VolumeProfileFuturesBase`, 292 lines) is a 2026-11-15 sandbox port with later shared fixes (#159 sizer, the flat-by entry cut-off, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it in `SizerBatch2`, `:486`). There is no slot result for it in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Gap | Long: `gap = Session.rthOpen − Session.priorRthClose > 0`, `rthOpen >= prior.vah + GapMinAtrLong × ATR20d` (0.25), `gap <= GapMaxAtrLong × ATR20d` (1.5), as PS-05 (`sandbox/_PS_05_RejectedRepricingOpen.Strategy.CS:255–257`; PROPOSED, §14 item 1) | `s.Gap != 0` only (`Session.Gap`, `_VolumeProfileFuturesBase.Strategy.CS:404`); no value-area or ATR filter; no M-DAILY |
| Adjustment | A Data1 low `<= rthOpen − RetracePctLong × gap` (0.50) with ET close time in (09:30, `SignalEndHHMM` 10:30] | same 0.5 level by RthStart + 60 (`m_held`) |
| Defeat | No closed 5-minute Data2 close inside the prior VA (`prior.val <= close <= prior.vah`) from the 09:35 close until the entry fills; one such close ends the day (`value-reentry`) | `m_vaClose` from Data1 bars with minute % 5 == 0, strict `<` / `>` |
| Signal | The first PA layer-0 pivot low labelled `EPivotLabel.HL` on Data2 confirmed after the adjustment touch, confirmation bar ET close time `<= SignalEndHHMM` (10:30) (PROPOSED, §14 items 2–3) | 5-bar Data1 windows (`lo > prev`), tested only **from** 10:30 on (`tod < m_rthStart + 60` returns) |
| Entry | Buy-stop `PS06LE` 1 tick above the confirming 5-minute bar's high, valid `EntryValidBarsLong` = 2 five-minute bars | `PS06LE` 1 tick above the last five 1-minute highs, through `hostGate(true)` |
| Stop | HL pivot price − 1 tick, widened to `optionalCostFloor(1)` | 5-bar low − 1 tick, `widen(…)` |
| Target | `ExitMode = GapTarget`: `rthOpen + TargetGapLong × gap` (1.0); `ExitMode = Trail`: EX-05 under confirmed 5-minute HLs (sweep) | `s.rthOpen + s.Gap` limit; no trail |
| Session flatten | 15:55 ET (GX `FlatBy`) | same, `flatByExchangeHhmm(m_flatOverride)` |
| Long / short | Both; short = mirror on down gaps (§5a) | both (`up = s.Gap > 0`) |
| Side | `Side` input, nested `ESide`, default `Both` | none |
| Attempts | One per trading day | one per day (`sandboxBook()`, `m_done`) |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); prior profile across a splice gives no setup | `rollSkip()` |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (PROPOSED, §14 item 8)
- Keep the file and class name `sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS` / `_PS_06_DefeatedAdjustmentContinuation` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern, replace `sandboxBook()` / `RestingEntry` with the direct pending-stop lifecycle of the PS-24 / PS-07 rebuilds (§5), drop `Gate` and `ExitMode` (`EGxPreset`, `honorExit()`), and drop the Data1 ring (`lbBar`, `requireRing`) once the pivots come from Data2.

## 3. Engines
- **F-PROF.** `PriorRthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:551`): the prior completed Own RTH profile, `vah`, `val`, `poc`, `crossesRoll`. Keep `DevelopingSource = EDevelopingSource.Own` and `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and again in `StartCalc` (they are `[Input]`s on the base; the port re-applies them for that reason).
- **F-SESS.** `Session.rthOpen`, `Session.priorRthClose` (`_VolumeProfileFuturesBase.Strategy.CS:392,396`), `IsRth()`, `sessionClock`, `tradingDayKey`, `GlobexDate`. The gap is computed explicitly as `Session.rthOpen − Session.priorRthClose`, both `> 0` (`Session.Gap` returns 0 when either is missing, `:404`).
- **M-DAILY.** `NeedsDaily = true`, `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false` (owner 2026-11-16, as PS-05 and TS-06); `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`, NaN until warm, so `warmup`).
- **M-PA.** PRICEACTION engine on Data2 (`PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 2`), layer-0 `NewPivotLow` / `NewPivotHigh` and `LastLow(0)` / `LastHigh(0)` with `label` (`_PriceActionEngine.Function.CS:196,296`), set in `Create()` and again in `StartCalc` after `sizerNeeds`, as `sandbox/_PS_07_OpenDrive.Strategy.CS:577,588`. A pivot is used only from its confirmation bar (Prog §3 rule 6). `PriceAction` is not changed.
- **Data2 closes.** Each new closed 5-minute bar is read once per Data1 bar with `HtfClosedBar(2, 0, …)` (`_CustomSignal.Strategy.CS:4037`), which applies the M-MTF closed-bar rule (bar 0 is closed iff `Status == EBarState.Close`, or `Status == EBarState.None` and its time is not after the Data1 time, `htfBarZeroClosed`, `:4024–4028`; `HtfClosedIndex`, `:4033`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `EventBlackout` is `false` while `EventConfig.enabled == false` (`_CustomSignal.Strategy.CS:1672`), so `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`: `EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;` (Prog §7.6). The `NewsExitMinutes` entry window is a private `newsWindow()` helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069–1074`. Unscheduled news is not covered (Cat. PS-05 "Readiness").
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown, gap up; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`); the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar).** (1) Detect whether a new 5-minute Data2 bar has closed and keep that result in one new-bar flag for this Data1 bar. (2) Set `GxMinutesToNews = minutesToNews()`; set `GxInvalidate = false` when flat; run `exitBar()`. (3) Then the Data2 guard (`logMissingData("Data2")`). (4) Then the setup, the pending-stop logic and the entry, reusing the same new-bar flag.

1. **Day open.** At the first RTH Data1 bar of each trading day, read `prior = PriorRthProfile()`, `atr = DailyContext.Atr20d`, `o = Session.rthOpen`, `pc = Session.priorRthClose`. Skip the day (once) when `prior == null` or `atr` is not `> 0` or `o` / `pc` is not `> 0` (`warmup`), or `prior.crossesRoll` (`prior-crosses-roll`).
2. **Gap filter (long, gap up; PROPOSED, §14 item 1).** `gap = o − pc > 0`; `o >= prior.vah + GapMinAtrLong × atr` (0.25); `gap <= GapMaxAtrLong × atr` (1.5). These are PS-05's filters ("gap as in PS-05", Cat. PS-06; `sandbox/_PS_05_RejectedRepricingOpen.Strategy.CS:255–257`). Otherwise skip once: `no-gap` (gap ≤ 0 for long and ≥ 0 for short), `open-inside-value`, `gap-too-large`, `gap-against-value` (the open is above prior VAH but the gap is down, or the mirror).
3. **Adjustment.** On a Data1 bar with ET close time in (09:30, `SignalEndHHMM`] (10:30), `Low[0] <= o − RetracePctLong × gap` (0.50; sweep {0.38, 0.50}) sets `adjusted = true` (the touch time is that bar's close time). No touch by `SignalEndHHMM` ends the day (`no-retrace`).
4. **Defeat check (value re-entry).** On every new closed 5-minute Data2 bar with ET close time ≥ 09:35 and before the entry fills: if `prior.val <= close <= prior.vah`, the adjustment got inside value, so the day ends (`value-reentry`); a pending stop is cancelled (§5). The check is inclusive at both edges (a close exactly at VAH is inside), PROPOSED; the port uses strict inequalities.
5. **Signal (PROPOSED, §14 items 2–3).** After `adjusted`, the first new layer-0 pivot low on Data2 (`NewPivotLow`) with `LastLow(0).label == EPivotLabel.HL` whose pivot extreme time is at or after the adjustment touch and whose confirmation bar ET close time is `<= SignalEndHHMM` (10:30). An HL confirmed after 10:30 does not qualify (`signal-deadline` ends the day at the first 5-minute close after 10:30 without a signal). Several HLs: only the first counts. A pivot low labelled `LL` after the touch does not end the setup (the defeat check of step 4 is the setup's end condition).
6. **Opening block.** The shared 09:30–09:45 block applies (Prog §7.6a; PROPOSED, §14 item 4): no entry stop is sent on a Data1 bar with ET close time before 09:45. An HL confirmed earlier is armed on the first Data1 bar at or after 09:45 if it is still valid (step 7). In practice the 50% adjustment plus a confirmed 5-minute pivot rarely completes before 09:45.
7. **Entry.** Buy-stop `PS06LE` (`m_leStp`) 1 tick above the confirming 5-minute bar's high (Cat. §2.2), valid `EntryValidBarsLong` = 2 new closed 5-minute bars counted from the confirmation bar, re-sent on every closed Data1 bar while pending (§5).
8. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day = tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_24_OvernightBreak.Strategy.CS:763`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
9. **Attempts.** One attempt per trading day, both sides together. The attempt is consumed when the stop is first armed (`exitPlan` + first `Send`), or by a `size-0` / `no-target` / gate skip at the arm; an expired or cancelled stop does not give it back.
10. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | HL pivot price − 1 tick (short: LH pivot price + 1 tick), widened to `optionalCostFloor(1)` ticks from the planned entry when shorter. `PS06LS` / `PS06SS`. | Cat. PS-06 "HL − 1 tick (or floor)" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | `ExitMode = GapTarget` (primary): limit `PS06LT` at `o + TargetGapLong × gap` (1.0, "1.0 × gap size beyond the open"); `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. `ExitMode = Trail` (sweep cell): EX-05 under confirmed 5-minute HLs through `GxTrailLow` with the **PS-25 wiring** (set `GxTrailLow = double.NegativeInfinity` / `GxTrailHigh = double.PositiveInfinity` at `exitPlan`, `PS-25:822`; reset both to `±∞` while in position when `GxTrailLow` is `NaN`, `PS-25:953`; write the raw `pivot.price` only for a confirmed HL whose extreme is after the fill; no extra tick), `GxConfig.TargetMode = ETargetMode.None`, `GxConfig.TrailMode = ETrailMode.BarExtreme`, `GxConfig.TrailStart = ETrailStart.Immediately`, as spec 11 §5. | Cat. PS-06 |
| **No target behind entry** | With `GapTarget`, if the target is not at least 1 tick above the planned entry, skip (`no-target`, consumes the day). A fill that gaps past the target is left to GX (it skips the target and turns the trail on, `_GenericExit.Strategy.CS:862–866`; with `TrailMode = None` the stop and flat-by manage it). | spec 11 §5 |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Coder Batch 3 review B3 |
| **Time stop** | None beyond the session flatten (the catalogue gives none). `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`. | Cat. PS-06 |
| **Post-fill invalidation** | None: a later 5-minute close back inside value is not an exit trigger (PROPOSED, §14 item 5); the structural stop decides. `GxInvalidate` stays `false` and is cleared whenever flat (`sandbox/_PS_07_OpenDrive.Strategy.CS:632`). | Cat. PS-06 "Fails when" (a late re-entry is a known failure, not a stated exit) |
| **Session flatten** | 15:55 ET (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`, early-close aware). | Cat. §2.1 |
| **Pending stop-entry lifecycle** | On each pending bar, first the fill check: while flat, `armed && !GxArmed` means the resting stop filled and was stopped out on the same bar (`sandbox/_PS_07_OpenDrive.Strategy.CS:638`): the attempt is used. Then `proposeSize` runs. `exitPlan` is called with the first stop `Send`, and on a pending resend again whenever `q != m_restQty \|\| !GxArmed` (`sandbox/_PS_24_OvernightBreak.Strategy.CS:918`). Re-send through `(entryOpen() ? m_leStp : null)?.Send(trigger, q)`. Cancel when `EntryValidBarsLong` five-minute bars pass unfilled (`expired`), when the defeat check fires (`value-reentry`), or when a gate blocks the resend: stop re-sending and call `exitDisarm()` when `GxArmed` (`PS-24:937`). The trigger is locked at the first send. | Coder Batch 3 review I4, R1 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, target fields per `ExitMode` (above), `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS06"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()` (helper as `PS-25:706,1062`). | Prog §7.1 |
| **Orders** | Entry: buy-stop `PS06LE` (`m_leStp`) / sell-stop `PS06SE` (`m_seStp`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7571`): `PS06LS` / `PS06SS`, `PS06LT1` / `PS06ST1` (unused with `SingleTarget`), `PS06LT` / `PS06ST`, `PS06LX` / `PS06SX`, `PS06LF` / `PS06SF`. The host creates no exit orders. Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (mechanical mirror on down gaps; PROPOSED, §14 item 6)
| Item | Short rule |
|---|---|
| Gap filter | `gap = pc − o > 0`; `o <= prior.val − GapMinAtrShort × atr`; `gap <= GapMaxAtrShort × atr`. |
| Adjustment | A Data1 high `>= o + RetracePctShort × gap` with ET close time in (09:30, 10:30]. |
| Defeat | Same value re-entry check (a 5-minute close in [VAL, VAH] ends the day). |
| Signal | First Data2 layer-0 pivot high labelled `EPivotLabel.LH` after the touch, confirmed by 10:30. |
| Entry | Sell-stop `PS06SE` 1 tick below the confirming 5-minute bar's low, valid `EntryValidBarsShort` = 2. |
| Stop | LH pivot price + 1 tick, cost-floored. `PS06SS`. |
| Target | `GapTarget`: `o − TargetGapShort × gap`; `Trail`: EX-05 above confirmed 5-minute LHs (`GxTrailHigh`). Skip `no-target` if not at least 1 tick below the planned entry. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`), on the arming bar and every pending bar. No separate `portfolioArm`.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule; q is never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-06 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Adjustment and signal by 10:30 ET (`SignalEndHHMM`); first stop send at or after 09:45 (§4 step 6); entries end at the flat-by cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`, replacing `hostGate(bool)` / `entryCutoff()`.
- **Flatten.** 15:55 ET; early closes from `_CmeHolidays` (RTH close − 5 min).
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries (calendar enabled in `Create()`, §3); `NewsExitMinutes` (default 0 = off) through `newsWindow()`. GDP/PCE coverage holes 2016–24 are a known caveat (Cat. PS-05 "Readiness").
- **Holidays.** A day with no prior RTH session (`priorRthClose` not `> 0`) gives no setup.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol, as the port); no entry on a roll-window day; a prior profile across a splice gives no setup (`prior-crosses-roll`).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only (no input structs or classes). Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with the seven fields Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `ExitMode` | enum `EPs06Exit { GapTarget, Trail }` | GapTarget | — | GapTarget, Trail | Sweep axis (Cat. PS-06) | 1.0 × gap target or EX-05 trail (§5) |
| `RetracePctLong` / `RetracePctShort` | double | 0.50 | fraction of the gap (0–1) | (0, 1] | Sweep axis {0.38, 0.50} | Adjustment depth (§4 step 3) |
| `GapMinAtrLong` / `GapMinAtrShort` | double | 0.25 | × ATR20d | ≥ 0 | Fixed (PS-05) | Minimum distance of the open outside prior VA |
| `GapMaxAtrLong` / `GapMaxAtrShort` | double | 1.5 | × ATR20d | > `GapMin…` | Fixed (PS-05) | Maximum gap size |
| `TargetGapLong` / `TargetGapShort` | double | 1.0 | × gap | > 0 | Fixed (Cat. PS-06) | `GapTarget` distance beyond the open |
| `EntryValidBarsLong` / `EntryValidBarsShort` | int | 2 | 5-minute bars | 1–12 | Fixed | Life of the pending stop |
| `SignalEndHHMM` | int | 1030 | ET HHMM | valid HHMM, 0945 ≤ value ≤ 1200 | Fixed (Cat. PS-06 "by 10:30") | Deadline for the adjustment touch and the HL confirmation |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }      // default Both
public enum EPs06Exit { GapTarget, Trail }           // default GapTarget
```

Registered sweep = `RetracePctLong` / `RetracePctShort` ∈ {0.38, 0.50} × `ExitMode` ∈ {GapTarget, Trail} → 4 cells (Cat. PS-06; "38%" is the fraction 0.38).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `ExitMode`, `SignalEndHHMM` and the session / sizer inputs are shared by both sides.

## 9. Logging
Prog §8, prefix `PS-06`. Per-line `File.AppendAllText` through the base trace.
- `PS-06 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `ExitMode`, `Side`, `RetracePct`.
- `PS-06 OPEN day() rthOpen() priorClose() gap() priorVal() priorVah() atr20d() side()` once per session at the first RTH bar.
- `PS-06 ADJUST time() level() low()` at the touch; `PS-06 SIGNAL side() pivotTime() trigger() stop() target()`; `journalArm` / `logSignal("PS-06", …)` for every armed signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day, with risk$ and the binding cap for sizer skips): `warmup`, `prior-crosses-roll`, `no-gap`, `open-inside-value`, `gap-too-large`, `gap-against-value`, `no-retrace`, `value-reentry`, `signal-deadline`, `no-target`, `expired`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`.
- `PS-06 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-06).** Same slot as PS-05 (run the PS-05 port on the same window and days as the comparison leg), K-RT restricted to gap days. **Kill:** combined PS-05/06 ≤ 0 R, or one leg carries everything (then keep only that leg, charged as a new configuration).
- **Off-MC tests** (new `tests/Ps06Tests`, PS-25 / PS-07 layout): the sandbox file holds a pure `internal static class _Ps06Rules` outside `#if !PS06_OFFMC` and the strategy class inside it (as `PS-25:294,525`); `tests/Ps06Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: gap sign and value filters (0.25 / 1.5 × ATR20d, `gap-against-value`); adjustment level for 0.38 and 0.50; 10:30 deadline edges (a touch on the 10:30 bar counts, 10:31 does not); inclusive value re-entry at VAH / VAL; HL after the touch only; HL confirmed at 10:30 vs 10:35; 09:45 opening block with a pre-09:45 HL armed at 09:45; stop and cost floor; `GapTarget` and `no-target`; EX-05 trail wiring; pending-stop lifecycle (expiry after 2 five-minute bars, cancel on value re-entry, fill-and-stop on one bar); short mirror; one attempt per day. `PortfolioFamily = "PS"`, the no-cost-row Warning-once and the order names are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-06 kill (above). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS` in place (§14 item 8); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry`, `lbBar` / `requireRing`. Never add the file to `PLStudies.csproj`.
- [ ] Data2 = 5-minute (header §8 updated from "60-minute"); keep the `IsExist(2)` / `logMissingData("Data2")` guard after `exitBar()`; daily series on Data3 (`AdvDataStream = 3`); `NeedsDaily = true`, `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false`; PA on Data2 in `Create()` and `StartCalc`; event calendar in `Create()` as `PS-24:650`; `newsWindow()` as `PS-25:1069–1074`.
- [ ] Gap filter, adjustment, inclusive value re-entry, HL / LH signal with the 10:30 deadline, 09:45 opening block, short mirror (§4, §5a).
- [ ] Stop entries `PS06LE` / `PS06SE`; pending-stop lifecycle per §5; stop HL − 1 tick with `optionalCostFloor(1)`; `GapTarget` with `FinalTargetUnit = ETriggerUnit.Points` or `Trail` with the PS-25 EX-05 wiring; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; `GxConfig.FlatByHHMM = -1`, `TimeStopBars = 0`, `TimeStopMinutes = 0`, `MaxHoldDays = 0`; `GxInvalidate = false` when flat.
- [ ] `Side` (nested `ESide`); Long/Short pairs `XLong` / `XShort`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the `SizerBatch2` requirements (`tests/SandboxCompile/Program.cs:486`): `sizerNeeds(...)` first in `StartCalc`; all six sizer `[Input]`s with the `_PortSize` defaults; `proposeSize` on the entry path; no `[Obsolete]` or `ESandbox` members; every entry order `Contracts.UserSpecified` with the quantity in `Send`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_leStp : null)?.Send(` / `(entryOpen() ? m_seStp : null)?.Send(`. PS-06 moves from `cutHosts` to `cutOwn` (`:380`, `cutHosts >= 70 && cutOwn >= 35`; 77 / 37 on `53e2424`).
- [ ] `SandboxCompile` counts in the PS-06 PR (live values on `main` @ `53e2424`; recompute from the live file at PR time, because the Batch 3–5 rebuilds land first). Dropping `Gate` / `hostGate` / `entryCutoff()` removes PS-06 from `:203` "gate hosts found" (83, `>= 83`), `:232` "gate hosts wired" (90, `>= 89`) and `:1315` `gateHosts` (90, `>= 89`) and `cutHosts` (77, `>= 76`). Dropping `sandboxBook()` / `m_resting` removes PS-06 from `:255` resting-book `books` (35, `>= 35`) and `:444` `books` (84, `>= 84`). Rule: the PR that takes a count below its threshold lowers that threshold, with a comment naming the strategy. Unchanged: `:981` / `:983` `flatBy` == `gx` == 135 (the port already selects `ESessionExit.FlatBy` and calls `exitBar()`), `:985` `mf` (13; PS-06 has no `mustFlatten()`), `:1315` `d2Hosts` (104; the `logMissingData` guard stays), `:1350` `sideWired` / `sideHosts` (12 / 14; the nested `ESide` is not counted).
- [ ] Add a dedicated PS-06 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, Data2 = 5-minute header line, no host exit orders, event calendar enabled).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: open outside prior VA by ≥ 0.25 × ATR20d, gap ≤ 1.5 × ATR20d (as PS-05). Signal: by 10:30 ET, a retrace of ≥ 50% of the gap with no 5-minute close inside prior value, then a confirmed 5-minute HL (gap up). Entry: buy-stop 1 tick above the HL bar. Stop: HL − 1 tick, floored. Target: open + 1.0 × gap, or EX-05 trail. Flat by 15:55 ET. Short mirror on down gaps.

## 14. Open decisions / defaults to confirm (Ettienne)
Eight decisions are open. Each has a concrete recommended default; "all defaults" accepts items 1–8 as recommended.
1. **Gap filter — recommended: PS-05's filter exactly:** open ≥ prior VAH + 0.25 × ATR20d (short: ≤ VAL − 0.25 × ATR20d), gap = |RTH open − prior RTH close| ≤ 1.5 × ATR20d, gap sign must agree with the side (`gap-against-value` otherwise). Alternative: the port's "any non-zero gap". (§4 step 2.)
2. **Signal deadline — recommended: the adjustment touch and the HL confirmation both by 10:30 ET** (5-minute confirmation bar stamped ≤ 10:30), the catalogue reading "by 10:30 … then a confirmed 5m HL". Alternative: the port, which tests the HL only from 10:30 on (no deadline). (§4 steps 3, 5.)
3. **HL definition — recommended: the first PA layer-0 pivot low labelled `HL` on the 5-minute Data2 confirmed after the touch,** buy-stop 1 tick above the confirming 5-minute bar, valid 2 five-minute bars, as PS-07 / PS-08. Alternative: the port's 5-bar Data1 window compare. (§4 steps 5, 7.)
4. **Opening block — recommended: keep the shared 09:30–09:45 block** (no stop sent before the 09:45 bar; an earlier HL arms at 09:45 if still valid), because PS-06 is a confirmation entry, not an opening-bar entry. (§4 step 6.)
5. **Value re-entry — recommended: inclusive 5-minute close in [VAL, VAH] before the fill ends the day (and cancels a pending stop); no post-fill invalidation exit.** (§4 step 4, §5.)
6. **Short side — recommended: mechanical mirror on down gaps,** `Side` default `Both`, as the port and PS-05. (§5a.)
7. **Exit — recommended: `GapTarget` (open + 1.0 × gap) primary, `Trail` (EX-05 under 5-minute HLs, PS-25 wiring) as the sweep cell; no time stop;** flat by 15:55 ET. (§5, §8.1.)
8. **File — recommended: rebuild in place.** Rebuild `sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS` in place, keeping the file and class name. (Current code.)

## 15. Sources
Cat. PS-06, PS-05, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.37 §3–§8, §7.6a; `specs/strategies/10-ps-07-open-drive-first-pullback.md` rev 1.4; `specs/strategies/11-ps-08-narrow-ib-extension.md` rev 1.4; `specs/strategies/17-ts-06-overnight-inventory-correction.md` rev 1.3; `specs/m-port-spec.md`; code on `origin/main` @ `53e2424`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PriceActionEngine.Function.CS`, `_DailyContext.Function.CS`, `sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS`, `sandbox/_PS_05_RejectedRepricingOpen.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Gap filter as PS-05 | §4 step 2; §14 item 1 |
| ≥ 50% retrace by 10:30, no 5m close inside prior VA | §4 steps 3–4; §14 items 2, 5 |
| Confirmed 5m HL, buy-stop above | §4 steps 5–7; §14 item 3 |
| Stop HL − 1 tick, floored | §5 |
| Target 1.0 × gap or trail EX-05 | §5; §8.1; §14 item 7 |
| Sweep retrace {0.38, 0.50} × target | §8.1 |
| Kill vs PS-05 / K-RT | §10; §11 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
