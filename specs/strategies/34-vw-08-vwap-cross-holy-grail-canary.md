# VW-08 · VWAP-cross "Holy Grail" (canary) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. The canary's pass line, net Sharpe > 0.5, is a Sharpe ratio, not a percentage.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.1 folds in Coder's technical review of Batch 11 Rev 1.0 (Draft PR #273, `dc8d861`, base `origin/main` @ `cd7c8ab`; VW-08: blockers B2–B4, gaps G1–G2, nits N2–N3), checked against the live code on `cursor/batch11-specs` @ `dc8d861`, and records Ettienne's card answer of 2026-12-27. **Locked (Ettienne, 2026-12-27), §14 item 1:** keep the Gate 0 `VW08` canary as the reference **and** build the standalone sandbox host `sandbox/_VW_08_VwapCrossCanary.Strategy.CS`. Because the sandbox host is locked in, Coder's B2, B3 and B4 fixes are firm requirements of this spec. The other seven §14 items stay open with their recommended defaults. **B2:** the Rev 1.0 GX reversal does not give Gate 0 parity: `GxInvalidate` is read only inside `exitBar()` (`_CustomSignal.Strategy.CS:8210`), which runs before the signal step, so the GX exit fills one bar after the opposite entry; the opposite market order reverses the position directly, so GX never sees the flat branch (`:8132–8159`) and `GxInvalidate`, cleared only when flat (`:7534–7536`), stays true and closes the new position. §4 step 4 and §5 now require **host-managed reversal exits without GX**: on an opposite close the host sends its own market exit for the open side and the opposite market entry on the same closed bar, so both fill at the next bar open. The GX alternative (go flat first with `GxInvalidate`, enter the opposite side on the bar after GX sees flat) is written out but is not the recommendation. **B3:** `NoEntryMinutesBeforeFlat = 0` fails `tests/SandboxCompile/Program.cs:352` (constructor default 25) and `:353` (header "Default: 25 minutes"); the host adds `VW_08` to `ownWindowExempt` (`:349`) and uses exactly `bool entryOpen() { return !gxPastFlatCutoff(-1); }` (`:377`) with no `NoEntryMinutesBeforeFlat` input. **B4:** constructor `SizingMode = FixedContracts` / `FixedContracts = 1` fails `:603–604`, and sizer calls outside a SizerBatch list fail `:632`; the constructor keeps the `_PortSize` defaults (`ThreeCap`, `_PortSize.FixedContractsDefault`), the research chart sets `SizingMode = FixedContracts`, `FixedContracts = 1`, and the file is added to a `SizerBatch` list. **G1:** `NeedsDaily = false` for the recommended host-managed host without a stop; if a disaster stop on ATR20d is ever chosen, `NeedsDaily = true` with `DailyConfig.dataStream = 2`, `warmup` until 20 daily bars (`Atr20d` is `NaN` until then, `_DailyContext.Function.CS:131`), and no cost-floor widening of the canary disaster stop. **G2:** the host skips bars with `Volume <= 0` in its VWAP, as Gate 0 does (`_Gate0.Function.CS:238`); §10 notes that `IsRollWindow` also blocks the session before a roll (`_CustomSignal.Strategy.CS:3500`), while Gate 0 skips live only the roll session and the one after (`_Gate0.Function.CS:449–450`). **N2:** redundant roll wording removed from §12. **N3:** the skip log's risk$ wording no longer contradicts the stop. §12 counts updated: the host-managed host writes no `ESessionExit.FlatBy`, so `flatBy` / `gx` stay 138; `cutOwn` +1. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 11 spec for VW-08 (build-order row 34 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after SW-06), written for Coder's technical review and Ettienne's §14 decisions. The Batch 11 scope (SW-06, VW-08, A2-11, rows 33–35) follows Ettienne's "Yes" of 2026-12-27 to drafting the Batch 11 strategy specs; it is not yet confirmed as a scope. VW-08 is a **control** row (kind `control` on the Page), already implemented as the Gate 0 canary `EGate0Canary.VW08` in `_Gate0.Function.CS` / `_TestGate0.Strategy.CS`; there is no `sandbox/` port. Checked against `origin/main` @ `cd7c8ab` (after PR #272 merged the PS-06 rebuild and PR #271 merged the locked Batch 10 specs, overview rev 1.53): `specs/trading-idea-catalogue.md` (VW-08; §2.1 sessions and costs; §2.6 Gate 0), `specs/sandbox-coding-plan.md` (VW-08: "already on main as _TestGate0 canary VW08. No second sandbox copy in batch 1."), `specs/strategies/00-programme-overview.md` rev 1.55, and the live code (`_Gate0.Function.CS`, `_TestGate0.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_VpVwapEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–10 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → `exitBar()` → setup; `DailyConfig.dataStream` stated explicitly when a daily series is used; exact boundary equality; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `GxInvalidate` cleared when flat; `barMinutes(1)`; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Purpose.** A **canary** for the cost model and fill engine: with honest 1-tick slippage it **must** come out ≈ 0 or negative. If it comes out strongly positive, the simulator is lying (Cat. VW-08, "Why include it").
- **Source.** Zarattini & Aziz 2023 (SSRN 4631351) (Cat. VW-08).
- **Evidence.** **B (−).** Telonics replicates Sharpe 1.91 at zero slippage → 0.10 at 1 tick on QQQ; post-publication Sharpe 0.63 even at zero cost. RipBacktest ES VWAP-trend PF 0.89 (n = 11,707) (Cat. VW-08).
- **Question this host answers:** does the simulator, with 1-tick slippage on every fill, show net Sharpe > 0.5 for a rule with no expected edge? **Kill the simulator, not the idea,** if net Sharpe > 0.5 at 1-tick slippage (Cat. VW-08 "Test").
- **Frequency:** ~15 reversals per day (Cat. VW-08).
- **Sweep:** none (1 config, charged to the trial budget as a control) (Cat. VW-08).
- **Merged ideas.** A2-24 (canary suite arms i–iii) and DV-10 (arm iv) are merged into VW-08 in the catalogue and run as separate `EGate0Canary` values (`_Gate0.Function.CS:33`). They are not part of this spec's rule set (§14 item 8).

