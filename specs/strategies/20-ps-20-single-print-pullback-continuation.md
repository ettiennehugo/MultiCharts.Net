# PS-20 · Single-print (initiative tail) pullback continuation — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1; the single-print row cut used by `SinglePrints(…, pct = 0.2)` is the base default fraction 0.2 (not an input). No 0–100 values and no /100 formulas. `ZoneMinTicksLong` / `ZoneMinTicksShort` (4) and `TopTicksLong` / `TopTicksShort` (2) are ticks; `TargetZoneLong` / `TargetZoneShort` (0.5) is a multiple of the zone height, not a percentage.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 6 spec for PS-20 (build-order row 20 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `53e2424` (after PR #255 merged the Batch 5 specs and PR #256 merged the PS-07 rebuild): `specs/trading-idea-catalogue.md` (PS-20, A2-45, DV-08, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.37, `specs/strategies/10-ps-07-open-drive-first-pullback.md` rev 1.4 and `11-ps-08-narrow-ib-extension.md` rev 1.4 (5-minute HL stop entry and EX-05 wiring), `specs/strategies/17-ts-06-overnight-inventory-correction.md` rev 1.3 (format), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-20 review: developing single prints empty in backtests) and `keller-b4-p6-7.md` (Ch 6.5 single-print shelf), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_ProfileMath.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PriceActionEngine.Function.CS`, `sandbox/_PS_20_SinglePrintInitiative.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–5 review lessons are built in (explicit `FinalTargetUnit`, `BreakEven = Off`, `GxMinutesToNews = minutesToNews()`, `barMinutes(1)`, `XLong` / `XShort` pairs, explicit GX fields, the own-entry `entryOpen()` pattern, `IsRollWindow(day) || rollOn(1)`, the event calendar enabled in `Create()` with `newsWindow()`, the pending-stop lifecycle, and `SandboxCompile` counts read from the live file). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Single prints left by an initiative move mark urgency. Full reversal through them is rare, so the top of a single-print zone left by an upward move is the line the initiators defend; the first pullback into it that holds is a continuation entry (Cat. PS-20, "Why it might work").
- **Source.** Dalton single prints; Keller B1; tradingstats (single-print days fully reverse only 6–10%) (Cat. PS-20). Keller B4 Ch 6.5 treats a single-print shelf as a *destination* (behaviour #24, "shelf filled"); A2-45 trades that side, so PS-20 is the defence leg of the same object (Cat. A2-45 "Differs from").
- **Evidence.** **B (+) descriptive** (non-reversal) · trade untested. Lit: Indep (descriptive) + Author (Cat. PS-20).
- **Question this host answers:** on days with an intraday single-print zone formed before noon, does a buy-stop above the first 5-minute HL inside the zone's upper half beat a random entry on single-print days (K-RT) and a shifted zone (K-FL)?
- **Frequency (est.):** 2–5 per month (Cat. PS-20).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 30m TPO in the catalogue, 5m trigger (Cat. PS-20). ES first; NQ as correlated replication (Prog §6 item 8). The zone is computed from the volume profile of today's RTH Data1 bars (§3; PROPOSED, §14 item 1), not a 30-minute TPO profile.
- **Chart layout (as the sandbox port).** Data1 = @ES 1-minute, **Data2 = @ES 5-minute** (same symbol, 24h Globex template; the port already declares it but reads only `IsExist(2)`), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3** (`AdvDataStream = 3`; input default 0 = not set, Prog §7.8.1). The rebuild reads the 5-minute pivots and 5-minute closes from Data2, so Data2 is required and read; keep `if (!IsExist(2)) { logMissingData("Data2"); return; }` after `exitBar()`; `d2Hosts` is unchanged.
- **Signal stream `ds`.** `ds = 2` for the HL / LH pivots (`PriceActionConfig.dataStream = 2`, as `sandbox/_PS_07_OpenDrive.Strategy.CS:588`) and the 5-minute zone-failure closes; the zone scan runs on Data1 profiles at each new closed 5-minute bar. GX `ExitMarket.BarMinutes` is the Data1 minutes, `barMinutes(1)` (private helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`).
- **Bar time.** MultiCharts stamps a bar with its **end** time. Times are ET close times (`sessionClock`).
- **Data.** 1m · W-M (Cat. PS-20).

## Current code on `main` (checked on `origin/main` @ `53e2424`)
`sandbox/_PS_20_SinglePrintInitiative.Strategy.CS` (class `_PS_20_SinglePrintInitiative`, base `_VolumeProfileFuturesBase`, 309 lines) is a 2026-11-15 sandbox port with later fixes (Coder 2026-11-22: "PS-20 never traded", because `SinglePrints()` reads only a completed profile, so the zone is now taken from `RangeProfile(1, firstRthBar, Bars.Time[1])`; #159 sizer; flat-by entry cut-off; the 2026-12-20 no-cost-row rule). It is **not** a full-spec build and it trades the **long side only**. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it in `SizerBatch2`, `:488`). Since that fix the port finds zones and trades in native runs (`results/sandbox/slot-results.csv`, `_Test24` @ES 2023–2024 mechanics rows), which answers the educator note that developing-profile single prints are empty in backtests (`batch-02.md` PS-20); those rows are mechanics checks, not a performance read.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Profile | `dev = RangeProfile(1, m_open, Bars.Time[1])`: today's RTH Data1 bars from the first RTH bar through the previous closed bar (`_VolumeProfileBase.Strategy.CS:3379`) | same |
| Zone | `SinglePrints(dev, ZoneMinTicks)` (`_VolumeProfileBase.Strategy.CS:1152`): runs of ≥ `ZoneMinTicks` rows with volume ≤ the 0.2-quantile of traded rows, outside the developing VA (`_ProfileMath.Function.CS:144`); long zone = a run below `dev.val` with the close above it; short zone = a run above `dev.vah` with the close below it | first run returned (lowest), long only, no side test |
| Scan | At each new closed 5-minute Data2 bar with ET close time ≤ `ZoneEndHHMM` (12:00); latch the first qualifying zone (nearest to the close if several), never re-scan (PROPOSED, §14 item 2) | every Data1 bar through RthStart + 150 min, first run latched |
| Signal | First Data2 layer-0 pivot low labelled `EPivotLabel.HL` confirmed after the latch with pivot price in [zone mid, zone high] (`EntryDepth = UpperHalf`) (PROPOSED, §14 items 3–4) | 5-bar Data1 windows: `lo > prev && lo >= mid && lo <= hi` |
| Zone failure | A closed 5-minute close below the zone low, or an HL / LL pivot below it, before the fill ends the day (`zone-filled`) | none |
| Entry | Buy-stop `PS20LE` 1 tick above the confirming 5-minute bar's high, valid `EntryValidBarsLong` = 2 five-minute bars | `PS20LE` 1 tick above the last five 1-minute highs |
| Stop | Zone low − 1 tick, widened to `optionalCostFloor(1)` | same |
| Target | `ExitMode = ZoneTarget`: `Session.rthHigh` at the signal + `TargetZoneLong` × zone height (0.5); `Trail`: EX-05 under confirmed 5-minute HLs | same target; no trail |
| Long / short | Both; short = mirror at a zone above the developing VAH, flagged "short side unconfirmed" (PROPOSED, §14 item 5) | long only |
| Side | `Side` input, nested `ESide`, default `Both` | none |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`) | `RollDetection = Table` only |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (PROPOSED, §14 item 8)
- Keep the file and class name `sandbox/_PS_20_SinglePrintInitiative.Strategy.CS` / `_PS_20_SinglePrintInitiative` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with `entryOpen()`, replace `sandboxBook()` / `RestingEntry` with the direct pending-stop lifecycle (§5), drop `Gate`, `ExitMode` (`EGxPreset`, `honorExit()`), the Data1 ring (`lbBar`, `requireRing`) and the `m_chk` counters (their content moves into the `PS-20 DAY` line, §9). Keep `RangeProfiles.enabled = true` in `Create()` (`_VolumeProfileBase.Strategy.CS:3261`).

## 3. Engines
- **F-PROF (range profile and single prints).** `VpExtra RangeProfile(int stream, DateTime t0, DateTime t1)` (`_VolumeProfileBase.Strategy.CS:3379`; inclusive start, closed bars only, `null` across a roll or when disabled) over `[m_open, Bars.Time[1]]`, where `m_open` is the close stamp of the first RTH Data1 bar of the day. `List<double[]> SinglePrints(VpExtra e, int minTicks, double pct = 0.2)` (`:1152`) returns `{ low, high }` runs, low to high, of ≥ `minTicks` rows whose volume is ≤ the `pct`-quantile of traded rows, **outside** `[e.val, e.vah]` (`ProfileMath.SinglePrints`, `_ProfileMath.Function.CS:144–162`), and an empty list when `e` is not completed or has no VA. Because the runs sit outside the VA, a run below `dev.val` is a low tail (long candidate) and a run above `dev.vah` a high tail (short candidate). Through `Bars.Time[1]` (not `[0]`) is required: `SinglePrints` reads only a completed profile (Coder 2026-11-22 port comment).
- **M-PA.** PRICEACTION engine on Data2 (`PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 2`), layer-0 `NewPivotLow` / `NewPivotHigh`, `LastLow(0)` / `LastHigh(0)` with `label` (`_PriceActionEngine.Function.CS:196,296`), set in `Create()` and again in `StartCalc` after `sizerNeeds`. `PriceAction` is not changed.
- **Data2 closes** through `HtfClosedBar(2, 0, …)` (`_CustomSignal.Strategy.CS:4037`) and the M-MTF closed-bar rule (`Status == EBarState.Close`, or `None` with time not after Data1; `:4024–4033`).
- **F-SESS.** `Session.rthHigh` / `rthLow` (`_VolumeProfileFuturesBase.Strategy.CS:392`), `IsRth()`, `sessionClock`, `tradingDayKey`, `GlobexDate`.
- **M-EVENT**: `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`); the entry window uses `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069–1074`. **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar; the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar).** (1) Detect whether a new 5-minute Data2 bar has closed (one new-bar flag for this Data1 bar). (2) `GxMinutesToNews = minutesToNews()`; `GxInvalidate = false` when flat; `exitBar()`. (3) Data2 guard. (4) Zone scan, zone-failure check, signal, pending-stop logic and entry, reusing the new-bar flag.

