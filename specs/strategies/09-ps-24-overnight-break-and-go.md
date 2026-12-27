# PS-24 · Overnight high/low break-and-go at RTH — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `WickRetestCloseLoc` 0.25. No 0–100 values and no /100 formulas. ATR multiples (`MinOutsideAtr`, `StopAtr`, `DeltaAtr`, `WickRetestTolAtr`) and the target multiple `TargetR` are multiples, not percentages.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all six §14 items with Ettienne's approval of 2026-12-27 ("Yes, the above looks good"): primary target `TargetR` = 1.5 (sweep {0.75, 1.5}); δ = max(2 ticks, 0.10 × ATR5); ATR5 = the port's simple mean of the last 14 closed 5-minute true ranges; one attempt per session, both sides together; the `WickRetest` wick candle read on the 5-minute signal bars; rebuild `sandbox/_PS_24_OvernightBreak.Strategy.CS` in place. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Pending Coder's technical review. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 3 spec for PS-24 (build-order row 9 on the *Strategy-planning phase* Page), written for Coder's technical review. Checked against `origin/main` @ `69fc5b1` (after PR #251 merged): `specs/trading-idea-catalogue.md` (PS-24 §3.1, §2.1–2.3), `specs/video-ideas-2026-11-10-additions.md` (PS-24 cited variant), `specs/strategies/00-programme-overview.md` rev 1.24, `specs/strategies/07-ps-25-dvp-rail-continuation.md` rev 1.3 (format), `docs/engines-manual.md` §3.14 (example 11), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. Rules the sources did not settle were marked **PROPOSED** and listed in §14; rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Overnight extremes are thin-liquidity prices with resting stops. Once RTH participation takes price through them, stops and breakout orders add fuel (Cat. PS-24, "Why it might work"). Keller B3 §4.2: ON high/low are violated in RTH more often than RTH extremes.
- **Source.** Keller B3 §4.2; R4 C3 (Cat. PS-24). Cited variant: SMB Market Memory Model setup 3 "Breakout Pullback" (https://youtu.be/y_ujkIcs6so), `specs/video-ideas-2026-11-10-additions.md`.
- **Evidence.** **B (+)** for run-through at real levels (Telonics); **D** for the setup. Lit: Indep + Book (Cat. PS-24).
- **Question this host answers:** does the ON-extreme break beat the same rule at the prior RTH extreme (Keller says the ON extreme should be better), and beat fake ON extremes (Cat. PS-24 Test · Kill)?
- **Frequency (est.):** 6–10 per month (Cat. PS-24). **Fails when:** a flat V-score; the break occurs right after a news release.

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 1m/5m (Cat. PS-24). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout (as the sandbox port and manual example 11).** Data1 = @ES 1-minute, Data2 = @ES 5-minute (same symbol, 24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream` for `ThreeCap` (§6). Signal bars are the closed 5-minute Data2 bars, read with `HtfClosedBar(2, ago, …)` once per new closed 5-minute bar (the port compares the Data2 closed-bar time with `m_last5`).
- **Signal stream `ds`.** `ds = 2` (the 5-minute Data2). The GX `ExitMarket.BarMinutes` is the **Data1 minutes** (`barMinutes(1)`, 1 on this chart), not the 5-minute signal-bar length, because GX uses `BarMinutes` for the flat-by pre-close cutoff and the news window (spec 07 rev 1.3, PR #250). The port's 5-minute ATR is computed from closed Data2 bars (§3).
- **Data.** 1m · W-M, and needs ETH bars (verify E5) (Cat. PS-24). The overnight extreme is `Session.ethHigh` / `Session.ethLow` (Globex open to the RTH open, `_VolumeProfileFuturesBase.Strategy.CS:391`).

## Current code on `main` (checked on `origin/main` @ `69fc5b1`)
`sandbox/_PS_24_OvernightBreak.Strategy.CS` (class `_PS_24_OvernightBreak`, base `_VolumeProfileFuturesBase`, 304 lines) is the 2026-11-15 port of engines-manual example 11 with later shared fixes (#159 sizer, T-C3 floor migration, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No sandbox file derives from it (`tests/SandboxCompile/Program.cs` `SizerInheritors2` lists none). It is in `SizerBatch2` (`:486–489`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Level | ON extreme (primary); `PriorRthExtreme` as cited-variant axis | `s.ethHigh` / `s.ethLow` only |
| Window | 09:45–11:30 ET | `Cfg.from` 09:45, `Cfg.to` 11:30 |
| Filter | ON extreme ≥ 0.5 × ATR5 outside the RTH open; V-score not opposed | same; V unknown or opposed resets the run and logs `logSignal(…, false)` |
| δ | max(2 ticks, 0.10 × ATR5) (Cat. §2.1 units) — locked, §14 item 2 | `deltaTicks = 1` |
| Signal | 2 consecutive closed 5m closes beyond level ± δ | `closesNeeded = 2`, consecutive (`m_runUp`/`m_runDn` reset on a non-qualifying close) |
| Entry | market next bar (primary); HL and WickRetest variants | market next bar `PS24LE` / `PS24SE` |
| Stop | 0.5 × ATR5 back inside the level, floored | `level − side × 0.5 × atr`, widened by `optionalCostFloor(1)` |
| Target | primary 1.5 R (locked, §14 item 1); sweep {0.75, 1.5} | `Cfg.targetR = 1.0` (not a sweep value) |
| ATR5 | simple mean of the last 14 closed 5m true ranges (locked, §14 item 3) | simple mean of the last 14 closed-5m true ranges (`atr5()`), length 14 although named "ATR5" |
| Exits | embedded `_GenericExit` (`exitPlan` / `exitBar`) | local `sendExits()` stop + limit + 15:55 flat |
| Attempts | one attempt per session, both sides together (locked, §14 item 4) | `m_tradedToday` set on arm or size-0 skip |
| Side | long and short, `Side` input | long and short, no `Side` input |
| Rolls | no entry on a roll-window day | `rollOn(1)` sets `m_tradedToday` (roll day only) |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` in `StartCalc`, `proposeSize(side, entry, stop)` |
| PortfolioFamily | `"PS"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 6)
- Keep the file and class name `sandbox/_PS_24_OvernightBreak.Strategy.CS` / `_PS_24_OvernightBreak` and rebuild it in place, as PS-25 did (spec 07 rev 1.2 item 1). No derived class depends on it, but the name is keyed by `SandboxCompile` `SizerBatch2` and by `results/sandbox/slot-results.csv`.
- Replace the local `sendExits()` with the embedded `_GenericExit`, drop nothing that `SandboxCompile` requires of a `SizerBatch2` host (sizer inputs, `sizerNeeds` first in `StartCalc`, `Contracts.UserSpecified` entries).

## 3. Engines
- **F-SESS** (`_VolumeProfileFuturesBase`): `SessionStats Session` with `ethHigh`, `ethLow`, `rthOpen`, `priorRthHigh`, `priorRthLow`, `priorRthClose` (`_VolumeProfileFuturesBase.Strategy.CS:388–404`); `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey` (= `GlobexDate`).
- **F-PROF V-score:** `int? ValueMigrationScore(int stream, int n = 3, double minChangeAtrFraction = 0.10, int atrLen = 20, bool includeDeveloping = true, double dailyAtr = 0)` (`_VolumeProfileBase.Strategy.CS:1237`); null = unknown. The port calls `ValueMigrationScore(1)` and sets `DevelopingSource = EDevelopingSource.Own`, `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and again in `StartCalc` (saved chart inputs replace `Create()` values). Keep both.
- **M-MTF:** `HtfClosedBar(int ds, int ago, …)` (`_CustomSignal.Strategy.CS:4037`) for closed 5-minute bars; the port sets `HtfStreams = new[] { 2 }`.
- **PRICEACTION** only for the `HigherLow` entry variant (layer-0 confirmed pivots on Data1: `PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 1`, `PriceActionEngine`, `NewPivotLow` / `LastLow(0)`, `NewPivotHigh` / `LastHigh(0)`, `EPivotLabel.HL` / `EPivotLabel.LH`, `IsWarm`). Not enabled for the primary `CloseBeyond` entry (engines run only when used).
- **ATR5 (locked, §14 item 3).** Every ATR5 in this spec (δ, the distance filter, the stop, the WickRetest tolerance) is the port's simple mean of the last 14 closed 5-minute Data2 true ranges (`atr5()` in `sandbox/_PS_24_OvernightBreak.Strategy.CS`), not Wilder ATR(14).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`; **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit` (`GxConfig`, `exitPlan`, `exitBar`) for the stop, target and session exit. `_GenericExit` is not changed.
- **IOG:** keep `[IOGMode(IOGMode.Disabled)]`; closed-bar evaluation only.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar; the signal logic runs once per new closed 5-minute Data2 bar.
1. **Level.** `Level = OvernightExtreme` (primary): `L` = `Session.ethHigh`. `Level = PriorRthExtreme` (cited variant): `L` = `Session.priorRthHigh`. Skip while the level or `Session.rthOpen` is not positive.
2. **Window.** The 5-minute bar's ET close time is in [09:45, 11:30) (Cat. PS-24). Outside it the consecutive-close counters reset. The 09:45 start already satisfies the shared 09:30–09:45 block.
3. **Signal.** `ClosesNeeded` = 2 consecutive closed 5-minute closes > `L + δ`. A close that is not beyond resets the count.
4. **δ (locked, §14 item 2).** δ = max(`DeltaMinTicks` × tick, `DeltaAtr` × ATR5) = max(2 ticks, 0.10 × ATR5), the catalogue §2.1 definition of δ. The port's fixed 1 tick is not used.
5. **Distance filter.** `L − Session.rthOpen ≥ MinOutsideAtr × ATR5` (0.5). Otherwise the run is reset (port behaviour) and the skip is logged `level-too-close`.
6. **V-score filter.** `vs = ValueMigrationScore(1)`; long allowed when `vs` has a value and `vs ≥ 0` ("V-score not opposed"). Unknown or negative: skip `vscore` (unknown logged as `vscore-unknown`).
7. **Gates.** No entry on a roll-window day (`IsRollWindow(tradingDayKey(Bars.Time[0]))`, G0-c), during `EventBlackout`, inside the `NewsExitMinutes` window, or inside the `NoEntryMinutesBeforeFlat` window; while a position is open; or when the session's attempt is used (§5).
8. **Entry (primary `CloseBeyond`).** Market next bar `PS24LE` at the close of the second qualifying 5-minute bar (Cat. PS-24 "Entry: market"). `exitPlan` is called in the same `CalcBar` as the entry `Send`.
9. **Entry variant `HigherLow` (Cat. PS-24 sweep axis).** After the 2-close acceptance, wait for the first confirmed 1-minute pivot low labelled `EPivotLabel.HL` that holds above `L`; buy-stop 1 tick above the high of the confirming bar (Cat. §2.2 "Higher low (HL) entry"), valid `EntryValidBars` = 2 bars, re-sent on every closed Data1 bar while pending with `proposeSize` on every pending bar. Cancel if a 5-minute close falls back below `L`.
10. **Entry variant `WickRetest` (cited variant, with `Level = PriorRthExtreme`).** After 2 closes beyond PDH + δ, a pullback to PDH ± `WickRetestTolAtr` × ATR5 (0.10) that prints a lower-wick candle (lower wick ≥ `WickFraction` 0.5 × range, close in the top `WickRetestCloseLoc` = 0.25 of the range) → buy-stop at its high + 1 tick; stop at the wick low − 1 tick, floored (`specs/video-ideas-2026-11-10-additions.md`). The wick candle is read on the 5-minute signal bars (locked, §14 item 5).
11. **Side.** `Side` (`ESide { Both, LongOnly, ShortOnly }`, default `Both`); a blocked side is skipped `side-off`.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `L − StopAtr × ATR5` (0.5), i.e. 0.5 × ATR5 back inside the broken level; widened to `optionalCostFloor(1)` ticks from the entry when shorter. `PS24LS`. | Cat. PS-24 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor (ES 14 ticks). | Ettienne 2026-12-20 |
| **Target** | Limit `PS24LT` at entry + `TargetR` × R, R = entry − stop. Catalogue sweep b ∈ {0.75, 1.5}; primary `TargetR` = 1.5 (locked, §14 item 1). Whole position, no partial. | Cat. PS-24 |
| **Break-even / trail** | None in the catalogue rule. | Cat. PS-24 |
| **Time exit** | Flat by **15:55 ET** (`GxConfig.SessionExit = ESessionExit.FlatBy`), early close RTH close − 5 min. No overnight hold. | Cat. §2.1 |
| **Attempts** | One attempt per session (the port's `m_tradedToday`), both sides together (locked, §14 item 4). | Port; Prog §7.7 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes` = Data1 minutes (`barMinutes(1)`). `GxConfig.TargetMode = ETargetMode.SingleTarget`, `FinalTargetValue` = `TargetR` × R, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.TimeStopBars = 0`, `GxConfig.NewsExitMinutes = NewsExitMinutes`. Order prefix `GxOrderPrefix = "PS24"`. | Prog §7.1; spec 07 §5 |
| **Orders** | `PS24LE` market (primary) or buy-stop (variants); `PS24LS` stop; `PS24LT` target; `PS24LX` market exits. Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Level | `OvernightExtreme`: `L` = `Session.ethLow`. `PriorRthExtreme`: `L` = `Session.priorRthLow`. |
| Signal | 2 consecutive closed 5-minute closes < `L − δ`. |
| Distance filter | `Session.rthOpen − L ≥ MinOutsideAtrShort × ATR5`. |
| V-score | Allowed when `vs` has a value and `vs ≤ 0`. |
| Entry | Market next bar `PS24SE`. `HigherLow` mirror: first confirmed 1-minute pivot high labelled `EPivotLabel.LH` below `L`, sell-stop 1 tick below the confirming bar's low. `WickRetest` mirror: 2 closes below PDL − δ, pullback to PDL ± 0.10 × ATR5 printing an upper-wick candle (close in the bottom 25%), sell-stop at its low − 1 tick, stop at the wick high + 1 tick (`specs/video-ideas-2026-11-10-additions.md`). |
| Stop | `L + StopAtrShort × ATR5`, widened upward by the cost floor. `PS24SS`. |
| Target | `PS24ST` at entry − `TargetRShort` × R. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` with the cost-floor-widened stop. No separate `portfolioArm` (it would double-arm in Portfolio Trader).
- **Skipped entries** logged at Info with reason, risk$ and binding cap; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }` (m-port-spec §`pm.family`: catalogue family). PS-24 never adds (`AddPolicy` default `Refuse`).

## 7. Session, news, holiday and roll handling
- **Window.** Entries only from 5-minute bars closing in [09:45, 11:30) ET (Cat. PS-24). No new entries after the 15:30 ET cut-off (`NoEntryMinutesBeforeFlat` 25), which the 11:30 end already precedes.
- **Flatten.** 15:55 ET, early close RTH close − 5 min.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries; `NewsExitMinutes` (default 0). The catalogue lists "the break occurs right after a news release" as a failure mode.
- **Holidays.** Early closes from `_CmeHolidays`.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day (`IsRollWindow`), replacing the port's roll-day-only `rollOn(1)`.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | enum | Fixed | Direction filter |
| `Level` | enum `EPs24Level { OvernightExtreme, PriorRthExtreme }` | OvernightExtreme | — | enum | Fixed (cited variant) | Broken level |
| `EntryMode` | enum `EPs24Entry { CloseBeyond, HigherLow, WickRetest }` | CloseBeyond | — | enum | Sweep axis | Entry trigger |
| `ClosesNeeded` | int | 2 | closes | ≥ 1 | Fixed | Consecutive 5m closes beyond level ± δ |
| `DeltaMinTicks` / `DeltaMinTicksShort` | int | 2 | ticks | ≥ 0 | Fixed (Cat. §2.1) | δ floor |
| `DeltaAtr` / `DeltaAtrShort` | double | 0.10 | × ATR5 | ≥ 0 | Fixed (Cat. §2.1) | δ ATR term |
| `MinOutsideAtr` / `MinOutsideAtrShort` | double | 0.5 | × ATR5 | ≥ 0 | Fixed | Level distance from the RTH open |
| `StopAtr` / `StopAtrShort` | double | 0.5 | × ATR5 | > 0 | Fixed | Stop back inside the level |
| `TargetR` / `TargetRShort` | double | 1.5 (locked) | × R | > 0 | Sweep axis {0.75, 1.5} | Target multiple |
| `EntryValidBars` | int | 2 | bars | ≥ 1 | Fixed | Life of variant stop entries |
| `WickRetestTolAtr` | double | 0.10 | × ATR5 | ≥ 0 | Fixed | Pullback tolerance to the level |
| `WickFraction` | double | 0.5 | fraction of range | 0–1 | Fixed | Wick length test |
| `WickRetestCloseLoc` | double | 0.25 | fraction of range | 0–1 | Fixed | Close location in the wick candle |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                                   // default Both
public enum EPs24Level { OvernightExtreme, PriorRthExtreme }                       // default OvernightExtreme
public enum EPs24Entry { CloseBeyond, HigherLow, WickRetest }                     // default CloseBeyond
```

Registered sweep = entry ∈ {CloseBeyond, HigherLow} × b ∈ {0.75, 1.5} → 4 cells (Cat. PS-24). The cited `PriorRthExtreme` level is the catalogue's comparison test, not a primary.

### 8.2 Long / Short input pairs
Every numeric input that shapes an entry, stop or target is a Long/Short pair with equal defaults (Prog §7.9 item 12; Batch 2 locked the same, Ettienne 2026-12-26): `DeltaMinTicks`, `DeltaAtr`, `MinOutsideAtr`, `StopAtr`, `TargetR`.

## 9. Logging
Prog §8, prefix `PS-24`. Per-line append through the base trace.
- `PS-24 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `Level`, `EntryMode`.
- `PS-24 LEVEL day() onHigh() onLow() priorRthHigh() priorRthLow() rthOpen() atr5()` once per session at 09:45.
- `PS-24 SIGNAL side() level() closes() close() delta()` on acceptance; `journalArm` / `logSignal("PS-24", …)` for every accepted setup, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `level-too-close`, `vscore`, `vscore-unknown`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `expired`, `warmup`. Detail carries the values, risk$ and cap/rule when known.
- `PS-24 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Gates.** G0-a on every result; G0-d for ONH/ONL (Cat. §5.1 `_Test4`). Verify ETH bars (E5).
- **Windows.** W-M (Prog §5.2): development to 31 Dec 2022, validation 2023–2024, holdout from 2025-01-01 unseen.
- **Test (Cat. PS-24).** K-FL (fake ON extremes), plus the same rule at the prior RTH high. **Kill:** ON ≤ RTH-extreme version.
- **Off-MC tests** (new `tests/Ps24Tests`, `gen.sh` copying the sandbox file into `Generated/` as `tests/Ps25Tests`): 2 consecutive closes, reset on a non-qualifying close; δ formula; distance filter; V-score unknown/opposed; window edges 09:45 and 11:30; stop and target; short mirror; one attempt per session; no-cost-row Warning once; `PortfolioFamily` = PS.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + 5-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-24 kill: ON ≤ RTH-extreme version. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_24_OvernightBreak.Strategy.CS` in place (§14 item 6); keep `[IOGMode(IOGMode.Disabled)]`.
- [ ] Closed 5-minute signal bars through `HtfClosedBar(2, …)`; `mkt.BarMinutes` = `barMinutes(1)`.
- [ ] Level, window, 2 consecutive closes, δ, distance filter, V-score filter, gates (§4).
- [ ] Market entry (primary); HL and WickRetest variants behind `EntryMode`.
- [ ] Stop 0.5 × ATR5 back inside, `optionalCostFloor(1)`; target `TargetR` × R through GX; flat by 15:55 ET.
- [ ] `Side` input; Long/Short pairs (§8.2); `PortfolioFamily` = `"PS"`.
- [ ] Keep `SizerBatch2` requirements; add a dedicated PS-24 block to `tests/SandboxCompile/Program.cs`.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Trigger: 2 consecutive closed 5-minute closes beyond the overnight high (short: low) + δ between 09:45 and 11:30 ET, the extreme ≥ 0.5 × ATR5 outside the RTH open, V-score not opposed. Entry: market next bar. Stop: 0.5 × ATR5 back inside the extreme, cost-floored. Target: `TargetR` × R (primary 1.5). Flat by 15:55 ET.

## 14. Locked decisions (Ettienne, 2026-12-27)
0 open questions remain. Ettienne approved all six recommended defaults on 2026-12-27 ("Yes, the above looks good").
1. **Target multiple — locked: primary 1.5 R.** Primary `TargetR` = 1.5; 0.75 is the other sweep cell (sweep {0.75, 1.5}). (§5, §8.1.)
2. **δ — locked: catalogue δ.** δ = max(2 ticks, 0.10 × ATR5) (Cat. §2.1), not the port's fixed 1 tick. (§4 step 4.)
3. **ATR5 — locked: simple mean.** ATR5 is the port's simple mean of the last 14 closed 5-minute true ranges, not Wilder ATR(14). (§3 ATR5 bullet, current-code table.)
4. **Attempts — locked: one per session.** One attempt per session, both sides together (port). (§5.)
5. **WickRetest bars — locked: 5-minute.** The `WickRetest` wick candle is read on the 5-minute signal bars; 1-minute only as a later sensitivity. (§4 step 10.)
6. **File — locked: rebuild in place.** Rebuild `sandbox/_PS_24_OvernightBreak.Strategy.CS` in place, keeping the file and class name. (Current code.)

## 15. Sources
Cat. PS-24 (§3.1), §2.1–2.3, §5.1; `specs/video-ideas-2026-11-10-additions.md` (SMB setup 3); `docs/engines-manual.md` §3.14; `specs/strategies/00-programme-overview.md` rev 1.24 §3–§8; `specs/m-port-spec.md`; code on `origin/main` @ `69fc5b1`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Window 09:45–11:30 | §4 step 2; §7 |
| ON extreme ≥ 0.5 × ATR5 outside RTH open | §4 step 5 |
| V-score not opposed | §4 step 6; §5a |
| 2 closes beyond ON extreme + δ | §4 steps 3–4 |
| Market entry; first 1m HL variant | §4 steps 8–9 |
| Stop 0.5 × ATR5 back inside, floored | §5 |
| Target b sweep | §5; §8.1; §14 item 1 |
| K-FL and prior-RTH-high comparison; kill | §10; §11 |
| Cited `PriorRthExtreme` / `WickRetest` variant | §4 steps 1, 10; §5a; §8.1 |