## 2. Instruments and timeframes
- **Markets.** MNQ/MES; 1m and 5m (Cat. VW-08). The Gate 0 canary runs on the chart instrument. ES/NQ as the index reference.
- **Chart layout (PROPOSED, §14 item 2).** Data1 = 1-minute (24h Globex template), dxFeed continuous unadjusted. The rule reads only Data1 closes and a session VWAP built in the strategy, so no intraday Data2 is needed. With the recommended host-managed exits and no stop (Rev 1.1, B2 / G1), the host sets `NeedsDaily = false` and needs no daily series unless `ThreeCap` is selected; if a disaster stop on ATR20d is chosen, `NeedsDaily = true` and `DailyConfig.dataStream = 2` (the default `0` aggregates Data1 per trading day, `_DailyContext.Function.CS:22`), set in `Create()` and re-applied before `base.StartCalc()`. If the #159 `ThreeCap` sizer is used (§6), a separate **1-day** series is added as **Data2** (`AdvDataStream = 2`); a missing daily Data2 fails at startup through the `ThreeCap` `AdvDataStream` checks (`_CustomSignal.Strategy.CS:6443–6451`).
- **Signal stream.** Every closed Data1 bar in RTH. If GX is ever used, GX `ExitMarket.BarMinutes` is the Data1 minutes, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`).
- **Data.** 1m · W-M; 1-tick slippage on every fill (Cat. VW-08).

## Current code on `main` (checked on `origin/main` @ `cd7c8ab`)
There is **no** `sandbox/_VW_08_*.Strategy.CS`. VW-08 is implemented as Gate 0 canary 0:
- `_Gate0.Function.CS:33`: `public enum EGate0Canary { VW08 = 0, … }`.
- `_Gate0.Function.CS:1676–1678`: `case EGate0Canary.VW08:` `if (c > vw) enter(1, EGate0Entry.Market, double.NaN, double.NaN, double.NaN, "VW08L");` `else if (c < vw) enter(-1, …, "VW08S");` — no stop, no target; `vw` is the canary's current session VWAP (`m_cur.vwap.Value`, `:1671`).
- `_Gate0.Function.CS:1673`: `if (!m_rthLive || end.TimeOfDay >= new TimeSpan(15, 55, 0)) return;` — RTH only, nothing at or after 15:55.
- `_Gate0.Function.CS:1647`: when the position goes flat, `if (Cv != EGate0Canary.VW08) intent.side = 0;` — VW-08 keeps its side intent so it can re-enter.
- `_Gate0.Function.CS:1651–1656`: at or after 15:55 ET or outside RTH, the intent is cleared and an open position is flattened.
- `_TestGate0.Strategy.CS:135`: "0 VW-08 long on a 1m close above session (RTH) VWAP, short below, reverse on the opposite close".

| Item | Target (this spec) | Code on `main` (Gate 0 canary) |
|---|---|---|
| VWAP | RTH session VWAP from the first RTH value bar of the day, p = (H + L + C) / 3; bars with `Volume <= 0` are skipped, as Gate 0 does (Rev 1.1, G2a) (§14 item 3) | canary session VWAP `m_cur.vwap` |
| Long / short | Closed 1m bar close > VWAP → long; close < VWAP → short; close equal to VWAP → no change | `c > vw` / `c < vw` (`:1677–1678`) |
| Reverse | Opposite close reverses the position (exit and enter the other side at the next bar open) | Gate 0 intent reversal |
| Stop | None (catalogue has no stop) (§14 item 4) | `double.NaN` stop |
| Flat | 15:55 ET (flat-by, early-close aware) | 15:55 ET (`:1651–1656`) |
| Rolls | Roll session and the session after skipped, as the G0-b common rules | G0-b rules (`_TestGate0.Strategy.CS` header) |
| Sizing | Fixed 1 contract for the canary (mechanics), or #159 `ThreeCap` (§14 item 5) | Gate 0 sizing |

### Implementation choice (§14 item 1)
- **Locked (Ettienne, 2026-12-27)**: keep the Gate 0 canary (`_Gate0` / `_TestGate0`) as the reference implementation **and** build the standalone sandbox host `sandbox/_VW_08_VwapCrossCanary.Strategy.CS` (class `_VW_08_VwapCrossCanary`, base `_VolumeProfileFuturesBase`), runnable as a normal chart strategy with the shared logging, sizer and cost model. The file name follows the `_<ID>_<StudyName>.Strategy.CS` rule. A new sandbox file is never added to `PLStudies.csproj`. The B2, B3 and B4 requirements below apply to this host.
- `_Gate0.Function.CS` and `_TestGate0.Strategy.CS` are **not** changed by this spec.

## 3. Engines
- **RTH VWAP (strategy-local accumulator, PROPOSED §14 item 3).** Σ(p × v) / Σ v over the current trading day's Data1 bars with ET close strictly after the RTH start and at or before the RTH value end; p = (H + L + C) / 3; a bar with `Volume <= 0` is **not** added (Rev 1.1, G2a: Gate 0 skips it, `Gate0Vwap.Add`: `if (!(vol > 0)) return;`, `_Gate0.Function.CS:238`), so the sandbox VWAP matches the Gate 0 canary exactly; reset at the first RTH value bar of each trading day. The base Session VWAP slot (`Vwap1Type = EVwapType.Session`, `_VolumeProfileBase.Strategy.CS:60`) resets on the first bar of the chart session (`_VpVwapEngine.Function.CS:178–183`), which on a 24h Globex chart is 18:00 ET, so it includes overnight bars; the Gate 0 canary uses an RTH VWAP (`_TestGate0.Strategy.CS:135`, "session (RTH) VWAP").
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate` (`:273`), `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`). `IsRth()` is not used (§2).
- **M-INSTR** for margin rows (only if `ThreeCap` is used). **Generic exit:** not used; exits are host-managed (Rev 1.1, B2). **IOG:** `[IOGMode(IOGMode.Disabled)]`. PRICEACTION, M-EVENT (optional, §7), `_TodNormaliser` and `_DvpEngine` are not used.

