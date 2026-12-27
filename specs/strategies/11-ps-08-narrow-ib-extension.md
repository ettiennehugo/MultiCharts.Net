# PS-08 · IB extension with acceptance (narrow-IB tier) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `IbTierPct` 0.33 (the catalogue's "33rd percentile"). No 0–100 values and no /100 formulas. `StopInsideIb` and `TargetIb` are multiples of the IB range, not percentages.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all six §14 items with Ettienne's approval of 2026-12-27 ("Yes, the above looks good"): the higher-low entry as primary (`Close` = market on the 2nd close as the variant); the fixed 1.0 × IB target as primary, with the trail as the other cell; δ = 1 tick; entries end at the 15:30 ET cut-off; keep `[Input] public ETradeSide Side` for `_MT_03_CompositeValueGate`; rebuild `sandbox/_PS_08_NarrowIbBreak.Strategy.CS` in place, keeping the MT-03 hook. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Pending Coder's technical review. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 3 spec for PS-08 (build-order row 11 on the *Strategy-planning phase* Page), written for Coder's technical review. Checked against `origin/main` @ `69fc5b1` (after PR #251 merged): `specs/trading-idea-catalogue.md` (PS-08 §3.1, merged A2-08 variant, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.24, `specs/strategies/07-ps-25-dvp-rail-continuation.md` rev 1.3 (format), `docs/engines-manual.md` §3.15 (example 15) and §3.17 (example 21, MT-03), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_EntryGates.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_08_NarrowIbBreak.Strategy.CS`, `sandbox/_MT_03_CompositeValueGate.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. Rules the sources did not settle were marked **PROPOSED** and listed in §14; rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only.

