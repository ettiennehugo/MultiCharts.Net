# PS-02 full-spec rebuild: check D (D2) and the per-rule journal assertions

**Rev 1, Thursday 3 Dec 2026 (ET).** Coder (Cursor Agent) for Analyst and Ettienne. Source of truth: the PS-02 section of
`specs/batch1-full-spec-plan.md` (PR #149, `4bad5e6`) and `specs/strategies/01-ps-02-balance-break-close.md` Rev 1.6.
Check D is **D2** (Confirmed by Ettienne 2026-11-29): the rebuild is compared trade by trade with the engines-manual port, which
stays at commit `621df46` (`origin/main` before this PR) as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`. Every place the port
deviates from the spec is listed below with its reason; any trade difference not covered by an entry is a D1-fallback trigger.

## 1. Runs

| Run | File | Inputs | Purpose |
|---|---|---|---|
| OLD | port `621df46`, compiled as a slot copy `_TestNN` (header section 22) | defaults (1 contract, 0.30 W, single 1 W target) | the D2 reference |
| PARITY | rebuild | `Variant = BookSpec`, `Contracts = 1`, `SingleLotMode = ExitAtT1`, `FailedBreakExit = false` (rest default) | trade-for-trade with OLD; with q = 1 the whole position exits at T1 (PS02LT1), so BookSpec's BE / 30m trail never act |
| PRIMARY | rebuild | defaults (Primary, 2 contracts, 0.25 W, failed-break on, scale-out + EX-05) | spec acceptance (check E) and the journal assertions |

All three: `@ES` Data1 1-minute + Data2 5-minute (same instrument), 24h CME Globex template, Exchange time zone,
2023-01-01 to 2024-12-31 (validation, 1-minute bars), IC $100,000, commission / slippage per Prog 4, Bar Magnifier **off**,
IOG off, `TraceLevel = Journal`. Development runs (2016-06 to 2022-12-31) are smoke only. Nothing from 2025-01-01 on.

## 2. Tools

`tools/ps02-d2/ps02_d2.py` (Python 3.9+, standard library; its self-test runs in `tests/Ps02Tests/run.sh`):

```bash
# D2: OLD vs PARITY (exit 1 when a difference is UNEXPLAINED)
python3 tools/ps02-d2/ps02_d2.py compare --old MCJournal_<oldRunId>.csv --new MCJournal_<parityRunId>.csv --new-trace MCSignal<...>.csv
# per-rule journal assertions on PRIMARY (and PARITY), long and short reported separately
python3 tools/ps02-d2/ps02_d2.py assert --journal MCJournal_<primaryRunId>.csv --trace MCSignal<...>.csv --early-close 2023-11-24=1315,2023-07-03=1315,2024-07-03=1315,2024-11-29=1315,2024-12-24=1315
```

`--chart-tz` (default `America/Chicago`) is the chart / Exchange zone; ET rules are evaluated in `America/New_York`.
The trace CSV is process-wide: filter it to the run's `runId` first when several runs share it.

## 3. Expected differences (port at 621df46 vs the spec)

| Id | The port does | The spec / rebuild does | Reason | D2 effect (PARITY) |
|---|---|---|---|---|
| E01 | delta = 2 ticks fixed; the BookSpec noise test uses ATR14 on Data1 (1-minute) | delta = max(DeltaMinTicks x tick, 0.10 x ATR5), ATR5 = ATR14 on the 5m series, for the counters and the noise test | spec 01 section 4 items 2 and 7 | an acceptance or noise / too-wide decision can flip on high-ATR days |
| E02 | single 1 W target, no BE, no trail | ScaleOutThenRunner 50%; BookSpec BE entry + 0 after T1 and the 30m trail (best 30m close - 0.5 W) with a hard exit on a 30m close back inside the VA | spec 01 section 5 / A2-41 | none at q = 1 (T1 exits everything); PRIMARY only |
| E03 | no M-EVENT blackout | tier-1 blackout -2 / +10 delays the entry (no attempt used); strict calendar coverage (`allowPartialCoverage` false) blocks coverage-hole days; optional news exit | Prog 7.6 | OLD trades inside a blackout / coverage hole are missing in PARITY (`SKIP event-blackout`) |
| E04 | skips the day only when `rollOn(1)` is true on the bar | no entry on an `IsRollWindow` day and none while the composite spans the splice (`SKIP roll-window` / `roll-warmup`) | spec 01 section 4 item 3 + roll row | OLD trades in the roll window and the n sessions after the splice are missing |
| E05 | flat-by only | on a CME early-close day no entry in the last 60 minutes before the close (PROPOSED) | Prog 7.6 | OLD trades after close - 60 on half days are missing (`SKIP early-close`) |
| E06 | acceptance closes counted only inside 09:45-14:30 | counted over all RTH 5m closes; the signal bar must close in the window | spec 01 section 4 item 4 reads "consecutive closed 5m bars"; the window applies to the signal bar (item 3) | an entry can come 1 bar earlier at 09:45 (two closes from 09:40); after 14:30 the day ends with `SKIP outside-window` |
| E07 | target order PS02LT / PS02ST | T1 order PS02LT1 / PS02ST1 (GX ScaleOutThenRunner); PS02LT / PS02ST is the optional runner destination | GX naming (spec 01 section 5) | same price and time, different exit order name |
| E08 | cost floor hard-coded at 14 ticks | the M-INSTR profile floor (ES 14); a missing cost row is an Error with no trades | Prog 9 item 1 / M-INSTR 9.1 | none on ES; NQ has no cost row yet (T-C1), so the rebuild refuses NQ |
| E09 | no failed-break exit | FailedBreakExit: 2 closes < vah - delta exits at market (INVALIDATION), before and after T1 | spec 01 section 5 (EX-10) | off in PARITY; PRIMARY only |
| E10 | 1 contract | 2 contracts (chart), sizeForRisk in Portfolio Trader; skip (never resize) above MaxRiskPct | spec 01 section 6 | PARITY uses Contracts = 1 |
| E11 | 0.30 W stop, noise / too-wide skips always on | Primary 0.25 W, no noise / too-wide skips (BookSpec keeps them), EX-05 runner trail | spec 01 sections 4, 5 | PRIMARY only |
| E13 | the 1 W limit simply fills | a fill at or past the planned T1 logs T1-SKIPPED and trails the whole position | GX T1-SKIPPED (spec 01 section 5) | rare: a gap past T1 at the entry bar; the PARITY trade exits by stop or flat-by instead |

Not a difference (checked): the entry order and fill (MarketNextBar on Data1), the composite, `IsBalanced(1, 3, 0.6)`,
the V-score and its alignment, the entropy veto, the risk budget (1% of equity), the date-aware flat-by (15:55 ET, early close
minus 5) and the `NoEntryMinutesBeforeFlat` 25-minute cutoff, one attempt per day. A day that the port trades and the rebuild
skips with `no-composite`, `no-balance` or `entropy` is **not** auto-explained: investigate it.

## 4. Per-rule journal assertions (`assert`)

Each rule is reported for long and short separately: `entry-window` (ARM in 09:45-14:30 ET, at most one entry per Globex day),
`stops` (widened stop no tighter than the structural stop, at least the profile floor from the entry), `targets` (T1 beyond the
entry; PS02LT1 fills at or better than T1), `scale-outs` (ARM t1Qty = floor(q / 2), q = 1 per SingleLotMode; the PS02LT1 row
is half the position), `break-even` (BookSpec only, after T1), `trailing` (TRAIL stops one-way, only after T1 / T1-SKIPPED),
`time-stops` (none), `flat-by` (every exit the same day, by 15:55 ET or early close - 5), `same-bar` (no exit before the entry),
`failed-break` (INVALIDATION only with FailedBreakExit on), `skips` (reason vocabulary of spec 01 section 9), `t1-skipped`
(EXIT t1Skipped flags have a T1-SKIPPED line), `holdout` (nothing on or after 2025-01-01).
