# PS-07 · Open-drive / one-way open: first-pullback continuation — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `OpenExtremePctLong` / `OpenExtremePctShort` 0.10 (the catalogue's "within 10% of the range extreme"), `PullbackPctLong` / `PullbackPctShort` 0.30 (the catalogue's "pullback of ≥ 30% of the drive"). No 0–100 values and no /100 formulas. `DriveMultLong` / `DriveMultShort` and the target multiples are multiples, not percentages.

**Rev 1.4 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.4 applies Coder's conditional-pass re-check of Rev 1.2 (`5ad2a53`) on Draft PR #252, which found every earlier finding (B1–B6, I1–I12, nits 1–10) resolved. R1: the pending HL stop keeps the `armed && !GxArmed` fill check first and calls `exitPlan` again on a pending resend whenever `q != m_restQty || !GxArmed` (`PS-01:1075`), so GX's planned exit quantity and the Portfolio Trader plan never diverge if `proposeSize` changes `q` (§4 step 5, §5). R2: `GxMinutesToNews = minutesToNews()` before every `exitBar()`, through a private helper as in `PS-25:706,1062` / `PS-02:859,1173`, with `GxConfig.NewsExitMinutes = NewsExitMinutes`, so `NewsExitMinutes` (0–120) and the news entry gate stay live (§5). Wording polish from the same re-check: `EntryValidUntilHHMM <= TimeStopHHMM` (§5, §8.1). Ettienne's Rev 1.3 decisions stay locked; 0 open questions remain. Coder needs no further re-check; Draft PR #252 is ready for Ettienne's go-ahead to mark it ready and merge. Docs only.

**Rev 1.3 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.3 locks the two Rev 1.2 follow-ups with Ettienne's approval of 2026-12-27 (answers to "Batch 3 follow-ups from Coder's review"): §14 item 1 now also requires the 09:45 close to sit in the drive half of the 09:30–09:45 range (`close0945 ≥ (hi + lo) / 2` long, `≤` short), alongside the open-within-10% test; §14 item 4 uses a 20-session rolling median of 09:30–09:45 high-low ranges (host-kept ring, `tod-warmup` skip until 20 ranges are stored) instead of the port's 1-minute-sum TOD median. Both items are marked **Locked by Ettienne (2026-12-27)**. The body is aligned with these choices; 0 open questions remain. Pending only Coder's quick re-check on Draft PR #252. Docs only.

