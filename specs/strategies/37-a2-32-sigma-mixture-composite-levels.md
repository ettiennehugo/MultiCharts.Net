# A2-32 · Volatility-normalised (σ-space) mixture composite levels — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `StopAtrLong` / `StopAtrShort` (0.3) are ATR14(30m) multiples and `MinTargetRLong` / `MinTargetRShort` (1.2) are R multiples; none of them is a percentage. The component edge `z_k ± 1σ_k` is one component standard deviation in σ-space, not a percentage.

**Rev 1.0 (draft), Monday 28 Dec 2026 (CT).** First Batch 12 spec for A2-32 (build-order row 37 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after A2-30), written for Coder's technical review and Ettienne's §14 decisions. The Batch 12 scope (A2-30, A2-32, PS-12, rows 36–38) follows Ettienne's "273 is merged, continue with the next batch" of 2026-12-28; its scope confirmation is pending. Checked against `origin/main` @ `e676ead` (PR #273 merged the locked Batch 11 specs, overview rev 1.57): `specs/trading-idea-catalogue.md` (A2-32; §2.3 controls and the A2 generic kill), `specs/strategies/00-programme-overview.md` rev 1.57, `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md` (structure, citation style, `SandboxCompile` checklist), `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-32 port review) and `recheck-vs-stack.md`, `results/sandbox/slot-results.csv` (A2-32 native run), and the live code (`_ProfileStats.Function.CS`, `_Gate0.Function.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_A2_32_SigmaMixture.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–11 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → `exitBar()` → unfilled-entry disarm → setup, with the unfilled-entry disarm before any early return, `sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`; multi-bar state reset at the day change and in `StartCalc`; `DailyConfig.dataStream` stated explicitly; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `GxInvalidate` cleared when flat; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). A2-32 enters at market, so no resting-stop `trigger-passed` guard applies. Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Tick-space composites are biased toward quiet days; normalising each session's profile to σ-space before pooling gives levels that scale with volatility (Keller B2 Ch 10.5, Heresy 7; mixture fit Ch 10.4, as cited in Cat. A2-32).
- **Source.** PS (profile structure) · Analyst 2 Rev 6 · Keller B2 Ch 10.5 and 10.4 (Cat. A2-32).
- **Evidence.** **D (method) · H (trade)** · original A2 grade: B (method) / C (trade) (Cat. A2-32).
- **Question this host answers:** do σ-space component levels beat the tick-space 20-day composite POC/VA levels under the identical acceptance-breakout rule? **Kill:** σ-levels do not beat tick levels on the level study, or strategy lift < 0.05 R over the control (Cat. A2-32).
- **Frequency (est.):** 2–4 per month (author estimate, Cat. A2-32).
- **Sweep (Cat. A2-32):** the pre-registered ranges in A2's specification (M2/M3; ≤ 30 configs; W-T ≤ 4). This spec registers only the fixed defaults below.
- **Gate (v2):** the A2-33 verdict for its level type must be positive before the strategy is judged (Cat. A2-32). This gates the §10 performance read, not the build.

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 20-session σ-space composite, 15-minute acceptance (Cat. A2-32). ES first; NQ as replication.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data2**, so the research chart sets `AdvDataStream = 2` (the input default stays 0 = not set, Prog §7.8.1). The port uses Data1 only (header `:42`). **PROPOSED – owner to confirm (§14 item 5):** 15-minute closes and 30-minute ATR bars are built from closed Data1 bars, no intraday Data2 is added, and the daily series is Data2: `NeedsDaily = false` (no rule reads M-DAILY; `ThreeCap` reads the daily series through `AdvDataStream`), or `NeedsDaily = true` with `DailyConfig.dataStream = 2` if a daily value is logged. The port has no `logMissingData(` call, so `d2Hosts` is unchanged (§12).
- **Signal stream.** 15-minute closes from Data1: the Data1 bar whose ET close minute is divisible by 15 (port `:229`, pinned by `tests/SandboxCompile/Program.cs:309` `Minute % 15 != 0`). GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). The port gates on `IsRth()` (`:227`). A 15-minute bar counts only when its ET close is strictly after 09:30 and at or before the RTH value end and its start is at or after 09:30.
- **Data.** 1m · W-M; multi-session statistics reset at roll splices (A2-39): the 20-session window must lie inside one contract (Cat. A2-32).

