# PS-07 · Open-drive / one-way open: first-pullback continuation — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `OpenExtremePct` 0.10 (the catalogue's "within 10% of the range extreme"), `PullbackPct` 0.30 (the catalogue's "pullback of ≥ 30% of the drive"). No 0–100 values and no /100 formulas. `DriveMult` and `TargetR` are multiples, not percentages.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all six §14 items with Ettienne's approval of 2026-12-27 ("Yes, the above looks good"): the catalogue drive test (the open within 10% of the range extreme opposite the drive); the 30% pullback depth test; 5-minute pivots; the port's sum of the three 5-minute TOD Range slot medians as the median opening range; primary target 1.5 R, with the 11:30 ET time stop in every cell; rebuild `sandbox/_PS_07_OpenDrive.Strategy.CS` in place. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Pending Coder's technical review. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 3 spec for PS-07 (build-order row 10 on the *Strategy-planning phase* Page), written for Coder's technical review. Checked against `origin/main` @ `69fc5b1` (after PR #251 merged): `specs/trading-idea-catalogue.md` (PS-07 §3.1, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.24, `specs/strategies/07-ps-25-dvp-rail-continuation.md` rev 1.3 (format), `docs/engines-manual.md` §3.16 (example 19), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_TodNormaliser.Function.CS`, `_PriceActionEngine.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. Rules the sources did not settle were marked **PROPOSED** and listed in §14; rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only.