1. **Day reset.** At the first RTH Data1 bar of a trading day, record `m_open` and clear the zone, the signal and the attempt.
2. **Zone scan (PROPOSED, §14 items 1–2).** While no zone is latched, at each new closed 5-minute bar with ET close time ≤ `ZoneEndHHMM` (12:00, "created before 12:00") and `Bars.Time[1] >= m_open`: `dev = RangeProfile(1, m_open, Bars.Time[1])`; for each run in `SinglePrints(dev, ZoneMinTicksLong)` with `run.high < dev.val` and the Data1 close `> run.high` (price above the tail), it is a long candidate (short candidates per §5a with `ZoneMinTicksShort`). Latch the candidate nearest to the Data1 close (by distance from the close to the zone's near edge); ties go to the larger zone. Latched zone `[zL, zH]`, `zMid = (zL + zH) / 2`, height `zh = zH − zL`. The zone is never re-scanned that day (a pullback adds volume to the zone rows, so a later profile would no longer report it). No latch by 12:00 ends the day (`no-zone`).
3. **Zone failure.** After the latch and before the fill, a new closed 5-minute close `< zL`, or a confirmed Data2 pivot low below `zL`, ends the day (`zone-filled`) and cancels a pending stop.
4. **Signal (PROPOSED, §14 items 3–4).** The first new layer-0 pivot low on Data2 (`NewPivotLow`) after the latch with `LastLow(0).label == EPivotLabel.HL` and a pivot price in the entry band: `EntryDepth = UpperHalf` (primary): `zMid <= price <= zH` ("the upper half of the zone"); `EntryDepth = TopOfZone` (sweep cell): `zH − TopTicksLong × tick <= price <= zH + TopTicksLong × tick` (2 ticks; the pullback holds at the top of the zone). An HL outside the band (above it) does not qualify and the scan continues; only the first qualifying HL counts.
5. **Opening block.** The shared 09:30–09:45 block applies (Prog §7.6a); no stop is sent before the 09:45 Data1 bar. A zone and an HL both before 09:45 are not possible in practice (the profile needs bars), so this is a guard only.
6. **Entry.** Buy-stop `PS20LE` (`m_leStp`) 1 tick above the confirming 5-minute bar's high (Cat. §2.2), valid `EntryValidBarsLong` = 2 new closed 5-minute bars, re-sent on every closed Data1 bar while pending (§5). Entries end at the flat-by cut-off (no separate signal deadline after the 12:00 zone deadline; the port has none).
7. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day = tradingDayKey(Bars.Time[0])`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
8. **Attempts.** One attempt per trading day, both sides together. Consumed when the stop is first armed, or by a `size-0` / `no-target` / gate skip at the arm; an expired stop does not give it back.
9. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | `zL − 1 tick` (short: `zH + 1 tick`), widened to `optionalCostFloor(1)` ticks from the planned entry when shorter. `PS20LS` / `PS20SS`. | Cat. PS-20 "below the zone's low, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), once per run. No row in `InstrumentConfig.costs`: **one startup `Warning`**, keep running, stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | `ExitMode = ZoneTarget` (primary): limit `PS20LT` at `Session.rthHigh + TargetZoneLong × zh` (0.5), with `rthHigh` read on the signal bar and frozen; `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. `ExitMode = Trail`: EX-05 under confirmed 5-minute HLs through `GxTrailLow` with the PS-25 wiring (`PS-25:822,953`; raw `pivot.price` of a confirmed HL whose extreme is after the fill; no extra tick), `GxConfig.TargetMode = ETargetMode.None`, `GxConfig.TrailMode = ETrailMode.BarExtreme`, `GxConfig.TrailStart = ETrailStart.Immediately`, as spec 11 §5. | Cat. PS-20 "session high + 0.5 × zone height, or trail" |
| **No target behind entry** | With `ZoneTarget`, skip (`no-target`, consumes the day) when the target is not at least 1 tick above the planned entry (the port's "target not above the entry"). A fill that gaps past the target is left to GX (`_GenericExit.Strategy.CS:862–866`). | Port |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Coder Batch 3 review B3 |
| **Time stop** | None beyond the session flatten (the catalogue gives none): `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`. | Cat. PS-20 |
| **Session flatten** | 15:55 ET (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`, early-close aware). | Cat. §2.1 |
| **Pending stop-entry lifecycle** | Fill check first (while flat, `armed && !GxArmed` = filled and stopped on one bar, `sandbox/_PS_07_OpenDrive.Strategy.CS:638`: the attempt is used); then `proposeSize`; `exitPlan` with the first `Send` and again on a resend whenever `q != m_restQty \|\| !GxArmed` (`sandbox/_PS_24_OvernightBreak.Strategy.CS:918`); re-send through `(entryOpen() ? m_leStp : null)?.Send(trigger, q)`. Cancel (stop re-sending, `exitDisarm()` when `GxArmed`, `PS-24:937`) after `EntryValidBarsLong` five-minute bars (`expired`), on zone failure (`zone-filled`), or when a gate blocks the resend. The trigger is locked at the first send. | Coder Batch 3 review I4, R1 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, target fields per `ExitMode`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS20"`. `GxMinutesToNews = minutesToNews()` before every `exitBar()` (helper as `PS-25:706,1062`). | Prog §7.1 |
| **Orders** | Entry: buy-stop `PS20LE` (`m_leStp`) / sell-stop `PS20SE` (`m_seStp`, new), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7571`): `PS20LS` / `PS20SS`, `PS20LT1` / `PS20ST1` (unused), `PS20LT` / `PS20ST`, `PS20LX` / `PS20SX`, `PS20LF` / `PS20SF`. The host creates no exit orders. Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (mechanical mirror; PROPOSED, §14 item 5)
| Item | Short rule |
|---|---|
| Zone | A `SinglePrints(dev, ZoneMinTicksShort)` run with `run.low > dev.vah` and the Data1 close `< run.low` (a high tail left by a downward initiative move), latched as in §4 step 2. |
| Zone failure | A 5-minute close `> zH`, or a confirmed pivot high above `zH`, before the fill ends the day. |
| Signal | First Data2 pivot high labelled `EPivotLabel.LH` with price in [`zL`, `zMid`] (`UpperHalf` mirror = the lower half) or within `TopTicksShort` ticks of `zL` (`TopOfZone` mirror). |
| Entry | Sell-stop `PS20SE` 1 tick below the confirming 5-minute bar's low, valid `EntryValidBarsShort` = 2. |
| Stop | `zH + 1 tick`, cost-floored. `PS20SS`. |
| Target | `ZoneTarget`: `Session.rthLow − TargetZoneShort × zh`; skip `no-target` if not at least 1 tick below the planned entry; `Trail`: EX-05 above confirmed 5-minute LHs. |
| Flag | Reported as "short side unconfirmed" until reviewed (Prog §7.9 item 11). |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`), on the arming bar and every pending bar. The zone-low stop can be wide on a tall zone; the 1% risk cap then lowers q or skips (`size-0` with risk$ and the binding cap), never a forced 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-20 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Zone latched by 12:00 ET; first stop send at or after 09:45; entries end at the flat-by cut-off; flat by 15:55 ET.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`, every entry through `(entryOpen() ? m_x : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries (calendar enabled in `Create()`); `NewsExitMinutes` (default 0 = off) through `newsWindow()`.
- **Holidays.** Early closes from `_CmeHolidays`; on a 13:00 ET close the zone deadline 12:00 still applies and entries end at 12:30 ET.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); no entry on a roll-window day; `RangeProfile` returns `null` across a splice (no zone).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with the seven fields Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `EntryDepth` | enum `EPs20Depth { UpperHalf, TopOfZone }` | UpperHalf | — | UpperHalf, TopOfZone | Sweep axis (Cat. PS-20) | Entry band for the HL (§4 step 4) |
| `ExitMode` | enum `EPs20Exit { ZoneTarget, Trail }` | ZoneTarget | — | ZoneTarget, Trail | Variant (Cat. PS-20 "or trail") | Target or EX-05 trail (§5) |
| `ZoneMinTicksLong` / `ZoneMinTicksShort` | int | 4 | ticks (profile rows) | 2–40 | Sweep axis {4, 8} | Minimum single-print run height |
| `TopTicksLong` / `TopTicksShort` | int | 2 | ticks | 0–8 | Fixed | Band half-width for `TopOfZone` |
| `TargetZoneLong` / `TargetZoneShort` | double | 0.5 | × zone height | > 0 | Fixed (Cat. PS-20) | `ZoneTarget` distance beyond the session extreme |
| `EntryValidBarsLong` / `EntryValidBarsShort` | int | 2 | 5-minute bars | 1–12 | Fixed | Life of the pending stop |
| `ZoneEndHHMM` | int | 1200 | ET HHMM | valid HHMM, 0945 < value ≤ 1400 | Fixed (Cat. PS-20 "before 12:00") | Last 5-minute close on which a zone may be latched |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }      // default Both (short side unconfirmed)
public enum EPs20Depth { UpperHalf, TopOfZone }      // default UpperHalf
public enum EPs20Exit { ZoneTarget, Trail }          // default ZoneTarget
```

Registered sweep = `ZoneMinTicksLong` / `ZoneMinTicksShort` ∈ {4, 8} × `EntryDepth` ∈ {TopOfZone, UpperHalf} → 4 cells (Cat. PS-20). `ExitMode = Trail` is a labelled variant outside the registered sweep.

### 8.2 Long / Short input pairs
Every numeric input that shapes the zone, entry band, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). The enum inputs and the HHMM, session and sizer inputs are shared.

## 9. Logging
Prog §8, prefix `PS-20`. Per-line `File.AppendAllText` through the base trace.
- `PS-20 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `EntryDepth`, `ExitMode`, `Side`, `ZoneMinTicks`.
- `PS-20 ZONE side() low() high() height() devVal() devVah() profileThrough()` at the latch.
- `PS-20 SIGNAL side() pivotTime() trigger() stop() target() rthExtreme()`; `journalArm` / `logSignal("PS-20", …)` for every armed signal, traded or skipped.
- `PS-20 DAY day() zone() checks5m() hlOutsideBand() result()` once per trading day (replaces the port's `chkDay()` counters).
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day, with risk$ and the binding cap for sizer skips): `no-zone`, `zone-filled`, `no-target`, `expired`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`.
- `PS-20 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-20).** K-FL (shift the zone by a distance-matched offset) and K-RT (random entries on single-print days). **Kill:** no lift over K-RT.
- **Off-MC tests** (new `tests/Ps20Tests`, PS-25 / PS-07 layout): pure `internal static class _Ps20Rules` outside `#if !PS20_OFFMC`, the strategy class inside it; `tests/Ps20Tests/gen.sh` copies the sandbox file into `Generated/` (`tests/RepoLintTests/Program.cs:305`). Cases: zone side from the VA (below VAL = long, above VAH = short); nearest-zone latch and tie rule; no re-scan after the latch; 12:00 deadline edge; `UpperHalf` and `TopOfZone` bands at their edges; HL above the band ignored; zone failure by close and by pivot; stop and cost floor; `ZoneTarget` (frozen `rthHigh`) and `no-target`; EX-05 wiring; pending-stop lifecycle; short mirror; one attempt per day. `ProfileMath.SinglePrints` itself is already covered off-MC in `tests/ProfileTests` (`PM.SinglePrints`); add a case there only if the rebuild needs a new edge (runs outside the VA only, `minRows` edge). `PortfolioFamily = "PS"`, the no-cost-row Warning-once and the order names are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only; the run must log `PS-20 ZONE` lines on some days (the zone source works in backtests).

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-20 kill (no lift over K-RT). `catalogue-default`. Per-side reporting (Prog §6 item 12), with the short side flagged unconfirmed.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_20_SinglePrintInitiative.Strategy.CS` in place (§14 item 8); keep `[IOGMode(IOGMode.Disabled)]` and `RangeProfiles.enabled = true`; drop `Gate`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry`, `lbBar` / `requireRing`, `m_chk` / `chkDay()`. Never add the file to `PLStudies.csproj`.
- [ ] Keep the `IsExist(2)` / `logMissingData("Data2")` guard after `exitBar()`; daily series on Data3 (`AdvDataStream = 3`); PA on Data2 in `Create()` and `StartCalc`; event calendar in `Create()` as `PS-24:650`; `newsWindow()` as `PS-25:1069–1074`.
- [ ] Zone scan with `RangeProfile(1, m_open, Bars.Time[1])` + `SinglePrints(dev, ZoneMinTicks…)`, side from the VA, nearest-zone latch, no re-scan; zone failure; HL / LH signal in the entry band; short mirror (§4, §5a).
- [ ] Stop entries `PS20LE` / `PS20SE`; pending-stop lifecycle per §5; stop beyond the zone with `optionalCostFloor(1)`; `ZoneTarget` with `FinalTargetUnit = ETriggerUnit.Points` or `Trail` with the PS-25 EX-05 wiring; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; `GxConfig.FlatByHHMM = -1`, `TimeStopBars = 0`, `TimeStopMinutes = 0`, `MaxHoldDays = 0`; `GxInvalidate = false` when flat.
- [ ] `Side` (nested `ESide`); Long/Short pairs `XLong` / `XShort`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the `SizerBatch2` requirements (`tests/SandboxCompile/Program.cs:488`): `sizerNeeds(...)` first in `StartCalc`; the six sizer `[Input]`s with `_PortSize` defaults; `proposeSize` on the entry path; no `[Obsolete]` / `ESandbox` members; `Contracts.UserSpecified` entries with the quantity in `Send` (including the new `PS20SE`); `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and `(entryOpen() ? m_leStp : null)?.Send(` / `(entryOpen() ? m_seStp : null)?.Send(`. PS-20 moves from `cutHosts` to `cutOwn` (`:380`; 77 / 37 on `53e2424`).
- [ ] `SandboxCompile` counts in the PS-20 PR (live values on `main` @ `53e2424`; recompute at PR time). Dropping `Gate` / `hostGate` / `entryCutoff()` removes PS-20 from `:203` (83, `>= 83`), `:232` (90, `>= 89`), `:1315` `gateHosts` (90, `>= 89`) and `cutHosts` (77, `>= 76`). Dropping `sandboxBook()` / `m_resting` removes PS-20 from `:255` (35, `>= 35`) and `:444` (84, `>= 84`). The PR that takes a count below its threshold lowers it, with a comment naming the strategy. Unchanged: `:981` / `:983` `flatBy` == `gx` == 135, `:985` `mf` 13, `:1315` `d2Hosts` 104, `:1350` 12 / 14.
- [ ] Add a dedicated PS-20 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names including `PS20SE`, `RangeProfile(1, m_open, Bars.Time[1])` through the previous bar, no host exit orders, event calendar enabled).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: today's RTH volume profile (first RTH bar through the previous bar) has a single-print run of ≥ 4 ticks outside value, latched by 12:00 ET. Entry: the first confirmed 5-minute HL in the upper half of a low tail (long), buy-stop 1 tick above the HL bar. Stop: below the zone low, floored. Target: session high + 0.5 × zone height, or EX-05 trail. Flat by 15:55 ET. Short mirror at a high tail (unconfirmed).

## 14. Open decisions / defaults to confirm (Ettienne)
Eight decisions are open. Each has a concrete recommended default; "all defaults" accepts items 1–8 as recommended.
1. **Zone source — recommended: volume single prints (`SinglePrints`, row volume ≤ the 0.2-quantile, outside value) on today's RTH `RangeProfile` through the previous Data1 bar** (the port after Coder's 2026-11-22 fix, which trades in native runs). Alternative: 30-minute TPO single prints (the catalogue's "30m TPO"; `Gate0Profile.TpoSinglePrints`, `_Gate0.Function.CS:203`, is a G0 helper, not a strategy API). (§3, §4 step 2.)
2. **Zone latch — recommended: latch the first qualifying zone (nearest to the close if several, ties to the larger), scanned at 5-minute closes through 12:00 ET, never re-scanned.** Alternative: the port's first run in list order (always the lowest). (§4 step 2.)
3. **HL definition — recommended: the first PA layer-0 pivot low labelled `HL` on the 5-minute Data2, buy-stop 1 tick above the confirming bar, valid 2 five-minute bars,** as PS-06 / PS-07 / PS-08. Alternative: the port's 5-bar Data1 window compare. (§4 steps 4, 6.)
4. **Entry depth cells — recommended: `UpperHalf` (HL pivot in [zone mid, zone high]) primary and `TopOfZone` (HL pivot within ±2 ticks of the zone high) as the sweep cell.** (§4 step 4, §8.1.)
5. **Short side — recommended: mechanical mirror at a high tail above the developing VAH, `Side` default `Both`, flagged "short side unconfirmed".** Alternative: long only, as the port. (§5a.)
6. **Zone failure — recommended: a 5-minute close (or a confirmed pivot) beyond the far zone edge before the fill ends the day and cancels a pending stop.** (§4 step 3.)
7. **Exit — recommended: `ZoneTarget` (session high at the signal + 0.5 × zone height) primary, `Trail` (EX-05 under 5-minute HLs, PS-25 wiring) as a labelled variant; no time stop; flat by 15:55 ET; no entry deadline beyond the flat-by cut-off.** (§5, §4 step 6.)
8. **File — recommended: rebuild in place.** Rebuild `sandbox/_PS_20_SinglePrintInitiative.Strategy.CS` in place, keeping the file and class name. (Current code.)

## 15. Sources
Cat. PS-20, A2-45, DV-08, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.37 §3–§8, §7.6a, §7.9; `specs/strategies/10-ps-07-open-drive-first-pullback.md` rev 1.4; `specs/strategies/11-ps-08-narrow-ib-extension.md` rev 1.4; `specs/strategies/17-ts-06-overnight-inventory-correction.md` rev 1.3; `specs/m-port-spec.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-20), `keller-b4-p6-7.md` (Ch 6.5); code on `origin/main` @ `53e2424`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_ProfileMath.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PriceActionEngine.Function.CS`, `_Gate0.Function.CS`, `sandbox/_PS_20_SinglePrintInitiative.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Developing RTH single-print zone ≥ 4 ticks before 12:00 | §3; §4 step 2; §14 items 1–2 |
| First pullback into the upper half with a 5m HL | §4 step 4; §14 items 3–4 |
| Stop below the zone low, floored | §5 |
| Target session high + 0.5 × zone height, or trail | §5; §14 item 7 |
| Sweep zone min {4, 8} × depth {top, mid} | §8.1 |
| K-FL / K-RT; kill no lift over K-RT | §10; §11 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