## Current code on `main` (checked on `origin/main` @ `e676ead`)
`sandbox/_A2_32_SigmaMixture.Strategy.CS` (class `_A2_32_SigmaMixture`, base `_VolumeProfileFuturesBase`, 341 lines) is a 2026-11-15 sandbox port with later shared fixes (#144 break fix; T-SR2 sizer q; the flat-by cut-off). It is **not** a full-spec build. Educator review status: **bug** (`batch-00.md`); the never-enters defect is fixed in #144 (`recheck-vs-stack.md`). No file derives from it or names the class outside its own file and the `tests/SandboxCompile/Program.cs` lists (`SizerBatch3`, `:505`; pin `:308–309`). Native run (`results/sandbox/slot-results.csv`, `_Test26`, @ES 2023-01-02 to 2024-12-31, PR #152): 105 trades, net 1605, PF 1.056.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Levels | σ-space 20-session mixture from `_GmmProfileTracker`; component **edges** `priorVwap + (mu_k ± sd_k) × sigmaHat` (§14 item 1) | `LastSigma.levels`, the component **centres** `priorVwap + z_k × sigmaHat` (`:230–231`; header `:15` says the edge is not a separate field) |
| Acceptance | 2 consecutive RTH 15-minute closes beyond a component edge, after 10:00 ET (§14 item 2) | 2 consecutive 15-minute closes beyond the nearest centre frozen before the run (`:240–246`), after 10:00 (`:228`) |
| Entry | Market at the second close, filling at the next 15-minute open | market `A232LE` / `A232SE` through `hostGate` (`:270`) |
| Stop | Back inside the broken edge by `StopAtrLong` (0.3) × ATR(14, 30m), widened to the cost floor (§14 item 3) | opposite nearest centre − 1 tick (`:251–253`), floor from `optionalCostFloor(1)` on the bar (`:254`) |
| Target | Next component centre in the trade direction, ≥ `MinTargetRLong` (1.2) × risk, else skip; single target (§14 item 4) | next centre, ≥ 1.2 R (`:256–259`); GX `ScaleOutThenRunner` with T1 at the next centre and a runner to the centre beyond, `BreakEven = AfterT1` (`:279–283`) |
| Exit | Flat-by 15:55 ET | `ESessionExit.FlatBy`, `FlatByHHMM = -1` (`:285–286`), plus host backstop `A232FLX` / `A232FSX` (`:191–192`, `:212–216`) |
| Short side | Mirror, `Side` default `Both` | both sides |
| Rolls | Window inside one contract (tracker returns `insufficient window`); no entry on a roll-window day | `rollOn(1)` passed to `OnSessionClose` (`:224`) |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `hostGate` / `entryCutoff()` (`:301–313`) |
| PortfolioFamily | `"A2"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 9)
- Keep the file and class name `sandbox/_A2_32_SigmaMixture.Strategy.CS` / `_A2_32_SigmaMixture` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern; drop `Gate` (`EEntryGate`, `entryGateNeeds`, `:168`, `:197`), `ExitMode` (`EGxPreset`, `honorExit()`, `:169`, `:320`), `RestingEntry` / `sandboxBook()` (`:207`, `:324–339`, empty resend branches) and the host backstop exits `m_lxFlat` / `m_sxFlat` (`:160`, `:191–192`, `:212–216`; GX `FlatBy` covers the flatten).
- Update the pin `tests/SandboxCompile/Program.cs:309` in the same PR, naming A2-32: it requires `ETargetMode.ScaleOutThenRunner`, which the recommended single target (§14 item 4) replaces; keep `m_le.Send(m_q)` inside the `entryOpen()` send, `exitPlan(…, m_q, mkt` and `Minute % 15 != 0`.

## 3. Engines
- **σ-space mixture (`_GmmProfileTracker`, `_ProfileStats.Function.CS:928`).** `ProfileStats.enabled = true` (port `:187`). At each day's RTH value end (`Session.rthComplete` first true, `_VolumeProfileFuturesBase.Strategy.CS:395`, `:479`), feed the day's RTH bars: `m_gmm.OnSessionClose(day, SessionBars(day, true), rollOn(1))` then `m_gmm.Levels()` (port `:220–226`). `LastSigma` (`_ProfileStats.Function.CS:945`) is a `SigmaMixtureResult` (`_ProfileStats.Function.CS:172–182`): `ok`, `reason`, `mix` (z-space `ProfileMixtureResult` with `mu`, `sd`, `pi`, `_ProfileStats.Function.CS:119–125`), `priorVwap`, `sigmaHat`, `levels` (centres `priorVwap + z_k × sigmaHat`, `_ProfileStats.Function.CS:845`). Defaults: 20 sessions, EWMA span 10, ≥ 60 bars, K ≤ 4, bin 0.05 (`_ProfileStats.Function.CS:720–721`). A window with a roll or a different contract, or fewer than 20 sessions, gives `ok = false`, `reason = "insufficient window"` (`_ProfileStats.Function.CS:822–825`). The tracker is created in `StartCalc` (port `:200`) and recreated there on a recalc, so its session history starts clean.
- **Component edges (strategy-local, §14 item 1).** For component k, `centre_k = priorVwap + mix.mu[k] × sigmaHat` and `edge_k± = priorVwap + (mix.mu[k] ± mix.sd[k]) × sigmaHat`, rounded to the tick (edges away from the centre). `mix.sd` is in z units, so multiplying by `sigmaHat` gives price.
- **15-minute and 30-minute bars.** Built from closed Data1 bars on ET close times; complete bars only.
- **30-minute ATR (stop).** ATR(14, 30m): simple mean of the true ranges of the last 14 complete RTH 30-minute bars, NaN until 14 exist.
- **M-DAILY (ADV20).** `ThreeCap` reads ADV20 from the daily series Data2 (`AdvDataStream = 2`). `NeedsDaily = false` unless a daily value is logged (§2).
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION is not used.

## 4. Entry rules (long shown, upside break; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517`).** (0) Day reset (step 1). (1) Feed the tracker at the RTH value end; update the 15-minute and 30-minute builders. (2) Set `GxMinutesToNews = minutesToNews()`; if flat, set `GxInvalidate = false`; run `exitBar()`. (3) Unfilled-entry disarm: a market entry sent on the previous bar that did not fill → `exitDisarm()` when `GxArmed` while flat, logged `unfilled` — **before** any early return. (4) 15-minute close detection (Data1 ET close minute divisible by 15). (5) Setup and entry.

1. **Day reset.** On the first Data1 bar of a new Globex date, clear the acceptance counts, the frozen edges, the 15-minute builder state and the day's attempt flag; reset the fed flag. `StartCalc` clears the same state and recreates the tracker.
2. **Levels for today.** Today's levels are those computed at the prior RTH session's close (`LastSigma`). `LastSigma == null || !ok` → `warmup` (or `insufficient-window`, Info once per day). Compute centres and edges (§3).
3. **Acceptance (long, §14 items 1–2).** After 10:00 ET, on each RTH 15-minute close `c`: if no upside run is counting, freeze the **reference edge** = the lowest upper edge `edge_k+` that is strictly above the previous 15-minute close (the edge price would break next). Count consecutive closes strictly `> reference edge`; a close `<= reference edge` ends the run and clears the frozen edge. When the count reaches 2, the second bar is the signal bar. A close exactly on the edge does not count.
4. **Entry.** Planned entry = the signal bar's close. Compute the stop and target (§5), check every gate of step 5, the sizer (q ≥ 1), `stop-beyond-entry` and `no-target`, then `exitPlan` and send market `A232LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(m_q)`; it fills at the next bar's open, the next 15-minute open.
5. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), when `entryOpen()` is false, while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
6. **Attempts.** One attempt per trading day, both sides together. Consumed when the entry is sent, or by a `size-0` / `no-target` / `stop-beyond-entry` / `side-off` skip at the entry. An `event-blackout`, `news` or `entry-cutoff` skip on the signal bar does **not** consume the day's attempt; a later qualifying break the same day may still enter.
7. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Broken edge − `StopAtrLong` (0.3) × ATR(14, 30m), widened to `m_floorTicks` ticks from the planned entry when shorter. `A232LS`. If the stop is not at least 1 tick below the planned entry, skip `stop-beyond-entry`. ATR NaN → `warmup`. | Cat. A2-32 "back inside the edge by 0.3×ATR(14, 30m)" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every bar as the port does (`:254`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | The lowest component centre strictly above the planned entry; none → skip `no-target`. If target − planned entry < `MinTargetRLong` (1.2) × (planned entry − stop), skip `no-target`. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − plannedEntry`. | Cat. A2-32 "Target: next μ (≥ 1.2R, else skip)" |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Cat. A2-32 "Flat 15:55" |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. A2-32 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "A232"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: market `A232LE` (`m_le`) / `A232SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `A232LS` / `A232SS`, `A232LT1` / `A232ST1` (unused), `A232LT` / `A232ST`, `A232LX` / `A232SX`, `A232LF` / `A232SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (downside break; mirror)
| Item | Short rule |
|---|---|
| Acceptance | Reference edge = the highest lower edge `edge_k−` strictly below the previous 15-minute close; 2 consecutive RTH 15-minute closes strictly `< reference edge`, after 10:00. |
| Entry | Market `A232SE` on the second close. |
| Stop | Broken edge + `StopAtrShort` × ATR(14, 30m), cost-floored. `A232SS`. |
| Target | Highest component centre strictly below the planned entry, ≥ `MinTargetRShort` × risk. `A232ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, the daily series on Data2, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5). The owner's 2026-11-22 "Make A2-32 2 contracts" applies only to the `FixedContracts` mechanics mode (Prog §7.2).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) on the signal bar. A2-32 is in `SizerBatch3` (`tests/SandboxCompile/Program.cs:505`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "A2"; } }`. A2-32 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Acceptance and entries in RTH after 10:00 ET until the entry cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the entry; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** A no-RTH day is not fed to the tracker as an RTH session (`SessionBars(day, true)` is empty; the feed runs only when `Session.rthComplete`). Early closes move the RTH value end, the flat-by and the entry cut-off; a 15-minute bar cut short by an early close is not counted.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol). The tracker itself refuses a window with a roll or a contract change (`insufficient window`, `_ProfileStats.Function.CS:822`), so no levels exist until 20 sessions of one contract have closed (Cat. A2-32: about ⅓ of each ES quarter). No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `StopAtrLong` / `StopAtrShort` | double | 0.3 | × ATR(14, 30m) | > 0 | Fixed (Cat. A2-32) | Stop distance back inside the broken edge |
| `MinTargetRLong` / `MinTargetRShort` | double | 1.2 | R | > 0 | Fixed (Cat. A2-32) | Minimum target distance in R |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
```

The 20-session window, EWMA span 10, K ≤ 4 and the edge width 1σ_k are tracker / catalogue constants, not inputs. The tick-space control runs offline (§14 item 8).

### 8.2 Long / Short input pairs
Every numeric input that shapes a stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `A2-32`. Per-line `File.AppendAllText` through the base trace.
- `A2-32 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `Side`.
- `A2-32 LEVELS day() K() centres() edges() sigmaHat() priorVwap()` once per session when today's levels are first read, or `A2-32 LEVELS day() none(reason)`.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `insufficient-window`, `no-target`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `position-open`, `unfilled`, `entry-cutoff`.
- `A2-32 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`). Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()` (`:200`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen. First the level study (A2-33 design) for σ-composite components vs tick-composite POC/VA, then the strategy (Cat. A2-32).
- **Test (Cat. A2-32).** The identical rule on the tick-space 20-day composite POC/VA (A1 levels). **Kill:** σ-levels do not beat tick levels on the level study, or strategy lift < 0.05 R over the control. Report longs and shorts separately (K-DR). Report trade overlap with PS-25 (KD-01) (Cat. A2-32 overlap note).
- **Off-MC tests** (new `tests/A232Tests`, PS-25 / PS-07 layout): pure `internal static class _A232Rules` outside `#if !A232_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: edge = priorVwap + (mu ± sd) × sigmaHat; reference upper edge frozen from the previous close; two consecutive closes above the edge; close equal to the edge resets; non-consecutive reset; before 10:00 not counted; 15-minute bar spanning 09:30 not counted; stop edge − 0.3 × ATR30m and floor widening; target next centre above; target exactly 1.2 R accepted; no centre above → skip; insufficient window → no levels; roll-window day skipped; event-blackout / news / cut-off skip keeps the day's attempt; unfilled market entry disarms GX; day reset and `StartCalc` reset; short mirror. Source checks in `tests/SandboxCompile/Program.cs`: `PortfolioFamily`, no-cost-row Warning once, order names, `Minute % 15 != 0`, `m_le.Send(m_q)`, `exitPlan(…, m_q, mkt`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. A2-32 kill and the A2 generic kill. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_A2_32_SigmaMixture.Strategy.CS` in place (§14 item 9); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `entryGateNeeds`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry` / `sandboxBook()`, `hostGate`, `entryCutoff()` and the host backstop exits `m_lxFlat` / `m_sxFlat`. Never add the file to `PLStudies.csproj`.
- [ ] `NeedsDaily = false` (daily series Data2 read by `ThreeCap`, `AdvDataStream = 2`); header §8: change "Further series: Not applicable" (`:45`) to "Data2 = 1-day (AdvDataStream)."; `ProfileStats.enabled = true`; tracker created in `StartCalc`; RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`; `StartCalc` clears day state.
- [ ] Component edges, reference-edge acceptance, market entry, stop, single target, short mirror (§3–§5a).
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxInvalidate = false` when flat.
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"A2"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Add `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (the input, constructor default 25 and header §17 already exist, `:180–181`); send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. A2-32 moves from `cutHosts` to `cutOwn` at `:384`.
- [ ] `SandboxCompile` counts on `main` @ `e676ead` (counting run, 6073 checks passed): `:203` gate hosts found 78 (`>= 78`), `:233` gate hosts wired 85 (`>= 85`), `:256` resting-book `books` 32 (`>= 32`), `:384` `cutHosts` / `cutOwn` 72 / 42 (`>= 70` / `>= 35`), `:448` `sandboxBook` windows 80 (`>= 80`), `:985–986` `flatBy` / `gx` == 138, `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85 (`>= 85`), `cutHosts` 72 (`>= 72`), `d2Hosts` 103 (`>= 100`). Recompute at PR time. **A2-32 effect:** dropping `Gate` / `hostGate` / `entryCutoff()` removes A2-32 from `:203` (78 → 77), `:233` (85 → 84), `:1321` `gateHosts` (85 → 84) and `cutHosts` (72 → 71), and moves it from `cutHosts` to `cutOwn` at `:384` (`cutOwn` 42 → 43). Dropping `sandboxBook()` removes it from `:448` (80 → 79); `:256` is unchanged (the port never sets `m_resting.On = true`, only `false` at `:210`). No `logMissingData(` call, so `d2Hosts` is unchanged. The port already selects `ESessionExit.FlatBy` (`:285`), so `flatBy` / `gx` stay 138. `holds` unchanged. Update the `:309` pin if `ScaleOutThenRunner` is replaced (§14 item 4). **Exactly at their floors on `e676ead`:** `:203` (78), `:233` (85), `:256` (32), `:448` (80), `:1321` `gateHosts` (85) and `cutHosts` (72). The A2-32 rebuild takes `:203`, `:233`, `:448`, `:1321` `gateHosts` and `cutHosts` below their floors. The PR that takes a count below its floor lowers it, naming the strategy. The Batch 6 rebuild still to land (PS-20) and the Batch 10–11 rebuilds will shift these counts, so recompute on the `main` of the day.
- [ ] Add a dedicated A2-32 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, component edges from `mix.sd`, unfilled-entry disarm before any early return, `GxInvalidate` cleared when flat, `ensureFloor` once, no host exit orders, event calendar enabled, RTH test not `IsRth()`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Levels: σ-space 20-session mixture (K ≤ 4), component edges z_k ± 1σ_k translated with the prior-session VWAP and the EWMA σ̂. Entry: after 10:00, 2 consecutive 15-minute closes beyond a component edge; market at the next 15-minute open toward the next component centre. Stop: back inside the edge by 0.3 × ATR(14, 30m), ≥ floor. Target: next component centre if ≥ 1.2 R, else skip. Flat 15:55 ET. Short mirror.