## 4. Entry rules (both sides; the rule is symmetric)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar).** (0) Day reset (step 1). (1) Update the RTH VWAP on this bar. (2) Host-managed flat-by (§5): if a position is open and `flatByDue(-1, out reason)` (`_CustomSignal.Strategy.CS:7980`) is true, send the host exit and do not evaluate the signal. (3) Reversal / unfilled handling: if a reversal or entry was sent on the previous bar and the position is not the intended side, log `unfilled` (Info); this runs **before** any early return (`sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`). (4) Then the signal on this bar. The host does not call `exitBar()`, `exitPlan()` or `createGxOrders()` (Rev 1.1, B2).

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`, `_VolumeProfileFuturesBase.Strategy.CS:374`), reset the RTH VWAP sums and the day's counters.
2. **Window.** Only closed Data1 bars with ET close strictly after the RTH start and strictly before the flat-by (15:55 ET on ES/NQ, early-close aware) are evaluated. The 09:30–09:45 block (Prog §7.6a) is **not** applied: the canary trades from the first RTH bars (PROPOSED, §14 item 6).
3. **Signal.** `c` = `Bars.Close[0]`, `vw` = the RTH VWAP after this bar. `c > vw` → desired side long; `c < vw` → desired side short; `c == vw` → desired side unchanged.
4. **Action.** If the desired side equals the current position side, do nothing. If flat, enter the desired side at market on the next bar. If positioned on the other side, reverse with **host-managed exits, no GX** (Rev 1.1, B2, firm because the sandbox host is locked in, §14 item 1): on this closed bar send the host's own market exit for the open side (`VW08LX` long exit / `VW08SX` short exit, quantity = the open position) **and** the opposite market entry (`VW08SE` / `VW08LE`, the sized quantity), so both fill at the next bar open, as the Gate 0 reversal does. Do not use `GxInvalidate`: it is read only inside `exitBar()` (`_CustomSignal.Strategy.CS:8210`), which runs before the signal step, so a GX exit would fill one bar after the opposite entry; and an opposite market order reverses the position directly, so GX never reaches its flat branch (`:8132–8159`), `GxInvalidate` is not cleared (`:7534–7536`) and it would close the new position. GX alternative (not recommended, §14 item 4): set `GxInvalidate = true`, send no opposite entry on that bar, and enter the opposite side only on the first later bar on which the position is flat, so the reversal is one bar later than Gate 0.
5. **Gates.** No new entry or reversal on a roll session or the session after a roll (G0-b common rules), or when `entryOpen()` is false. Every skipped entry or reversal is logged at Info with the reason, risk$ (the disaster-stop risk when a stop is used, otherwise `n/a` for the no-stop canary) and the rule. **Roll gate (Rev 1.1, G2b):** `IsRollWindow(day)` is true on the session before a roll, the roll session and the session after (`_CustomSignal.Strategy.CS:3500`), while the Gate 0 canary skips live only the roll session and the session after (`_Gate0.Function.CS:449–450`) and drops the session before a roll only from its reported totals. For Gate 0 parity the host skips the roll session and the session after it: skip when `rollOn(1)` is seen on the session, or when the previous session had a roll (tracked by the host), and do not use `IsRollWindow(day)` alone (§10).
6. **Flat.** At the flat-by, the host's own flat-by exit (§5) closes any open position; no new entry after it.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Stop** | None. The catalogue rule has no stop; the opposite VWAP cross reverses the position. **PROPOSED** (§14 item 4): host-managed exits without GX and no stop, as the Gate 0 canary (`double.NaN` stop). Alternative: a far disaster stop `DisasterStopAtr` × ATR20d (default 1.0) as a host-managed stop order; it needs `NeedsDaily = true`, `DailyConfig.dataStream = 2`, skips `warmup` until 20 daily bars exist (`Atr20d` is `NaN` before that, `_DailyContext.Function.CS:131`), and is **not** widened to the cost floor (a canary disaster stop is not a structural stop). | Cat. VW-08 (no stop named) |
| **Target** | None. | Cat. VW-08 |
| **Reversal exit** | Host-managed, no GX (Rev 1.1, B2): on an opposite close, send the host exit for the open side and the opposite market entry on the same closed bar; both fill at the next bar open (single-bar reversal, Gate 0 parity). See §4 step 4 for why `GxInvalidate` cannot do this. | Cat. VW-08 "reverse on an opposite close" |
| **Session flatten** | Host-managed: on the first closed bar at or after the flat-by (15:55 ET, early-close aware) where `flatByDue(-1, out reason)` is true (`_CustomSignal.Strategy.CS:7978–7980`), send the host exit `VW08LX` / `VW08SX`. The host does not write `ESessionExit.FlatBy` (§12). | Cat. VW-08 "flat at 15:55" |
| **Break-even / trail** | None. | Cat. VW-08 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | None: the host is host-managed and does not embed GX (Rev 1.1, B2). Only the GX alternative of §4 step 4 would configure GX. | Rev 1.1 |
| **Orders** | Entries: market `VW08LE` (`m_le`) / `VW08SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Host exits: market `VW08LX` (`m_lx`, `EOrderAction.Sell`) / `VW08SX` (`m_sx`, `EOrderAction.BuyToCover`), as `sandbox/_VW_05_LateDayVwap.Strategy.CS:213–214`. No GX exit orders. | Rev 1.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