## 1. Purpose and edge (with sources)
- **Mechanism.** A narrow IB means other-timeframe participants haven't committed. Accepted range extension means they have, and responsive IB-edge faders are offside (Cat. PS-08).
- **Source.** R1 S2/P3; Dalton IB (Cat. PS-08).
- **Evidence.** **B (0/+)** descriptive. The first IB break fails 34% of the time; Zarattini's noise-band ORB is decayed (C). Setup untested. Lit: Indep (descriptive).
- **Question this host answers:** does the narrow-IB tier add ≥ 0.05 R over the unconditional IB break (all IB widths) (Cat. PS-08 Kill)?
- **Frequency (est.):** 4–8 per month. **Fails when:** the C-period failure (failed C-period on 30% of days, R1).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5m / 30m (Cat. PS-08). ES first.
- **Chart layout (sandbox port).** Data1 = @ES 1-minute, Data2 = @ES 5-minute, plus a separate **1-day** series named by `AdvDataStream`. `IbMinutes` = 60 (default, protected, not an input).
- **Signal stream.** Closed 5-minute Data2 bars, one evaluation per new closed 5-minute bar (the port's `takeNative()`).
- **GX `ExitMarket.BarMinutes`** = Data1 minutes (`barMinutes(1)`), not 5 (spec 07 rev 1.3, PR #250).

## Current code on `main` (checked on `origin/main` @ `69fc5b1`)
`sandbox/_PS_08_NarrowIbBreak.Strategy.CS` (class `_PS_08_NarrowIbBreak`, base `_VolumeProfileFuturesBase`, 308 lines) is the 2026-11-15 port of engines-manual example 15 plus shared fixes. **`sandbox/_MT_03_CompositeValueGate.Strategy.CS` derives from it** (`public class _MT_03_CompositeValueGate : _PS_08_NarrowIbBreak`, `SizerInheritors2`, `tests/SandboxCompile/Program.cs:544`). MT-03 overrides `CalcBar`, `Create`, `StartCalc` and `protected override bool hostGate(int side, out string why)`, and its constructor sets `Side = ETradeSide.Both`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| IB tier | IB range ≤ 33rd percentile of the last 20 IBs (sweep {33rd, 50th}) | `maxPercentile = 0.33`, `lookback = 20`; `percentileRank` = fraction of stored widths ≤ today's; today's width stored after the test |
| Signal | 2 closed 5m bars beyond IB ± δ after 10:30 | 2 consecutive closed 5m closes beyond IB ± 1 tick |
| Entry | first 5m HL above IBH (primary, locked §14 item 1); market on the 2nd close (variant) | market on the 2nd close `PS08LE` / `PS08SE` |
| Stop | back inside the IB by 0.25 × IB range, floored | `edge − side × 0.25 × ib`, `optionalCostFloor(1)` |
| Target | fixed 1.0 × IB range beyond the IB (primary, locked §14 item 2); trail (other cell) | limit at `edge + side × 1.0 × ib` |
| Window end | 15:30 ET cut-off (locked, §14 item 4) | `Cfg.to` 15:00 |
| Attempts | one attempt per session | `m_done = true` on signal |
| Side | long and short; keep `ETradeSide Side` (locked, §14 item 5) | `[Input] public ETradeSide Side`, default `Both` |
| Hook | keep MT-03 compiling | `protected virtual bool hostGate(int side, out string why)` |
| Exits | embedded `_GenericExit` | local `sendExits()` |
| PortfolioFamily | `"PS"` (MT-03 inherits) | no override |

### Rebuild in place and MT-03 (locked, §14 item 6)
- Keep the file and class name and rebuild in place.
- **Keep `protected virtual bool hostGate(int side, out string why)`** with its current signature and `protected` visibility, and keep `[Input] public ETradeSide Side` (type `ETradeSide { Long = 0, Short = 1, Both = 2 }`, `_EntryGates.Function.CS:23`), because MT-03 overrides the hook and assigns `Side`. Do not rename `Side` to a nested `ESide` without updating MT-03 in the same PR.
- Keep `Cfg` members MT-03 does not use unchanged in name, and keep the constructor signature `_PS_08_NarrowIbBreak(object _ctx)`.
- MT-03 needs native re-validation after the rebuild.

## 3. Engines
- **F-SESS:** `SessionStats Session`: `ibHigh`, `ibLow`, `ibComplete`, `IbRange` (`_VolumeProfileFuturesBase.Strategy.CS:393–398`); `IbMinutes` (60).
- **M-MTF:** closed Data2 bars; the port requires `BarsOfData(2).Status == EBarState.Close` once per Data2 bar.
- **PRICEACTION** for the primary HL entry: `PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 2`; `NewPivotLow` / `LastLow(0)`, `NewPivotHigh` / `LastHigh(0)`, `EPivotLabel.HL` / `LH`.
- **M-EVENT**, **M-INSTR**, embedded `_GenericExit`. Keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
1. **IB.** Once `Session.ibComplete` is true (after 10:30 ET), read `ibHigh`, `ibLow`, `ib = Session.IbRange`.
2. **Narrow tier.** `narrow` = at least `IbLookback` (20) stored widths and `percentileRank(ib) ≤ IbTierPct` (0.33), where `percentileRank` is the fraction of the stored widths ≤ ib (port). Store today's width after the test, keep the last 20. `IbTierPct` 0.50 is the sweep cell.
3. **Signal.** After 10:30, `ClosesNeeded` = 2 consecutive closed 5-minute closes > `ibHigh + δ`, δ = `DeltaTicks` ticks (1, port; locked, §14 item 3).
4. **Entry (primary `HigherLow`, Cat. PS-08).** After the 2-close acceptance, the first confirmed 5-minute pivot low labelled `EPivotLabel.HL` above `ibHigh`; buy-stop `PS08LE` 1 tick above the high of the confirming bar (Cat. §2.2), valid `EntryValidBars` = 2 five-minute bars, re-sent on every closed Data1 bar while pending with `proposeSize` and `exitPlan` in the same `CalcBar`. Cancel if a 5-minute close falls back to or below `ibHigh`.
5. **Entry variant `Close`.** Market next bar at the close of the second qualifying 5-minute bar (the port's entry).
6. **Gates.** `hostGate(+1, out why)` (true in PS-08; MT-03's composite-value gate), roll-window day, `EventBlackout`, `NewsExitMinutes` window, `NoEntryMinutesBeforeFlat` window, entry window end (§7), open position, attempt used.
7. **Side.** `Side` (`ETradeSide`), blocked side skipped `side-off`.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `ibHigh − StopInsideIb × ib` (0.25), widened to `optionalCostFloor(1)` ticks from the entry. `PS08LS`. | Cat. PS-08 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` once per run; no cost row → one startup `Warning`, stop unchanged. | Ettienne 2026-12-20 |
| **Target** | `ExitMode = IbTarget` (primary, locked §14 item 2): limit `PS08LT` at `ibHigh + TargetIb × ib` (1.0). `ExitMode = Trail`: EX-05 under confirmed 5-minute HLs through `GxTrailLow` with the PS-02 wiring. Whole position. | Cat. PS-08 |
| **No target behind entry** | If the `IbTarget` price is not at least 1 tick above the entry (possible for a late HL entry), skip `no-target`. | spec 07 B6 |
| **Session flatten** | 15:55 ET, early close RTH close − 5 min. | Cat. §2.1 |
| **Attempts** | One attempt per session (port). | Port |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `IbTarget`: `TargetMode = ETargetMode.SingleTarget`, `FinalTargetValue` = distance entry → target. `Trail`: `TargetMode = ETargetMode.None`, `TrailMode = ETrailMode.BarExtreme`, `TrailStart = ETrailStart.Immediately`. `BreakEven = EBreakEven.Off`, `SessionExit = ESessionExit.FlatBy`. `GxOrderPrefix = "PS08"`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Signal | 2 consecutive closed 5-minute closes < `ibLow − δ`. |
| Entry | `HigherLow` mirror: first confirmed 5-minute pivot high labelled `EPivotLabel.LH` below `ibLow`; sell-stop `PS08SE` 1 tick below the confirming bar's low. `Close`: market next bar. |
| Stop | `ibLow + StopInsideIbShort × ib`, widened upward by the cost floor. `PS08SS`. |
| Target | `PS08ST` at `ibLow − TargetIbShort × ib`; skip `no-target` if not at least 1 tick below the entry. `Trail`: above confirmed LHs through `GxTrailHigh`. |

## 6. Sizing, risk and M-PORT
- #159 `ThreeCap` (Prog §7.8.1); `sizerNeeds` first in `StartCalc`; futures runs $100,000 capital, `AllocationPct` 0.50.
- `proposeSize(side, entry, structuralStop, widenedStop)`; no separate `portfolioArm`.
- `protected override string PortfolioFamily { get { return "PS"; } }`; MT-03 inherits `"PS"` and gets no override of its own.

## 7. Session, news, holiday and roll handling
- Entries only after the IB completes (10:30 ET) and before the entry window end: the 15:30 ET cut-off through `NoEntryMinutesBeforeFlat` (default 25; locked, §14 item 4); the port's 15:00 end is not used.
- Flat by 15:55 ET. News blackout −2/+10; `NewsExitMinutes` default 0. Early closes from `_CmeHolidays`.
- Rolls: `RollDetection = ERollDetection.Table`; no entry on a roll-window day (`IsRollWindow`), replacing `rollOn(1)`. The IB history keeps widths across rolls (price ranges, not levels).

## 8. Native inputs (header §17)
### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ETradeSide { Long, Short, Both }` | Both | — | enum | Fixed | Direction filter; kept for MT-03 |
| `EntryMode` | enum `EPs08Entry { HigherLow, Close }` | HigherLow | — | enum | Sweep axis | Entry trigger |
| `ExitMode` | enum `EPs08Exit { IbTarget, Trail }` | IbTarget (locked) | — | enum | Sweep axis | Exit cell |
| `IbTierPct` | double | 0.33 | percentile fraction | 0–1 | Sweep axis {0.33, 0.50} | Narrow-IB tier |
| `IbLookback` | int | 20 | sessions | ≥ 1 | Fixed | IB width history |
| `ClosesNeeded` | int | 2 | closes | ≥ 1 | Fixed | Acceptance closes |
| `DeltaTicks` / `DeltaTicksShort` | int | 1 | ticks | ≥ 0 | Fixed | δ beyond IB edge |
| `StopInsideIb` / `StopInsideIbShort` | double | 0.25 | × IB range | ≥ 0 | Fixed | Stop back inside IB |
| `TargetIb` / `TargetIbShort` | double | 1.0 | × IB range | > 0 | Fixed | Target beyond IB edge |
| `EntryValidBars` | int | 2 | 5m bars | ≥ 1 | Fixed | Life of the HL stop entry |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum EPs08Entry { HigherLow, Close }     // default HigherLow
public enum EPs08Exit { IbTarget, Trail }       // default IbTarget (locked, Ettienne 2026-12-27)
```

Registered sweep = IB tier ∈ {33rd, 50th} × entry ∈ {HL, close} → 4 cells (Cat. PS-08). The merged A2-08 AVWAP variant is not part of this build unless registered later.

### 8.2 Long / Short input pairs
`DeltaTicks`, `StopInsideIb`, `TargetIb` are Long/Short pairs with equal defaults (Prog §7.9 item 12).

## 9. Logging
Prefix `PS-08`.
- `PS-08 CFG …` including `floorTicks`, `IbTierPct`, `EntryMode`, `ExitMode`.
- `PS-08 IB day() low() high() width() rank() narrow()` once per session after the IB completes.
- `PS-08 ACCEPT side() closes()` and `PS-08 ARM side() entry() stop() target() qty()`; `journalArm` / `logSignal("PS-08", …)`.
- `logSkip(reason, detail)` keys: `not-narrow`, `ib-warmup`, `gate` (MT-03), `no-target`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `expired`, `back-inside`.
- `PS-08 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Windows.** W-M; holdout from 2025-01-01 unseen. `results/sandbox/slot-results.csv` has a PS-08 `_Test8` validation row (2023–2024, 132 trades) for the port; it is not a result of this spec.
- **Test (Cat. PS-08).** Compare against the unconditional IB break (all IB widths). **Kill:** the narrow-IB tier adds < 0.05 R over unconditional.
- **Off-MC tests** (`tests/Ps08Tests`): percentile rank, warm-up < 20 widths, 2 consecutive closes, HL entry and cancel, target beyond IB, `no-target`, short mirror, MT-03 hook signature compiles, no-cost-row Warning once, `PortfolioFamily` = PS.
- **Native.** EttienneMiniPC, @ES 1-minute + 5-minute + daily, plus MT-03 attached on the same layout, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-08 kill. `catalogue-default`. Per-side reporting.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_08_NarrowIbBreak.Strategy.CS` in place; keep `protected virtual bool hostGate(int side, out string why)`, `ETradeSide Side`, the constructor signature; keep `[IOGMode(IOGMode.Disabled)]`.
- [ ] Narrow tier, acceptance, HL entry (primary) and Close variant.
- [ ] Stop 0.25 × IB inside, `optionalCostFloor(1)`; `IbTarget` / `Trail` through GX; `mkt.BarMinutes = barMinutes(1)`; flat by 15:55 ET.
- [ ] Long/Short pairs; `PortfolioFamily` = `"PS"`.
- [ ] `SizerBatch2` and `SizerInheritors2` requirements kept; MT-03 compiles unchanged or with a minimal update; dedicated PS-08 block in `SandboxCompile`.
- [ ] Header §17; off-MC tests; native compile and smoke run of PS-08 and MT-03.

## 13. Header mapping
Filter: IB range ≤ 33rd percentile of the last 20 IBs. Signal: 2 consecutive closed 5-minute closes beyond IB ± δ after 10:30 ET. Entry: first 5-minute HL above IBH, buy-stop 1 tick above the confirming bar (variant: market on the 2nd close). Stop: back inside the IB by 0.25 × IB range, floored. Target: IBH + 1.0 × IB range. Flat by 15:55 ET.

## 14. Locked decisions (Ettienne, 2026-12-27)
0 open questions remain. Ettienne approved all six recommended defaults on 2026-12-27 ("Yes, the above looks good").
1. **Primary entry — locked: higher low.** The first 5-minute HL above IBH is primary; market on the 2nd close (`Close`) is the variant. (§4 steps 4–5, §5a.)
2. **Exit — locked: fixed 1.0 × IB target.** `ExitMode = IbTarget` primary; `Trail` is the other cell. (§5, §8.1.)
3. **δ — locked: 1 tick.** δ = 1 tick (port). (§4 step 3.)
4. **Entry window end — locked: 15:30 ET.** New entries end at the 15:30 ET cut-off (`NoEntryMinutesBeforeFlat` 25), not the port's 15:00. (§7.)
5. **Side input type — locked: keep `ETradeSide Side`.** So `_MT_03_CompositeValueGate` compiles unchanged. (Current code, §4 step 7.)
6. **File — locked: rebuild in place.** Rebuild `sandbox/_PS_08_NarrowIbBreak.Strategy.CS` in place, keeping the `hostGate(int side, out string why)` hook MT-03 overrides. (Current code, §12.)

## 15. Sources
Cat. PS-08 (§3.1, merged A2-08), §2.1–2.3; `docs/engines-manual.md` §3.15, §3.17; `specs/strategies/00-programme-overview.md` rev 1.24; `specs/m-port-spec.md`; code on `origin/main` @ `69fc5b1`: `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_EntryGates.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_08_NarrowIbBreak.Strategy.CS`, `sandbox/_MT_03_CompositeValueGate.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `results/sandbox/slot-results.csv`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| IB ≤ 33rd percentile of last 20 IBs | §4 step 2 |
| 2 closed 5m bars beyond IB ± δ after 10:30 | §4 step 3 |
| First 5m HL above IBH; market on 2nd close variant | §4 steps 4–5; §14 item 1 |
| Stop back inside by 0.25 × IB, floored | §5 |
| Target 1.0 × IB beyond; trail | §5; §14 item 2 |
| Sweep 4 cells | §8.1 |
| Unconditional IB break comparison; kill | §10; §11 |
| MT-03 derived host | Current code; §12 |
