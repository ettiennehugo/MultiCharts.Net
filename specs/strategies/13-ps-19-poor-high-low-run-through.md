# PS-19 · Poor high/low run-through — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `PoorFractionLong` / `PoorFractionShort` 0.5 (the `IsPoorHigh` / `IsPoorLow` fraction). No 0–100 values and no /100 formulas. `DeltaAtrLong` / `DeltaAtrShort` and `StopAtrLong` / `StopAtrShort` are ATR multiples, and `TargetRLong` / `TargetRShort` is an R multiple, not percentages.

**Rev 1.2, Sunday 27 Dec 2026 (CT).** Rev 1.2 folds in Coder's read-only technical review of Draft PR #253 (`2a906a2`), checked against the live code on `cursor/batch4-specs` @ `16bfc05`: blocker B1, important gap I6, nits N2, N3, N4 and N6, and Coder's verification note on the host exit orders. **B1:** dropping PS-19's `Gate` input, `hostGate(bool)` and `entryCutoff()` lowers the `SandboxCompile` gate-host count, so the PS-19 PR lowers `:203` "gate hosts found" from `>= 83` to `>= 82`, with an explanatory comment (§12). **I6:** `LevelMode` gains `NonPoorOnly` (prior RTH high/low only when it is **not** poor), alongside the default `PoorOnly` and `AnyPriorExtreme`, so the catalogue's "normal prior-day highs" (K-FL) control runs without including poor extremes (§8.1, §10). **N2:** GX places the final target from `plannedEntry` in both units (`_GenericExit.Strategy.CS:861`), so `Points` and `RMultiple` give the same target whenever the entry and stop match, and the `RMultiple` value is the plain multiple. **N3:** `exitPlan` receives the qualifying 5-minute close `c` as the planned entry; the port passes the Data1 close (`sandbox/_PS_19_PoorHighRun.Strategy.CS:261`). **N4:** `PoorFractionLong` / `PoorFractionShort` range is `(0, 1]`, because 0 would mark every extreme poor. **N6:** `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopMinutes = 0` and `GxConfig.MaxHoldDays = 0` are set explicitly. The seven items Ettienne locked on 2026-12-27 stay locked; **0 open questions.** Docs only.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all seven §14 items with Ettienne's approval of 2026-12-27 ("Looks good"), which also confirmed the Batch 4 scope (A2-12, PS-19, DV-23, build-order rows 12–14): catalogue δ = max(2 ticks, 0.10 × ATR5); primary target 1.0 R with the sweep {0.75, 1, 1.5}; simple-mean ATR5; the window tested on the 5-minute close time, inclusive of 14:30; a gate-blocked first qualifying close still uses the day's signal; rebuild `sandbox/_PS_19_PoorHighRun.Strategy.CS` in place; `LevelMode = AnyPriorExtreme` control input, default `PoorOnly`. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Awaiting Coder's technical review on Draft PR #253. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 4 spec for PS-19 (build-order row 13 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `21621c5` (after PR #252 merged the Batch 3 specs): `specs/trading-idea-catalogue.md` (PS-19, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.29, `specs/strategies/09-ps-24-overnight-break-and-go.md` rev 1.3 (format; same break-and-go shape), `docs/engines-manual.md` §3.25 (example 22), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3 review lessons (Coder's B1–B6, I1–I12, nits 1–10, and the conditional-pass re-check R1 / R2) are built in. Rules the sources did not settle were marked **PROPOSED** and listed in §14; Rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A poor (flat, unfinished) high has resting buy stops above it. Once price trades through, those stops fill and add momentum. The *break*, not the magnet, is the edge (Cat. PS-19, "Why it might work").
- **Source.** Keller B1 card 3.5 (poor extreme = repair candidate), re-cast by the catalogue author as a run-through trade (Cat. PS-19).
- **Evidence.** **B (0) as a magnet** (Perfiltrade: poor highs revisited 11.9% vs 12.9% for controls). Telonics: real levels are run through more often than fakes. **H** for the run-through trade. Lit: Indep + Author (Cat. PS-19).
- **Question this host answers:** does the run-through of a prior-session poor high/low beat the same rule at normal prior-day highs of matched distance (Cat. PS-19 Test · Kill)?
- **Frequency (est.):** 2–5 per month (Cat. PS-19). **Fails when:** the run-through is a single tick and reverses (stop hunt).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5m (Cat. PS-19). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout (as the sandbox port).** Data1 = @ES 1-minute, Data2 = @ES 5-minute (same symbol, 24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream` for `ThreeCap` (§6). Signal bars are the closed 5-minute Data2 bars. The port detects a new closed Data2 bar with `takeNative()` (`BarsOfData(2).Status == EBarState.Close` and a new `CurrentBar`); the rebuild may read the same closed bar with `HtfClosedBar(2, ago, …)` (`_CustomSignal.Strategy.CS:4037`), as spec 09 does.
- **Signal stream `ds`.** `ds = 2`. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)` (`barMinutes(int ds)` is a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`, not a base-class member).
- **Data.** 1m · W-M; skip the first session after a splice (Cat. PS-19).

## Current code on `main` (checked on `origin/main` @ `21621c5`)
`sandbox/_PS_19_PoorHighRun.Strategy.CS` (class `_PS_19_PoorHighRun`, base `_VolumeProfileFuturesBase`, 311 lines) is the 2026-11-15 port of engines-manual example 22 with later shared fixes (#159 sizer, the flat-by entry cut-off, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it only in `SizerBatch2`, `:488`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Level | Prior RTH profile high when `IsPoorHigh(prior)`; low when `IsPoorLow(prior)` | same (`PriorRthProfile()`, skipped when `prior.crossesRoll`) |
| Poor test | `IsPoorHigh(e, fraction, minRows)` defaults 0.5 / 2, exposed as inputs | defaults (not exposed) |
| Window | 5-minute bar close time in [09:45, 14:30] ET (locked, §14 item 4) | Data1 `tod` in [`Cfg.from` 09:45, `Cfg.to` 14:30] |
| Signal | First closed 5m close ≥ level + δ (long) | first qualifying close, `m_done = true` |
| δ | max(2 ticks, 0.10 × ATR5) (locked, §14 item 1) | `deltaTicks = 2` |
| Entry | Market next bar | `PS19LE` / `PS19SE` through `hostGate(bool)` |
| Stop | 0.5 × ATR5 back inside the level, cost-floored | `lvl − side × 0.5 × atr`, widened by `optionalCostFloor(1)` |
| ATR5 | Simple mean of the last 14 closed 5-minute true ranges (locked, §14 item 3) | `averageTrueRange(BarsOfData(2), 14)` (simple mean, `_CustomSignal.Strategy.CS:6865–6876`) |
| Target | b × R, primary 1.0 (locked, §14 item 2); sweep {0.75, 1, 1.5} | `Cfg.targetR = 1.0` |
| Exits | Embedded `_GenericExit` | GX already used (`takeGx`, `exitBar()`, `ESessionExit.FlatBy`) |
| Attempts | One trade per day, both sides together | `m_done` |
| Side | Long and short, `Side` input | long and short, no `Side` input |
| Inputs | Typed nested enums; no `Gate` / `ExitMode` preset inputs | `Gate` (`EEntryGate`), `ExitMode` (`EGxPreset`), `Cfg` class |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); prior profile across a splice skipped | `rollOn(1)`; `prior.crossesRoll` |
| PortfolioFamily | `"PS"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 6)
- Keep the file and class name `sandbox/_PS_19_PoorHighRun.Strategy.CS` / `_PS_19_PoorHighRun` and rebuild it in place. No derived class depends on it.
- Replace the `hostGate(bool buy)` / `entryCutoff()` entry path with the own-entry `entryOpen()` pattern used by the Batch 3 rebuilds (§7, §12), drop the `Cfg` class in favour of native inputs, and keep the GX exits.

## 3. Engines
- **F-PROF.** `VpExtra PriorRthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:551`, last completed RTH Own profile, null unless `OwnProfileWindow == Rth`); `bool IsPoorHigh(VpExtra e, double fraction = 0.5, int minRows = 2)` and `IsPoorLow` (`_VolumeProfileBase.Strategy.CS:1125,1132`: the extreme row and at least `minRows` rows inside it each hold ≥ fraction × mean row volume). Keep `DevelopingSource = EDevelopingSource.Own` and `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and again in `StartCalc` (saved chart inputs replace `Create()` values), as the port does.
- **F-SESS.** `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey`.
- **M-MTF.** Closed 5-minute Data2 bars (§2).
- **ATR5 (locked, §14 item 3).** `averageTrueRange(BarsOfData(2), 14)`, the simple mean of the last 14 closed 5-minute true ranges, as the port and Batch 3 (spec 09 §14 item 3).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`; **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit`. `_GenericExit` is not changed.
- **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar; the signal logic runs once per new closed 5-minute Data2 bar.
1. **Level.** At the first bar of each trading day, read `prior = PriorRthProfile()`. `L` = `prior.high` when `prior` is not null, `!prior.crossesRoll` and `IsPoorHigh(prior, PoorFractionLong, PoorMinRowsLong)`; otherwise there is no long level today (skip `no-poor-high` once). A prior profile that crosses a roll splice is skipped (Cat. PS-19 "skip the first session after a splice"). **`LevelMode` (I6):** `PoorOnly` (default) requires `IsPoorHigh(...)` as above; `NonPoorOnly` (the K-FL control) takes `L` = `prior.high` only when `prior` is not null, `!prior.crossesRoll` and **not** `IsPoorHigh(prior, PoorFractionLong, PoorMinRowsLong)`; `AnyPriorExtreme` takes `prior.high` whenever `prior` is not null and `!prior.crossesRoll`. The short side (§5a) mirrors this with `IsPoorLow` and `prior.low`.
2. **Window.** The 5-minute bar's ET close time is in [09:45, 14:30] (Cat. PS-19 "during 09:45–14:30"; locked inclusive end and 5-minute close time, §14 item 4). The port tests the Data1 bar's `tod`. The 09:45 start already satisfies the shared 09:30–09:45 block.
3. **Signal.** The first closed 5-minute close ≥ `L + δ` inside the window (Cat. PS-19).
4. **δ (locked, §14 item 1).** δ = max(`DeltaMinTicksLong` × tick, `DeltaAtrLong` × ATR5) = max(2 ticks, 0.10 × ATR5), the catalogue §2.1 definition of δ. The port's fixed 2 ticks equals only the floor.
5. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day` = `tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:893`; `IsRollWindow` returns `false` when no roll window is built, `_CustomSignal.Strategy.CS:3502`), during `EventBlackout`, inside the `NewsExitMinutes` window, or inside the `NoEntryMinutesBeforeFlat` window; while a position is open; when the day's attempt is used; or when `Side` blocks the side (`side-off`). **Locked (§14 item 5):** a qualifying close that a gate blocks still uses the day's "first" signal, as the port's `m_done` does for rolls; the skip is logged with the gate's key.
6. **Entry.** Market next bar `PS19LE` (`m_le`) at the close `c` of the qualifying 5-minute bar. `exitPlan` is called in the same `CalcBar` as the entry `Send`, with the 5-minute close `c` as the planned entry (N3, Coder Batch 4 review); the port passes the Data1 close instead (`takeGx(side > 0, Bars.Close[0], …)`, `sandbox/_PS_19_PoorHighRun.Strategy.CS:261`). The attempt is consumed when the order is sent, or when the sizer returns q = 0.
7. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `L − StopAtrLong × ATR5` (0.5), i.e. 0.5 × ATR5 back below the poor high; widened to `optionalCostFloor(1)` ticks from the entry when shorter. `PS19LS`. | Cat. PS-19 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `PS19LT` at entry + `TargetRLong` × R, R = entry − stop. Catalogue sweep b ∈ {0.75, 1, 1.5}; primary 1.0 (locked, §14 item 2). Whole position. | Cat. PS-19 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off` (the default `AfterT1`, `_GenericExit.Strategy.CS:58`, with no T1 falls back to `AtTrigger` at +1 R, `:610–611`). `GxConfig.TrailMode = ETrailMode.None`. | Coder Batch 3 review B3 |
| **Time exit** | Flat by **15:55 ET** (`GxConfig.SessionExit = ESessionExit.FlatBy`), early close RTH close − 5 min. | Cat. §2.1; port |
| **Attempts** | One trade per day, both sides together (port `m_done`). | Port |
| **Pending entries** | None: the entry is a market order, so there is no pending stop-entry lifecycle. | — |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | The exit settings are `protected ExitConfig GxConfig` (`_CustomSignal.Strategy.CS:7526`). `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)` on the `ExitMarket mkt` passed to `exitPlan`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple` (the default, `_GenericExit.Strategy.CS:53`, set explicitly), `GxConfig.FinalTargetValue = TargetRLong` (short `TargetRShort`): GX measures R from the planned entry to the widened stop (`PlannedRPrice`, `_GenericExit.Strategy.CS:835`), so the value is the multiple itself. The port sets `FinalTargetUnit = Points` with `|target − entry|`. GX places the final target from `plannedEntry` in both units (`_GenericExit.Strategy.CS:861`), so `Points` with `|target − entry|` and `RMultiple` with the multiple give the same target whenever the entry and stop match; the `RMultiple` value is the plain multiple (no R × R). The rebuild uses the R multiple (N2, Coder Batch 4 review). `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (the default flat-by, 15:55 ET; as the port, `:275`), `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.NewsExitMinutes = NewsExitMinutes` (N6: the three are set explicitly so no default is relied on). Order prefix `GxOrderPrefix = "PS19"`. Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()`, with a private helper matching `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062` and `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:859,1173`: `minutesToNews()` returns `double.NaN` when `NewsExitMinutes <= 0` or no event calendar is available, otherwise `EventCalendar.MinutesTo(EEventTier.T1)`. `NaN` means no news exit (`_CustomSignal.Strategy.CS:7531–7532`), right only while `NewsExitMinutes` is 0; an unconditional `double.NaN` would make `NewsExitMinutes` (0–120) a no-op. `exitBar()` runs on every closed Data1 bar before any entry decision. A fill that gaps past the final target: GX skips the target and turns the trail on (`_GenericExit.Strategy.CS:862–866`); with `TrailMode = None` the position is then managed by the stop and the 15:55 flat-by; log such a close with GX's reason. | Prog §7.1; Coder Batch 3 review B2, B3, nit 7; re-check R2 |
| **Orders** | Entry: `PS19LE` (`m_le`) / `PS19SE` (`m_se`), market next bar. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7568`): `PS19LS` / `PS19SS` stop, `PS19LT` / `PS19ST` target, `PS19LX` / `PS19SX` market exits. The host creates no exit orders; the port's unused own `PS19LX` / `PS19SX` / stop / limit exit orders are dropped, to avoid the `LX` / `LS` / `LT` name clashes with GX's orders (Coder Batch 4 verification). Every entry order is `Contracts.UserSpecified` and its `Send` carries the quantity (`tests/SandboxCompile/Program.cs:609–621`). Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Level | `L` = `prior.low` when `prior` is not null, `!prior.crossesRoll` and `IsPoorLow(prior, PoorFractionShort, PoorMinRowsShort)`. |
| Signal | First closed 5-minute close ≤ `L − δ` in the window, δ = max(`DeltaMinTicksShort` × tick, `DeltaAtrShort` × ATR5). |
| Entry | Market next bar `PS19SE` (`m_se`). |
| Stop | `L + StopAtrShort × ATR5`, widened upward by the cost floor. `PS19SS`. |
| Target | `PS19ST` at entry − `TargetRShort` × R. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`. No separate `portfolioArm`.
- **Skipped entries** logged at Info with reason, risk$ and binding cap; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-19 never adds.