## 6. Sizing, risk and M-PORT
- **PROPOSED (§14 item 5):** the canary trades **1 contract**, because its result is judged by Sharpe, not by R, and a varying size would mix sizing into the simulator check. The six #159 sizer inputs are still declared (`SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream`), and `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. **Constructor defaults (Rev 1.1, B4, firm):** the constructor keeps the `_PortSize` defaults, `SizingMode = ESizingMode.ThreeCap;` and `FixedContracts = _PortSize.FixedContractsDefault;`, because `tests/SandboxCompile/Program.cs:603–604` requires them for every SizerBatch strategy; the research chart sets `SizingMode = FixedContracts` and `FixedContracts = 1`. The file must be added to a `SizerBatch` list (`SizerBatch1`–`SizerBatch5`, `:478–545`), otherwise its `sizerNeeds(` / `proposeSize(` calls fail `:632`. With `ThreeCap`, the research chart sets `AllocationPct` 0.50 and `AdvDataStream = 2` (daily series on Data2), $100,000 capital (Prog §7.8.5).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "VW"; } }`. VW-08 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** RTH from the first RTH value bar to the flat-by.
- **Entry cut-off (Rev 1.1, B3, firm).** Exactly `bool entryOpen() { return !gxPastFlatCutoff(-1); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`; accepted form `tests/SandboxCompile/Program.cs:377`), with **no** `NoEntryMinutesBeforeFlat` input, and `VW_08` added to `ownWindowExempt` (`:349`), so `:378` passes. A `NoEntryMinutesBeforeFlat = 0` input would fail `:352` (constructor default must be 25) and `:353` (header "Default: 25 minutes"). Every entry and reversal is sent through `(entryOpen() ? m_x : null)?.Send(`. **PROPOSED (§14 item 6):** the canary keeps entering and reversing until the flat-by, as the Gate 0 canary does.
- **News.** No news filter in the catalogue rule; M-EVENT off (PROPOSED, §14 item 7).
- **Holidays.** Early closes move the flat-by (`flatByDue`, early-close aware). No-RTH days have no signals.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; the roll session and the session after are skipped (G0-b common rules); the session before a roll is not skipped live (§4 step 5, G2b).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `DisasterStopAtr` | double | 1.0 | × ATR20d | > 0 | Fixed | Only if the disaster-stop alternative of §14 item 4 is chosen; not declared for the recommended no-stop host |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, `_PortSize.FixedContractsDefault`, 0 (research chart: `FixedContracts`, 1) | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | 1-contract canary sizing (§6) |

