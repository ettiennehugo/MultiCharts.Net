# PS-02 full-spec rebuild: check D (D2) and the per-rule journal assertions

> **Percent inputs are fractions (0–1), per PR #200.**


**Rev 4, Tuesday 8 Dec 2026 (ET): PS-02 decisions 1, 3 and 6 (Ettienne 2026-12-08; code in PR #192). §1 recipe: Data3 1-day, `SizingMode = ThreeCap`, `AdvDataStream = 3` for OLD / PARITY / PRIMARY, date range starts in 2024; E08: CL and 6E rows in code, no longer refused; §6 item 2: mechanics `MechanicsStopWidth` allowance in code.** **Rev 3, Sunday 6 Dec 2026 (ET): Ettienne turned EntropyFilter off by default (the input is kept; on remains a catalogue sweep option), after Analyst's native recheck of `b89cd61`. Rev 2 (3 Dec): Ettienne's answers of 2026-12-03 (risk-percentage sizing with no other cap, calendar-coverage gaps trade with a Warning, the repo's `NoEntryMinutesBeforeFlat` cutoff, GX §8.6 amended). Rev 1 (earlier that day): first version.** Coder (Cursor Agent) for Analyst and Ettienne. Source of truth: the PS-02 section of
**Rev 3, Sunday 6 Dec 2026 (ET): Ettienne turned EntropyFilter off by default (the input is kept; on remains a catalogue sweep option), after Analyst's native recheck of `b89cd61`. Rev 2 (3 Dec): Ettienne's answers of 2026-12-03 (risk-percentage sizing with no other cap, calendar-coverage gaps trade with a Warning, the repo's `NoEntryMinutesBeforeFlat` cutoff, GX §8.6 amended). Rev 1 (earlier that day): first version.** Coder (Cursor Agent) for Analyst and Ettienne. Source of truth: the PS-02 section of
`specs/batch1-full-spec-plan.md` (PR #149, `4bad5e6`) and `specs/strategies/01-ps-02-balance-break-close.md` Rev 1.6.
Check D is **D2** (Confirmed by Ettienne 2026-11-29): the rebuild is compared trade by trade with the engines-manual port, which
stays at commit `621df46` (`origin/main` before this PR) as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`. Every place the port
deviates from the spec is listed below with its reason; any trade difference not covered by an entry is a D1-fallback trigger.

## 1. Runs

| Run | File | Inputs | Purpose |
|---|---|---|---|
| OLD | port `621df46`, compiled as a slot copy `_TestNN` (header section 22) | defaults (1 contract, 0.30 W, single 1 W target) | the D2 reference |
| PARITY | rebuild | `Variant = BookSpec`, `FailedBreakExit = false` (rest default; `RiskFractionPct` 0.01) | entries and first exits trade-for-trade with OLD. The rebuild sizes from risk (there is no fixed-contracts input), so a trade with q >= 2 exits half at T1 (PS02LT1, the OLD single target) and trails the runner (BookSpec BE / 30m trail): the first exit row is compared, the rest is tagged E02 / E10. A q = 1 trade (`ExitAtT1`) exits whole at T1, identical to OLD |
| PRIMARY | rebuild | defaults (Primary, risk-sized, 0.25 W, failed-break on, scale-out + EX-05, `EntropyFilter` off) | spec acceptance (check E) and the journal assertions. This is the config Analyst validated as PRIMARY-NOENT on `b89cd61` (11 trades) |

All three: `@ES` Data1 1-minute + Data2 5-minute (same instrument), 24h CME Globex template, Exchange time zone,
2024-01-01 to 2024-12-31 (validation, 1-minute bars; the date range starts in 2024), IC $100,000, commission / slippage per Prog 4, Bar Magnifier **off**,
IOG off, `TraceLevel = Journal`. Nothing from 2025-01-01 on.

**Daily series for ThreeCap (rev 4, Ettienne 2026-12-08 PS-02 decision 3: keep ThreeCap).** All three runs also get **Data3 = 1-day** (same instrument, session template and time zone), `SizingMode = ThreeCap` and `AdvDataStream = 3`. ThreeCap stops at StartCalc with an Error when there is no daily series (`AdvDataStream` 0, not a 1-day series, or Data1), so without Data3 no rebuild run trades. The OLD port at `621df46` has no `SizingMode` / `AdvDataStream` input (it trades 1 contract); it gets the same Data3 so all three charts have the same data layout. (Before rev 4 this recipe read 2023-01-01 to 2024-12-31 and said "Development runs (2016-06 to 2022-12-31) are smoke only"; the 2024 start replaces that.)

## 2. Tools

`tools/ps02-d2/ps02_d2.py` (Python 3.9+, standard library; its self-test runs in `tests/Ps02Tests/run.sh`):

```bash
# D2: OLD vs PARITY (exit 1 when a difference is UNEXPLAINED)
python3 tools/ps02-d2/ps02_d2.py compare --old MCJournal_<oldRunId>.csv --new MCJournal_<parityRunId>.csv --new-trace MCSignal<...>.csv
# per-rule journal assertions on PRIMARY (and PARITY), long and short reported separately
python3 tools/ps02-d2/ps02_d2.py assert --journal MCJournal_<primaryRunId>.csv --trace MCSignal<...>.csv --early-close 2023-11-24=1315,2023-07-03=1315,2024-07-03=1315,2024-11-29=1315,2024-12-24=1315
```

`assert` also checks sizing: each ARM's quantity is the largest whole number whose risk to the widened stop fits `riskPct` of the ARM's `equity()` (no other cap). `--chart-tz` (default `America/Chicago`) is the chart / Exchange zone; ET rules are evaluated in `America/New_York`.
The trace CSV is process-wide: filter it to the run's `runId` first when several runs share it.

## 3. Expected differences (port at 621df46 vs the spec)

| Id | The port does | The spec / rebuild does | Reason | D2 effect (PARITY) |
|---|---|---|---|---|
| E01 | delta = 2 ticks fixed; the BookSpec noise test uses ATR14 on Data1 (1-minute) | delta = max(DeltaMinTicks x tick, 0.10 x ATR5), ATR5 = ATR14 on the 5m series, for the counters and the noise test | spec 01 section 4 items 2 and 7 | an acceptance or noise / too-wide decision can flip on high-ATR days |
| E02 | single 1 W target, no BE, no trail | ScaleOutThenRunner 50%; BookSpec BE entry + 0 after T1 and the 30m trail (best 30m close - 0.5 W) with a hard exit on a 30m close back inside the VA | spec 01 section 5 / A2-41 | none at q = 1 (T1 exits everything); PRIMARY only |
| E03 | no M-EVENT blackout | tier-1 blackout -2 / +10 delays the entry (no attempt used); optional news exit. `allowPartialCoverage = true`: a day with a calendar coverage gap trades, with one Warning per day naming the kinds | Prog 7.6; Ettienne 2026-12-03 ("Allow trading but log a warning") | OLD trades inside a blackout are missing in PARITY (`SKIP event-blackout`); coverage-gap days are not a difference (Warning only) |
| E04 | skips the day only when `rollOn(1)` is true on the bar | no entry on an `IsRollWindow` day and none while the composite spans the splice (`SKIP roll-window` / `roll-warmup`) | spec 01 section 4 item 3 + roll row | OLD trades in the roll window and the n sessions after the splice are missing |
| E05 | `NoEntryMinutesBeforeFlat` 25 against the date-aware flat-by cutoff (already in the port) | the same, unchanged (catalogue 2.1: no new entries after 15:30, flat by 15:55; an early close moves it to session end - 5 - 25). The 60-minute early-close window is dropped | Ettienne 2026-12-03 | none; listed so nobody looks for the dropped 60-minute window |
| E06 | acceptance closes counted only inside 09:45-14:30 | counted over all RTH 5m closes; the signal bar must close in the window | spec 01 section 4 item 4 reads "consecutive closed 5m bars"; the window applies to the signal bar (item 3) | an entry can come 1 bar earlier at 09:45 (two closes from 09:40); after 14:30 the day ends with `SKIP outside-window` |
| E07 | target order PS02LT / PS02ST | T1 order PS02LT1 / PS02ST1 (GX ScaleOutThenRunner); PS02LT / PS02ST is the optional runner destination | GX naming (spec 01 section 5) | same price and time, different exit order name |
| E08 | cost floor hard-coded at 14 ticks | the M-INSTR profile floor (ES 14); a missing cost row is an Error with no trades | Prog 9 item 1 / M-INSTR 9.1 | none on ES; NQ has a cost row since #185 (Future:NQ 948, floor 19; MNQ 172, floor 35; Stock:SPY / Stock:AMD 3, floor 30; Confirmed by Ettienne 2026-12-08), so the rebuild runs on NQ and MNQ with a 19- / 35-tick floor. CL and 6E now have rows in code (PR #192: Future:CL 1472, floor 15 ticks; Future:6E 1117, floor 18 ticks) and are no longer refused |
| E09 | no failed-break exit | FailedBreakExit: 2 closes < vah - delta exits at market (INVALIDATION), before and after T1 | spec 01 section 5 (EX-10) | off in PARITY; PRIMARY only |
| E10 | 1 contract; skip when 1 contract risks more than 1% of equity (widened stop) | qty = floor(equity x RiskFractionPct / (\|entry - widened stop\| x BPV)) on the chart (`stopLossBasedPositionSize`) and in Portfolio Trader (`sizeForRisk`, equity base from Portfolio); qty 0 skips with `size 0 (risk too small for stop)`; no other cap | Ettienne 2026-12-03 ("Sizing should be determined by the risk percentage") | the OLD skip (1 contract above 1% risk) is the same condition as qty 0 at 1%, so those days match; q >= 2 trades differ after the first exit (E02) |
| E11 | 0.30 W stop, noise / too-wide skips always on | Primary 0.25 W, no noise / too-wide skips (BookSpec keeps them), EX-05 runner trail | spec 01 sections 4, 5 | PRIMARY only |
| E13 | the 1 W limit simply fills | a fill at or past the planned T1 logs T1-SKIPPED and trails the whole position | GX T1-SKIPPED (spec 01 section 5) | rare: a gap past T1 at the entry bar; the PARITY trade exits by stop or flat-by instead |
| E14 | entropy veto on (Hnorm > 0.93 skipped; the port and the `b89cd61` PRIMARY each made 1 trade) | `EntropyFilter` default is false; on remains a catalogue sweep option | Ettienne 2026-12-06, after Analyst's native PRIMARY-NOENT run of 11 trades | PARITY/PRIMARY gain the days the port skipped on entropy; `compare` tags a new trade `E14-entropy-off` when the day's Hnorm is above 0.93 |

Not a difference (checked): the entry order and fill (MarketNextBar on Data1), the composite, `IsBalanced(1, 3, 0.6)`,
the V-score and its alignment, the 1% risk budget (the port's skip when 1 contract risks more than 1% is quantity 0 here), the date-aware flat-by (15:55 ET, early close
minus 5) and the `NoEntryMinutesBeforeFlat` 25-minute cutoff, one attempt per day. A day that the port trades and the rebuild
skips with `no-composite` or `no-balance` is **not** auto-explained: investigate it. A rebuild skip of `entropy` can only happen when the filter is turned on (a sweep cell); it is also not auto-explained.

## 4. Per-rule journal assertions (`assert`)

Each rule is reported for long and short separately: `entry-window` (ARM in 09:45-14:30 ET, at most one entry per Globex day),
`sizing` (ARM quantity = floor(equity x riskPct / risk per contract); since T-SR2 / #159 the size is the shared sizer q = min(qA, qR, qV), so a q below the risk figure is a cap, not a failure: check the `SIZE Info` line's bind), `stops` (widened stop no tighter than the structural stop, at least the profile floor from the entry), `targets` (T1 beyond the
entry; PS02LT1 fills at or better than T1), `scale-outs` (ARM t1Qty = floor(q / 2), q = 1 per SingleLotMode; the PS02LT1 row
is half the position), `break-even` (BookSpec only, after T1), `trailing` (TRAIL stops one-way, only after T1 / T1-SKIPPED),
`time-stops` (none), `flat-by` (every exit the same day, by 15:55 ET or early close - 5), `same-bar` (no exit before the entry),
`failed-break` (INVALIDATION only with FailedBreakExit on), `skips` (reason vocabulary of spec 01 section 9), `t1-skipped`
(EXIT t1Skipped flags have a T1-SKIPPED line), `holdout` (nothing on or after 2025-01-01).

## 5. Native results and the entropy default (Analyst)

**Recheck of `b89cd61`, recorded Sunday 6 Dec 2026 (ET).** 0 assert failures, 0 unexplained D2 differences, Portfolio Trader byte-identical to the chart.
PRIMARY (`EntropyFilter` still true on that commit) made 1 trade. PRIMARY-NOENT (`EntropyFilter = false`) made **11 trades**, with the T1 scale-out `floor(q / 2)` verified on q = 2 and q = 3 and a q = 1 trade exiting whole at T1. 46 calendar-gap Warnings (GDP 45, PCE 1) traded. The `no-balance` overlap diagnostic had a median of 9%.

**Ettienne 2026-12-06:** turn the entropy filter off by default. The input is kept; on is still a catalogue sweep option. The rebuild default now matches the natively validated NOENT run (11 trades).

The earlier funnel, from the `81b04f7` / `b89cd61` PRIMARY trace (entropy on, about 512 Globex days, also 1 trade — a short on 2023-05-12 — matching the port at `621df46`):
about 25 roll-window / roll-warmup, **437 no-balance**, **44 entropy** (Hnorm above 0.93), 10 setup days. On those days 3 had a V-aligned accepted break (the 2023-05-12 short traded; 2024-01-30 and 2024-09-19 were skipped on the old fixed-2-contract budget, stops of 119 and 222 ticks from gap-open breaks far from the edge) and 8 logged a `v-against` break (V of 0 or against the side; 2023-05-12 had one of each).
Findings:

- `IsBalanced(1, 3, 0.6)` is called exactly as spec 01 section 4 item 1 writes it, on the Own RTH profiles of Data1, the same call and settings as PS-01 and AV-11 (PS-01 logged 21 accepted breaks and 9 trades on the same data with the same filter, no entropy veto). No wiring fault was found: 54 of about 512 days (about 10%) are balanced under a pairwise 60% overlap of the narrower value area on three consecutive RTH sessions, with composite widths of 12 to 45 points.
- The entropy veto was the strongest filter: 44 of the 54 balanced days fail `Hnorm <= 0.93`, and every day that passed sat at 0.914-0.927, so the threshold lay inside the distribution. `Hnorm` here is H / ln(dense 1-tick rows of the composite), not necessarily Keller's binning, so 0.93 may not transfer. That is why the default is now off.
- `no-balance` skips carry the overlap of each consecutive pair (`VA overlap of the narrower, oldest pair first: 71.2% 38.5%`); the native median overlap among those skips was 9%.
- Risk sizing at IC $100,000 and 1% ($1,000) skips any stop wider than about 80 ticks per contract (`size 0 (risk too small for stop)`).

## 6. Floor-widening diagnostic and the open PS-02 items (2026-12-08)

**Why no stop was widened natively (Analyst, #185 check).** The Primary structural stop is `edge -/+ StopWidthW x W` with StopWidthW 0.25 (0.50 allowed, BookSpec 0.30), measured from the signal close, which is beyond the edge. So the structural distance is at least 0.25 W. Composites on ES are 12-45 points wide, i.e. 0.25 W is 3-11 points = 12-45 ticks, against an ES floor of 14 ticks. The floor can only bind on a narrow composite, so it is expected that the path was not exercised, not a wiring fault.

**Journal field (logging only, no trade change).** Every `PS-02 ARM` line now ends with `floorTicks(<n>) floorWidened(yes|no)`. `floorWidened` is yes when the sent stop is farther from the planned entry than the structural stop. `ps02_d2.py assert` prints one summary line, `floor widening: floorTicks(..) tick(..); long x of n ARMs widened, short y of m`, and lists the widened ARMs. Older traces without the field are counted by comparing the distances.

**Exercising the widening on purpose.** Two ways, neither changes a default:
1. Run PS_02 on `@MES` (floor 20 ticks = 5.00 points) instead of `@ES` (14 ticks = 3.50 points): the floor is 1.43x larger in points, so a narrow composite is likelier to bind. Still not guaranteed.
2. Guaranteed: allow a smaller stop multiple for a mechanics run. **Decided and in code (rev 4; Ettienne 2026-12-08, PS-02 decision 1; PR #192):** set `MechanicsStopWidth = true` (bool, default false, last input). Only then may `StopWidthWLong / StopWidthWShort` take a value in (0, 0.25), e.g. 0.05; normal runs keep {0.25, 0.50}, and BookSpec ignores `StopWidthW*` (0.30 W). StartCalc logs one Info line "MECHANICS RUN" (via `traceAlways`, so it is on disk at any `TraceLevel`); with the flag false, a value below 0.25 is an invalid-inputs Error naming `MechanicsStopWidth`. Use `Variant = Primary`. A mechanics run is not a normal run and its results are not used for acceptance (spec 01 section 8).

**Skip vocabulary.** Since T-SR2 / #159 PS_02 logs `PS-02 SKIP size 0 (sizer): ...` when the shared sizer returns 0. The D2 tool's reason list now accepts it (tagged E10-risk-sizing), beside the old `size 0 (risk too small for stop)`.

**Sizing assertion.** `assert` used to require the ARM quantity to equal floor(risk budget / unit risk). With the shared sizer, q = min(qA, qR, qV) can be lower when the allocation or ADV cap binds. It now fails only when q is **above** the risk quantity; a lower q is listed under `sizing: n ARM(s) below the risk quantity (sizer cap, not a failure)` and is checked against the `SIZE Info` line's bind.