## 7. Session, news, holiday and roll handling
- **Window.** 5-minute bars closing in [09:45, 14:30] ET (§4 step 2). No new entries after the 15:30 ET cut-off (`NoEntryMinutesBeforeFlat` 25). The rebuild uses the own-entry pattern `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and sends every entry through `(entryOpen() ? m_x : null)?.Send(`, replacing the port's `hostGate(bool)` / `entryCutoff()` path (§12).
- **Flatten.** 15:55 ET, early close RTH close − 5 min. On an early close before 14:30 the cut-off and flat-by apply first.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries; `NewsExitMinutes` (default 0 = off) as §5.
- **Holidays.** Early closes from `_CmeHolidays`.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), replacing the port's roll-day-only `rollOn(1)`; a prior profile across a splice gives no level (§4 step 1).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `LevelMode` | enum `EPs19Level { PoorOnly, AnyPriorExtreme, NonPoorOnly }` | PoorOnly | — | PoorOnly, AnyPriorExtreme, NonPoorOnly | Control (locked, §14 item 7) | `PoorOnly`: the prior RTH high/low only when it is poor. `NonPoorOnly`: the prior RTH high/low only when it is **not** poor, the catalogue's "normal prior-day highs" (K-FL) control (I6, Coder Batch 4 review). `AnyPriorExtreme`: the prior RTH high/low whether or not it is poor (includes poor extremes, so it is not the K-FL control by itself) |
| `PoorFractionLong` / `PoorFractionShort` | double | 0.5 | fraction of mean row volume | (0, 1] (N4: 0 would mark every extreme poor) | Fixed (`IsPoorHigh` default) | Poor-extreme test |
| `PoorMinRowsLong` / `PoorMinRowsShort` | int | 2 | rows | ≥ 1 | Fixed (`IsPoorHigh` default) | Rows inside the extreme |
| `DeltaMinTicksLong` / `DeltaMinTicksShort` | int | 2 | ticks | ≥ 0 | Fixed (Cat. §2.1) | δ floor |
| `DeltaAtrLong` / `DeltaAtrShort` | double | 0.10 (locked) | × ATR5 | ≥ 0 | Fixed (Cat. §2.1) | δ ATR term; 0 gives the port's fixed 2 ticks |
| `StopAtrLong` / `StopAtrShort` | double | 0.5 | × ATR5 | > 0 | Fixed | Stop back inside the level |
| `TargetRLong` / `TargetRShort` | double | 1.0 (locked) | × R | > 0 | Sweep axis {0.75, 1, 1.5} | Target multiple |
| `WindowStartHHMM` | int | 0945 | ET HHMM | valid HHMM, 0930 ≤ value < 1430 | Fixed (Cat. PS-19) | Window start |
| `WindowEndHHMM` | int | 1430 | ET HHMM | valid HHMM, 0945 < value ≤ 1530 | Fixed (Cat. PS-19) | Window end (inclusive) |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
public enum EPs19Level { PoorOnly, AnyPriorExtreme, NonPoorOnly }   // default PoorOnly (locked control input); NonPoorOnly = K-FL control (I6)
```

Registered sweep = b ∈ {0.75, 1, 1.5} → 3 cells (Cat. PS-19).

### 8.2 Long / Short input pairs
Every numeric input that shapes a level, entry, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12; naming as `PS-25:552–559` and `PS-02:667–706`): `PoorFractionLong` / `PoorFractionShort`, `PoorMinRowsLong` / `PoorMinRowsShort`, `DeltaMinTicksLong` / `DeltaMinTicksShort`, `DeltaAtrLong` / `DeltaAtrShort`, `StopAtrLong` / `StopAtrShort`, `TargetRLong` / `TargetRShort`. The enum inputs (`Side`, `LevelMode`), the HHMM window inputs and the session inputs are shared by both sides.