Registered sweep: none (1 config, Cat. VW-08).

### 8.2 Long / Short input pairs
The rule is symmetric; `DisasterStopAtr` may be split into `DisasterStopAtrLong` / `DisasterStopAtrShort` with equal defaults (Prog §7.9 item 12).

## 9. Logging
Prog §8, prefix `VW-08`. Per-line `File.AppendAllText` through the base trace.
- `VW-08 CFG …` at the first `CalcBar`, including sizing, `roll(Table)`, `DisasterStopAtr`.
- `VW-08 SIGNAL side() time() close() vwap() action(enter|reverse|hold)` and `logSignal("VW-08", …)` for every side change, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `roll-window`, `unfilled`, `size-0`, `entry-cutoff`.
- `VW-08 EXIT reason() px() pnl()` and a daily summary `VW-08 DAY day() reversals() pnl()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. VW-08).** Net Sharpe at 1-tick slippage on every fill. **Kill the simulator, not the idea,** if net Sharpe > 0.5. Report longs and shorts separately (K-DR). Compare with the Gate 0 canary `VW08` result on the same data.
- **Off-MC tests** (new `tests/Vw08Tests`): RTH VWAP reset at the first RTH bar; close equal to VWAP holds the side; reversal on opposite close: host exit and opposite entry sent on the same bar and filled at the same next open; `Volume <= 0` bar not added to the VWAP; no entry at or after flat-by; roll session and session after skipped, session before a roll not skipped; 1-contract sizing; flat at 15:55. **Gate 0 parity (Rev 1.1, G2):** compare trade by trade with the Gate 0 `VW08` canary; the VWAP matches because both skip `Volume <= 0` bars; the only intended roll difference is removed by not skipping the session before a roll.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, MES or MNQ 1-minute, Offline, data through 2024 only; research chart `SizingMode = FixedContracts`, `FixedContracts = 1`.

## 11. Acceptance criteria
The canary passes (simulator honest) when net Sharpe ≤ 0.5 at 1-tick slippage; net Sharpe > 0.5 means the simulator is suspect (Cat. VW-08). `catalogue-default`.

## 12. Implementation checklist
- [ ] §14 item 1 is locked: build the sandbox host and keep Gate 0. New `sandbox/_VW_08_VwapCrossCanary.Strategy.CS`, `[IOGMode(IOGMode.Disabled)]`, own-entry `entryOpen()` pattern, no `Gate` / `hostGate` / `entryCutoff()`, no `sandboxBook()`. Never add the file to `PLStudies.csproj`. Do not change `_Gate0.Function.CS` / `_TestGate0.Strategy.CS`.
- [ ] RTH VWAP accumulator; RTH test by ET close time, not `IsRth()`; skip `Volume <= 0` bars in the VWAP; host-managed reversal (host exit + opposite entry on the same bar), no `exitBar()` / `exitPlan()` / `createGxOrders()` / `GxInvalidate`; host flat-by through `flatByDue(-1, out reason)`; `NeedsDaily = false` unless a disaster stop is chosen; unfilled handling before any early return; `StartCalc` reset of VWAP sums and roll tracking.
- [ ] No `ESessionExit.FlatBy` literal and no GX configuration; host exit orders `VW08LX` / `VW08SX`.
- [ ] `PortfolioFamily` = `"VW"`; roll gate: roll session and the session after it (not `IsRollWindow(day)` alone, which also blocks the session before a roll, G2b).
- [ ] Sizer inputs declared with the `_PortSize` constructor defaults (`ThreeCap`, `FixedContracts = _PortSize.FixedContractsDefault`); file added to a `SizerBatch` list (B4); `sizerNeeds(...)` first in `StartCalc`; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`.
- [ ] No `NoEntryMinutesBeforeFlat` input; add `VW_08` to `ownWindowExempt` (`tests/SandboxCompile/Program.cs:349`) and write exactly `bool entryOpen() { return !gxPastFlatCutoff(-1); }` (B3); entries sent through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `cd7c8ab` (counting run, 6073 checks passed): `:203` gate hosts found 78 (`>= 78`), `:233` gate hosts wired 85 (`>= 85`), `:256` resting-book `books` 32 (`>= 32`), `:384` `cutHosts` / `cutOwn` 72 / 42 (`>= 70` / `>= 35`), `:448` `sandboxBook` windows 80 (`>= 80`), `:985–986` `flatBy` / `gx` == 138, `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85 (`>= 85`), `cutHosts` 72 (`>= 72`), `d2Hosts` 103 (`>= 100`). Recompute at PR time. **VW-08 effect (Rev 1.1, sandbox host locked in):** the new own-entry host raises `cutOwn` at `:384` by 1 (42 → 43). It is host-managed and writes no `ESessionExit.FlatBy` literal, and `flatBy` / `gx` count only files containing that literal (`:956`, `:965`), so `flatBy` / `gx` **stay 138**. `VW_08` joins `ownWindowExempt` (`:349`) and a `SizerBatch` list. `d2Hosts` unchanged if the host has no `logMissingData(` call. Gate, resting-book and `sandboxBook` counts unchanged (no `Gate`, `hostGate`, `sandboxBook`). **Exactly at their floors on `cd7c8ab`:** `:203` (78), `:233` (85), `:256` (32), `:448` (80), `:1321` `gateHosts` (85) and `cutHosts` (72). The Batch 6 rebuilds still to land (PS-09, PS-20) and the Batch 10 rebuilds will shift these counts.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Canary. Long when a 1m close is above the RTH session VWAP, short below, reverse on an opposite close, flat at 15:55. No stop, no target. 1 contract. Judged by net Sharpe at 1-tick slippage.

## 14. Decisions (1 locked, 7 open with recommended defaults)

**Locked (Ettienne, 2026-12-27):** item 1 (keep Gate 0 and build the sandbox host), by Ettienne's card answer of 2026-12-27. **Open:** items 2–8 keep their recommended defaults until Ettienne confirms them.
1. **Implementation — Locked (Ettienne, 2026-12-27): keep the Gate 0 canary (`_Gate0` / `_TestGate0`) as the reference and also build the standalone sandbox host `sandbox/_VW_08_VwapCrossCanary.Strategy.CS`.** (Current code.)
2. **Chart layout — PROPOSED: Data1 = 1-minute; daily series on Data2 only if `ThreeCap` is used.** (§2.)
3. **VWAP — PROPOSED: RTH session VWAP from the first RTH value bar, strategy-local accumulator.** Alternative: chart-session VWAP slot (includes overnight on a 24h chart). (§3.)
4. **Stop and reversal — PROPOSED: no catalogue stop; host-managed reversal exits without GX (host exit and opposite market entry on the same closed bar, both filling at the next bar open; Rev 1.1, B2).** Alternative: GX, going flat first with `GxInvalidate` and entering the opposite side on the bar after GX sees flat (one bar later than Gate 0); optional far disaster stop `DisasterStopAtr` 1.0 × ATR20d. (§4 step 4, §5.)
5. **Sizing — PROPOSED: fixed 1 contract.** Alternative: #159 `ThreeCap`. (§6.)
6. **Entry windows — PROPOSED: trade from the first RTH bars (no 09:30–09:45 block) and until the flat-by (no `NoEntryMinutesBeforeFlat` input; `VW_08` in `ownWindowExempt`, Rev 1.1 B3), as the Gate 0 canary.** Alternative: shared blocks. (§4 step 2, §7.)
7. **News — PROPOSED: no news filter.** (§7.)
8. **Merged arms — PROPOSED: A2-24 (i–iii) and DV-10 stay in Gate 0 and are not rebuilt here.** (§1.)

## 15. Sources
Cat. VW-08, §2.1, §2.6; `specs/sandbox-coding-plan.md` (VW-08); `specs/strategies/00-programme-overview.md` rev 1.55 §3–§8, §7.6a; the *Strategy-planning phase* Page queue row 34; code on `origin/main` @ `cd7c8ab`: `_Gate0.Function.CS`, `_TestGate0.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_VpVwapEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Long on 1m close above session VWAP, short below | §4 step 3; §14 item 3 |
| Reverse on opposite close | §4 step 4; §5; §14 item 4 |
| Flat at 15:55 | §5; §4 step 6 |
| 1-tick slippage; kill simulator if net Sharpe > 0.5 | §10; §11 |
| No sweep (1 config, control) | §8.1 |
| `SandboxCompile` counts | §12 |