## 1. Purpose and edge (with sources)
- **Mechanism.** An open-drive means one side (often overnight-informed or institutional) is executing urgently. Late responsive traders who fade the drive are forced out on the first pullback failure (Cat. PS-07).
- **Source.** R1 S5; Dalton opening types; Keller B2 15.7 ("do nothing 0–5 min") (Cat. PS-07).
- **Evidence.** **B (+) for the behaviour:** open-drive continuation 62.5% (n = 793); one-way opens positive in 7/7 markets; first-candle direction worth about +0.1 R (Krueger ORB replication). **Setup untested.** ORB as a whole nets about 0 (B, 0). Lit: Indep.
- **Question this host answers:** does the first-pullback HL entry on drive days beat entering at 09:45 market in the drive direction by ≥ 0.05 R (Cat. PS-07 Kill)?
- **Frequency (est.):** 3–6 per month per instrument. **Fails when:** the drive is news-driven and mean-reverts; low-volatility regimes.

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL (09:00 open), GC (08:20 open); 1m/3m/5m (Cat. PS-07). ES first; CL/GC only as later replications (K-DR).
- **Chart layout (sandbox port).** Data1 = @ES 1-minute, Data2 = @ES 5-minute, dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream`.
- **Signal stream.** The drive is measured on closed Data1 1-minute bars from 09:30 to 09:45 ET. The pullback pivot is read on the 5-minute Data2 stream in the port (`PriceActionConfig.dataStream = 2`); the catalogue says "1m/3m HL". Locked: keep the 5-minute pivots (§14 item 3).
- **GX `ExitMarket.BarMinutes`** = Data1 minutes (`barMinutes(1)`), not the pivot stream's minutes (spec 07 rev 1.3, PR #250).

## Current code on `main` (checked on `origin/main` @ `69fc5b1`)
`sandbox/_PS_07_OpenDrive.Strategy.CS` (class `_PS_07_OpenDrive`, base `_VolumeProfileFuturesBase`, 312 lines) is the 2026-11-15 port of engines-manual example 19 plus shared fixes. Not a full-spec build. No sandbox file derives from it. It is in `SizerBatch2` (`tests/SandboxCompile/Program.cs:486`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Drive range | 09:30–09:45 range ≥ 0.6 × median 15-minute opening range (20 sessions) | `range >= driveMult × m_medSum`, `driveMult` 0.6 marked PLACEHOLDER; `m_medSum` = sum of the three 5-minute TOD Range slot medians (09:34, 09:39, 09:44) |
| Drive direction | open within 10% of the range extreme opposite the drive | 09:45 close in the outer third of the range (`c >= m_hi − range / 3`) |
| Pullback | first pullback of ≥ 30% of the drive that prints a 1m/3m HL | first PA pivot low labelled `HL` on Data2; no 30% depth test |
| Entry | buy-stop above the HL | stop order 1 tick above the confirming 5m bar's high (`BarsOfData(2).High[0] + tick`), re-sent while pending; `sandboxBook()` present |
| Stop | HL − 1 tick, floored | `p.price − tick`, widened by `optionalCostFloor(1)` |
| Target | 1.0 R / 1.5 R / trail; time stop 11:30 | no target; exit at 11:30 (`tod >= Cfg.timeStop`) |
| Attempts | one trade per day | `m_done` |
| Exits | embedded `_GenericExit` | local `sendExits()` |
| PortfolioFamily | `"PS"` | no override |
| IOG | disabled | present |

## 3. Engines
- **M-TOD:** `TodMetrics = ETodMetric.Range`, `TodSessions = 20`, `TodMinSessions = 10`, `TodBucketMinutes = 5` (port). `TodNormaliser` is `internal` on `_CustomSignal` (`_CustomSignal.Strategy.CS:1402`); `bool Valid(ETodMetric m)` and `double Median(ETodMetric m)` (`_TodNormaliser.Function.CS:96–99`).
- **PRICEACTION:** `PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 2` (port); `PriceActionEngine`, `IsWarm`, `NewPivotLow` / `LastLow(0)`, `NewPivotHigh` / `LastHigh(0)`, `_Pivot.price`, `_Pivot.label`, `EPivotLabel.HL` / `EPivotLabel.LH`.
- **F-SESS:** `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey`. The RTH open is `Session.rthOpen`.
- **M-EVENT**, **M-INSTR**, embedded `_GenericExit`. Keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
1. **Opening range.** From closed Data1 bars with ET close time in (09:30, 09:45]: `hi`, `lo`, `range = hi − lo`; the RTH open `O = Session.rthOpen`.
2. **Range test (classified at 09:45).** `range ≥ DriveMult × median15`, `DriveMult` 0.6 (sweep {0.6, 1.0}). `median15` = the port's sum of the three same-slot 5-minute TOD Range medians, the locked operationalisation of "median 15-min opening range" (§14 item 4). Not classified when fewer than 3 slots are valid.
3. **Drive test (locked, §14 item 1).** Up drive when `(O − lo) / range ≤ OpenExtremePct` (0.10): the open is within 10% of the range low (Cat. PS-07). The port's "09:45 close in the outer third" is not used.
4. **Pullback (depth locked, §14 item 2).** After 09:45, track the drive extreme `D` = highest high since 09:30 (updated while no pullback pivot is armed). A pullback qualifies when `(D − pullback low) / (D − O) ≥ PullbackPct` (0.30). The first confirmed 5-minute pivot low labelled `EPivotLabel.HL` after a qualifying pullback, confirmed before 11:30, is the trigger.
5. **Entry.** Buy-stop `PS07LE` 1 tick above the high of the confirming 5-minute bar, re-sent on every closed Data1 bar while pending, with `proposeSize` on every pending bar and `exitPlan` in the same `CalcBar`. Cancel at 11:30 if unfilled. A newer qualifying HL replaces the trigger and stop (as PS-01).
6. **Gates.** Roll-window day (`IsRollWindow(tradingDayKey(Bars.Time[0]))`), `EventBlackout`, `NewsExitMinutes` window, `NoEntryMinutesBeforeFlat` window, open position, attempt used.
7. **Side.** `Side` (`ESide { Both, LongOnly, ShortOnly }`, default `Both`); blocked side skipped `side-off`.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | HL pivot price − 1 tick (`p.price − tick`), widened to `optionalCostFloor(1)` ticks from the entry. `PS07LS`. | Cat. PS-07 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` once per run; no cost row → one startup `Warning`, stop unchanged. | Ettienne 2026-12-20 |
| **Target** | `TargetMode` ∈ {R1, R15, Trail}; primary `R15` = limit at entry + 1.5 × R (locked, §14 item 5). `R1` = 1.0 × R. `Trail`: EX-05 under confirmed HLs through `GxTrailLow` with the PS-02 wiring (`GxTrailLow = double.NegativeInfinity` on the fill; raw pivot price on a new HL after entry). | Cat. PS-07 sweep |
| **Time stop** | Exit at **11:30 ET** (`PS07LX` market next bar, reason `TIME`), whichever comes first with stop and target. | Cat. PS-07 |
| **Session flatten** | 15:55 ET safety net (GX `FlatBy`); the 11:30 exit comes first. | Cat. §2.1 |
| **Attempts** | One trade per day (port `m_done`). | Port |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `R1`/`R15`: `TargetMode = ETargetMode.SingleTarget`, `FinalTargetValue` = multiple × R, `BreakEven = Off`, `TrailMode = None`. `Trail`: `TargetMode = ETargetMode.None`, `TrailMode = ETrailMode.BarExtreme`, `TrailStart = ETrailStart.Immediately`. `SessionExit = ESessionExit.FlatBy`. `GxOrderPrefix = "PS07"`. The 11:30 exit is host-sent. | Prog §7.1; spec 07 §5 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Drive | Down drive when `(hi − O) / range ≤ OpenExtremePctShort`: the open is within 10% of the range high. |
| Pullback | `(pullback high − D) / (O − D) ≥ PullbackPctShort`, `D` = lowest low since 09:30; first confirmed 5-minute pivot high labelled `EPivotLabel.LH` before 11:30. |
| Entry | Sell-stop `PS07SE` 1 tick below the confirming bar's low. |
| Stop | LH pivot price + 1 tick, widened upward by the cost floor. `PS07SS`. |
| Target | `R1`/`R15` below the entry; `Trail` above confirmed LHs through `GxTrailHigh`. |
| Time stop | 11:30 ET, `PS07SX`. |