## 9. Logging
Prog §8, prefix `PS-19`. Per-line append through the base trace.
- `PS-19 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `LevelMode`, `Side`.
- `PS-19 LEVEL day() priorHigh() priorLow() poorHigh() poorLow() crossesRoll() atr5()` once per session.
- `PS-19 SIGNAL side() level() close() delta()`; `journalArm` / `logSignal("PS-19", …)` for every qualifying signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `no-poor-high`, `no-poor-low`, `prior-crosses-roll`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `warmup`.
- `PS-19 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Gates.** G0-d for prior-session extremes where applicable (Cat. §5.1).
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-19).** K-FL (normal highs of matched distance): compare `LevelMode = PoorOnly` with `LevelMode = NonPoorOnly`, which trades the same rule only at prior-day highs/lows that are not poor (I6). `AnyPriorExtreme` mixes poor and normal extremes and is reported only as a reference. **Kill:** no lift over normal prior-day highs.
- **Off-MC tests** (new `tests/Ps19Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _Ps19Rules` outside `#if !PS19_OFFMC` and the strategy class inside it (`PS-25:525`); `tests/Ps19Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: poor-level selection and splice skip; `LevelMode` `PoorOnly` / `NonPoorOnly` / `AnyPriorExtreme` level selection; δ formula; first qualifying close only; window edges 09:45 and 14:30 on the 5-minute close time; stop and target; short mirror; one trade per day; gate-blocked first signal. The `PortfolioFamily` = PS and no-cost-row Warning-once checks are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + 5-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-19 kill: no lift over normal prior-day highs. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_19_PoorHighRun.Strategy.CS` in place (§14 item 6); keep `[IOGMode(IOGMode.Disabled)]`; drop `Cfg`, `Gate` and `ExitMode`.
- [ ] Prior-session poor high/low level (§4 step 1); window on the 5-minute close time; first qualifying close; δ; gates.
- [ ] Market entry `PS19LE` / `PS19SE`; `exitPlan` with the 5-minute close `c` as the planned entry (N3); stop 0.5 × ATR5 back inside, `optionalCostFloor(1)`; target through GX with `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple`, `GxConfig.FinalTargetValue = TargetRLong` / `TargetRShort`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()` and `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; flat by 15:55 ET; `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0` set explicitly (N6); `LevelMode` with `PoorOnly`, `AnyPriorExtreme` and `NonPoorOnly` (I6).
- [ ] `Side` (nested `ESide`); Long/Short pairs named `XLong` / `XShort`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep `SizerBatch2` requirements (`tests/SandboxCompile/Program.cs`): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); the DVP `Verbose` line before `base.StartCalc()` (`:389`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). `McStubs` needs no additions.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. PS-19 then moves from `cutHosts` to `cutOwn` (`:340–380`): `cutOwn` rises by 1 and `cutHosts` falls by 1; both checks are `>=` (`cutHosts >= 70 && cutOwn >= 35`; about 77 and 37 on `main` today), so neither fails: after Batch 3 and A2-12 the expected move is `cutHosts` / `cutOwn` 77 / 37 → 76 / 38.
- [ ] `SandboxCompile` gate counts in the PS-19 PR (after the A2-12 PR) (B1, Coder Batch 4 review). Dropping PS-19's `Gate` input, `hostGate(bool buy)` and `entryCutoff()` removes PS-19 from the gate-host counts: `:203` "gate hosts found" falls from 83 to 82, so the PS-19 PR lowers that check from `>= 83` to `>= 82`, with a comment naming PS-19 (full-spec rebuild, own-entry `entryOpen()` pattern, no `Gate` input). `:232` "gate hosts wired" (`>= 89`, 90 today) and `:1315` (`gateHosts >= 89`, 90 today; `cutHosts >= 76`, 77 today) each fall by 1 in the PS-19 PR and still pass; they are lowered in the DV-23 PR (spec 14 §12), which is the second of the two hosts to drop them; if the build order changes, the PR that takes a count below its threshold lowers that threshold. Batch 3 (PS-24, PS-07, PS-08) does not have these members and does not shift these counts.
- [ ] `SandboxCompile` counts in the PS-19 PR (after the A2-12 PR). PS-19 already selects `ESessionExit.FlatBy` and calls `exitBar()`, so `:981` `flatBy` and `:982` `gx` are **unchanged** (137 after Batch 3 and A2-12). `:444` `books` unchanged (no `sandboxBook()`). `:1350` unchanged (nested `ESide`).
- [ ] Add a dedicated PS-19 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `FinalTargetUnit`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Level: prior RTH poor high (short: poor low). Signal: the first closed 5-minute close ≥ δ beyond it (short: ≤), 09:45–14:30 ET. Entry: market next bar. Stop: 0.5 × ATR5 back inside the level, cost-floored. Target: `TargetRLong` × R (primary 1.0). Flat by 15:55 ET. One trade per day.