**Rev 1.2, Sunday 27 Dec 2026 (CT).** Rev 1.2 folds in Coder's read-only technical review of Draft PR #252 (B1–B6, I1–I12 and nits 1–10, checked against the live code on this branch). For PS-07: the 11:30 ET time stop is `GxInvalidate = true` on the first closed Data1 bar at or after `TimeStopHHMM`, not a host-sent `PS07LX` / `PS07SX`, and `FlatByHHMM = 1130` is forbidden (B1); `FinalTargetUnit = ETriggerUnit.RMultiple` with `FinalTargetValue` = 1.0 / 1.5 (B2); `BreakEven = EBreakEven.Off` in every cell (B3); Long/Short pairs are named `XLong` / `XShort` (B4); the median opening range is recommended as a 20-session ring of 09:30–09:45 high-low ranges, reopened for Ettienne in §14 (B5; locked in Rev 1.3); §12 lists the `SandboxCompile` updates (`flatBy` / `gx` → 135, `books >= 85` → `84`) and keeps the own-entry `entryOpen()` pattern (B6); the pending stop-entry lifecycle is defined (I4); the EX-05 trail uses the PS-25 wiring (I5); `GxMinutesToNews` is set before `exitBar()` (I6); order names are distinct (I8); the four internal conflicts are settled: first HL locks, pullback-depth formula, drive-half close check, side first (I9); the off-MC layout follows PS-25 (I11); the roll gate is `IsRollWindow(day) || rollOn(1)` (I12); `barMinutes(1)` is a private helper (nit 1); `TargetMode` is renamed `ExitMode` (nit 3); enum and HHMM inputs get explicit ranges (nit 4); CL/GC replication takes its open clock from the M-INSTR session rows (nit 9); drive and pullback state lives in member variables, not deep `Bars[k]` reads (nit 10). Ettienne's Rev 1.1 decisions stay locked except §14 item 4, which B5 reopens, and §14 item 1, which gains a follow-up (both locked in Rev 1.3). Docs only.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all six §14 items with Ettienne's approval of 2026-12-27 ("Yes, the above looks good"): the catalogue drive test (the open within 10% of the range extreme opposite the drive); the 30% pullback depth test; 5-minute pivots; the port's sum of the three 5-minute TOD Range slot medians as the median opening range; primary target 1.5 R, with the 11:30 ET time stop in every cell; rebuild `sandbox/_PS_07_OpenDrive.Strategy.CS` in place. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Pending Coder's technical review. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 3 spec for PS-07 (build-order row 10 on the *Strategy-planning phase* Page), written for Coder's technical review. Checked against `origin/main` @ `69fc5b1` (after PR #251 merged): `specs/trading-idea-catalogue.md` (PS-07 §3.1, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.24, `specs/strategies/07-ps-25-dvp-rail-continuation.md` rev 1.3 (format), `docs/engines-manual.md` §3.16 (example 19), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_TodNormaliser.Function.CS`, `_PriceActionEngine.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. Rules the sources did not settle were marked **PROPOSED** and listed in §14; rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only.

## 1. Purpose and edge (with sources)
- **Mechanism.** An open-drive means one side (often overnight-informed or institutional) is executing urgently. Late responsive traders who fade the drive are forced out on the first pullback failure (Cat. PS-07).
- **Source.** R1 S5; Dalton opening types; Keller B2 15.7 ("do nothing 0–5 min") (Cat. PS-07).
- **Evidence.** **B (+) for the behaviour:** open-drive continuation 62.5% (n = 793); one-way opens positive in 7/7 markets; first-candle direction worth about +0.1 R (Krueger ORB replication). **Setup untested.** ORB as a whole nets about 0 (B, 0). Lit: Indep.
- **Question this host answers:** does the first-pullback HL entry on drive days beat entering at 09:45 market in the drive direction by ≥ 0.05 R (Cat. PS-07 Kill)?
- **Frequency (est.):** 3–6 per month per instrument. **Fails when:** the drive is news-driven and mean-reverts; low-volatility regimes.

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL (09:00 open), GC (08:20 open); 1m/3m/5m (Cat. PS-07). ES first; CL/GC only as later replications (K-DR). If PS-07 is replicated on CL/GC, the opening clock (the open, the 15-minute drive end and the times measured from the open) is taken from the M-INSTR regular-session rows, as `_TS_04_CLGCPit` does (SR-7: CL 09:00 ET, GC 08:20 ET), not hard-coded (`tests/SandboxCompile/Program.cs:334` checks that TS-04 has no hard-coded CL clock).
- **Chart layout (sandbox port).** Data1 = @ES 1-minute, Data2 = @ES 5-minute, dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream`.
- **Signal stream.** The drive is measured on closed Data1 1-minute bars from 09:30 to 09:45 ET. The pullback pivot is read on the 5-minute Data2 stream in the port (`PriceActionConfig.dataStream = 2`); the catalogue says "1m/3m HL". Locked: keep the 5-minute pivots (§14 item 3).
- **GX `ExitMarket.BarMinutes`** = Data1 minutes (`barMinutes(1)`), not the pivot stream's minutes (spec 07 rev 1.3, PR #250). `barMinutes(int ds)` is a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`, not a base-class member.
- **Lookback.** Data1 reads past `MaxBarsBack` 49 fail (Analyst MC17 note, e.g. `sandbox/_PS_16_LVNSlowApproach.Strategy.CS:175`). The drive range, the drive extreme `D`, the pullback low / high and the 20-session opening-range ring are kept in member variables updated bar by bar, never rebuilt from deep `Bars[k]` reads.

## Current code on `main` (checked on `origin/main` @ `69fc5b1`)
`sandbox/_PS_07_OpenDrive.Strategy.CS` (class `_PS_07_OpenDrive`, base `_VolumeProfileFuturesBase`, 312 lines) is the 2026-11-15 port of engines-manual example 19 plus shared fixes. Not a full-spec build. No sandbox file derives from it. It is in `SizerBatch2` (`tests/SandboxCompile/Program.cs:486`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Drive range | 09:30–09:45 range ≥ 0.6 × median 15-minute opening range (20 sessions) | `range >= driveMult × m_medSum`, `driveMult` 0.6 marked PLACEHOLDER; `m_medSum` = sum of the three 5-minute TOD Range slot medians (09:34, 09:39, 09:44) |
| Drive direction | open within 10% of the range extreme opposite the drive, and the 09:45 close in the drive half of the range (locked, §14 item 1) | 09:45 close in the outer third of the range (`c >= m_hi − range / 3`) |
| Pullback | first pullback of ≥ 30% of the drive that prints a 1m/3m HL | first PA pivot low labelled `HL` on Data2; no 30% depth test |
| Entry | buy-stop above the HL | stop order 1 tick above the confirming 5m bar's high (`BarsOfData(2).High[0] + tick`), re-sent while pending; `sandboxBook()` present |
| Stop | HL − 1 tick, floored | `p.price − tick`, widened by `optionalCostFloor(1)` |
| Target | 1.0 R / 1.5 R / trail; time stop 11:30 | no target; exit at 11:30 (`tod >= Cfg.timeStop`) |
| Attempts | one trade per day | `m_done` |
| Exits | embedded `_GenericExit` | local `sendExits()` |
| PortfolioFamily | `"PS"` | no override |
| IOG | disabled | present |

## 3. Engines
- **M-TOD (port only; replaced, locked §14 item 4):** the port sets `TodMetrics = ETodMetric.Range`, `TodSessions = 20`, `TodMinSessions = 10`, `TodBucketMinutes = 5`. `TodNormaliser` is `internal` on `_CustomSignal` (`_CustomSignal.Strategy.CS:1402`); `bool Valid(ETodMetric m)` and `double Median(ETodMetric m)` (`_TodNormaliser.Function.CS:96–99`). M-TOD `Range` is the **sum** of the 1-minute bar ranges in a bucket (`_TodNormaliser.Function.CS:5,41,147–149`), so the port's `m_medSum` is a median sum of fifteen 1-minute ranges, while `range` is the 15-minute high-low, which is always smaller; `0.6 ×` that median would be much stricter than the catalogue's "median 15-min opening range". **Locked by Ettienne (2026-12-27) (B5):** the host keeps its own 20-session ring of completed 09:30–09:45 high-low ranges (like PS-08's `m_ibHist`, `sandbox/_PS_08_NarrowIbBreak.Strategy.CS:174`) and uses their median; see §4 step 2 and §14 item 4. M-TOD is then not needed by PS-07.
- **PRICEACTION:** `PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 2` (port); `PriceActionEngine`, `IsWarm`, `NewPivotLow` / `LastLow(0)`, `NewPivotHigh` / `LastHigh(0)`, `_Pivot.price`, `_Pivot.label`, `EPivotLabel.HL` / `EPivotLabel.LH`.
- **F-SESS:** `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey`. The RTH open is `Session.rthOpen`.
- **M-EVENT**, **M-INSTR**, embedded `_GenericExit`. Keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
1. **Opening range.** From closed Data1 bars with ET close time in (09:30, 09:45]: `hi`, `lo`, `range = hi − lo`; the RTH open `O = Session.rthOpen`.
2. **Range test (classified at 09:45).** `range ≥ DriveMultLong × median15`, `DriveMultLong` 0.6 (sweep {0.6, 1.0}). **Locked by Ettienne (2026-12-27) (B5, §14 item 4):** `median15` = the median of the host's ring of the last 20 completed sessions' 09:30–09:45 high-low ranges (prior sessions only; today's range is stored after the test, as PS-08 stores its IB width). Fewer than 20 stored ranges: not classified, skip `tod-warmup`. This replaces the Rev 1.1 choice of the port's sum of the three same-slot 5-minute TOD Range medians, which is in different units from `range`. Roll-window sessions are still stored (ranges, not levels).
3. **Side first, then drive test (locked, §14 item 1; I9).** Determine the direction first: `close0945 > O` → long candidate; `close0945 < O` → short candidate; `close0945 = O` → no drive (skip `no-drive`). Only the candidate side's inputs apply, so there is no tie between the long and short tests. Up drive when `(O − lo) / range ≤ OpenExtremePctLong` (0.10) — the open is within 10% of the range low (Cat. PS-07) — **and** the 09:45 close is in the drive (upper) half of the 09:30–09:45 range, `close0945 ≥ (hi + lo) / 2` (rev 1.2 addition, **locked by Ettienne (2026-12-27)**, §14 item 1). The port's "09:45 close in the outer third" is not used.
4. **Pullback (depth locked, §14 item 2).** After 09:45, track the drive extreme `D` = highest high since 09:30 (updated while no pullback pivot is armed), kept in a member variable. For a confirmed 5-minute pivot low `p`, the pullback depth is `depth = (D − p.price) / (D − O)` (I9). A pullback qualifies when `depth ≥ PullbackPctLong` (0.30) and `D > O`. The first confirmed 5-minute pivot low labelled `EPivotLabel.HL` with a qualifying depth, confirmed before 11:30, is the trigger; it locks, and later HLs do not replace it (port behaviour).
5. **Entry.** Buy-stop `PS07LE` (`m_leStp`) 1 tick above the high of the confirming 5-minute bar, re-sent on every closed Data1 bar while pending, with `proposeSize` on every pending bar. `exitPlan` is called in the same `CalcBar` as the first `Send`, and on a pending resend it is called again whenever `q != m_restQty || !GxArmed`, after the `armed && !GxArmed` fill check (§5, R1). Cancel at `EntryValidUntilHHMM` (11:30) if unfilled; `EntryValidUntilHHMM <= TimeStopHHMM` (§5). The first qualifying HL locks the trigger and stop; a newer HL does not replace it (port; I9). The pending-stop lifecycle is in §5.
6. **Gates.** Roll-window day (`IsRollWindow(day) || rollOn(1)`, `day` = `tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:893`; `IsRollWindow` returns `false` when no roll window is built, `_CustomSignal.Strategy.CS:3502`), `EventBlackout`, `NewsExitMinutes` window, `NoEntryMinutesBeforeFlat` window, open position, attempt used.
7. **Side.** `Side` (`ESide { Both, LongOnly, ShortOnly }`, default `Both`); blocked side skipped `side-off`.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | HL pivot price − 1 tick (`p.price − tick`), widened to `optionalCostFloor(1)` ticks from the entry. `PS07LS`. | Cat. PS-07 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` once per run; no cost row → one startup `Warning`, stop unchanged. | Ettienne 2026-12-20 |
| **Target** | `ExitMode` ∈ {R1, R15, Trail} (rev 1.2 rename from `TargetMode`, as spec 11); primary `R15` = limit at entry + 1.5 × R (locked, §14 item 5). `R1` = 1.0 × R. `Trail`: EX-05 under confirmed HLs through `GxTrailLow`, with the **PS-25 wiring** (I5): set `GxTrailLow = double.NegativeInfinity` and `GxTrailHigh = double.PositiveInfinity` at `exitPlan` (`PS-25:822`), not on the fill; while in position, if `GxTrailLow` is `NaN`, reset both to `±∞` (`PS-25:953`); write the raw `pivot.price` only for a confirmed HL whose extreme is after the fill (`PS-25:976–988`); no extra tick, because GX `BarExtreme` already subtracts one (`_GenericExit.Strategy.CS:1330`). `NaN` would trail the bar low (`_CustomSignal.Strategy.CS:8209`). | Cat. PS-07 sweep; Coder review I5 |
| **Time stop** | Exit at **11:30 ET**, whichever comes first with stop and target (B1). On the first closed Data1 bar at or after `TimeStopHHMM` ET while in position, the host sets `GxInvalidate = true`; GX exits at market next bar with reason `INVALIDATE` (`_CustomSignal.Strategy.CS:7534–7536`, in GX's precedence after stop and target); the `PS-07 EXIT` line labels an `INVALIDATE` close at or after `TimeStopHHMM` as `TIME`. The host does **not** send `PS07LX` / `PS07SX`: `createGxOrders` already creates those names when `GxOrderPrefix = "PS07"` (`_CustomSignal.Strategy.CS:7567–7568`), and a host exit would bypass GX state. `GxInvalidate` is cleared when flat. Do **not** set `GxConfig.FlatByHHMM = 1130`: `gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)` resolves the flat-by from GX (`_CustomSignal.Strategy.CS:7939–7941`), so that would pull the entry cut-off back to 11:05. | Cat. PS-07; Coder review B1 |
| **Orders** | Entry: buy-stop `PS07LE` (`m_leStp`) / sell-stop `PS07SE` (`m_seStp`), `Contracts.UserSpecified` with the quantity in `Send` (`tests/SandboxCompile/Program.cs:609–621`). Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7568`): `PS07LS` / `PS07SS` stop, `PS07LT` / `PS07ST` target, `PS07LX` / `PS07SX` market exits (time stop via `GxInvalidate`, flat-by). The host creates no exit orders and sends no `PS07LX` / `PS07SX` of its own (B1, I8). | Prog §7.1 |
| **Session flatten** | 15:55 ET safety net (GX `FlatBy`); the 11:30 exit comes first. | Cat. §2.1 |
| **Attempts** | One trade per day (port `m_done`). The attempt is consumed when the HL stop entry is first armed (`exitPlan` + first `Send`), or when the sizer returns q = 0 at that point; a cancelled or expired stop does not give it back. | Port; Coder review I4 |
| **Pending stop-entry lifecycle (I4)** | On each pending bar, first run the fill check (later in this row). `exitPlan` is called with the first stop `Send`, and on a pending resend it is called again whenever `q != m_restQty \|\| !GxArmed`, matching `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:1075` (`if (m_needPlan \|\| q != m_restQty \|\| !GxArmed)`, which stores the planned `q` in `m_restQty`, `:1093`); calling `exitPlan` on every resend, as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:833–851` does, is equally acceptable, so GX's planned exit quantity and the Portfolio Trader plan never diverge if `proposeSize` changes `q` (R1). While pending, re-send on each closed Data1 bar through `(entryOpen() ? m_leStp : null)?.Send(trigger, m_q)`. Cancel at `EntryValidUntilHHMM` (11:30) or when a gate blocks the resend: stop re-sending and call `exitDisarm()` when `GxArmed` (`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:788,1048`), logged `expired`. While flat, `armed && !GxArmed` means the stop filled and was stopped out on the same bar (`PS-01:837`): the attempt is used. PS-07 has no back-inside cancel; if the stop is cancelled unfilled at 11:30, no later HL is armed that day, because the attempt is used and entries end at 11:30. Constraint: `EntryValidUntilHHMM <= TimeStopHHMM` (defaults 1130 and 1130), so an unfilled entry stop is never left resting past the time at which an open position would be closed by the 11:30 time stop. | Coder review I4; PS-01 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | The exit settings are `protected ExitConfig GxConfig` (`_CustomSignal.Strategy.CS:7526`); `mkt` is the `ExitMarket` passed to `exitPlan`. `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `R1`/`R15`: `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple` (the default, `_GenericExit.Strategy.CS:53`, set explicitly), `GxConfig.FinalTargetValue` = 1.0 (`R1`) or 1.5 (`R15`) — GX measures R from the planned entry to the widened stop (`PlannedRPrice`, `_GenericExit.Strategy.CS:835`), so the value is the multiple itself (B2); `GxConfig.TrailMode = ETrailMode.None`. `Trail`: `GxConfig.TargetMode = ETargetMode.None`, `GxConfig.TrailMode = ETrailMode.BarExtreme`, `GxConfig.TrailStart = ETrailStart.Immediately`. **Every cell:** `GxConfig.BreakEven = EBreakEven.Off` (B3): the default `AfterT1` (`_GenericExit.Strategy.CS:58`) with no T1 falls back to `AtTrigger` at +1 R (`:610–611`). `GxConfig.SessionExit = ESessionExit.FlatBy`; `GxConfig.FlatByHHMM` stays at its default (never 1130, B1). `GxOrderPrefix = "PS07"`. The 11:30 exit is `GxInvalidate` (time-stop row). Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()` (R2), with a private helper matching `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062` and `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:859,1173`: `minutesToNews()` returns `double.NaN` when `NewsExitMinutes <= 0` or no event calendar is available, otherwise `EventCalendar.MinutesTo(EEventTier.T1)`. `NaN` means no news exit (`_CustomSignal.Strategy.CS:7531–7532`), which is right only while `NewsExitMinutes` is 0 (the default); setting `GxMinutesToNews = double.NaN` unconditionally would turn off the news exit and make `NewsExitMinutes` (0–120) and the news entry gate a no-op. Also set `GxConfig.NewsExitMinutes = NewsExitMinutes` (as `PS-25:891` / `PS-02:1106`). | Prog §7.1; spec 07 §5 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Drive | Short candidate when `close0945 < O`. Down drive when `(hi − O) / range ≤ OpenExtremePctShort` (the open is within 10% of the range high) and `close0945 ≤ (hi + lo) / 2` (close in the lower half). |
| Pullback | `depth = (p.price − D) / (O − D) ≥ PullbackPctShort` for a confirmed pivot high `p`, `D` = lowest low since 09:30, `O > D`; first confirmed 5-minute pivot high labelled `EPivotLabel.LH` before 11:30; it locks. |
| Entry | Sell-stop `PS07SE` (`m_seStp`) 1 tick below the confirming bar's low. |
| Stop | LH pivot price + 1 tick, widened upward by the cost floor. `PS07SS`. |
| Target | `R1`/`R15` below the entry; `Trail` above confirmed LHs through `GxTrailHigh`. |
| Time stop | 11:30 ET, `GxInvalidate = true`; GX exits with `PS07SX`. |

## 6. Sizing, risk and M-PORT
- #159 `ThreeCap` as Prog §7.8.1 (`SizingMode`, `AllocationPct` 0 = 0.5 futures, `RiskPct` 0.01, `MaxAdvPct` 0.2, `FixedContracts` 2, `AdvDataStream`); `sizerNeeds` first in `StartCalc`; futures runs $100,000 capital, `AllocationPct` 0.50.
- `proposeSize(side, entry, structuralStop, widenedStop)` on every pending bar; no separate `portfolioArm`.
- `protected override string PortfolioFamily { get { return "PS"; } }`.

## 7. Session, news, holiday and roll handling
- Opening idea, but classification ends at 09:45, so no entry can be armed inside 09:30–09:45. Entries only after 09:45 and before 11:30 ET. The flat-by cut-off keeps the port's own-entry pattern: `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and every entry `Send` through `(entryOpen() ? m_x : null)?.Send(` (§12, B6).
- News blackout −2/+10; `NewsExitMinutes` default 0 = off (when > 0, GX exits before a tier-1 release through `GxMinutesToNews = minutesToNews()`, §5). Early closes from `_CmeHolidays`.
- Rolls: `RollDetection = ERollDetection.Table`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `PS-02:893`), replacing the port's `rollOn(1)`.

## 8. Native inputs (header §17)
### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `DriveMultLong` / `DriveMultShort` | double | 0.6 | × median range | > 0 | Sweep axis {0.6, 1.0} | Opening-range size test |
| `OpenExtremePctLong` / `OpenExtremePctShort` | double | 0.10 | fraction of range | 0–1 | Fixed (Cat. PS-07) | Open within this fraction of the opposite extreme |
| `PullbackPctLong` / `PullbackPctShort` | double | 0.30 | fraction of drive | 0–1 | Fixed (Cat. PS-07) | Minimum pullback depth |
| `ExitMode` | enum `EPs07Exit { R1, R15, Trail }` | R15 (locked) | — | R1, R15, Trail | Sweep axis | Exit cell (rev 1.2 rename from `TargetMode`) |
| `EntryValidUntilHHMM` | int | 1130 | ET HHMM | valid HHMM, 0945 < value ≤ 1530; `EntryValidUntilHHMM <= TimeStopHHMM` | Fixed | Unfilled entry cancelled at 11:30 |
| `TimeStopHHMM` | int | 1130 | ET HHMM | valid HHMM, 0945 < value < 1555 | Fixed (Cat. PS-07) | Time exit (`GxInvalidate`) |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }          // default Both
public enum EPs07Exit { R1, R15, Trail }                 // default R15 (locked, Ettienne 2026-12-27); rev 1.2 rename from EPs07Target
```

Registered sweep = `DriveMultLong` / `DriveMultShort` ∈ {0.6, 1.0} × `ExitMode` ∈ {R1, R15, Trail} → 6 cells (Cat. PS-07).

### 8.2 Long / Short input pairs
`DriveMultLong` / `DriveMultShort`, `OpenExtremePctLong` / `OpenExtremePctShort` and `PullbackPctLong` / `PullbackPctShort` are Long/Short pairs named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12; naming as `PS-25:552–559` and `PS-02:667–706`). PS-07 has no `ClosesNeeded` or `EntryValidBars` input (its stop lives until `EntryValidUntilHHMM`), so I10 adds no pair here. `Side`, `ExitMode` and the HHMM inputs are shared by both sides.

## 9. Logging
Prefix `PS-07`.
- `PS-07 CFG …` including `floorTicks`, `DriveMultLong`, `DriveMultShort`, `ExitMode`.
- `PS-07 DRIVE day() side() open() hi() lo() range() median() openFrac()` at 09:45 (side 0 when not a drive).
- `PS-07 PULLBACK side() depth() pivot() confirmHigh()` and `journalArm` / `logSignal("PS-07", …)`.
- `logSkip(reason, detail)` keys: `no-drive`, `tod-warmup` (fewer than 20 stored opening ranges), `shallow-pullback`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `expired`.
- `PS-07 EXIT reason() px() R() mfe() mae()`; an `INVALIDATE` close at or after `TimeStopHHMM` is logged with reason `TIME`.

## 10. Test plan
- **Windows.** W-M; holdout from 2025-01-01 unseen.
- **Test (Cat. PS-07).** K-RT (random pullback entries on drive days only), K-DR (shorts and CL/GC). **Kill:** lift over "enter at 09:45 market in the drive direction" < 0.05 R.
- **Off-MC tests** (`tests/Ps07Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _Ps07Rules` outside `#if !PS07_OFFMC` and the strategy class inside it (`PS-25:525`); `tests/Ps07Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: 20-session high-low median and `tod-warmup`; side from the 09:45 close; open-extreme and drive-half test both sides; 30% pullback depth formula; HL/LH label and first-HL lock; 11:30 cancel and `GxInvalidate` time exit; exit cells; short mirror; pending stop lifecycle. The `PortfolioFamily` = PS and no-cost-row Warning-once checks are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** EttienneMiniPC, @ES 1-minute + 5-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-07 kill. `catalogue-default`. Per-side reporting.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_07_OpenDrive.Strategy.CS` in place (§14 item 6); keep `[IOGMode(IOGMode.Disabled)]`; drop `sandboxBook()` / `RestingEntry` and re-send the pending stop entry directly.
- [ ] Drive classification per §4 (side first from the 09:45 close; open-extreme and drive-half tests); 20-session 09:30–09:45 high-low ring and median (§14 item 4); pullback depth formula; first HL/LH locks; buy-stop re-sent each closed bar; pending-stop lifecycle per §5 (I4), with the `armed && !GxArmed` fill check first and `exitPlan` again on a resend whenever `q != m_restQty || !GxArmed` (R1); `EntryValidUntilHHMM <= TimeStopHHMM`. Keep drive / pullback state in member variables (Data1 `MaxBarsBack` 49).
- [ ] Stop HL − 1 tick, `optionalCostFloor(1)`; exit cells with `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple` and `GxConfig.FinalTargetValue` = 1.0 / 1.5; `GxConfig.BreakEven = EBreakEven.Off` in every cell; PS-25 EX-05 trail wiring in the `Trail` cell; 11:30 time exit by `GxInvalidate = true`, no host `PS07LX` / `PS07SX`, `FlatByHHMM` not 1130; `GxMinutesToNews = minutesToNews()` before `exitBar()` and `GxConfig.NewsExitMinutes = NewsExitMinutes` (R2); `mkt.BarMinutes = barMinutes(1)`.
- [ ] `Side` (nested `ESide`); Long/Short pairs named `XLong` / `XShort`; `ExitMode` input; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] `SizerBatch2` requirements kept (`tests/SandboxCompile/Program.cs`): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); the DVP `Verbose` line before `base.StartCalc()` (`:389`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). `McStubs` needs no additions.
- [ ] Keep the own-entry cut-off pattern exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and send the stop entries through `(entryOpen() ? m_leStp : null)?.Send(` / `(entryOpen() ? m_seStp : null)?.Send(`, so the study stays in `cutOwn` and `cutOwn >= 35` (`:372–380`; 38 today) needs no change.
- [ ] `SandboxCompile` counts to update in the PS-07 PR (after the PS-24 PR): `:981` `flatBy == 134` → `135` and `:982` `gx == 134` → `135` (with the `:982` message), because the rebuild selects `ESessionExit.FlatBy` and calls `exitBar()`; `:444` `books >= 85` → `books >= 84`, because the rebuild drops PS-07's `sandboxBook()` (`sandbox/_PS_07_OpenDrive.Strategy.CS:250,292`).
- [ ] Dedicated PS-07 block in `SandboxCompile`.
- [ ] Header §17; off-MC tests; native compile and smoke run.