## 14. Open decisions (Ettienne to confirm)

**9 open questions.** Each carries a recommended default; none is locked yet.
1. **Levels — PROPOSED – owner to confirm: component edges `priorVwap + (mix.mu[k] ± mix.sd[k]) × sigmaHat` (z_k ± 1σ_k in price), computed in the strategy from `LastSigma.mix`.** Alternative: the port's component centres. (§3, §4 step 3.)
2. **Acceptance — PROPOSED – owner to confirm: after 10:00 ET, 2 consecutive RTH 15-minute closes strictly beyond the reference edge (the nearest edge in the break direction, frozen from the previous 15-minute close).** (§4 step 3.)
3. **Stop — PROPOSED – owner to confirm: broken edge back inside by 0.3 × ATR(14, 30m), widened to the cost floor.** (§5.)
4. **Target — PROPOSED – owner to confirm: single target at the next component centre in the trade direction, ≥ 1.2 R, else skip.** Alternative: the port's T1 + runner scale-out (`ScaleOutThenRunner`, `BreakEven = AfterT1`). (§5.)
5. **Data — PROPOSED – owner to confirm: Data1 = 1-minute only for signals (15-minute and 30-minute bars built from Data1); daily series on Data2, `AdvDataStream = 2`; `NeedsDaily = false`.** (§2.)
6. **Rolls — PROPOSED – owner to confirm: rely on the tracker's `insufficient window` for a window with a roll or contract change, plus no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`).** (§7.)
7. **Short side — PROPOSED – owner to confirm: mechanical mirror below the lower edges, `Side` default `Both`.** (§5a.)
8. **Control — PROPOSED – owner to confirm: the identical rule on the tick-space 20-day composite POC/VA runs offline.** (§10.)
9. **File — PROPOSED – owner to confirm: rebuild in place**, keeping `sandbox/_A2_32_SigmaMixture.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. A2-32, §2.3; `specs/strategies/00-programme-overview.md` rev 1.57 §3–§8, §7.2, §7.6a, §7.9; `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md`; `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-32); `/workspace/educator-notes/sandbox-studies/recheck-vs-stack.md`; `results/sandbox/slot-results.csv`; the *Strategy-planning phase* Page queue row 37; code on `origin/main` @ `e676ead`: `_ProfileStats.Function.CS`, `_Gate0.Function.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_A2_32_SigmaMixture.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| σ-space 20-session composite, component edges z_k ± 1σ_k | §3; §14 item 1 |
| 2 consecutive 15m closes beyond an edge after 10:00; next 15m open | §4 steps 3–4; §14 item 2 |
| Stop back inside the edge by 0.3 × ATR(14, 30m) | §5; §14 item 3 |
| Target next μ ≥ 1.2 R, else skip | §5; §14 item 4 |
| Window inside one contract | §7; §14 item 6 |
| Control tick-space composite; kill | §10; §11; §14 item 8 |
| `SandboxCompile` counts | §12 |
