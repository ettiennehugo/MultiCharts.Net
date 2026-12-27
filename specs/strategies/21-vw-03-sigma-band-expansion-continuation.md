# VW-03 · σ-band expansion continuation — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, and `SigmaExpandPctLong` / `SigmaExpandPctShort` 0.10 (the catalogue's "σ has expanded by 10 percent", tested as `σ(t) > σ(t−6) × (1 + SigmaExpandPctLong)`). No 0–100 values and no /100 formulas. `BandSigmaLong` / `BandSigmaShort` (2.0), `StopSigmaLong` / `StopSigmaShort` (1.0) and `TargetSigmaLong` / `TargetSigmaShort` (3.0) are σ multiples, and `SlopeAtrPerBarLong` / `SlopeAtrPerBarShort` (0.15) is an ATR5 multiple per bar; none of them is a percentage.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 7 spec for VW-03 (build-order row 21 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `f6c6296` (after PR #260 merged the locked Batch 6 specs and PR #261 merged the PS-19 rebuild): `specs/trading-idea-catalogue.md` (VW-03 with merged A2-10, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.40, `specs/strategies/03-vw-01-trend-day-vwap-pullback.md` and `12-a2-12-vwap-twap-divergence.md` rev 1.4 (RTH-anchored local VWAP with σ, `VwapAnchor`), `specs/strategies/18-ps-06-defeated-adjustment-continuation.md` rev 1.2 (format and Batch 6 review fixes), `/workspace/educator-notes/sandbox-studies/batch-03.md` (VW-03 port review), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_VpVwapEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_VW_03_BandExpansionContinuation.Strategy.CS`, `sandbox/_VW_01_TrendDayFirst.Strategy.CS`, `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–6 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()` on the 09:30 bar; `DailyConfig.dataStream` stated explicitly; exact boundary equality; `trigger-passed` for resting orders; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()` with `newsWindow()`; the `SandboxCompile` invariants `:348–349`, `:404`, `:690–706`, `:959`; invariant `HH:mm` log formatting; and `SandboxCompile` counts read from the live file). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A close beyond +2σ while σ itself is expanding and VWAP is sloping up means price is accelerating away from where most volume traded. Mean-reverters who sold +2σ are now trapped (Cat. VW-03, "Why it might work").
- **Source.** Author idea, the mirror of the failed band fade; merged A2-10 (AVWAP σ-band breakout continuation) (Cat. VW-03). Supporting text: Coles & Hawkins (MIDAS ch. 15), price "either returns to the centre or travels through to the outer band".
- **Evidence.** **H** · Lit: Author. A losing fade does *not* imply a winning mirror (costs are paid twice), so this is a genuine hypothesis (Cat. VW-03).
- **Question this host answers:** is VWAP special? Compare the same rule on Keltner (EMA ± ATR) bands with matched trigger frequency (Cat. VW-03 "Test"). **Kill:** VWAP version ≤ Keltner version.
- **Frequency (est.):** 3–6 per month (Cat. VW-03).
- **Overlap (report only).** KD-06 (PS-25 σ2 arm) is the detrended-curve analogue; VW-03 on the same bars is KD-06's flat-σ twin control. Trade overlap is reported only (Cat. VW-03).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL, GC; 5m (Cat. VW-03). ES first; NQ, CL and GC as replication, each with its own RTH clock from the M-INSTR row (Prog §6 item 8).
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port's header declares "Data2 = 5-minute" (`sandbox/_VW_03_BandExpansionContinuation.Strategy.CS` §8) but never reads Data2: it samples Data1 whenever `(int)tod.TotalMinutes % 5 == 0` (`:197`) and compares `Bars.Close[0]` with `Bars.Close[5]` (`:207–208`). The rebuild reads closed 5-minute Data2 bars with `HtfClosedBar(2, …)` and keeps the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard, placed **after** `exitBar()`, so a missing Data2 never leaves an open trade without GX; `d2Hosts` is unchanged (§12).
- **Signal stream.** The 5-minute closes, the VWAP / σ samples and ATR5 all come from Data2. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)` (a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`), not 5.
- **Bar time.** MultiCharts stamps a bar with its **end** time, so the 5-minute bar stamped 09:35 covers 09:30–09:35. Windows are tested on ET close times (`sessionClock`, which the futures base overrides to ET).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar (09:29–09:30), while the RTH value bars are those with ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). The RTH VWAP accumulator and the 5-minute samples therefore use Data1 / Data2 bars with ET close time in **(09:30, 16:00]** (early-close days: up to that day's RTH end), never `IsRth()`. The port samples with `IsRth()` (`:194`), so it includes the 09:30 bar.
- **Data.** 1m · W-M (Cat. VW-03).

## Current code on `main` (checked on `origin/main` @ `f6c6296`)
`sandbox/_VW_03_BandExpansionContinuation.Strategy.CS` (class `_VW_03_BandExpansionContinuation`, base `_VolumeProfileFuturesBase`, 296 lines) is a 2026-11-15 sandbox port with later shared fixes (#159 sizer, the flat-by entry cut-off, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it in the sizer batch at `:477`). There is no slot result for it in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| VWAP and σ | Local RTH accumulator from the first bar with ET close > 09:30, typical price (H + L + C) / 3, volume-weighted σ as the engine (`_VpVwapEngine.Function.CS:349`); `VwapAnchor = RthLocal` (PROPOSED, §14 item 1) | `CurrentVwap1` / `CurrentVwapSigma1` with `Vwap1Type = EVwapType.Session` (`:175`), which resets at the chart session start (18:00 ET on a Globex chart), so overnight volume is inside the bands |
| 5-minute bars | Closed Data2 bars through `HtfClosedBar(2, …)` (`_CustomSignal.Strategy.CS:4037`) | Data1 sampled when `(int)tod.TotalMinutes % 5 == 0` |
| Slope filter | (VWAP(t) − VWAP(t−6)) / 6 > `SlopeAtrPerBarLong` × ATR5 (0.15), "per bar" read literally (PROPOSED, §14 item 2) | `vwap − v6 > 0.15 × atr` over the 6-sample change, not divided by 6 (`:203`) |
| σ expansion | σ(t) > σ(t−6) × (1 + `SigmaExpandPctLong`) (0.10) | `sig > s6 * 1.1` (`:203`) |
| ATR5 | `averageTrueRange(BarsOfData(2), 14)`, simple mean of the last 14 closed 5-minute true ranges (as PS-19 spec 13 §3) | `averageTrueRange(Bars, 5)` on Data1: ATR(5) of 1-minute bars (`:198`) |
| Trigger | Second consecutive closed 5-minute close above VWAP + `BandSigmaLong` × σ (2.0), each close compared with **its own bar's** band (PROPOSED, §14 item 3) | `Close[0] > vwap + 2σ && Close[5] > vwap + 2σ`, both against the current band (`:207`) |
| Entry | Market next bar `VW03LE` (catalogue "buy next bar open") | market next bar `VW03LE` through `hostGate(true)` |
| Stop | VWAP − …: long stop at VWAP + `StopSigmaLong` × σ (1.0) of the signal bar, frozen, widened to `optionalCostFloor(1)` | `vwap + sig` at the signal, `widen(…)` |
| Target | `ExitMode = BandTarget`: VWAP + `TargetSigmaLong` × σ (3.0) of the signal bar, frozen; `ExitMode = Trail`: exit on a 5-minute close back below VWAP + 1σ (sweep) | `vwap + 3σ` limit; no trail |
| Session flatten | 15:55 ET (GX `FlatBy`) | same |
| Long / short | Both; short = mirror below −2σ (§5a) | both |
| Side | `Side` input, nested `ESide`, default `Both` | none |
| Attempts | One per trading day | one per day (`sandboxBook()`, `m_done`) |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`) | `rollOn(1)` |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"VW"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (PROPOSED, §14 item 8)
- Keep the file and class name `sandbox/_VW_03_BandExpansionContinuation.Strategy.CS` / `_VW_03_BandExpansionContinuation` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern, replace `sandboxBook()` / `RestingEntry` with a plain per-day attempt flag, and drop `Gate` and `ExitMode` (`EGxPreset`, `honorExit()`).

## 3. Engines
- **F-VWAP (RTH, PROPOSED §14 item 1).** A local RTH accumulator inside the strategy, built as VW-01's and A2-12's: Σ(p × v), Σ(p² × v), Σ v over Data1 bars with ET close time in (09:30, 16:00] (early-close days: up to the day's RTH end), p = (H + L + C) / 3, v = `max(1, Volume)` when volume can be 0; VWAP = Σpv / Σv, σ = sqrt(max(0, Σp²v / Σv − VWAP²)) (engine formula, `_VpVwapEngine.Function.CS:349`). `VwapAnchor = ChartSession` uses `CurrentVwap1` / `CurrentVwapSigma1` (`_VolumeProfileBase.Strategy.CS:1832,1838`) with `Vwap1Type = EVwapType.Session` as the comparison cell. The accumulator is updated on every closed Data1 bar; the 5-minute logic samples it on each new closed Data2 bar.
- **ATR5.** `averageTrueRange(BarsOfData(2), 14)` (`_CustomSignal.Strategy.CS:6865`), the simple mean of the last 14 closed 5-minute true ranges, as PS-19 (spec 13 §3).
- **F-SESS.** `sessionClock`, `tradingDayKey`, `GlobexDate`, `IsRollWindow`. `IsRth()` is not used for the RTH test (§2).
- **M-DAILY.** Not used: VW-03 reads no daily ATR. `NeedsDaily` stays `false` and `DailyConfig.dataStream` is left at its default; Data3 serves only `ThreeCap` through `AdvDataStream = 3`.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `EventBlackout` is `false` while `EventConfig.enabled == false` (`_CustomSignal.Strategy.CS:1672`), so `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`: `EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;` (Prog §7.6). The `NewsExitMinutes` entry window is a private `newsWindow()` helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`. This also addresses the catalogue's "fails when the move is a news spike" for scheduled tier-1 releases.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. `PriceAction` is not used and not changed.

## 4. Entry rules (long shown, expansion up; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`); the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar).** (1) Update the RTH VWAP accumulator on RTH value bars. (2) Detect whether a new 5-minute Data2 bar has closed and keep that result in one new-bar flag. (3) Set `GxMinutesToNews = minutesToNews()`; set `GxInvalidate = false` when flat; run `exitBar()`; then run the `Trail` exit check (§5). (4) Then the Data2 guard (`logMissingData("Data2")`). (5) Then the setup and the entry, reusing the same new-bar flag.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), clear the accumulator, the 5-minute sample history and the attempt flag.
2. **5-minute sample.** On each new closed Data2 bar with ET close time in (09:30, 16:00], record (`close`, `vwap`, `sigma`) of that bar in a per-day history. A sample with `sigma` not `> 0` or VWAP not `> 0` is recorded as invalid and breaks any consecutive-close count.
3. **Filters (long; PROPOSED, §14 item 2).** With at least 7 samples today (t and t−6) and ATR5 `> 0`: slope `= (vwap(t) − vwap(t−6)) / 6 > SlopeAtrPerBarLong × ATR5` (0.15), and `sigma(t) > sigma(t−6) × (1 + SigmaExpandPctLong)` (0.10). The six-sample look-back stays inside today (history cleared at the day reset), so the first evaluable sample is the 7th RTH 5-minute bar, stamped 10:05.
4. **Trigger (PROPOSED, §14 item 3).** `close(t) > vwap(t) + BandSigmaLong × sigma(t)` **and** `close(t−1) > vwap(t−1) + BandSigmaLong × sigma(t−1)` (2.0; sweep {1.5, 2.0}), strict inequality (a close exactly on the band does not count). Each close is compared with the band of its own bar.
5. **Opening block.** The shared 09:30–09:45 block applies (Prog §7.6a; PROPOSED, §14 item 6): no entry on a Data1 bar with ET close time before 09:45. With the 7-sample warm-up the earliest signal is the 10:05 bar, so the block never binds in practice; it is kept for consistency.
6. **Entry.** Market order `VW03LE` (`m_le`) at the close of the signal's Data1 bar, filled at the next bar's open (catalogue "buy next bar open"). The planned entry for sizing, stop and target is the signal bar's close. A market entry has no resting trigger, so `trigger-passed` does not apply; if the next bar opens at or beyond the frozen target, GX handles the fill past the target (§5).
7. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day = tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_24_OvernightBreak.Strategy.CS:763`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
8. **Attempts.** One attempt per trading day, both sides together. The attempt is consumed when the entry is sent, or by a `size-0` / `no-target` / `stop-beyond-entry` / gate skip at the signal.
9. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = VWAP(t) + `StopSigmaLong` × σ(t) (1.0) of the signal bar, frozen at the signal ("back below +1σ"), widened to `optionalCostFloor(1)` ticks from the planned entry when shorter. `VW03LS`. If the frozen stop is not at least 1 tick below the planned entry (the signal close is already at or below +1σ, impossible for a close above +2σ unless σ = 0), skip `stop-beyond-entry`. | Cat. VW-03 "back below +1σ, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | `ExitMode = BandTarget` (primary): limit `VW03LT` at VWAP(t) + `TargetSigmaLong` × σ(t) (3.0) of the signal bar, frozen; `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. `ExitMode = Trail` (sweep cell): no target, `GxConfig.TargetMode = ETargetMode.None`; on each new closed 5-minute bar after the fill, a close below the **live** VWAP + `StopSigmaLong` × live σ (long) sets `GxInvalidate = true` before the next `exitBar()`; GX exits at market next bar with reason `INVALIDATE` (`_GenericExit.Strategy.CS:1506–1509`). The initial +1σ stop stays in place underneath. | Cat. VW-03 "+3σ, or trail at +1σ" |
| **No target behind entry** | With `BandTarget`, if the target is not at least 1 tick above the planned entry, skip (`no-target`, consumes the day). A fill that gaps past the target is left to GX. | spec 11 §5 |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Coder Batch 3 review B3 |
| **Time stop** | None beyond the session flatten. `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`. | Cat. VW-03 |
| **Session flatten** | 15:55 ET (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`, early-close aware). | Cat. §2.1; A2-10 "flat 15:55" |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, target fields per `ExitMode`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "VW03"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()` (helper as `PS-25:706,1062`). `exitPlan` is called on the signal bar with the planned entry = signal close. | Prog §7.1 |
| **Orders** | Entry: market `VW03LE` (`m_le`) / `VW03SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `VW03LS` / `VW03SS`, `VW03LT1` / `VW03ST1` (unused), `VW03LT` / `VW03ST`, `VW03LX` / `VW03SX`, `VW03LF` / `VW03SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (mechanical mirror below −2σ; PROPOSED, §14 item 7)
| Item | Short rule |
|---|---|
| Filters | (vwap(t−6) − vwap(t)) / 6 > `SlopeAtrPerBarShort` × ATR5; `sigma(t) > sigma(t−6) × (1 + SigmaExpandPctShort)`. |
| Trigger | `close(t) < vwap(t) − BandSigmaShort × sigma(t)` and the same for t−1. |
| Entry | Market `VW03SE` next bar. |
| Stop | VWAP(t) − `StopSigmaShort` × σ(t), frozen, cost-floored. `VW03SS`. |
| Target | `BandTarget`: VWAP(t) − `TargetSigmaShort` × σ(t), frozen; `Trail`: a 5-minute close above the live VWAP − `StopSigmaShort` × live σ sets `GxInvalidate`. Skip `no-target` if not at least 1 tick below the planned entry. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`, on the signal bar. No separate `portfolioArm`.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule; q is never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "VW"; } }` (as `sandbox/_VW_01_TrendDayFirst.Strategy.CS:846`). VW-03 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Signals from the 7th RTH 5-minute sample (10:05 ET) and not before 09:45; entries end at the flat-by cut-off. No other entry deadline (PROPOSED, §14 item 6).
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`, replacing `hostGate(bool)` / `entryCutoff()`.
- **Flatten.** 15:55 ET; early closes from `_CmeHolidays` (RTH close − 5 min). On an early-close day the accumulator stops at that day's RTH end.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries (calendar enabled in `Create()`, §3); `NewsExitMinutes` (default 0 = off) through `newsWindow()`.
- **Holidays.** A no-RTH day has no RTH value bars, so no samples and no setup. A short session after a holiday simply starts its own accumulator at its RTH open.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol, as the port); no entry on a roll-window day.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only (no input structs or classes). Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with the seven fields Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `VwapAnchor` | enum `EVw03VwapAnchor { RthLocal, ChartSession }` | RthLocal (PROPOSED) | — | RthLocal, ChartSession | Comparison cell | VWAP / σ source (§3) |
| `ExitMode` | enum `EVw03Exit { BandTarget, Trail }` | BandTarget | — | BandTarget, Trail | Sweep axis (Cat. VW-03) | +3σ target or +1σ close trail (§5) |
| `BandSigmaLong` / `BandSigmaShort` | double | 2.0 | σ | > 1 | Sweep axis {1.5, 2.0} | Trigger band |
| `SlopeAtrPerBarLong` / `SlopeAtrPerBarShort` | double | 0.15 | × ATR5 per 5-minute bar | ≥ 0 | Fixed (Cat. VW-03) | VWAP slope filter |
| `SlopeBars` | int | 6 | 5-minute samples | 1–24 | Fixed (Cat. VW-03) | Look-back for slope and σ expansion |
| `SigmaExpandPctLong` / `SigmaExpandPctShort` | double | 0.10 | fraction (0–1) | ≥ 0 | Fixed (Cat. VW-03) | σ expansion: σ(t) > σ(t−n) × (1 + value) |
| `StopSigmaLong` / `StopSigmaShort` | double | 1.0 | σ | ≥ 0, < `BandSigma…` | Fixed (Cat. VW-03) | Stop band; also the `Trail` exit band |
| `TargetSigmaLong` / `TargetSigmaShort` | double | 3.0 | σ | > `BandSigma…` | Fixed (Cat. VW-03) | `BandTarget` level |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
public enum EVw03VwapAnchor { RthLocal, ChartSession }          // default RthLocal (PROPOSED)
public enum EVw03Exit { BandTarget, Trail }                     // default BandTarget
```

Registered sweep = `BandSigmaLong` / `BandSigmaShort` ∈ {1.5, 2.0} × `ExitMode` ∈ {BandTarget, Trail} → 4 cells (Cat. VW-03).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `VwapAnchor`, `ExitMode`, `SlopeBars` and the session / sizer inputs are shared by both sides.

## 9. Logging
Prog §8, prefix `VW-03`. Per-line `File.AppendAllText` through the base trace.
- `VW-03 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `VwapAnchor`, `ExitMode`, `Side`, `BandSigma`.
- `VW-03 SAMPLE time() close() vwap() sigma() atr5() slopePerBar() sigmaRatio()` at Verbose on each 5-minute sample.
- `VW-03 SIGNAL side() time() close() vwap() sigma() stop() target()` and `journalArm` / `logSignal("VW-03", …)` for every signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day, with risk$ and the binding cap for sizer skips): `warmup`, `no-expansion`, `no-slope`, `no-target`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `entry-cutoff`.
- `VW-03 EXIT reason() px() R() mfe() mae()`; the `Trail` exit is labelled `TRAIL-1S` in the exit line.
- **Time formatting.** `time()` prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)` (or `DateTime.ToString("HH:mm", CultureInfo.InvariantCulture)`), never culture-dependent formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:404`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. VW-03).** Compare with the same rule on Keltner bands (EMA ± ATR on the same 5-minute bars) with matched trigger frequency, run offline as the control. KD-06 overlap reported only.
- **Off-MC tests** (new `tests/Vw03Tests`, PS-25 / PS-07 layout): the sandbox file holds a pure `internal static class _Vw03Rules` outside `#if !VW03_OFFMC` and the strategy class inside it (as `PS-25:293,525`); `tests/Vw03Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: RTH accumulator starts on the 09:31 bar, not the 09:30 bar; σ formula; slope per bar (divided by 6) vs the 6-bar change; σ expansion at exactly 1.10 (strict >); two consecutive closes each against its own band, equality on the band rejected; 7-sample warm-up (first evaluable 10:05); day reset clears history; stop and target frozen at the signal; cost floor; `no-target`; `Trail` exit on a 5-minute close below live +1σ; short mirror; one attempt per day; 09:45 block. `PortfolioFamily = "VW"`, the no-cost-row Warning-once and the order names are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. VW-03 kill (VWAP version ≤ Keltner version). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_VW_03_BandExpansionContinuation.Strategy.CS` in place (§14 item 8); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry` / `sandboxBook()`. Never add the file to `PLStudies.csproj`.
- [ ] Data2 = 5-minute read through `HtfClosedBar(2, …)`; keep the `IsExist(2)` / `logMissingData("Data2")` guard after `exitBar()`; daily ADV series on Data3 (`AdvDataStream = 3`); `NeedsDaily` stays `false` (no `DailyConfig.dataStream`, §3); RTH local VWAP accumulator on bars with ET close in (09:30, 16:00], not `IsRth()`; ATR5 = `averageTrueRange(BarsOfData(2), 14)`; event calendar in `Create()` as `PS-24:650`; `newsWindow()` as `PS-25:1069`.
- [ ] Slope, σ expansion, two-close trigger, short mirror (§4, §5a).
- [ ] Market entries `VW03LE` / `VW03SE`; `exitPlan` on the signal bar; stop +1σ frozen with `optionalCostFloor(1)`; `BandTarget` with `FinalTargetUnit = ETriggerUnit.Points` or `Trail` through `GxInvalidate`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; `GxConfig.FlatByHHMM = -1`, `TimeStopBars = 0`, `TimeStopMinutes = 0`, `MaxHoldDays = 0`; `GxInvalidate = false` when flat.
- [ ] `Side` (nested `ESide`); Long/Short pairs `XLong` / `XShort`; `PortfolioFamily` = `"VW"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the sizer-batch requirements (`tests/SandboxCompile/Program.cs:477`): `sizerNeeds(...)` first in `StartCalc`; all six sizer `[Input]`s with the `_PortSize` defaults; `proposeSize` on the entry path; no `[Obsolete]` or `ESandbox` members; every entry order `Contracts.UserSpecified` with the quantity in `Send`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. VW-03 moves from `cutHosts` to `cutOwn` (`:380`, `cutHosts >= 70 && cutOwn >= 35`; 76 / 38 on `f6c6296`).
- [ ] `SandboxCompile` counts in the VW-03 PR (live values on `main` @ `f6c6296`, read from a counting run of `tests/SandboxCompile`: `:203` gate hosts found 82 (`>= 82`), `:232` gate hosts wired 89 (`>= 89`), `:255` resting-book `books` 35 (`>= 35`), `:380` `cutHosts` / `cutOwn` 76 / 38, `:444` `books` 84 (`>= 84`), `:981` / `:982` `flatBy` / `gx` == 137, `:985` `mf` 12 (`>= 12`), `:1315` `gateHosts` 89 (`>= 89`), `cutHosts` 76 (`>= 76`), `d2Hosts` 103 (`>= 100`), `:1350` `sideWired` / `sideHosts` 12 / 14; recompute from the live file at PR time, because the Batch 4–6 rebuilds still to land change them). Dropping `Gate` / `hostGate` / `entryCutoff()` removes VW-03 from `:203`, `:232`, `:1315` `gateHosts` and `cutHosts`. Dropping `sandboxBook()` removes it from `:255` and `:444`. **Threshold arithmetic:** `:203` (82 vs `>= 82`), `:232` (89 vs `>= 89`), `:255` (35 vs `>= 35`), `:444` (84 vs `>= 84`) and `:1315` (`gateHosts` 89 vs `>= 89`, `cutHosts` 76 vs `>= 76`) are exactly at threshold on `f6c6296`, so the first rebuild that leaves each of them lowers it. Rule: the PR that takes a count below its threshold lowers that threshold, with a comment naming the strategy. Unchanged: `flatBy` / `gx` (the port already selects `ESessionExit.FlatBy` and calls `exitBar()`), `mf` (VW-03 has no `mustFlatten()`), `d2Hosts` (the `logMissingData` guard stays), `:1350` (no `Side` today; the nested `ESide` is not counted).
- [ ] Add a dedicated VW-03 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, Data2 read through `HtfClosedBar(2`, no host exit orders, event calendar enabled, RTH test not `IsRth()`, `NeedsDaily` not set).
- [ ] Existing `SandboxCompile` invariants the rebuild must keep (line numbers on `f6c6296`): `:348–349` `[Input] public int NoEntryMinutesBeforeFlat` with `NoEntryMinutesBeforeFlat = 25;` in the `(object _ctx) : base(_ctx)` constructor, plus header §17 lines `// Input: NoEntryMinutesBeforeFlat` and `// Default: 25 minutes`; `:959` the flat-by path (`exitBar()`) runs before any `arm(` / entry or GX arm call in `CalcBar`; `:404` every Journal-level line written from `CalcBar` is guarded once per day or on change; `:690–706` the sizer probe calls `StartCalc` with `AdvDataStream = 2`, so `StartCalc` must not throw a `"SIZE …"` exception when `AdvDataStream == 2` (only the documented ADV warm-up skip, `size 0 (AdvWarmup)`). `:854` (`DevelopingSource = Own` re-applied before `base.StartCalc()`) applies only if the rebuild reads `PriorRthProfile()`; this spec does not.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: VWAP slope > 0.15 × ATR5 per bar over 6 five-minute bars and σ(t) > σ(t−6) × 1.10. Signal: the second consecutive 5-minute close above VWAP + 2σ (RTH VWAP). Entry: market next bar. Stop: VWAP + 1σ at the signal, floored. Target: VWAP + 3σ at the signal, or exit on a 5-minute close below VWAP + 1σ. Flat by 15:55 ET. Short mirror below −2σ.

## 14. Open questions / recommended defaults
1. **VWAP anchor — recommended: `VwapAnchor = RthLocal`**, a local RTH accumulator from the first bar with ET close strictly after 09:30, as VW-01 and A2-12 locked. Alternative: the port's `CurrentVwap1` `Session` slot, which resets at 18:00 ET on a Globex chart and includes overnight volume. (§2, §3.)
2. **Slope reading — recommended: per bar, (VWAP(t) − VWAP(t−6)) / 6 > 0.15 × ATR5**, the literal "slope > 0.15 × ATR5 per bar over 6 bars". Alternative: the port's 6-bar change > 0.15 × ATR5 (six times looser). (§4 step 3.)
3. **Band comparison — recommended: each of the two closes against its own bar's VWAP ± band**, strict. Alternative: the port, both closes against the current bar's band. (§4 step 4.)
4. **ATR5 — recommended: simple mean of the last 14 closed 5-minute true ranges** (`averageTrueRange(BarsOfData(2), 14)`), as PS-19. Alternative: the port's ATR(5) on 1-minute bars. (§3.)
5. **Exit — recommended: `BandTarget` (frozen VWAP + 3σ of the signal bar) primary; `Trail` (exit on a 5-minute close back below the live VWAP + 1σ, `GxInvalidate`) as the sweep cell; initial stop frozen at the signal's VWAP + 1σ; no time stop;** flat by 15:55 ET. Alternative: a stop that follows the live +1σ band. (§5.)
6. **Entry window — recommended: keep the shared 09:30–09:45 block and no other deadline** beyond the flat-by cut-off (the 7-sample warm-up already delays the first signal to 10:05). Alternative: start at 10:30 ET as the merged A2-10 variant B. (§4 step 5, §7.)
7. **Short side — recommended: mechanical mirror below −2σ, `Side` default `Both`**, as the port. (§5a.)
8. **File — recommended: rebuild in place.** Rebuild `sandbox/_VW_03_BandExpansionContinuation.Strategy.CS` in place, keeping the file and class name. (Current code.)
9. **A2-10 variant B — recommended: not built in this rebuild** (pullback entry after 10:30 with range and relative-volume filters); record it as a later variant. Alternative: add it as an `EntryStyle` cell now. (§1.)

## 15. Sources
Cat. VW-03, A2-10, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.40 §3–§8, §7.6a; `specs/strategies/03-vw-01-trend-day-vwap-pullback.md`; `specs/strategies/12-a2-12-vwap-twap-divergence.md` rev 1.4; `specs/strategies/18-ps-06-defeated-adjustment-continuation.md` rev 1.2; `specs/m-port-spec.md`; `/workspace/educator-notes/sandbox-studies/batch-03.md` (VW-03); code on `origin/main` @ `f6c6296`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_VpVwapEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_VW_03_BandExpansionContinuation.Strategy.CS`, `sandbox/_VW_01_TrendDayFirst.Strategy.CS`, `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| RTH VWAP and σ from 09:30 | §2; §3; §14 item 1 |
| Slope > 0.15 × ATR5 per bar over 6 bars; σ expansion × 1.10 | §4 step 3; §14 item 2 |
| Second consecutive 5m close beyond ±2σ | §4 step 4; §14 item 3 |
| Market entry next bar | §4 step 6 |
| Stop back below +1σ, floored | §5 |
| Target +3σ or trail at +1σ | §5; §8.1; §14 item 5 |
| Sweep band {1.5σ, 2σ} × target | §8.1 |
| Keltner control, kill | §10; §11 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