## 13. Header mapping
Classify at 09:45: 09:30–09:45 range ≥ `DriveMultLong` × median opening range (20-session 09:30–09:45 high-low median, locked), the open within 10% of the extreme opposite the drive, and the 09:45 close in the drive half of the range (locked). Entry: first pullback ≥ 30% of the drive that prints a confirmed HL, buy-stop 1 tick above the confirming bar. Stop: HL − 1 tick, floored. Exit: 1.5 R target (primary, locked), or the 11:30 ET time stop (`GxInvalidate`), which applies in every cell. One trade per day.

## 14. Decisions (Ettienne, 2026-12-27)
Ettienne approved all six recommended defaults on 2026-12-27 ("Yes, the above looks good"). Rev 1.2 (Coder's technical review) reopened item 4 and added a follow-up to item 1; Ettienne locked both on 2026-12-27. **0 open questions remain.**
1. **Drive direction test — locked: catalogue rule.** Up drive when the open is within 10% of the range low (`(O − lo) / range ≤ OpenExtremePctLong`, 0.10); down drive mirrored. The port's "09:45 close in the outer third" is not used. (§4 step 3, §5a.) **Drive-half close — locked by Ettienne (2026-12-27):** also require the 09:45 close in the drive half of the 09:30–09:45 range (`close0945 ≥ (hi + lo) / 2` long, `≤` short), with the side decided first from `close0945` vs the open.
2. **Pullback depth — locked: apply the 30% test.** A pullback qualifies only when it retraces ≥ 30% of the drive (`PullbackPctLong` / `PullbackPctShort` 0.30). (§4 step 4, §5a.)
3. **Pivot timeframe — locked: 5-minute.** Keep the port's 5-minute Data2 pivots; 1-minute only as a later sensitivity. (§2, §4 step 4.)
4. **Median opening range — locked by Ettienne (2026-12-27): 20-session 09:30–09:45 high-low median.** Rev 1.1 locked the port median; Rev 1.2 reopened it after Coder's technical review (B5). Rev 1.1 kept the port's sum of the three 5-minute TOD Range slot medians. Coder found that M-TOD `Range` is the sum of the 1-minute bar ranges in each bucket (`_TodNormaliser.Function.CS:5,41,147–149`), so that median is a median sum of fifteen 1-minute ranges, while `range` is the 15-minute high-low; `0.6 ×` it is much stricter than the catalogue. **Locked:** the median of a host-kept 20-session ring of 09:30–09:45 high-low ranges, with a `tod-warmup` skip until 20 ranges are stored, replacing the port's 1-minute-sum TOD median. (§3, §4 step 2.)
5. **Primary target — locked: 1.5 R.** `ExitMode = R15` primary; the 11:30 ET time stop applies in every cell (R1, R15, Trail). (§5, §8.1.)
6. **File — locked: rebuild in place.** Rebuild `sandbox/_PS_07_OpenDrive.Strategy.CS` in place, keeping the file and class name. (Current code, §12.)

## 15. Sources
Cat. PS-07 (§3.1), §2.1–2.3; `docs/engines-manual.md` §3.16; `specs/strategies/00-programme-overview.md` rev 1.24; `specs/m-port-spec.md`; code on `origin/main` @ `69fc5b1`: `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_TodNormaliser.Function.CS`, `_PriceActionEngine.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `sandbox/_PS_08_NarrowIbBreak.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`; rev 1.2 re-checked these on `cursor/batch3-specs` @ `ced0f33` for Coder's technical review.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Classify at 09:45; range ≥ 0.6 × median | §4 steps 1–2; §14 item 4 |
| Open within 10% of opposite extreme | §4 step 3; §14 item 1 |
| Pullback ≥ 30% with HL; buy-stop above it | §4 steps 4–5; §14 items 2–3 |
| Stop HL − 1 tick, floored | §5 |
| Target 1.0 R / 1.5 R / trail; time stop 11:30 | §5; §14 item 5 |
| Pending stop lifecycle; EX-05 wiring; `SandboxCompile` counts | §5; §12 |
| Sweep 6 cells | §8.1 |
| K-RT, K-DR; kill vs 09:45 market entry | §10; §11 |