## 6. Sizing, risk and M-PORT
- #159 `ThreeCap` as Prog §7.8.1 (`SizingMode`, `AllocationPct` 0 = 0.5 futures, `RiskPct` 0.01, `MaxAdvPct` 0.2, `FixedContracts` 2, `AdvDataStream`); `sizerNeeds` first in `StartCalc`; futures runs $100,000 capital, `AllocationPct` 0.50.
- `proposeSize(side, entry, structuralStop, widenedStop)` on every pending bar; no separate `portfolioArm`.
- `protected override string PortfolioFamily { get { return "PS"; } }`.

## 7. Session, news, holiday and roll handling
- Opening idea, but classification ends at 09:45, so no entry can be armed inside 09:30–09:45. Entries only after 09:45 and before 11:30 ET.
- News blackout −2/+10; `NewsExitMinutes` default 0. Early closes from `_CmeHolidays`.
- Rolls: `RollDetection = ERollDetection.Table`; no entry on a roll-window day (`IsRollWindow`), replacing the port's `rollOn(1)`.

## 8. Native inputs (header §17)
### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | enum | Fixed | Direction filter |
| `DriveMult` / `DriveMultShort` | double | 0.6 | × median range | > 0 | Sweep axis {0.6, 1.0} | Opening-range size test |
| `OpenExtremePct` / `OpenExtremePctShort` | double | 0.10 | fraction of range | 0–1 | Fixed (Cat. PS-07) | Open within this fraction of the opposite extreme |
| `PullbackPct` / `PullbackPctShort` | double | 0.30 | fraction of drive | 0–1 | Fixed (Cat. PS-07) | Minimum pullback depth |
| `TargetMode` | enum `EPs07Target { R1, R15, Trail }` | R15 (locked) | — | enum | Sweep axis | Exit cell |
| `EntryValidUntilHHMM` | int | 1130 | ET HHMM | — | Fixed | Unfilled entry cancelled at 11:30 |
| `TimeStopHHMM` | int | 1130 | ET HHMM | — | Fixed (Cat. PS-07) | Time exit |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }          // default Both
public enum EPs07Target { R1, R15, Trail }               // default R15 (locked, Ettienne 2026-12-27)
```

Registered sweep = `DriveMult` ∈ {0.6, 1.0} × target ∈ {1, 1.5, trail} → 6 cells (Cat. PS-07).

### 8.2 Long / Short input pairs
`DriveMult`, `OpenExtremePct`, `PullbackPct` are Long/Short pairs with equal defaults (Prog §7.9 item 12).

## 9. Logging
Prefix `PS-07`.
- `PS-07 CFG …` including `floorTicks`, `DriveMult`, `TargetMode`.
- `PS-07 DRIVE day() side() open() hi() lo() range() median() openFrac()` at 09:45 (side 0 when not a drive).
- `PS-07 PULLBACK side() depth() pivot() confirmHigh()` and `journalArm` / `logSignal("PS-07", …)`.
- `logSkip(reason, detail)` keys: `no-drive`, `tod-warmup`, `shallow-pullback`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `expired`.
- `PS-07 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Windows.** W-M; holdout from 2025-01-01 unseen.
- **Test (Cat. PS-07).** K-RT (random pullback entries on drive days only), K-DR (shorts and CL/GC). **Kill:** lift over "enter at 09:45 market in the drive direction" < 0.05 R.
- **Off-MC tests** (`tests/Ps07Tests`): range test, open-extreme test both sides, 30% pullback depth, HL/LH label, 11:30 cancel and exit, target cells, short mirror, no-cost-row Warning once, `PortfolioFamily` = PS.
- **Native.** EttienneMiniPC, @ES 1-minute + 5-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-07 kill. `catalogue-default`. Per-side reporting.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_07_OpenDrive.Strategy.CS` in place (§14 item 6); keep `[IOGMode(IOGMode.Disabled)]`; drop `sandboxBook()` / `RestingEntry` and re-send the pending stop entry directly.
- [ ] Drive classification per §4; pullback depth; HL/LH trigger; buy-stop re-sent each closed bar.
- [ ] Stop HL − 1 tick, `optionalCostFloor(1)`; target cells; 11:30 time exit; `mkt.BarMinutes = barMinutes(1)`.
- [ ] `Side`; Long/Short pairs; `PortfolioFamily` = `"PS"`.
- [ ] `SizerBatch2` requirements kept; dedicated PS-07 block in `SandboxCompile`.
- [ ] Header §17; off-MC tests; native compile and smoke run.

## 13. Header mapping
Classify at 09:45: 09:30–09:45 range ≥ `DriveMult` × median opening range, and the open within 10% of the extreme opposite the drive. Entry: first pullback ≥ 30% of the drive that prints a confirmed HL, buy-stop 1 tick above the confirming bar. Stop: HL − 1 tick, floored. Exit: 1.5 R target (primary, locked), or the 11:30 ET time stop, which applies in every cell. One trade per day.

## 14. Locked decisions (Ettienne, 2026-12-27)
0 open questions remain. Ettienne approved all six recommended defaults on 2026-12-27 ("Yes, the above looks good").
1. **Drive direction test — locked: catalogue rule.** Up drive when the open is within 10% of the range low (`(O − lo) / range ≤ OpenExtremePct`, 0.10); down drive mirrored. The port's "09:45 close in the outer third" is not used. (§4 step 3, §5a.)
2. **Pullback depth — locked: apply the 30% test.** A pullback qualifies only when it retraces ≥ 30% of the drive (`PullbackPct` 0.30). (§4 step 4, §5a.)
3. **Pivot timeframe — locked: 5-minute.** Keep the port's 5-minute Data2 pivots; 1-minute only as a later sensitivity. (§2, §4 step 4.)
4. **Median opening range — locked: port median.** Keep the port's sum of the three 5-minute TOD Range slot medians. (§4 step 2.)
5. **Primary target — locked: 1.5 R.** `TargetMode = R15` primary; the 11:30 ET time stop applies in every cell (R1, R15, Trail). (§5, §8.1.)
6. **File — locked: rebuild in place.** Rebuild `sandbox/_PS_07_OpenDrive.Strategy.CS` in place, keeping the file and class name. (Current code, §12.)

## 15. Sources
Cat. PS-07 (§3.1), §2.1–2.3; `docs/engines-manual.md` §3.16; `specs/strategies/00-programme-overview.md` rev 1.24; `specs/m-port-spec.md`; code on `origin/main` @ `69fc5b1`: `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_TodNormaliser.Function.CS`, `_PriceActionEngine.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Classify at 09:45; range ≥ 0.6 × median | §4 steps 1–2; §14 item 4 |
| Open within 10% of opposite extreme | §4 step 3; §14 item 1 |
| Pullback ≥ 30% with HL; buy-stop above it | §4 steps 4–5; §14 items 2–3 |
| Stop HL − 1 tick, floored | §5 |
| Target 1.0 R / 1.5 R / trail; time stop 11:30 | §5; §14 item 5 |
| Sweep 6 cells | §8.1 |
| K-RT, K-DR; kill vs 09:45 market entry | §10; §11 |