## 14. Locked decisions (Ettienne, 2026-12-27)
0 open questions remain. Ettienne approved all seven recommended defaults on 2026-12-27 ("Looks good"), and confirmed the Batch 4 scope.
1. **δ — locked: catalogue δ.** δ = max(2 ticks, 0.10 × ATR5) (Cat. §2.1), as Batch 3 locked for PS-24; not the port's fixed 2 ticks. (§4 step 4.)
2. **Primary target — locked: 1.0 R.** Primary `TargetRLong` / `TargetRShort` = 1.0 (port and manual example 22), sweep {0.75, 1, 1.5}. (§5, §8.1.)
3. **ATR5 — locked: simple mean.** The port's simple mean of the last 14 closed 5-minute true ranges (`averageTrueRange`), as Batch 3 locked for PS-24. (§3.)
4. **Window — locked: 5-minute close time, inclusive of 14:30.** Test the 5-minute bar's close time, inclusive of 14:30 (catalogue "during 09:45–14:30"), not the port's Data1 `tod`. (§4 step 2.)
5. **Gate-blocked first signal — locked: uses the day.** The first qualifying close uses the day's signal even when a gate blocks it (port behaviour for rolls). (§4 step 5.)
6. **File — locked: rebuild in place.** Rebuild `sandbox/_PS_19_PoorHighRun.Strategy.CS` in place, keeping the file and class name. (Current code.)
7. **Control input — locked: `LevelMode`.** Add `LevelMode = AnyPriorExtreme` so the catalogue's control (normal prior-day highs) runs on the same code; default `PoorOnly`. (§8.1, §10.) **Rev 1.2 (I6):** `LevelMode` also has `NonPoorOnly`, the prior RTH high/low only when it is not poor; the K-FL control is `NonPoorOnly`, because `AnyPriorExtreme` still includes poor extremes.

## 15. Sources
Cat. PS-19, §2.1–2.3; `docs/engines-manual.md` §3.25 (example 22); `specs/strategies/00-programme-overview.md` rev 1.29 §3–§8; `specs/strategies/09-ps-24-overnight-break-and-go.md` rev 1.3; `specs/m-port-spec.md`; code on `origin/main` @ `21621c5`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Prior-session poor high (`IsPoorHigh`) | §3; §4 step 1 |
| First 5m close ≥ δ above it, 09:45–14:30 | §4 steps 2–4 |
| Market next bar | §4 step 6 |
| Stop 0.5 × ATR5 back below, floored | §5 |
| Target b sweep | §5; §8.1; §14 item 2 |
| K-FL normal highs; kill | §8.1 `LevelMode`; §10; §11; §14 item 7 |
| GX `FinalTargetUnit`, order names, `SandboxCompile` counts | §5; §12 |
