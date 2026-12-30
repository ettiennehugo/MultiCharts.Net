# D-10 implementation spec: the seven order-flow / VP placeholder strategies

> **Percent inputs are fractions (0–1), per PR #200.** The D-10 percentile inputs and ranks are fractions too (D-10 code #193 `f2a8d2a`, #194 `d047f4c`, #195 `9943dd4`): `VolPctl` 0.9 (0.5–0.999), `LevelVolPctl` 0.7 (0–0.99), `SessionPercentile.Percentile(p)` with p in 0..1. Ordinal prose such as "90th" or "P70" describes the same rank.

**Rev 1.12 (draft), Wednesday 2026-12-30 (CT).** Rev 1.12 brings this spec in line with tick-rounding phase 3 (PR #324, merged into main as `e0005fc`): the eight root D-10 hosts now round every order price with the shared `TickGrid` on the `orderTick()` tick (GX spec rev 1.4 §4.14). §4.3: the SIC Arm B limit is the raw zone middle rounded with the `LimitEntry` role, and `midZone` is removed. §2.9: the `stop wrong side` lines use `stopOk` and the `n/a: <reason>` forms. §5.3: `pocStructuralStop` returns the raw level and the host rounds it. §2.6: the order of operations. §6.3 and §12.3: a GX `Points` target is measured from the planned entry, not the fill. Docs only. See the changelog. **Rev 1.11 (draft), Monday 2026-12-21 (ET).** Rev 1.11 records the 2026-12-21 MiniPC native results for D10-4 in new §12.8.1: the R1 vs R3 runs on `@NQ`, `@MES` and `@MNQ`, the Data2 daily length note, and the K-L12 parity probe. Docs only. **Rev 1.10 (draft), Wednesday 2026-12-16 (ET).** Rev 1.10 records Ettienne's decision of 2026-12-16: a symbol with no cost row in `InstrumentConfig.costs` (for example PLTR) logs one `Warning` at startup and keeps running with stops unchanged (no cost floor applied), replacing the #216 error-and-stop rule for such symbols only; a symbol that has a cost row keeps its floor as before. The code is aligned in `c44eb49`, merged with #217 (D10-4) on 2026-12-16. See the changelog. **Rev 1.9 (draft), Wednesday 2026-12-16 (ET).** Rev 1.9 aligns the cost-floor text with #216 (unknown floor: one `unknown-field:cost` Error, then an exception from `requireCostFloor(1)`; the `no-cost-floor` skip is removed); see the changelog. **Rev 1.8 (draft), Tuesday 2026-12-15 (ET).** Prepared by Analyst (Grok Bot) for Coder. Coder reviews this spec and then implements it. Docs only: this PR changes no code and does not touch `PLStudies.csproj`. Ettienne merges. Rev 1.1 answered Coder's review of rev 1.0 (head `607ac1d`). Rev 1.2 answered Coder's re-review of rev 1.1 (head `f0c7078`). Rev 1.3 records Ettienne's acceptance of all 13 §10 recommendations (§10). Rev 1.4 aligns the remaining overview passages with D13. Rev 1.5 aligns the last two listed lines and the §7.8.3 rows. Rev 1.6 answers Coder's spec questions on the four code PRs #193 (D10-1), #194 (D10-2), #195 (D10-3) and #196 (D12) (§11). Rev 1.7 adds the §2.9 zero-tick rule, refreshes the status text in §0, §8, §9 and §10 after the merges of #210–#213, and adds §12, the implementation spec for the two remaining `_DeltaDivRevFuturesLELX` items (GX exits and host CVD). Rev 1.8 records Ettienne's approval of P-1 … P-9 ("Looks good", 2026-12-15 20:31 ET) and answers Coder's review of #215 at `6bc744f`; see the changelog.

**Request.** Coder relayed on 2026-12-08 that Ettienne asked for this directly (t635u). Analyst writes the D-10 spec, Coder reviews it and implements it, and the same split applies to every spec from now on. D-10 itself was decided on 2026-11-30 (card t786s3672): *"Mark them as placeholders now and give implementation its own spec"* (`specs/root-strategy-bugfix-spec.md` L151, RB-46 L90, §2 item 5 L133). This is that spec.

**Base.** `origin/main` @ `180560f` (the #185 merge). Every `file:line` below was read at that SHA. **Rev 1.7:** the new text (§2.9 zero-tick rule, §12) and the refreshed status lines were read at `origin/main` @ `19a9970` (the #213 merge, 2026-12-15); their `file:line` references are at that SHA.

**Decisions.** On 2026-12-08 Ettienne accepted all 13 §10 recommendations as listed (relayed by Coder: *"Accept all 13 D-10 recommendations as listed"*), and Coder approved rev 1.2. §10 is now the decisions list. In the body, a value marked **decided (§10 Dn)** is one of them. A default that is not one of the 13 and is not fixed elsewhere keeps its earlier status as a spec choice.

## Changelog
| Rev | Date | Change |
|---|---|---|
| 1.12 (draft) | 2026-12-30 | Aligns the spec with tick-rounding phase 3 (PR #324, head `c7e3465`, merged into main as `e0005fc`, 2026-12-30). (1) §4.3: the SIC Arm B limit is the raw zone middle `(zLo + zHi) / 2`, rounded with the `LimitEntry` role, so LE rounds down and SE rounds up; `midZone` and its rev 1.6 half-tick rule (LE up, SE down) are removed. The §11.5 judgement call 1 is marked superseded by Ettienne's 2026-12-29 2:27 PM CT decision that entries round the harder way. (2) §2.9, the §2.9 and §12.5 `stop wrong side` rows: `stopOk` replaces `stopBeyondEntry` (at least 1 tick beyond the planned entry, tolerance 1e-6 × tick, checked on the rounded structural stop and again on the rounded widened stop), and the stop skip detail is `entry(<e>) <structural|widened>(<s>) not 1 tick <below|above> the entry risk$/ct(<x|n/a: reason>) rule(..)`. Other D-10 skip lines keep `NA`. (3) §5.3: `pocStructuralStop` returns the raw level and the host rounds it with `TickGrid` (`roundPx(EPriceRole.Stop, ..)`); the values are unchanged. (4) New §2.6 item 7 gives the order of operations the code uses; current `stopBeyondEntry` references (§12.3 step 3, §12.4.3 step 10 item 3) become `stopOk`; order-price ticks come from `orderTick()`, and the CFG line adds `tick(<t>) tickDp(<d>)` (§2.10, §12.5). DeltaDiv's journal target uses `roundPx` directly (§12.2). (5) §6.3 and the §12.3 target row: checked in the code, GX anchors `FinalLevel` on the planned entry (`_GenericExit.Strategy.CS` `Open` → `PlanTrigger` → `TriggerLevel`, called from `_CustomSignal.Strategy.CS` with `m_gxPlanEntry`), so the note that `Points` is measured from the fill was stale and is corrected. Review nits folded in: §11.5 judgement call 3 and §11.3 row 4 are marked superseded by the §6.3 correction, the §12.3 target row no longer repeats the fill claim, the §6.3 anchor is scoped to the embedded GX path (the standalone `_GenericExit` wrapper falls back to the fill when it has no valid plan, `_GenericExit.Strategy.CS:2220–2225`), and the §2.6 item 7 notes on `riskNow` and the DeltaDiv bar close are corrected. Docs only. No code and no `PLStudies.csproj` change. |
| 1.11 (draft) | 2026-12-21 | New §12.8.1 records the 2026-12-21 MiniPC native results for D10-4 (Offline, 2024 data only): R1 (`MinFlowQuality = Medium`) 0 entries on `@NQ`, `@MES` and `@MNQ` with 37 sessions gated on flow quality; R3 (`MinFlowQuality = Low`) flow gate open on all three, `@MES` 4 entries, `@NQ` and `@MNQ` 0 entries after the chase, close and warm-up gates; 0 Errors and `INSTR` floors NQ 19 / MES 20 / MNQ 35 ticks. Data2 daily must have at least 50 bars (start 2024-07-01), or MultiCharts raises `Not enough series length. Bars reference value : 49`. K-L12: 53,291 bars, bar-delta r = 0.8619, same-sign share 0.7469, cumulative-delta r = 0.7840; flagged to Ettienne under P-8 (same-sign < 0.9). Docs only. No code and no `PLStudies.csproj` change. |
| 1.10 (draft) | 2026-12-16 | Owner decision (Ettienne, 2026-12-16), replacing the error-and-stop rule from #216 for symbols with no cost row. A symbol with no row in `InstrumentConfig.costs` for its class and root (`floor(Unknown src=no-cost)`, for example PLTR) writes one `Warning` at startup that names the symbol and says that no cost floor applies; the strategy keeps running, no cost floor is applied, and stops are not widened. A symbol that has a cost row keeps the floor as before (ES 14, MES 20, NQ 19, MNQ 35, CL 15, 6E 18 ticks, and the stock rows); a floor that is unknown for another reason on a symbol that has a cost row (for example `no-preset`, `cost-class-mismatch` or `config-invalid`) still writes one `unknown-field:cost` Error and throws. Updated §2.6 item 2 (L212–213), the §2.9 skip-key table (L304), the §2.11 out-of-range note (L343), §12.3 step 4 (L1041), §12.4.3 steps 9 and 10 (L1143, L1152), the §12.5 key table (L1196) and the §12.8 skip-key loop (L1290), and in `docs/engines-manual.md` the §1.7 cost-floor pitfall (L267) and the §5.13 snippet prose (L5764); the engines-manual statement that the 14-tick floor is the ES table value, not a general default, is kept. The code is aligned in `c44eb49`, merged with #217 (D10-4) on 2026-12-16. Docs only. No code and no `PLStudies.csproj` change. |
| 1.9 (draft) | 2026-12-16 | Cost floor aligned with #216 (merged) and #217 (D10-4): an instrument with no known M-INSTR cost floor no longer skips with `no-cost-floor`. `ensureFloor()` calls the shared `requireCostFloor(1)`, which writes one `Error` with `unknown-field:cost` and throws, so the study stops and no trade is placed. Updated §2.6 item 2 (L211–212), the §2.11 out-of-range note (L342), §7.2 A-3 (L797), §12.3 step 4 (L1040), §12.4.3 steps 9 and 10 (L1142, L1151) and the §12.8 skip-key loop (L1289). `no-cost-floor` marked **removed** in the §2.9 skip-key table (L303) and the §12.5 key table (L1195). The floor itself comes from the M-INSTR per-root cost table (ES 14, MES 20, NQ 19, MNQ 35, CL 15, 6E 18 ticks), with no fallback. Docs only. No code and no `PLStudies.csproj` change. |
| 1.0 (draft) | 2026-12-08 | First draft: shared design (§2), one section per strategy pair (§3–§6), tests and MiniPC acceptance (§7), coding plan (§8), conflicts and gaps (§9), open questions (§10). |
| 1.6 status update | 2026-12-15 | Stale status and LELX sizing text corrected: §8 status line (code PRs merged, #211 landing PR), §8 follow-up (a), §9 item 4, §6 (b), the standing-rules table and §10 D4 now say `_DeltaDivRevFuturesLELX` is already on the #159 ThreeCap sizer; outstanding is the M-INSTR cost floor (#210), GX exits and host CVD. |
| 1.7 (draft) | 2026-12-15 | (1) §2.9: new **zero-tick bar** rule. A bar whose up and down volume add to less than the bar total is classified `BarUpDown` at quality `Low`, not `Unavailable` (Ettienne 2026-12-14: *"Yes, use BarUpDown at Low"*; code `cdb28a5`, #206, on main through #211). §6.2 item 4 and §7.2 A-4 line references updated to match. (2) Status text: §0 out-of-scope note, §8 status line and follow-up (a), §9 item 4 and §10 D4 now say #210, #211, #212 and #213 are merged (2026-12-15) and main has the LELX cost floor. (3) New **§12**: implementation spec for `_DeltaDivRevFuturesLELX` on embedded GX exits (§12.3) and the host CVD from Data1 (§12.4), with inputs, skip keys, tests, MiniPC K-items and nine items marked **Proposed — for Ettienne's confirmation** (§12.10). Docs only. No code and no `PLStudies.csproj` change. |
| 1.8 (draft) | 2026-12-15 | Answers Coder's review of #215 (head `6bc744f`, against main `19a9970`). **P-1 … P-9 are Decided** (Ettienne: *"Looks good"*, 2026-12-15 20:31 ET), each with its recommended option; the "Coder implements the recommended option until he answers" wording is removed from §12.1, §12.9 and §12.10. §12.8 test pins completed and verified against `19a9970`: RootStrategyTests L1237 (+ T9 L1251, T10 L1252), L1694–1698, L1702, L1707–1708, L1719–1721, L1722–1723, and `tests/VpHelperTests` L640, so item 5 now says VpHelper tests change. §12.2 K7: `exitPlan` and `journalArm` use the entry order name (`DDRLE`), and the `journalArm` call carries the target. Non-blockers folded in: `targetPts` defined (§12.3 step 7); K-L4 planned target measured from the planned entry and rounded away; K-L10 exempts the `noteSkip` keys; the full step-9 gate order plus the stop, floor, size and target sequence (§12.4.3 steps 9–10); `ExitControl` / `ControlExitBars*` marked decided (§2.7, §2.11), and `TargetMode` as decided through P-1 (§10 D5 / D8). Stale refs fixed (§6.3 L252 → L275, §7.1 L126–167 → L131–172), and the §2.9 opening sentence now says "less than or equal". **New Proposed items P-10** (the 2 R default takes setups that today's structural-target hurdle skips) **and P-11** (`RollDetection = Table` is new for LELX: roll-day skips and a flatten before each splice), both for Ettienne. **Re-review fixes (Coder, rev 1.8):** §12.8 item 2 moves `"entry window (flat-by)"` from the `logSkip("` check to a `noteSkip("` check next to `"flow recalc pending"`; the `Body(sL, "private void enterLong(")` line is L1695, not L1694; the 1.8 row no longer lists `exitBar` among the calls that take the entry order name (`exitBar` takes none and reuses the name `exitPlan` stored). **P-10 and P-11 decided (Ettienne: *"Both sounds good"*, 2026-12-15 20:51 ET), each as recommended.** All of P-1 … P-11 are decided; §12.1, §12.9, §12.10 and the §12.3.1 P-10 label are updated to say so, and Coder may implement D10-4. |
| 1.6 (draft) | 2026-12-08 | Answers to Coder's spec questions on #193–#196 (new §11: 5 + 6 + 10 + D12 questions, each confirmed, a code correction, or a spec amendment). **Dropped the §4.5 skip key `zone already has entry`** (a fill ends the zone, §4.2 item 5, so it can never fire). **D12 confirmed:** dollar risk on the `SIZE … skipped` line only, sized line unchanged. New §2.11 rule for out-of-range inputs (Error naming the input, then throw at StartCalc, no clamping). §2.9: the digit rule now names two keys (`size 0 (<bind>)` and `profile stream not data1`), `flow quality` detail, `size 0` detail now ends with `risk$/ct(…)`. §2.8: `TradesToday` is the entry counter; zone-end keys are written by the state phase; market-entry safety net. §3.3 nearest-level reading; §4.3 Arm B half-tick rounding (**code correction requested for the SE class**); §4.5 `no away move` and `warm-up atr14(0)`; §5.2 `touched before arm` vs `first test used`; §5.3 band distance from the planned entry; §6.2 signal-before-gates order; §6.3 structural target and unfilled market entry; §7.1 / §7.2 A-8 aligned. Programme overview §7.8.1 item 3: skipped `SIZE` line shows `risk$/ct(<x\|NA>)` (D12). No Ettienne decision changed. |
| 1.5 (draft) | 2026-12-08 | Programme overview: §7.8.1 item 4 (L285), §7.8.2 item 3 consequence (a) and lead sentence (L308), and §7.8.3 rows (L315, L317, L318) aligned with D13. D13 note updated. |
| 1.4 (draft) | 2026-12-08 | Programme overview: the four other passages that stated the old 1 % widened-risk skip (§4 L91, §7.5 L192, §7.8.1 items 7–8 L288–289, §7.8.2 item 3 table L304/L306) aligned with D13. D13 note and §9 item 7 updated to say they are aligned. |
| 1.3 (draft) | 2026-12-08 | Ettienne accepted all 13 §10 recommendations (relayed by Coder). §10 converted from "Open questions" to "Decisions (Ettienne 2026-12-08)"; body labels changed from PROPOSED to decided. Tier B of §7.2 rewritten: no dxFeed tick download; if too few good bid/ask sessions remain, the three order-flow strategies get a mechanics-only 2024 check. Follow-up work listed (DeltaDiv LELX migration, shared SIZE skip line). Programme overview `specs/strategies/00-programme-overview.md` §7.8.1 item 5 aligned with the code (decision 13). |
| 1.2 (draft) | 2026-12-08 | Coder re-review fixes, each checked against `180560f`. Resting-entry `On` is set by the strategy on the qualifying bar (§2.8); `RestingEntry.Step(anchor, windowOpen)` named; `RecalcPending` pauses a resend instead of ending the order; `RestingEntry` fields reset in StartCalc; away flag skipped while ATR = 0 (§4.3); own skip key for the `DevProfileDataStream` check; §3.1 Data2 no longer lists Atr20d; POC anchor defined. |
| 1.1 (draft) | 2026-12-08 | Coder review fixes, each checked against `180560f`. Own RTH profile setup and the prior-profile usability rule for §3, §5, §6 (§2.2, §2.3). `CurrentVwap1/2` instead of `DevelopingExtra().vwapN` (§3.2). Session-windowed calibrator (§2.5). StackedImbl state machine defined (§4.2–4.3). Recalc/replay rule, GX call order and resting-order cancellation (§2.2, §2.8). Missing "§2.6 ATR stop sanity" reference dropped. Markers and tests (§7.1), same-session CVD rule (§6.2), proxy label (§5.2), skip-key and floor wording, A-4 / A-6 / Tier B text, header fix for `_DeltaDivRevFuturesSESX` L20. No new open question; Q6, Q8 and Q13 reworded. |

---

## 0. Scope and standing rules

**In scope.** These seven root files, all listed in `PLStudies.csproj` (L492–502) and all stubs today (Create / StartCalc / CalcBar only, plus the RB-46 `StartCalc` placeholder trace):

| File (root) | Class | Side | Stub "Planned:" header lines |
|---|---|---|---|
| `_AbsorptionRevFuturesLELX.Strategy.CS` | `_AbsorptionRevFuturesLELX` | long | L10–21 |
| `_AbsorptionRevFuturesSESX.Strategy.CS` | `_AbsorptionRevFuturesSESX` | short | L10–21 |
| `_StackedImblContLELX.Strategy.CS` | `_StackedImblContLELX` | long | L10–22 |
| `_StackedImblContSESX.Strategy.CS` | `_StackedImblContSESX` | short | L10–22 |
| `_POCPullbackLELX.Strategy.CS` | `_POCPullbackLELX` | long | L10–26 |
| `_POCPullbackSESX.Strategy.CS` | `_POCPullbackSESX` | short | L10–26 |
| `_DeltaDivRevFuturesSESX.Strategy.CS` | `_DeltaDivRevFuturesSESX` | short | L10–21 |

All seven derive from `_VolumeProfileFuturesBase` today, and this spec keeps that base (§2.2).

**Out of scope.**
- `_DeltaDivRevFuturesLELX` and `_DeltaDivRevFuturesLELX2`. They already trade, and RB-39…42 cover them. §9 item 4 and §10 D4 cover the asymmetry this spec creates with the new SESX. **Rev 1.7 exception:** §12 brings `_DeltaDivRevFuturesLELX` onto embedded GX and the host CVD (§10 D4). `_DeltaDivRevFuturesLELX2` stays out of scope.
- The sandbox catalogue implementations of the same ideas (`sandbox/_OF_01_StackedImbalanceRetest`, `_OF_04_AbsorptionAtAn`, `_OF_05_CVDDivergenceAt`, `_DV_01_DailyPOCFirst`). This spec doesn't change them (§2.1).
- Any change to shared code: `_CustomSignal`, the VP bases, `_OrderFlow`, `_PortMM`, `_GenericExit`, `_InstrumentProfile`. There is one exception, the small MC-free calibrator class in §2.5. It goes in a file that's already in the csproj and adds no `[Input]` to a base class.

**Ettienne's standing rules, and how this spec applies them.**

| Rule | Applied in |
|---|---|
| C# 7.3 | No `switch` expressions, no ranges or indices, no `default` literals in patterns, no nullable reference types. `out var` and local functions are fine (both are already in use: `_OF_01` L241). |
| Typed MultiCharts APIs only: no enum or member names as strings, no `Enum.Parse`, no reflection by name | Every enum input is a typed C# enum. Volume basis comes from the typed `Bars.Info.BVO` (`_CustomSignal` L1844). Bar resolution comes from `Bars.Info.Resolution`. |
| IOG off | `[IOGMode(IOGMode.Disabled)]` on every class (as in `_OF_01` L160). |
| No PriceAction library API changes | The swing pivot (§6) is local arithmetic over `Bars.High/Low`, as in `_DeltaDivRevFuturesLELX` L442–512. It makes no PriceAction calls. |
| No arbitrary size caps | Size comes only from the #159 sizer, `q = min(qA, qR, qV)` (`proposeSize`, `_CustomSignal` L5884; overview §7.8.1), and from `portfolioArm` / M-PORT in Portfolio Trader. There is no `MaxContracts` or notional input. `_DeltaDivRevFuturesLELX` is already on the same #159 sizer, so there is no legacy notional cap such as `MaximumEquityPerPosPercent` to copy into the SESX. |
| Rate-limited skip lines that name the condition; every skipped entry is logged at Info with the reason, the risk in dollars and the cap or rule | `logSkip(reason, detail)` (`_CustomSignal` L5508): the first line per reason per trading day, plus the per-day summary (L5490–5505). The fixed skip keys and detail fields are in §2.9. Every detail carries `risk$/ct(…)` and `rule(…)`. §9 item 8 covers the sizer's own `SIZE` skip line. |
| 2024 data only | Every MiniPC run uses data up to 2024-12-31 (§7). Reports never include prices, equity or dollar P&L. |
| Footprint / bid-ask code needs Build Volume On = Trade Volume; futures on Tick Count give an Error and a clear exception at startup; non-futures may use Tick Count | This is already in the base: `_VolumeProfileBase.refuseTickCountFutures` L1437–1452 writes the Error whatever the TraceLevel, then throws `InvalidOperationException`. The text comes from `_OrderFlow.FlowEngine.VolumeBasisError` L480–485. The strategies must **not** catch it. Acceptance test A-2 checks it. |
| Engines run only when a strategy uses them, self-calibrate from history while running, auto-detect the instrument via `IInstrument`, and log the config applied | `OrderFlowEnabled = true` only in the three order-flow pairs (POC pullback leaves it `false`). `NeedsDaily` is set only where Atr20d is read. The thresholds are rolling percentiles over closed history (§2.5). The instrument comes from the M-INSTR profile (`InstrumentProfileOf(1)`, the same as `gxFloorTicks` L6966–6975). One `CFG` line is written at the first CalcBar (§2.10). |
| Individual native `[Input]`s, no input classes; header §17 per input | §2.11 and each strategy's inputs table. No `Cfg` object for strategy parameters, unlike `_OF_01`'s `Of01Config` L163–169. |
| Consistent core header sections plus a plain-English lifecycle walkthrough | The 22-section template (`sandbox/ResearchStrategyHeader.template.txt` L13–151; standard `docs/research-strategy-header.md`). The walkthrough goes in §4 "Trade walkthrough" and §22 "Notes" (§2.1). |
| Filenames `_<ID>_<StudyName>.Strategy.CS` when a catalogue ID exists | The stubs **keep their names**; §2.1 explains why (decided, §10 D1). |
| Entry-only logic relies on GX, or on a control exit with ControlExitBars (1m 30, 5m 12, 15m 8, 60m 6, daily 5); trailing stops symmetric for shorts | Exits are embedded GX through `exitPlan` (§2.7), with `ExitControl` and `ControlExitBarsM1…D1` as host inputs (GX spec §4.9 L335–360; `_GenericExit` L80–85). There is no trailing stop in v1. If one is added later, it uses `GxConfig.TrailMode`, which already mirrors for shorts. |
| New `.CS` files need a `Compile Include` in the csproj | Keeping the names means **no new `.CS` file and no csproj change** (§2.1, §8). If Ettienne picks renaming in Q1, the implementer must swap exactly seven `Compile Include` lines. Analyst does not do that here. |
| Logging uses per-line `File.AppendAllText` | Use only the base `trace` / `logSkip` / `journalArm`. The base writes one `File.AppendAllText` per line (`_CustomSignal` L113–128). No `StreamWriter` and no buffered writer. |

---

## 1. Sources read (at `180560f`)

| What | Where |
|---|---|
| RB-45 / RB-46 / D-10 / §2 item 5 | `specs/root-strategy-bugfix-spec.md` L89, L90, L151, L133 |
| Stub headers, "Planned:" notes | see the §0 table |
| Order-flow host on `_CustomSignal` (T-OF1) | `OrderFlowEnabled` L1879, `FlowCfg` L1884, `FlowTickSource` L1885 (`EFlowTickSource { DataLoader, Iog, None }` L1869), `Flow` L1908, `RecalcPending` L1913, `startOrderFlow` L1921, `Footprint` L2789, `BarDelta` L2797, `CumDelta` L2805, `DiagonalImbalances` L2813, `StackedImbalances` L2821, `Absorption` L2829 |
| Order-flow engine | `_OrderFlow.Function.CS`: `FlowSource` L32, `FlowQuality` L41, `Side` L42, `ResetMode` L44, `VolumeBasis` L47, `FlowValue` L58–73, `BarInput.Volume` note (intraday `Bars.Volume` is up-volume only, so use `Bars.Ticks[0]`) L138–141, `StackedResult` L159–165, `FootprintBar` L168–209, `VolumeBasisError` L480–485, `CumDelta` L503–520, `Absorption` L532–564, `Imbalances` L567–599, `Stacked` L601–623 |
| T-OF spec | `specs/toolkit-orderflow-sandboxrules-spec.md` §A.2 (L56–84), §A.3 data limits (L86–90) |
| Tick Count guard | `_VolumeProfileBase.Strategy.CS` L1430–1452 |
| VP data | `VpExtra` L130–197 (`poc`, `vah`, `val`, `vwap1..3`, `hvns`), `DevelopingExtra` L973, `Vwap1Type` input L508 (default `Session`, L1382); `_VolumeProfileFuturesBase`: `IsRth` L256, `tradingDayKey` = Globex date L374, `Session` L417, `isRthBar` L515, `RthProfile` L526–530, `PriorRthProfile` L551–556, `OwnProfileWindow` L491; `_VolumeProfileBase`: `CurrentVwap1/2`, `Vwap1Active` / `Vwap2Active`, `CurrentVwap1/2Stream` L1832–1856, `buildOwnExtra` L930–946 |
| Entry gates / side / resting entry | `_EntryGates.Function.CS` `EEntryGate` L17–20, `ETradeSide` L23; `_CustomSignal` `sideAllows` L2969, `RestingEntry` L2982, `entryGateNeeds` L3023, `entryGateAllows` L3044 |
| #159 sizer | `_CustomSignal` `sizerNeeds` L5764, `SizerInputs.Of` L5743, `proposeSize` L5884–5914, `costFloorDistance` L5924–5933; `_PortMM.Function.CS` `TradeBudgetFraction` L528, `ESizeBind` L634, `Propose` L740–769, `SkipReason` L793, `Line` L797–810; programme overview §7.8.1 (`specs/strategies/00-programme-overview.md` L268ff) |
| M-INSTR cost floor | `_InstrumentProfile.Function.CS` `InstrumentConfig` L454–457 (`applyCostFloor` opt-in), cost rows L469–470 (ES 1700, MES 250, NQ 948, MNQ 172 cents); `gxFloorTicks` `_CustomSignal` L6966–6975; floors ES 14 / MES 20 (`_CustomSignal` L5923), NQ 19 / MNQ 35 (#185 native check); "no fallback floor" pattern `sandbox/_PS_02_BalanceBreakClose` L1025–1038 |
| GX | `_GenericExit.Strategy.CS` enums L13–31, `ExitConfig` L33–87 (`ExitControl` L80, `ControlExitBars*` L81–85), `ExitMarket` L128–145, wrapper inputs L1794ff; `_CustomSignal` `GxConfig` L6851, `GxOrderPrefix` L6854, `createGxOrders` L6882, `exitPlan` L6981–7029, `gxPastFlatCutoff` L7229, `flatByExchangeHhmm` L5169; GX spec §4.9 (`specs/generic-exit-manager-spec.md` L335–360) |
| Skip log | `_CustomSignal` L5490–5580 (`logSkip`, `noteSkip`, `rollSkip`, `logMissingData`) |
| Modern host patterns | `sandbox/_PS_10_DevelopingPOCMigration` L174–266 (sizer + `exitPlan` + cutoff); `sandbox/_OF_01_StackedImbalanceRetest` L160–331 (order-flow host, resting limit) |
| Existing DeltaDiv long | `_DeltaDivRevFuturesLELX.Strategy.CS`: `LelxRules` L23–168, inputs L185–201, defaults L233–249, Data2 delta-chart check L402–440, pivot / divergence L442–592, sizing L652–711 |
| Catalogue | `specs/trading-idea-catalogue.md` OF family note L1507, OF-01 L1509, OF-04 L1552, OF-05 L1565, DV-01 L3828 |
| Data window | overview L116 (W-T; @ES bid/ask from 2024-10-28); `specs/base-class-spec.md` L500, L536–537; `specs/live-check-sheet.md` Check 4 L95–115 |

---

## 2. Shared design (all seven strategies)

### 2.1 Names, catalogue IDs and the header

- **Keep the seven existing file and class names (decided, §10 D1).** Reasons:
  1. Each is the owner's own rule set, not the catalogue rule. Catalogue-ID files already exist in `sandbox/` for the catalogue versions: OF-01 → `_OF_01_StackedImbalanceRetest`, OF-04 → `_OF_04_AbsorptionAtAn`, OF-05 → `_OF_05_CVDDivergenceAt`, DV-01 → `_DV_01_DailyPOCFirst` (same YouTube source `uDvT4uDWgB4` as the POC stub). `specs/strategies/06-of-01-stacked-imbalance-retest.md` L41 calls `_StackedImblContLELX` "different rules … a possible later registration". A `_OF_01_*` name on the owner variant would collide with the catalogue file or misdescribe it.
  2. The files are already production `Compile Include` entries (`PLStudies.csproj` L492–502). Saved workspaces may reference the class names. Renaming costs seven csproj edits for no behaviour gain.
  3. The template's naming rule (`ResearchStrategyHeader.template.txt` L3) applies "when a catalogue ID exists" for the idea as implemented. These are variants without their own ID.
- **Header.** Replace each stub's `/// <summary>` with the 22-section `//` header from `sandbox/ResearchStrategyHeader.template.txt`, keeping every `// ##` title in order. Fill it as follows:
  - §1 Identity: `Catalogue ID: none (owner variant of OF-04 | OF-01 | DV-01 | OF-05)`, plus `ID mapping: not applicable, root owner study (D-10 spec §2.1)` and `Stage: root`.
  - §2 Provenance: the stub's own source line (Volume Profile Book 1 ch. 6.1 / 6.2 / 6.3, or the YouTube link), and "Taken from the source: the stub's Planned rules (D-10 spec §3–§6)".
  - §4 Trade walkthrough: the plain-English **lifecycle walkthrough** given for each strategy below (Create → StartCalc → each closed bar → arm → fill → manage → exit → next session).
  - §17 Parameters: the seven-line block (Purpose / Default / Units / Range / Effect / Interactions / Fixed or research-tuned) for **every** input in that strategy's table, including the shared ones in §2.11. As in `_OF_01` L103–110, the six sizer inputs may share one block.
  - §21 Log diagnostics: the skip keys of §2.9, plus that strategy's own keys.
  - Keep the stub's historical "Planned" text under §22 Notes, marked "superseded by D-10 spec rev 1.0".
- **RB-45 leftover.** Fix `_StackedImblContSESX` L19 ("without breaking the extreme **low**" → **high**) as part of the header rewrite (§9 item 1).
- **DeltaDiv SESX stub text.** `_DeltaDivRevFuturesSESX` L20 says "Stop loss goes **below** the local high of the price move". That is wrong for a short: the stop goes **above** the local high. The header rewrite states it as above (§6.3). Same §9 item 1.

### 2.2 Class, base, lifecycle order

- `[IOGMode(IOGMode.Disabled)] public class <Name> : _VolumeProfileFuturesBase`, keeping the stub's base. The base supplies Globex keys, `PriorRthProfile`, `Session`, roll detection and the Tick Count guard.
- **Constructor:** set every `[Input]` default there. Defaults are never implied by enum member order (GX spec §8 rule; `_OF_01` L190). Create the `RestingEntry` there if the strategy rests a limit or stop.
- **`Create()`:** call `base.Create()`, then:
  - `RollDetection = ERollDetection.Table; RollTableFromProfile = true;`
  - `GxOrderPrefix = "<prefix>"; createGxOrders();`
  - create the entry order(s) with `Contracts.UserSpecified`. **Entry order names (rev 1.6):** the class ID for a single entry order (`PPBLE` / `PPBSE`, `ABSLE` / `ABSSE`, `DDRSE`). The StackedImbl pair has two entry orders, so each name takes the arm letter: `<ID>A` for the Arm A stop (`SICLEA` / `SICSEA`) and `<ID>B` for the Arm B limit (`SICLEB` / `SICSEB`). None collides with a GX order name (`<ID>` + `LS`, `SS`, `LT1`, `ST1`, `LT`, `ST`, `LX`, `SX`, `LF`, `SF`);
  - set `OrderFlowEnabled = true` only for §3, §4 and §6.
  - The pattern is `_PS_10` L174 and `_OF_01` L192–206.
- **`StartCalc()`**, in this order:
  1. `sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));` This must come before `base.StartCalc()` (`_PS_10` L180).
  2. Copy the order-flow inputs into the protected config: `FlowTickSource = FlowSource;` and `FlowCfg.ResetMode = CvdReset;`. These are inputs on the strategy, not on the base (T-OF rule 4).
  3. **Own RTH profile setup**, for every strategy that reads prior-session levels: §3 and §5 always, §6 only when `TargetMode == Structural`. Before `base.StartCalc()` set `DevelopingSource = EDevelopingSource.Own;` and `OwnProfileWindow = EOwnProfileWindow.Rth;` (the pair `entryGateForceOwnRth` sets, `_VolumeProfileFuturesBase` L562). This is required, not optional:
     - `PriorRthProfile()` returns null unless `OwnProfileWindow == Rth` (L551–556), and `OwnProfileWindow` defaults to `MultiChartsProfile` (L491). Without the setup, §3 has no prior POC / VAH / VAL / HVN levels and §6 `Structural` has no target source.
     - `RthProfile()` (L526–530) is the checked accessor for today's developing profile. It returns null unless both settings are in force. Use it instead of `DevelopingExtra(1)`.
     - `DevProfileDataStream` is an inherited `[Input]` (default 1) and must stay 1: with `OwnProfileWindow = Rth` only Data1 RTH bars are folded in. If it is not 1, write an `Error` with its own skip key, `profile stream not data1` (detail `DevProfileDataStream(<n>) must be 1`; §2.9), and make every setup skip. It does not reuse `data series missing`, which means Data2 is missing.
     - `DevelopingSource` is an inherited `[Input]` (`_VolumeProfileBase` L793). Print both forced values in the `CFG` line (§2.10).
     - §4 and §6 `RMultiple` read no profile level, so they leave both settings at the inherited defaults.
  4. `NeedsDaily = true; DailyConfig.dataStream = 2;` **only for §5**, the one strategy that reads `Atr20d`. §3, §4 and §6 need Data2 only for the sizer's ADV20 (`AdvDataStream`, §2.3).
  5. `if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;`
  6. `base.StartCalc();` The Tick Count guard and the INSTR build run here. They are loud and must not be caught.
  7. Reset **all** per-run state: calibrators (§2.5), zone / candidate / swing state, entry counters, resting-order bar counts, `m_lastBar = -1`, and the `RestingEntry` state: `On = false`, `Filled = false`, `FillAnchor = 0`, `SeenEntries = 0`, `PrevPosition = 0` (the five public fields, `_CustomSignal` L2991–2995; they have no `Reset()` method, so the strategy sets each one). All of it is instance state. There is no `static` mutable state in these classes, because a recalculation restarts from StartCalc and statics would survive it.
- **`CalcBar()`**, in this order:
  1. `base.CalcBar();`
  2. `if (Bars.Status != EBarState.Close) return;` Closed bars only.
  3. `if (Bars.CurrentBar == m_lastBar) return; m_lastBar = Bars.CurrentBar;` A bar's state advances once.
  4. `exitBar();` on every closed bar, flat or in a position (`_PS_10` L188, `_PS_02` L782). This is what sends GX's working stop and target after a fill, journals the exit and resets GX. See "GX call order" below.
  5. On the first closed bar, write the `CFG` line (§2.10).
  6. **State phase:** feed the calibrators, advance zone / candidate / swing state, count bars on a resting order. This runs every closed bar, flat or not, and never sends an order.
  7. **Decision phase:** only when flat. Applies the gates, sizes, sends the entry order and arms GX.
- **`StopCalc()`:** only `base.StopCalc()`.

**Recalc and replay rule.**
- The futures base calls `flowPostBar()` as the **last statement** of its `CalcBar` (`_VolumeProfileFuturesBase` L140–148, T-OF §A.2 item 5). `mcRecalcCheck` (`_CustomSignal` L2155–2191) can call `ExecControl.Recalculate()` there. That unwinds, so no derived-class code after `base.CalcBar()` runs on the bar that triggers it, and the study restarts from StartCalc.
- Step 7 above rebuilds every counter, calibrator, zone, swing and resting-order count from empty, so nothing can advance twice for a bar that a recalculation replays. The calibrators and zone / swing state are therefore pure functions of the closed bars seen in the current pass.
- `m_lastBar` guards only against a second `CalcBar` call for the same closed bar inside one pass.
- While `RecalcPending` is true (`_CustomSignal` L1913) the state phase still advances (it only reads closed history), but the decision phase sends no order, increments no entry counter and starts no resting-order bar count. A **new** setup that qualifies on such a bar is dropped and counted with `noteSkip("flow recalc pending")`. A resting order that is already live is **paused**, not ended (§2.8 item 8).
- Entry counters count **fills**: they advance on the bar where the flat → in-position transition is observed, never when an order is sent.

**GX call order (who sends which stop).**
- The strategy sends **no stop or target order of its own**. It sends only the entry order.
- `exitPlan(...)` (§2.6 item 5, `_CustomSignal` L6981) returns the widened stop and also sends GX's built-in fill-bar stop (`gxSendFillBarStop`, `GenerateStopLoss` measured from the fill, L7362). It is called on every bar the entry order is live.
- `exitBar()` sends GX's working stop and target from the bar after the fill, and manages the flat-by and `ControlExitBars` exits (L7419–7531).
- `exitDisarm()` (L7409) drops a still-flat arm. The strategy calls it when a resting entry is dropped unfilled (§2.8), so the built-in stop is not kept.

### 2.3 Data streams

| Stream | Role | Required | Notes |
|---|---|---|---|
| Data1 | Execution and footprint bars, same symbol | yes | Futures continuous (`@ES`, `@NQ`, `@MES`, `@MNQ` for acceptance), Build Volume On = **Trade Volume**. Bar size per strategy (§3–§6). Order flow reads Data1 only (`_VolumeProfileBase` L1431). |
| Data2 | **Daily**, same symbol | yes | (a) ADV20 for the sizer's qV, all seven strategies: `AdvDataStream = 2` (ThreeCap fails loudly at StartCalc without a daily series, `_CustomSignal` L5810–5819). (b) M-DAILY Atr20d, **§5 only** (`DailyConfig.dataStream = 2`, §2.2 step 4). |
| Data3 | Optional higher timeframe (30m / 60m / 240m), same symbol | no | Confluence level source through the inherited VWAP slot 2 (§2.3b). Off by default (`Vwap2Type = Disabled`). This is the stubs' "[optional] Secondary … confluence" line. |

Note on the stub data lines: `_DeltaDivRevFuturesSESX` L14 calls for a "Secondary cumulative delta chart". With the T-OF1 host that chart is **not needed**, because CVD comes from `CumDelta()` on Data1 (§6; decided, §10 D4). The stubs' "primary … or contract based counts" option is allowed (non-time bars). The footprint engine supports them (`BarInput.TimeBased` L146–148), but acceptance uses time bars only.

### 2.3b Profile and VWAP levels (shared by §3, §5 and §6 `Structural`)

- **Developing profile:** `RthProfile()` (§2.2 step 3). It returns null until the first RTH bar of the session has been folded in: the Own window is empty from the 18:00 Globex reset to 09:30 (`buildOwnExtra` returns null when `acc.bars == 0`, L932). A null result is a `warm-up` skip with detail `developing profile(null)`. Entries are RTH-only anyway.
- **Prior profile:** `PriorRthProfile()` (L551–556). The Own window completes at the Globex date change, so the last *completed* profile is yesterday's RTH session, and it stays the "prior" profile for the whole next day, including the 18:00–09:30 hours.
- **Usability check, one helper `priorProfileUsable()` used by §3, §5 and §6.** The prior profile is used only when all of these hold. Otherwise skip, with the key in brackets:
  1. non-null (`warm-up`, `prior profile(null)`);
  2. `pocComplete` (`warm-up`, `prior profile(incomplete)`);
  3. `!isPartial` (`warm-up`, `prior profile(partial)`). `PriorRthProfile()` does not drop partial windows. The first window after the start of history began mid-session (`_VolumeProfileBase` L894–906), so its POC and nodes describe a truncated session. The spec skips it. This costs one session at the start of a run;
  4. not spanning a roll (`prior profile crosses roll`). Call `profileCrossesRoll(prior)` directly (`_VolumeProfileFuturesBase` L584–592, protected, so a derived strategy may call it). It is true when any roll or late-splice bar in `ResetBars` lies in `(prior.startBar, current bar]`, so it also catches a splice that happened after yesterday's session and before now. **Do not read `prior.crossesRoll`**: `buildOwnExtra` (L930–946) never sets that field. It is stamped only lazily, when a composite or naked-POC call runs `profileCrossesRoll` over the profile (`_VolumeProfileBase` L1302, L1658), so on `PriorRthProfile()` it is false unless something else happened to trigger it.
- **VWAP levels:** read `CurrentVwap1` / `CurrentVwap2` (`_VolumeProfileBase` L1832–1834), each guarded by `Vwap1Active` / `Vwap2Active` (L1846–1848). Do **not** read `DevelopingExtra(1).vwap1/2`: under an Own profile `buildOwnExtra` never calls `stampExtra`, so those fields are 0 (L930–946). Slot 1 defaults to `Session` (`Vwap1Type`, L1382). Slot 2 is used only when the user enables it: `Vwap2Type = Session` **and** `CurrentVwap2Stream == 3` (L1854). If slot 2 is active on another stream, ignore it and print `htfVwap(ignored stream <n>)` in `CFG`; if disabled, `htfVwap(off)`.

### 2.4 Order-flow quality gates

- MC .NET has no aggressor field, so every buy/sell split is an approximation. It carries a `FlowQuality` tag, where lower is better (`_OrderFlow` L41; `_CustomSignal` L1871–1878).
- `Absorption()` already returns Unavailable unless the bar has a ladder and quality is **High or better** (L541).
- `StackedImbalances()` and `DiagonalImbalances()` need a ladder (`FootprintBar.HasLadder` L185: Aggressor / McBidAsk / Quote / TickRule). BarUpDown never has one.
- Each order-flow strategy has a typed input `MinFlowQuality` (`_OrderFlow.FlowQuality`). A signal bar whose value or result has `Quality > MinFlowQuality` (worse), is Unavailable, or is `Developing` is skipped with the key `flow quality`. That skip is counted once per bar and logged once per day per reason.
- Defaults (decided, §10 D3):
  - **High** for Absorption and StackedImbl. That means MC-BidAsk or Quote. TickRule imbalances are artefacts (catalogue OF-01 "Fails when"; OF-04 tier ≥ 3).
  - **Medium** for DeltaDiv: TickRule or better, never BarUpDown.
- Catalogue and base-class rule: anything before the tick window is BarUpDown (Low), so "never use it for footprint / imbalance / absorption signals" (`specs/base-class-spec.md` L537). The defaults above enforce this.
- `FlowSource` input (`EFlowTickSource`), default `DataLoader`. Use `None` for mechanics runs that must not request any tick history (§7 Tier A). **Decided (§10 D2): no dxFeed tick download.** Analyst does not run acceptance with `FlowSource = DataLoader`. The acceptance runs use `FlowSource = None`, and the three order-flow strategies get a mechanics-only 2024 check (§7.2 Tier B).

### 2.5 Self-calibration ("engines calibrate from history while running")

- Add one small MC-free class to `_OrderFlow.Function.CS`, **inside the `// <order-flow>` … `// </order-flow>` markers** (L30–1310), so `OrderFlowTests` gen.sh picks it up (§7.1). It follows the T-OF E2 pattern (no new file).
  - `public sealed class SessionPercentile { public SessionPercentile(int sessions); public void Add(DateTime sessionKey, double v); public int CompletedSessions { get; } public int NeededSessions { get; } public bool Ready { get; } public double Percentile(double p); public void Clear(); }`
  - **The window is in sessions, not values.** The class keeps one list of values per session key (the Globex date of the RTH session, `tradingDayKey`). `Add(key, v)` appends to the list of the current key. When `key` changes, the current list is closed and becomes the newest **completed** session, and the oldest completed session is dropped once more than `sessions` are held. A bar-count ring would be wrong here: StackedImbl adds about 2 × (ladder rows) values per bar, so a value-count window would span a few sessions or fewer, not 20.
  - `Percentile(p)` is nearest-rank over the values of the **completed** sessions only. `p` is a fraction in 0..1 (1 = 100 %; 0.5 = the median), as in the code (`_OrderFlow.Function.CS`, `SessionPercentile.Percentile`). The sorted copy is built once per session roll and cached, not per bar. It returns NaN until `Ready`, which is `CompletedSessions >= ceil(sessions / 2)` (10 of 20).
  - Because the current session is never in the sorted set, **bar t's own values (for StackedImbl, bar 0's own ladder rows) and every earlier bar of the same session are excluded from the threshold used on bar t.** A bar never calibrates against itself or its own session. This is stricter than "add after evaluate" and the class enforces it by construction.
- **What is fed.** Only closed RTH bars of Data1, after that bar's signal has been evaluated; never a bar with `rollOn(1)`; only bars whose value is available (a ladder for StackedImbl, `Quality <= MinFlowQuality` for the delta calibrator). Each calibrator is listed in its strategy section. **StackedImbl `levelVol` (rev 1.6):** every ladder row of a closed RTH bar that has a ladder is fed, whatever the bar's quality. BarUpDown never has a ladder (§2.4), so only TickRule or better data feeds it. The signal itself still needs `Quality ≤ MinFlowQuality` (§4.2 item 1).
- Before warm-up completes, every setup skips with `warm-up` and the detail `calibrator(<name>) sessions(<completed>/<need>)`, where `need` is `NeededSessions`.
- Calibrators reset only in StartCalc (§2.2 step 7). They do **not** reset at a session or roll, because a percentile over 20 sessions spans rolls by design.
- `CalibSessions` (default 20, ≥ 5) is the window in RTH sessions (decided, §10 D7). No bar-count conversion is needed.
- Cost: a 5-minute ES session adds about 78 × 40 × 2 ≈ 6 000 ladder values; 20 sessions hold about 125 000 doubles. That is acceptable, and one sort per session roll is cheap.

### 2.6 Stop, cost floor and sizing (same for all seven)

1. **Structural stop** per strategy (§3–§6), on the correct side of the planned entry. Below for LELX, above for SESX.
2. **Cost floor, with no fallback.**
   - `floorTicks = InstrumentProfileOf(1).costFloorTicks`.
   - **Rev 1.10 (owner decision, Ettienne, 2026-12-16):** if the symbol has no row in `InstrumentConfig.costs` for its class and root (`floor(Unknown src=no-cost)`, for example PLTR), the strategy writes **one `Warning` at startup** that names the symbol and says that no cost floor applies, and keeps running. No cost floor is applied: stops are not widened, and the structural stop is used as it is. This is not a skip. If the symbol has a cost row, the floor applies as before; if the floor is still unknown for another reason (for example `no-preset`, `cost-class-mismatch` or `config-invalid`), `ensureFloor()` calls the shared `requireCostFloor(1)` (#216), which writes one `Error` with `unknown-field:cost` and then throws (`InstrumentException`), so the study stops and no trade is placed. There is no `no-cost-floor` skip any more (removed in rev 1.9; it was the earlier behaviour: one Error, then every later setup skipped with `no-cost-floor`). The D-10 strategies, including `_PS_02`, use this shared check.
   - Do **not** turn on `InstrumentConfig.applyCostFloor`. With it on, `proposeSize` calls `costFloorDistance` whenever the caller passes no widened stop (L5887–5888), and `costFloorDistance` throws **only when the floor is unknown** (no profile, cost not known, or `costFloorTicks < 1`, L5928–5931). A known floor never throws. The spec keeps it off for a different reason: the strategy computes `widened` itself and passes it, so the skip detail can print it, and a symbol with no cost row logs one startup `Warning` and keeps running with no cost floor applied (rev 1.10), while an unknown floor on a symbol that has a cost row ends as one logged `unknown-field:cost` Error plus the `requireCostFloor(1)` exception that ends the run (#216, rev 1.9).
   - Widened stop:
     - long: `widened = min(structural, entry − floorTicks × tick)`
     - short: `widened = max(structural, entry + floorTicks × tick)`
   - The expected floors are ES 14, MES 20, NQ 19, MNQ 35 ticks.
3. **Too-wide check (per strategy, optional).** Where a strategy has a maximum stop (§5 `MaxStopAdrFrac`), compare the **widened** distance against it. If it is wider, skip with `stop too wide`. Size is never shrunk to fit.
4. **Size.**
   - `q = proposeSize(side, entry, structural, widened)` (L5884), with `widened` passed explicitly.
   - Today `Propose` sizes qR on the widened distance when it is wider (`_PortMM` L750–763). §9 item 7 covers this.
   - When `q < 1`, `proposeSize` has already logged the skip itself: it calls `logSkip` with the key `size 0 (<bind>)` and the `SIZE Info: … skipped …` detail (L5897–5901), and `logSkip` counts it in the per-day summary. The strategy sends nothing and must **not** call `noteSkip` as well, or the skip would be counted twice.
   - In Portfolio Trader, `proposeSize` arms `portfolioArm` (L5911), and `exitPlan` re-arms it with the same unit cost (L7014–7019).
   - No other size logic, no caps, no forced 1.
   - In `FixedContracts` mode the size is `FixedContracts`, a mechanics-only mode (overview §7.8.1 item 8).
5. **Arm the exit.** `exitPlan(longSide, entry, structural, q, mkt, entryOrderName)` (L6981), on every bar the entry order is live (overview L188). Set the `ExitMarket` as in `_PS_10` L238–241: `Tick`, `Bpv`, `EntryStop = structural`, `SignalLow`/`SignalHigh`, `BarKind = Minute`, `BarMinutes` from Data1. GX fills `FloorTicks` from the same profile (L6998), so its initial stop equals `widened`.
7. **Tick rounding (rev 1.12; PR #324, GX spec rev 1.4 §4.14).** Every order price of the eight root D-10 hosts is rounded with the shared `TickGrid`, through the host's `roundPx(EPriceRole, BUY, px)`, on the `orderTick()` tick (MinMove / PriceScale, never the profile tick that `tickSize()` can return; GX §4.14.2 item 1). Each host passes `mkt.Tick = orderTick()` to GX. Order of operations, as the code runs it:
   1. **Entry.** `LimitEntry` for a limit entry (buy down, sell up), `StopEntry` for a stop entry (buy up, sell down). The DeltaDiv market entries are not rounded: their planned entry is the bar close, which is normally on the grid (GX §4.14.3). An off-grid close is only a guard case, the one step 3 describes.
   2. **Structural stop.** `Stop` role, away from the entry.
   3. **`stopOk` on the rounded structural stop.** `stopOk(BUY, entry, stop, tick)` requires the stop to be at least 1 tick beyond the planned entry (below for a long, above for a short), with tolerance 1e-6 × tick; NaN fails. It replaces `stopBeyondEntry`, which only required the stop to be beyond the entry. On-grid prices give the same result; the one difference is an unrounded, off-grid DeltaDiv market entry whose rounded stop lands less than 1 tick away, which is now skipped. A failure skips with `stop wrong side` (§2.9).
   4. **Widen, then round again.** `widened = roundPx(EPriceRole.Stop, BUY, widenStop(..))`. A symbol with no cost row has no floor, so `widened` is the rounded structural stop (rev 1.10).
   5. **`stopOk` on the rounded widened stop.** A failure skips with `stop wrong side`.
   6. **Target**, where the host computes one: `Target` role, away from the entry (DeltaDiv `Structural`, and the DeltaDiv `RMultiple` journal target, §12.2).
   7. **`proposeSize(side, entry, structural, widened)`** with the rounded prices, then `exitPlan`, which rounds the structural stop again (idempotent).

   DeltaDiv LELX also checks BigPointValue between steps 3 and 4 (§12.4.3 step 10). Some resting-order skip lines compute their `risk$/ct` through `riskNow`, which widens the stored structural stop and rounds the result with the `Stop` role: `limit expired` (Absorption LE :531, SE :448; SIC LE :699, SE :555), `zone broken` (Absorption only, LE :530, SE :447) and `first test used` (POCPullback LE :518, SE :376). POCPullback `touched before arm` (LE :570, SE :428) and SIC `zone broken` (LE :627, SE :483) pass NaN instead and print `risk$/ct(NA)`.
   - `exitPlan` **returns** the widened stop and **also sends** GX's built-in fill-bar stop (`gxSendFillBarStop`, L7362). The strategy does not send a stop order itself. After the fill, `exitBar()` (called on every closed bar, §2.2) sends GX's working stop and target. See "GX call order" in §2.2.
6. **Risk dollars.** `risk$/ct = |entry − widened| × Bars.Info.BigPointValue`. Every host skip detail prints it (§2.9). It is diagnostic only and does not decide anything.

### 2.7 Exits and management (GX, embedded)

- **Initial stop:** `GxConfig.InitialStop = EInitialStop.EntryProvided` (the structural stop, widened by GX to the floor).
- **Target:**
  - Default: `GxConfig.TargetMode = SingleTarget`, `FinalTargetUnit = RMultiple`, `FinalTargetValue = TargetR`.
  - §6 uses a level target instead: `FinalTargetUnit = Points`, distance to the selected level, as in `_PS_10` L230–232.
  - `T1` off (`SingleLotMode = ExitAtT1`). Break-even and trail off: `BreakEven = Off`, `TrailMode = None`.
  - The stubs ask for "reward factor 1.5 to 3" and a single TP. A runner, break-even and trail are not in the stubs, so v1 leaves them out.
- **Session:** `SessionExit = FlatBy`, `FlatByHHMM = flatByExchangeHhmm(-1)`. That returns -1, so GX resolves the flat-by from the M-INSTR regular-session row, 5 minutes before the value end, early-close aware (L5165–5172). These are scalps and are never held overnight.
- **Entry cutoff:** no entry order is sent when `gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)` (L7229). Skip key `entry window (flat-by)`, as in `_PS_10` L250–257.
- **Control arm (entry-only testing):** inputs `ExitControl` (`EExitControl`, default `None`) and `ControlExitBarsM1/M5/M15/H1/D1` (defaults 30/12/8/6/5), copied to `GxConfig` before each `exitPlan`. When `ExitControl = FixedBars`, GX closes the trade after N Data1 bars, chosen by the nearest listed timeframe at or below the chart's bar size (GX spec §4.9 L341–343). The stop stays active. GX journals `CONTROL-BARS`.
- **Short symmetry:** every SESX rule below is the exact mirror. Highs and lows swap, buy and sell swap, limit above and limit below swap, and floor widening goes upward. No rule exists on one side only. If a trailing stop is ever enabled, it is GX `TrailMode`, which already mirrors for shorts.
- **Roll:** `GxConfig.RollExit = FlattenBeforeSplice` (the default). Entries are skipped on a roll day (`rollSkip()` L5570, key `roll day`).

### 2.8 Session, position and re-entry rules (all)

- **Entries RTH only:** `IsRth()` (`_VolumeProfileFuturesBase` L256). The setup state (zones, the absorption candidate, swings) is still tracked in ETH, and the entry order is sent only in RTH, as in `_OF_01` L251.
- **Position:** flat or one. No scale-in, no reversal. Each class trades one side.
- **Re-entry:** `MaxEntriesPerSession` (int; 0 = unlimited) counts entries per Globex trading day (`tradingDayKey`). **Counter (rev 1.6):** the host's `TradesToday` (`_CustomSignal` L5543), the entries of the current `tradingDayKey` counted from the positions, including a trade that opens and closes inside one bar. It is the same source `RestingEntry` reads (item 6). Skip key `session entry limit`. Decided (§10 D9): Absorption 2, StackedImbl 2, POC 1, DeltaDiv 0 (unlimited).
- **Event blackout:** none in v1 (decided, §10 D10). These are root owner studies, and the stubs don't mention news.
- **Resting entries and how an old order is cancelled.** MultiCharts orders live one bar, so a resting limit or stop stays alive only while the strategy sends it again each bar. A resting order from an earlier setup is therefore cancelled by **not sending it again**.
  - The decision comes from the `_CustomSignal` wrapper `RestingEntry` (`_CustomSignal` L2982–3007), not from the four-argument `RestingEntryState.Step` (`_EntryGates` L58–63). The strategy creates one `m_resting = new RestingEntry(this)` in its constructor and calls **`m_resting.Step(anchor, windowOpen)`** (L2998–3006). The wrapper reads `StrategyInfo.MarketPosition` and `TradesToday` itself.
  - **Only the host sets `On`.** `RestingEntryState.Step` returns `Look` when `!On` (`_EntryGates` L26–27, L52), and nothing inside `Step` ever turns `On` on. The sandbox hosts set `m_resting.On = true` in the same statement in which they send the resting order (`_PS_10` L210: `m_resting.On = true; … m_le.Send(entry, m_restQty);`).
  1. **Anchor.** Each setup has an integer `anchor`:
     - §3: the Data1 bar number of the absorption bar (`Bars.CurrentBar − 1`, because the absorption is evaluated at `ago = 1`);
     - §4: creation bar `c` × 2 + arm id (arm id 0 = Arm A, 1 = Arm B);
     - §5: the POC anchor, defined below.
  2. **Every closed bar while flat**, the decision phase calls `step = m_resting.Step(anchor, windowOpen)` once, including on bars with `RecalcPending` (item 8). The in-position bars are handled by `exitBar()` (§2.2). It returns `Look` (nothing resting, the host may look for a setup), `InPosition`, `Done` or `Resend`.
  3. **`windowOpen`** is true only while **all** hold: sent bars since placement < the order's validity (§3.4, §4.3; sent bars, see item 8), the setup is still valid (zone not broken or expired, §5 conditions unchanged), and the entry cutoff has not arrived. `RecalcPending` is **not** part of `windowOpen` (item 8).
  4. **`Look` on a qualifying bar.** If the setup qualifies on this bar and `RecalcPending` is false, the strategy:
     - sends the order;
     - sets `m_resting.On = true`;
     - calls `exitPlan` (§2.6 item 5).

     Without `On = true` every later bar would return `Look` again and the order would never be resent. If the setup does not qualify, nothing is sent.
  5. **`Resend` on a later bar** means the order is still live: the strategy **sends the same order again** (same price and quantity) and calls `exitPlan` again, unless `RecalcPending` is true (item 8).
  6. **Fill.** `position != 0` returns `InPosition`, and a rise in `TradesToday` marks the fill (`_EntryGates` L58–63). Either way `On` becomes false and the order is never resent. `Filled && FillAnchor == anchor` then returns `Done` on any later bar of the same setup, so a stale setup cannot re-enter.
     - `TradesToday` restarts at 0 on each new trading day (`_CustomSignal` L5425–5428). If `SeenEntries` still held yesterday's count, today's rise would go unseen. So on the first closed bar of a new Globex trading day (`tradingDayKey(Bars.Time[0])` changed) the strategy sets `m_resting.Filled = false` and `m_resting.SeenEntries = 0`, as `_PS_10` L273 does (wrapper doc L2979–2980). It also sets `On = false`, because no D-10 resting order lives across a Globex day (§3, §4 and §5 all end their orders by then).
  7. **Expiry or invalidation** (`windowOpen` false → `Done`, which sets `On` false) → send nothing, call `exitDisarm()` so GX's built-in stop is not kept (`_CustomSignal` L7409), and log the key (`limit expired`, `zone broken`, `zone expired`, `entry window (flat-by)`).
     - **Who writes the key (rev 1.6).** The key for the end of a setup's own state (`zone broken`, `zone expired`; a day change or a roll ends a zone silently) is written by the **state phase** on the bar that ends it. The decision phase then sees `Done` and only calls `exitDisarm()`; it writes `limit expired` or `entry window (flat-by)` itself, and never writes a zone-end key a second time.
     - **A new setup never replaces a live resting order.** While `On` is true, a newly qualifying setup is dropped and counted with `noteSkip("order pending")`. After `Done` the next setup uses a new `anchor`.
     - `Done` for an expired order is **not** "the day is done": it ends that order only. The POC pair's once-per-day rule is its own state (§5.2 step 2), not `RestingEntry`.
  8. **`RecalcPending`: pause the resend, do not end the order.**
     - *Code.* `RecalcPending` (`_CustomSignal` L1910–1916; `_OrderFlow` L1287–1298) is true while **this pass may still be thrown away**: McBidAsk history is not decided and a recalc is still allowed, or a recalc has already been triggered. `McRecalcOnLoad` defaults to true (`_OrderFlow` L92), but `McSig` is set only when `FlowCfg.McBidAsk != Off` (`_CustomSignal` L2041, L2057), and `McBidAsk` defaults to Off (`_OrderFlow` L87). With the default configuration `RecalcPending` is therefore false for the whole run. It covers the start of a pass until the McBidAsk decision, which is at most one recalc per cache signature (`McRecalcMax` 1, `_OrderFlow` L94).
     - *Problem with ending.* If `!RecalcPending` were part of `windowOpen`, a pending bar would make `Step` return `Done` and clear `On` (`_EntryGates` L53). The order would be gone for good even when no recalc happens, and the setup with it.
     - *Decision.* **Pause.** On a bar with `RecalcPending` true the strategy still calls `Step` (so fills and positions are tracked) with the normal `windowOpen`, but does not send or resend the order, and leaves `On` as it is. The paused bar does not count toward the order's validity: validity counts **sent bars** (bars on which the order was actually sent).
     - *Justification.* If a recalc happens, StartCalc resets everything anyway (§2.2 step 7), so nothing is lost by pausing. If none happens, the next bar resends the order. The cost is that the order is not working for the bar after a paused bar. A paused bar can never have an order working in it either, because a new order is not sent while `RecalcPending` is true (§2.2).
  9. **POC anchor (§5).** `anchor = yyyymmdd of the Globex trading date of the current closed bar`:
     - `DateTime g = tradingDayKey(Bars.Time[0]);` (`_VolumeProfileFuturesBase` L374, which is `GlobexDate`, L273). `Bars.Time[0]` is the bar's close time.
     - `GlobexDate` converts the bar time to US Eastern and returns the calendar date, or the next calendar date when the Eastern time of day is at or after the Globex open 18:00 (`_CmeSessionClock` L178–182, L248–251; L60). So the 18:00–23:59 ET bars belong to the next day's date.
     - `anchor = g.Year * 10000 + g.Month * 100 + g.Day;` This is between 20000101 and 99991231 and fits an `int`.
     - One anchor per Globex trading day. On the next Globex day the anchor differs, so yesterday's `Filled` / `FillAnchor` cannot return `Done` for today even before the day-change reset of item 6 runs. Within one day a fill on this anchor returns `Done` for every later bar, which backs up the POC pair's own one-entry-per-day state (§5.2 step 2).
  10. **Market entries (§6, rev 1.6).** A market-next-bar entry has no resting order to resend, so it does not use `RestingEntry`. As a safety net the strategy calls `exitDisarm()` on the next closed bar when the position is still flat and was flat at the previous close (the entry did not fill, for example a rejected order in live trading). In a backtest the order always fills. When the trade opens and exits inside its fill bar, the position is flat at the next close too, but `exitBar()` has already processed the exit, so the call is a no-op.

### 2.9 Skip keys and log text

- Every host skip uses `logSkip(ETraceLevel.Info, "<key>", "<detail>")`. Errors use the Error-level overload.
- `<key>` is a fixed string from a closed set, with **no measured values**, so the per-day rate limit groups by key (L5507). Two fixed keys contain a digit (rev 1.6): the sizer's own `size 0 (<bind>)`, produced by `_PortSize.SkipReason` (`_PortMM` L793), where `<bind>` is one of the fixed bind names (Allocation, Risk, Adv, AdvWarmup, Invalid), and `profile stream not data1` (§2.2 step 3). The digit is part of the fixed text in both. All values go in the detail. The headless test (§7.1) checks that no other key contains a digit.
- `<detail>` always ends with ` risk$/ct(<x|NA>) rule(<input or rule name>=<value>)`. `NA` is used when no stop exists yet.
- **Rev 1.12 (PR #324): stop skip lines.** The `stop wrong side` lines use the stop form of `skipDetail` (`_POCPullbackLELX.Strategy.CS`), so they end with ` risk$/ct(<x|n/a: reason>) rule(..)`. The detail is `entry(<e>) <structural|widened>(<s>) not 1 tick <below|above> the entry`, followed by `risk$/ct` and `rule`. `risk$/ct` is |entry − stop| × BigPointValue at the rounded stop that failed. `riskCtText` prints `n/a: no entry price`, `n/a: no stop`, `n/a: stop on or across the entry` or `n/a: no big point value` when the value cannot be computed. The rule is `StopBufferTicks=<n>` (`StopAdrFrac=<v>` for POCPullback) for the structural stop, and `CostFloorTicks=<n>` for the widened stop. Every other D-10 skip line keeps ` risk$/ct(<x|NA>) rule(..)`.
- Prices in details print with the invariant culture. Analyst redacts them in reports; this is not a code concern.
- **Zero-tick bars (rev 1.7; decided by Ettienne 2026-12-14: *"Yes, use BarUpDown at Low"*).** A bar on the `BarUpDown` path whose up and down volume add to **less than or equal to** the bar total (rev 1.8: the code's test is ≤; a shortfall below the total means MultiCharts booked some volume as neither up nor down, the unchanged-price, "zero-tick" trades), is classified **`BarUpDown` at quality `Low`**, not `Unavailable`. Code: `_OrderFlow.FlowEngine.BarUpDownUsable` (`_OrderFlow.Function.CS` L494–504) and the `CloseBar` branch L427–433, commit `cdb28a5` (#206, on main through #211). The exact behaviour:
  - **When the path is reached.** Only when the bar was not built from ticks: a tick-stream bar with trades is `Quote` (High) or `TickRule` (Medium), and an empty tick-stream bar has delta 0 (L417–426). A Tick Count chart and IOG history without a 1-tick magnifier are `Unavailable` first (L408–416).
  - **Usable split.** `BarUpDownUsable(basis, volume, up, down)` is true when Build Volume On is Trade Volume, the bar total `Bars.Ticks[0]` is > 0 (not NaN), `Bars.UpTicks[0]` ≥ 0, `Bars.DownTicks[0]` ≥ 0, and up + down ≤ total (tolerance 1e-9 × max(1, total)). The host passes `Bars.Ticks[0]` as the total (`_CustomSignal` L2808–2812), because on intraday charts `Bars.Volume` is the up volume only.
  - **A usable bar** gets `Source = BarUpDown`, `Quality = Low`, `Buy = up`, `Sell = down`, `Volume = total`, no ladder, and `FootprintBar.Unbooked = max(0, total − up − down)`. Its delta is buy − sell over the **booked** volume only. The unbooked part counts for neither side. A `BarUpDown` bar is never used for imbalances, stacks or absorption.
  - **Not usable** (up + down **above** the total, meaning the volume basis is not the bar total, or a negative or NaN input): `Unavailable`. Any `CumDelta` whose reset period contains that bar is `Unavailable` (L523).
  - **Consequence.** A reset period with zero-tick bars keeps a `CumDelta` value. Its quality is `Low`, the worst tag of its bars. Before `cdb28a5` one such bar made the whole period `Unavailable`, so with `FlowSource = None` a CVD strategy never had a value. With the default `MinFlowQuality` (High for §3 / §4, Medium for §6 / §12) such values are still refused with `flow quality`, detail `src(BarUpDown) q(Low) …`, so A-3 and the first A-4 run are unchanged. With `MinFlowQuality = Low` (mechanics only) the CVD rules can now trade on minute history.
  - **Tests (existing, `tests/OrderFlowTests`):** T7 (6 + 6 < 13 is BarUpDown / Low with 1 unbooked; 7 + 6 > 10 is Unavailable), BU1 (the usable-split truth table), BU2, BU4 (a Globex day whose first bar has unbooked volume keeps `CumDelta` available, and the next reset period starts again).
  - No new skip key and no code change. This line records the decision in the spec.

| Key | When | Level | Detail (besides risk$/rule) |
|---|---|---|---|
| `warm-up` | a calibrator, Atr20d, the developing profile or the prior profile is not ready | Info | `calibrator(<name>) sessions(<k>/<need>)`, `prior profile(null|incomplete|partial)`, `developing profile(null)`, `atr20d(0)` or `atr14(0)` (§4.3, a live zone while ATR(14) is 0) |
| `flow quality` | the order-flow value is Unavailable, Developing or worse than `MinFlowQuality` | Info | `src(<source>) q(<FlowQuality>) min(<MinFlowQuality>)`. **Rev 1.6:** `<source>` is the source of the footprint actually read (BarUpDown under `FlowSource = None`, the value A-3 expects), not the input name. Optional suffixes: ` no ladder`, ` footprint(<ago>) null`, ` truncated`, ` developing`. The §6 CVD checks prefix the value that failed: `cvd(swing)`, `cvd(prev)` or `cvd(now)`. |
| `flow recalc pending` | `RecalcPending` | Info (noteSkip only) | none |
| ~~`no-cost-floor`~~ | **removed** (rev 1.9, #216): an unknown M-INSTR floor is no longer a skip. **Rev 1.10:** a symbol with no cost row in `InstrumentConfig.costs` (for example PLTR) writes one `Warning` at startup naming the symbol and that no cost floor applies, and keeps running with stops not widened. A symbol that has a cost row keeps the floor as before; if that floor is still unknown, `requireCostFloor(1)` writes one `Error` with `unknown-field:cost` and throws, so the run stops | — | — |
| `stop too wide` | widened stop beyond the strategy maximum | Info | `stopTicks(<n>) maxTicks(<n>)` |
| `stop wrong side` | **Rev 1.12:** the rounded structural stop, or the rounded widened stop, is not at least 1 tick beyond the planned entry (`stopOk`, §2.6 item 7). Before rev 1.12: structural stop not beyond the entry | Info | **Rev 1.12:** `entry(<e>) <structural\|widened>(<s>) not 1 tick <below\|above> the entry`, with `risk$/ct(<x\|n/a: reason>)` (see above). Before rev 1.12: `entry stop side` |
| `size 0 (<bind>)` | `proposeSize` returned 0. Written and counted by `proposeSize` itself (`logSkip`, L5899); the strategy adds nothing | Info (Error for `Invalid`) | the sizer's `SIZE Info: … skipped …` line. **Rev 1.6 (D12, #196):** it ends with ` risk$/ct(<0.00\|NA>)`, the dollar risk per contract on the widened distance (`NA` when no valid stop). The sized line is unchanged |
| `order pending` | a setup qualified while a resting entry is live (§2.8) | Info (noteSkip only) | none |
| `prior profile crosses roll` | `profileCrossesRoll(prior)` (§2.3b) | Info | `priorStart(<n>) bar(<n>)` |
| `entry window (flat-by)` | cutoff | Info (noteSkip) | as `_PS_10` L254 |
| `roll day` | `rollSkip()` | Info | base text |
| `session entry limit` | `MaxEntriesPerSession` reached | Info | `entries(<n>)` |
| `not RTH` | the setup passed **every** signal rule but completed outside RTH (§6.2 item 8: the signal rules are evaluated before the gates, so an ETH bar that fails a signal rule writes that rule's key instead) | Info | `time(<bar time>)` |
| `data series missing` | Data2 missing | Error | `logMissingData("Data2 daily")` (L5578) |
| `profile stream not data1` | `DevProfileDataStream != 1` while the Own RTH profile setup is required (§2.2 step 3) | Error once, then Info | `DevProfileDataStream(<n>) must be 1` |
| `limit expired` | a resting entry not filled within `EntryValidBars` | Info | `bars(<n>)` |

Strategy-specific keys are listed in §3–§6.

### 2.10 Startup configuration line

- On the first closed CalcBar, write one Info line: `CFG <ID> <class> side(<long|short>) tf(<resolution>) data2(<daily|missing>) data3(<name|none>) profile(<own-rth|default> src=<DevelopingSource> window=<OwnProfileWindow> ds=<DevProfileDataStream>) htfVwap(<off|data3|ignored stream n>) flow(<on|off> src=<FlowSource> minQ=<MinFlowQuality> reset=<CvdReset>) floor(<ticks>|unknown) sizer(<mode> alloc=<a> risk=<r> adv=<v> advDs=<n>) gx(target=<TargetR|level> control=<ExitControl>/<N>) <all strategy inputs as name=value>`.
- The INSTR line from `buildProfiles` is the auto-detected instrument (root, tick, bpv, cost, floor). `CFG` reports what the strategy applied on top of it.
- `<ID>` is `ABS`, `SIC`, `PPB` or `DDR`, plus `LE`/`SE`.
- **Rev 1.12 (PR #324):** `tickCfgFields()` adds ` tick(<t>) tickDp(<d>)` right after `tf(<resolution>)`, for the `orderTick()` tick (GX §4.14.7).
- Typed values print through `ToString()` on the typed enum. That is output only, never parsed.

### 2.11 Shared inputs (every strategy declares its own copy)

| Input | Type | Default | Units | Constraints | Behaviour |
|---|---|---|---|---|---|
| `SizingMode` | `ESizingMode` | `ThreeCap` | n/a | n/a | #159 mode (overview §7.8.1 item 8). |
| `AllocationPct` | double | `_PortSize.AllocationPctClassDefault` (0 = class default, 0.5 futures) | fraction of equity (0.5 = 50%) | 0 (class default) or 0 < x ≤ 1 | qA. Invalid: Warning, default used. |
| `RiskPct` | double | `_PortSize.RiskPctDefault` (0.01) | fraction of equity (0.01 = 1%) | 0 < x ≤ 1 | qR. |
| `MaxAdvPct` | double | `_PortSize.MaxAdvPctDefault` (0.2) | fraction of ADV20 (0.2 = 20%) | 0 < x ≤ 1 | qV. |
| `FixedContracts` | int | `_PortSize.FixedContractsDefault` | contracts | ≥ 1 | Mechanics mode only. |
| `AdvDataStream` | int | **2** | Data index | daily, not Data1 | The shared default is 0 = unset (`_OF_01` L190), so this spec **sets 2** because Data2 is the required daily stream (§2.3). Decided, §10 D11. |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 (negative = 0) | Owner 2026-11-22 value (`_OF_01` L94–101). |
| `MaxEntriesPerSession` | int | per strategy | entries | ≥ 0, 0 = unlimited | §2.8. |
| `TargetR` | double | per strategy | R | > 0 | GX single target in R (§2.7). |
| `ExitControl` | `EExitControl` | `None` | n/a | n/a | Control arm (§2.7). |
| `ControlExitBarsM1` / `M5` / `M15` / `H1` / `D1` | int | 30 / 12 / 8 / 6 / 5 | bars | ≤ 0 = off, not range-checked; GX treats ≤ 0 as no control exit (`_GenericExit` `ControlHit`, L1268–1273). A rev 1.6 exception to the out-of-range rule below | Owner-approved 2026-11-11 (GX spec L337–349). |

**Out-of-range inputs (rev 1.6).** The ranges in the §2.11, §3.6, §4.6, §5.5 and §6.5 tables are enforced at StartCalc. A value outside its range writes one `Error` line, `<ID> Error: input out of range - <input>(<value>) must be <range> (D-10 spec §<n>); no trades`, and the strategy then throws (`ArgumentException`), so the study stops before any bar. Nothing is clamped, replaced or defaulted. This includes `CalibSessions` < 5. Exceptions: `NoEntryMinutesBeforeFlat` is not checked (negative = 0, and `gxPastFlatCutoff` clamps it); `ControlExitBarsM1` / `M5` / `M15` / `H1` / `D1` are not range-checked either (≤ 0 = off; GX treats ≤ 0 as no control exit, `_GenericExit` L1268–1273); and the sizer inputs keep the shared sizer's own handling (`AllocationPct`: Warning, default used). It differs on purpose from the cost floor (§2.6 item 2), which depends on the data: a symbol with no cost row writes one startup `Warning` and keeps running with stops not widened (rev 1.10), while an unknown floor on a symbol that has a cost row ends as one `unknown-field:cost` Error plus an exception from `requireCostFloor(1)` (#216, rev 1.9; it was one Error plus `no-cost-floor` skips before): a bad input is a setup mistake, and a run that quietly trades nothing would be read as "0 entries" evidence.

The order-flow pairs (§3, §4, §6) also declare:

| Input | Type | Default | Units | Constraints | Behaviour |
|---|---|---|---|---|---|
| `FlowSource` | `EFlowTickSource` | `DataLoader` | n/a | n/a | Copied to `FlowTickSource` in StartCalc. `None` = BarUpDown only, with no tick requests. |
| `MinFlowQuality` | `_OrderFlow.FlowQuality` | per strategy | n/a | n/a | §2.4. |
| `CvdReset` | `_OrderFlow.ResetMode` | `Session` | n/a | n/a | Copied to `FlowCfg.ResetMode`. Read only by §6. |
| `CalibSessions` | int | 20 | RTH sessions | ≥ 5 | Calibrator window (§2.5). |

`TraceLevel` stays the base input. No input classes. `EVwapType Vwap1Type…Vwap3Type` and the other VP base inputs are inherited, not redeclared.

---

## 3. `_AbsorptionRevFuturesLELX` / `_AbsorptionRevFuturesSESX`: absorption reversal at a VP / VWAP zone

**Source.** Stub L10–21: Volume Profile Book 1 ch. 6.2. The stub says:
1. price enters a support or resistance zone defined by the volume profile and VWAP;
2. high volume, measured by volume percentile, comes in at the zone;
3. a limit entry is placed just above (LE) or below (SE) the absorption zone.

The stop goes beyond the absorption extreme, and the target is a reward factor of 1.5–3.

**Catalogue caution.** OF-04 (L1552–1563) grades absorption fades **B (−)**: "absorption sorted trades the wrong way at sweeps … expected result: it predicts continuation through the level". This study is still worth building as the owner's rule, but its acceptance is about mechanics, not edge (§7).

### 3.1 Data and timeframes
- **Data1:** 1-minute (stub: 1–30 min; scalping). Acceptance runs 1m.
- **Data2:** daily (sizer ADV20).
- **Data3:** optional 30m/60m, as a VWAP-slot-2 confluence level (§2.3).

### 3.2 Zone levels (LE: support; SE: resistance)
This strategy needs the **Own RTH profile setup of §2.2 step 3** (`DevelopingSource = Own`, `OwnProfileWindow = Rth`, set before `base.StartCalc()`). Without it `PriorRthProfile()` is null (L551–556) and the prior-profile levels below do not exist. Level sources are assembled on bar t; **a source that is unusable is left out**, and the nearest-level test runs on whatever remains. If none remains, the bar is skipped with `no zone level`.

| Level | Source |
|---|---|
| Prior RTH POC / VAH / VAL | `PriorRthProfile().poc/.vah/.val`, only when `priorProfileUsable()` passes (§2.3b: non-null, `pocComplete`, `!isPartial`, not spanning a roll). |
| Prior RTH HVN peaks | `PriorRthProfile().hvns[i].peak` (`Node` L83–91), under the same check. |
| Developing session VWAP | `CurrentVwap1` when `Vwap1Active` (§2.3b). Not `DevelopingExtra(1).vwap1`, which is 0 under Own profiles. |
| HTF VWAP (optional) | `CurrentVwap2` when `Vwap2Active` and `CurrentVwap2Stream == 3` (§2.3b). |

An unusable prior profile therefore costs the POC / VAH / VAL / HVN levels for that day, and VWAP levels remain. The reason is logged once per day as `warm-up` (or `prior profile crosses roll`) only when it leaves the level set empty.

### 3.3 Entry conditions (LE), on the close of Data1 bar t, evaluating the absorption bar at `ago = 1`
The absorption result is `Developing` until the next bar has closed (L553–555). Bar t is that next bar.

1. Flat; `MaxEntriesPerSession` not reached; not a roll day; no `RecalcPending`; floor known.
2. `FlowValue a = Absorption(1, _OrderFlow.Side.Sell, EdgeTicks, AbsorbVolMult, HoldTicks)`. Require all of:
   - `a.IsAvailable`
   - `!a.Developing`
   - `a.Value == 1`
   - `a.Quality <= MinFlowQuality`

   The engine's rule (L532–563): Σ Bid within `EdgeTicks` of the bar's trade low ≥ `AbsorbVolMult` × the mean level volume; close ≥ low + `HoldTicks`; and bar t did not trade below that low.
3. **High volume.** The total volume of bar `ago = 1` (`Bars.Ticks[1]`, the bar total, L138–141) is ≥ `Percentile(VolPctl)` of the `absVol` calibrator (a `SessionPercentile`, §2.5). It holds the total volume of closed **RTH** Data1 bars of the last `CalibSessions` **completed** sessions; the current session, including bar 1 itself, is not in it. Warm-up detail: `calibrator(absVol) sessions(<k>/<need>)`.
4. **At the zone.** Let ℓ be the level of L **nearest** to `Footprint(1).TradeLow` (rev 1.6). Require `|Footprint(1).TradeLow − ℓ| ≤ ZoneTicks × tick`; otherwise skip with `no zone level`. ℓ is logged.
5. **Entering from above.** `Bars.High[2] > ℓ`, for that same nearest ℓ (rev 1.6: a farther level that is also inside the zone is not tried). The bar before the absorption bar was above the level, so price came *into* support and did not start below it.
6. RTH, and `!gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)`.

**SE mirror.**
- `Side.Buy`, at the high.
- `Footprint(1).TradeHigh` near ℓ.
- `Bars.Low[2] < ℓ`.
- Volume rule unchanged.

### 3.4 Order, stop, target
- **Entry (LE):** buy limit at `zoneTop + 1 tick`, where `zoneTop = TradeLow + EdgeTicks × tick` (stub: "just above the absorption zone").
  - The order is sent on the qualifying bar (with `On = true`) and resent each later bar through `RestingEntry` (§2.8, `anchor` = the absorption bar number) for up to `EntryValidBars` bars. Then it is dropped (`limit expired`).
  - It is dropped early if a bar trades below the absorption low (`zone broken`).
  - **How the order ends.**
    - *Filled:* the strategy never resends it, and `Filled && FillAnchor == anchor` blocks a second order for the same absorption bar.
    - *Expired or broken:* the strategy sends nothing on the next bar, which cancels the order, and calls `exitDisarm()` (§2.8 item 6).
    - *A newer absorption bar while the order is live:* ignored, counted as `order pending`. The next absorption bar after `Done` gets a new `anchor`.
- **SE:** sell limit at `TradeHigh − EdgeTicks × tick − 1 tick`.
- **Structural stop:** LE `TradeLow − StopBufferTicks × tick`; SE `TradeHigh + StopBufferTicks × tick`. Then widened (§2.6).
- **Target:** `TargetR` × R from the planned entry, through GX. Sizing as in §2.6. The strategy sends only the entry order; `exitPlan` returns the widened stop and GX sends the stops and the target (§2.2 "GX call order").

### 3.5 Strategy-specific skip keys
- `no absorption`: counted with `noteSkip` only. It happens on most bars, so it is never written as a line.
- `volume below percentile`: `vol(<v>) pctl(<p>) need(<VolPctl>)`.
- `no zone level`: `nearest(<ℓ|none>) distTicks(<n>) zoneTicks(<ZoneTicks>)`.
- `not entering zone`.
- `zone broken`.
- `order pending` (§2.8; noteSkip only).
- `prior profile crosses roll` (§2.3b).

### 3.6 Inputs (in addition to §2.11)

| Input | Type | Default | Units | Constraints | Behaviour / rationale |
|---|---|---|---|---|---|
| `EdgeTicks` | int | 2 | ticks | ≥ 1 | Absorption edge band. Engine default (L538). |
| `AbsorbVolMult` | double | 2.0 | × mean level volume | ≥ 1 | Engine default. |
| `HoldTicks` | int | 1 | ticks | ≥ 0 | Close must hold this far off the extreme. Engine default. |
| `VolPctl` | double | 0.9 | percentile as a fraction, 0 to 1 (0.9 = 90th) | 0.5–0.999 | Stub "high volume … volume percentile". P90 ≈ catalogue OF-04 "volume z ≥ 2". Decided, §10 D7. |
| `ZoneTicks` | int | 4 | ticks | ≥ 0 | Distance from the extreme to a level. One ES point. Decided, §10 D7. |
| `EntryValidBars` | int | 3 | bars | ≥ 1 | Scalp. The limit dies quickly. Decided, §10 D7. |
| `StopBufferTicks` | int | 1 | ticks | ≥ 0 | Beyond the absorption extreme (stub). Same as the LELX DeltaDiv default (L239). |
| `TargetR` | double | 2.0 | R | > 0 | Middle of the stub's 1.5–3. Decided, §10 D5. |
| `MaxEntriesPerSession` | int | 2 | entries | ≥ 0 | Scalp, so more than one attempt. Decided, §10 D9. |
| `MinFlowQuality` | FlowQuality | `High` | n/a | n/a | The engine needs High anyway (L541). Decided, §10 D3. |
| `CalibSessions` | int | 20 | completed RTH sessions | ≥ 5 | §2.5. Decided, §10 D7. |

### 3.7 Lifecycle walkthrough (header §4 text, LE)
1. **Create.** Order flow switches on, GX orders and the buy-limit entry are created, and roll detection is set to the CME table.
2. **StartCalc.** The sizer registers its inputs. The profile engine is switched to the Own RTH profile. Data2 feeds only the sizer's ADV20. The base checks Build Volume On: on a future with Tick Count it writes an Error and stops the study. Otherwise it builds the instrument profile (tick, point value, cost floor) and starts the footprint engine.
3. **Each closed 1-minute bar.**
   - Once the volume calibrator holds 10 completed RTH sessions (half of the 20-session window), the bar's total volume is added to it **after** the bar has been judged.
   - Then, the strategy asks whether the **previous** bar was a bid-absorption bar at its low that this bar did not break, whether its volume was in the top 10 % of recent RTH bars, and whether its low sat within 4 ticks of yesterday's POC, VAH, VAL, an HVN or today's VWAP after price came down into it.
   - If all hold, it plans a buy limit just above the absorption band, a stop one tick under the absorption low (widened to the cost floor), and a 2 R target. It asks the sizer for a size and arms GX.
4. **Resting.** The limit is resent for up to 3 bars; a bar that is not resent cancels it. It is dropped at once if price breaks the absorption low. GX's armed stop is released when the order ends unfilled.
5. **In the trade.** GX holds the stop and the target. Nothing else moves, and the position is flat by the RTH flat-by time.
6. **Next session.** The entry counter resets. The calibrators keep their history. At a recalculation everything restarts from StartCalc (§2.2).

### 3.8 SESX
SESX is the exact mirror of §3.3–§3.7: ask absorption at the high, a resistance zone, a sell limit just below the band, and the stop above the absorption high. The header uses "high" wherever LE uses "low" (RB-45).

---

## 4. `_StackedImblContLELX` / `_StackedImblContSESX`: stacked-imbalance continuation (owner variant of OF-01)

**Source.** Stub L10–22: Volume Profile Book 1 ch. 6.3.
1. A stack of bid/ask imbalances across at least N levels creates a zone.
2. Price then either:
   - 2.1 moves away, returns and tests the zone. On a test bar that does not break the zone extreme and closes bullish, a **stop entry at the bar close** is placed; or
   - 2.2 keeps testing inside the zone without breaking the extreme. A **limit at the zone middle** is placed on the 2nd or 3rd test bar.

The stop goes beyond the zone extreme plus a buffer, and the target is a reward factor of 1.5–3.

### 4.1 Data
- **Data1:** 5-minute (stub: 1–30 min). 5m matches the OF-01 zone bar (catalogue L1514).
- **Data2:** daily.
- **Data3:** optional HTF VWAP (§2.3).
- Acceptance runs 5m.

### 4.2 Zone creation (LE), on the close of Data1 bar t
Call bar t the **creation bar** `c` when it creates a zone.

1. `StackedResult s = StackedImbalances(0, Ratio, minVol, MinStack)` (L2821). Require:
   - `s.Found`
   - `s.Quality <= MinFlowQuality`
   - at least one **buy** run (`run[3] > 0`; runs are `{lo, hi, count, side}`, L161).

   **The creation bar needs a buy run for LE.** A bar whose runs are all sell runs creates nothing for LE (it creates a zone for SE, which needs a sell run). The LE zone is the lowest buy run `[zLo, zHi]`.
2. `minVol` is **self-calibrated**: `Percentile(LevelVolPctl)` of the `levelVol` calibrator (a `SessionPercentile`, §2.5). It holds the non-zero Bid and Ask volume of every ladder row (from `Footprint(ago).Rows()` L191–197) of closed RTH bars of the last `CalibSessions` **completed** sessions. This is the catalogue "volume floor P70" (L1514). `_OF_01` hardcodes 10 as a placeholder (L166). The engine floors `minVol` at 1 (L578).
   - **Bar `c`'s own rows are not in the `minVol` used on bar `c`.** Neither are the rows of any earlier bar of the same session, because only completed sessions count (§2.5). Bar `c`'s rows are added after it has been evaluated and enter the percentile from the next session on.
   - Warm-up detail: `calibrator(levelVol) sessions(<k>/<need>)`.
3. **Zone life.** The zone lives at most `ZoneMaxBars` Data1 bars after `c` (`bars since c > ZoneMaxBars` → `zone expired`).
4. **One live zone, and when a new stack may replace it.** A zone is in one of two states:
   - **Fresh:** no bar after `c` has touched it (`Low ≤ zHi`), the away flag is not set, no inside bar has been counted, and no order has been placed on it.
   - **Active:** any of those has happened.

   A new qualifying stack **replaces a Fresh zone** (the old one is dropped silently and counted with `noteSkip("zone replaced")`). It does **not** replace an Active zone: the new stack is ignored and counted with `noteSkip("zone active")`. This protects a zone whose away or test state has started.
5. A zone ends when:
   - its entry **fills** (one entry per zone);
   - a bar trades below `zLo` (`zone broken`);
   - `ZoneMaxBars` passes (`zone expired`); or
   - the Globex day changes or `rollOn(1)` is true.

### 4.3 Entry arms (LE). Both are available; `EntryArm` selects them.

**Definitions, used by both arms.** All are evaluated on each closed bar `t > c`, in the order of the numbered steps below. `ATR_t = averageTrueRange(Bars, 14)` (`_CustomSignal` L6190: simple mean of 14 true ranges; returns 0 until 15 bars exist, which is `warm-up` with detail `atr14(0)`) computed **on bar t**.
- **Inside bar (LE):** the bar **overlaps** the zone: `Low[t] ≤ zHi` and `High[t] ≥ zLo`. With the break rule below (a bar with `Low[t] < zLo` kills the zone first) an inside bar that survives therefore has `zLo ≤ Low[t] ≤ zHi`. "Fully inside" is not required; the stub says "trade inside the zone" and "test the zone", and a wick into the zone is a test. Decided, §10 D8.
- **Away flag:** latched once and kept until the zone ends. It is set on the first bar j > c with **`ATR_j > 0`** and `High[j] ≥ zHi + AwayAtr × ATR_j`, using the ATR of **the bar that makes the excursion**, not the creation bar's. A later bar never re-evaluates it.
  - **Skip the away test while `ATR_j == 0`** (fewer than 15 bars of Data1). Otherwise the threshold is `zHi + 0`, and any bar with `High ≥ zHi` would latch the flag. Such a bar leaves the flag unchanged.
- **Consecutive inside count:** the number of **consecutive** inside bars. A bar that is not inside (`Low[t] > zHi`) resets it to 0. It only counts while the away flag is not set; once the flag is set the count is frozen and Arm B can no longer arm on this zone. Decided, §10 D8 (a cumulative count was the alternative and is not used).

**Per-bar order of evaluation on bar t (zone live, flat, no live resting order):**
1. **Break check.** `Low[t] < zLo` → zone broken. Stop here.
2. **Arm A test** (uses the away flag as it stood **before** bar t, so a bar cannot both go away and be its own test). Test bar: `Low[t] ≤ zHi`, `Low[t] ≥ zLo`, `Close[t] > Open[t]`. If the flag was set and all three hold → place the Arm A order. If the flag was set but the bar is not bullish, count `test bar not bullish` and keep waiting.
3. **Arm B count.** If the away flag is not set and bar t is inside: increment the consecutive inside count. When it equals `TestBarIndex` (2 or 3), place the Arm B order. A bar that is not inside resets the count to 0.
4. **Update the away flag** with bar t (only when `ATR_t > 0`, see above).

**Arm A, "return and test" (stub 2.1).**
- *Order:* a buy **stop** at `Close[t]` (stub: "a stop entry is placed at the bar close"). Rev 1.12: rounded with the `StopEntry` role, which leaves a bar close unchanged.
- *Validity:* up to `EntryValidBars` bars after placement, **and** no longer than the zone is live. If the zone ends first (break, expiry, new day, roll), the order is not resent.

**Arm B, "keeps testing" (stub 2.2).**
- *Order:* a buy **limit** at the raw zone middle `(zLo + zHi) / 2`, rounded with the `LimitEntry` role: `roundPx(EPriceRole.LimitEntry, BUY, (m_zLo + m_zHi) / 2)` (**rev 1.12**, PR #324).
- *Rounding (rev 1.12).* The `LimitEntry` role rounds the harder way (GX spec rev 1.4 §4.14.3): **LE rounds down** (toward `zLo`), **SE rounds up** (toward `zHi`). `zLo` and `zHi` are on the tick grid, so the middle is on a tick or exactly half a tick off (when the zone spans an odd number of ticks); only an odd-tick zone moves. Example, tick 0.25, zone 4999.00–4999.75: the middle 4999.375 becomes 4999.25 for LE (was 4999.50) and 4999.50 for SE (was 4999.25); an even-tick zone is unchanged. `midZone` is removed. This replaces the rev 1.6 half-tick rule below, under Ettienne's 2026-12-29 2:27 PM CT decision that entries round the harder way.
- *Half-tick rounding (rev 1.6, superseded in rev 1.12).* `zLo` and `zHi` are on the tick grid, so the middle is on a tick or exactly half a tick off (when the zone spans an odd number of ticks). A half tick rounds toward the side price arrives from, so SE is the exact mirror of LE: **LE rounds up** (toward `zHi`), **SE rounds down** (toward `zLo`). Rounding both sides away from zero is not a mirror.
- *Validity:* the same rule as Arm A: `min(EntryValidBars, remaining zone life)`.

**Which limit governs validity.** Two limits apply to every order, and the shorter one wins:
- `ZoneMaxBars` (36) ends the **zone**, and with it any order on the zone;
- `EntryValidBars` (3) ends the **order** itself.

An order that expires unfilled leaves the zone Active. Each arm may place **at most one order per zone**, so Arm B's expired order does not re-arm Arm B. Arm A may still arm later if its conditions are met. At most one order is resting at a time (§2.8 item 7). Under `EntryArm = Both` the arms are evaluated in the numbered order and the first to place an order wins the bar.

**Both arms:**
- RTH only.
- Entry cutoff.
- One entry per zone: a fill ends the zone (§4.2 item 5), so a zone that has an entry cannot be traded again.
- `MaxEntriesPerSession`.
- The order is sent on the qualifying bar (with `On = true`) and resent each later bar through `RestingEntry` (§2.8, `anchor` = creation bar `c` × 2 + arm id); a bar that does not resend it cancels it, and `exitDisarm()` is called when it ends unfilled.

**SE mirror.**
- Sell runs, and the **highest** sell run `[zLo, zHi]`.
- *Inside bar:* `High[t] ≥ zLo` and `Low[t] ≤ zHi`; with the break rule, `zLo ≤ High[t] ≤ zHi`.
- *Away flag:* `Low[j] ≤ zLo − AwayAtr × ATR_j`.
- *Test:* `High[t] ≥ zLo`, `High[t] ≤ zHi`, bearish close. Then a sell stop at `Close[t]`.
- Arm B: the limit at the raw zone middle, rounded **up** with the `LimitEntry` role (rev 1.12; see Arm B above). Before rev 1.12: a half tick rounded **down**.
- Broken: a trade above `zHi`.

### 4.4 Stop, target
- **Structural stop:** LE `zLo − StopBufferTicks × tick`; SE `zHi + StopBufferTicks × tick` (stub: "zone low … + a buffer"). Then widened (§2.6).
- **Target:** `TargetR` R through GX (decided, §10 D5). HVN/VAH structural targets are opt-in only and not in v1 for this pair (decided, §10 D8).

### 4.5 Strategy-specific skip keys
- `no stack` (noteSkip only).
- `zone broken`.
- `zone expired`.
- `no away move` (`EntryArm = ReturnTest` only, rev 1.6): a bar with the test geometry (§4.3 Arm A) before the away flag is set. With `Both` or `InsideTest` that bar is an Arm B inside bar, so the key is not written.
- `test bar not bullish` / `test bar not bearish`.
- `warm-up` with detail `atr14(0)` (rev 1.6): written by the zone state phase while a zone is live and ATR(14) is 0 (§4.3).
- **Removed in rev 1.6:** `zone already has entry`. A fill ends the zone (§4.2 item 5), so no later setup can see a zone that has an entry and the key can never fire. The rule "one entry per zone" stays, as that invariant.
- `order pending` (§2.8; noteSkip only), `zone replaced` and `zone active` (noteSkip only, §4.2 item 4).

### 4.6 Inputs (in addition to §2.11)

| Input | Type | Default | Units | Constraints | Behaviour / rationale |
|---|---|---|---|---|---|
| `Ratio` | double | 3.0 | × diagonal | ≥ 3 (engine floor, L577) | Dale and the catalogue use 300 %. |
| `MinStack` | int | 3 | levels | ≥ 3 (engine floor, L606) | Stub: "at least a specific number of levels". |
| `LevelVolPctl` | double | 0.7 | percentile as a fraction, 0 to 1 (0.7 = 70th) | 0–0.99 | Catalogue P70 (L1514). |
| `EntryArm` | `EStackArm` (new nested enum `{ Both = 0, ReturnTest = 1, InsideTest = 2 }`) | `Both` | n/a | n/a | Stub 2.1 / 2.2. |
| `AwayAtr` | double | 1.0 | × ATR(14) Data1, ATR of the excursion bar | > 0 | Catalogue OF-01 "moves ≥ 1 ATR5 away". |
| `TestBarIndex` | int | 2 | n-th consecutive inside bar | 2 or 3 | Stub "second/third bar". Consecutive count, §4.3. |
| `ZoneMaxBars` | int | 36 | bars | ≥ 1 | Zone life, 3 h on 5m. Keller's "a stack from 3 hours ago is stale" (06-of-01 spec). Ends the zone and any order on it. Decided, §10 D8. |
| `EntryValidBars` | int | 3 | bars | ≥ 1 | Order life for the stop (Arm A) and the limit (Arm B), capped by the remaining zone life (§4.3). |
| `StopBufferTicks` | int | 2 | ticks | ≥ 0 | Stub "+ a buffer". Decided, §10 D8. |
| `TargetR` | double | 2.0 | R | > 0 | Decided, §10 D5. |
| `MaxEntriesPerSession` | int | 2 | entries | ≥ 0 | Decided, §10 D9. |
| `MinFlowQuality` | FlowQuality | `High` | n/a | n/a | §2.4. Decided, §10 D3. |

### 4.7 Lifecycle walkthrough (LE)
1. **On each closed 5-minute bar,** the footprint engine reports any runs of three or more buy imbalances at 300 %, where each level's volume is above the 70th percentile of recent ladder volume. The lowest such run becomes the zone.
2. **Arm A.** If price rallies at least one ATR (measured on the bar of the rally) above the zone, and a *later* bar dips back into it, closes up and does not break the zone low, the strategy places a buy stop at that bar's close.
3. **Arm B.** If price never leaves and instead keeps touching the zone, then on the second **consecutive** bar that touches it without breaking the zone low it places a buy limit at the zone middle. A bar that does not touch the zone resets the count.
4. **Stop and size.** The stop is two ticks under the zone low, widened to the cost floor if it is closer. Size comes from the three-cap sizer, and GX holds the stop and a 2 R target.
5. **Orders.** An order lives for 3 bars or until the zone ends, whichever is first. A bar that does not resend it cancels it, and GX's armed stop is released.
6. **Zone end.** A fill, a break of the zone low, 36 bars, a new day or a roll ends the zone. A new stack replaces the zone only while it is still untouched.

---

## 5. `_POCPullbackLELX` / `_POCPullbackSESX`: first test of the prior-day POC (owner variant of DV-01)

**Source.** Stub L10–26 (YouTube `uDvT4uDWgB4`, the same as catalogue DV-01 L3828).
1. The daily profile is fully formed.
2. The next day, price moves away and builds an HVN above (LE) or below (SE) the prior POC.
3. Price pulls back to the prior POC.
4. The trade is taken on the first touch, and only the first test is traded.

The exit has take profit equal to stop loss, and TP/SL must be no more than 10–20 % of the average daily range.

**No order flow** (`OrderFlowEnabled` stays false), so this pair is testable on all of 2024 1-minute history.

### 5.1 Data
- **Data1:** 10-minute (stub). 1m–15m is allowed.
- **Data2:** daily (ADV20 for the sizer, and Atr20d).
- **Data3:** none.
- **Profile:** the Own RTH profile setup of §2.2 step 3 (`DevelopingSource = Own`, `OwnProfileWindow = Rth`, set before `base.StartCalc()`, `PriorRthProfile()` L551–556 and `RthProfile()` L526–530).
  - With `OwnProfileWindow = Rth` and `DevProfileDataStream = 1`, the Own engine folds in **only RTH bars** of Data1. `RthProfile()` is the checked accessor for today's developing profile.
  - **Caveat 1, empty before 09:30.** After the 18:00 Globex reset the Own window is empty until the first RTH bar. `RthProfile()` is null then, so §5 skips with `warm-up` (`developing profile(null)`). Entries are RTH-only, so this costs nothing.
  - **Caveat 2, partial windows.** `PriorRthProfile()` does not drop `isPartial` windows (`_VolumeProfileFuturesBase` L551–556; `migrationProfiles` drops them at L544, but this accessor does not). **Decision:** a partial prior window is skipped (`warm-up`, `prior profile(partial)`), per `priorProfileUsable()` (§2.3b). On a 2024 run that is only the first session after the start of history.
  - The same helper rejects a prior profile that spans a roll.
- The stub says "VP over daily sessions (span = 138 bars for full futures day)". The profile is the prior **RTH** profile (decided, §10 D6), which matches DV-01 sandbox L15 and `PriorRthProfile`.

### 5.2 Entry conditions (LE), evaluated on each closed Data1 bar of the current RTH session

The bars are evaluated with:
- `P = PriorRthProfile().poc`
- `D = RthProfile().poc`, today's developing RTH POC
- `A = DailyContext.Atr20d`

**This is a proxy for the stub and DV-01, not a copy of them.**
- *What they say.* The stub (L10–26) and the DV-01 sandbox (L196–198) describe an **HVN built above the prior POC**, and an **away move of one 5-bar ATR**: DV-01 sets `m_away` when `|Close − priorPOC| ≥ atrBlocks(5, 14)`. (`atrBlocks` is a sandbox-local helper, `_DV_01` L210. It is not in any production base.)
- *What this spec uses.* Today's **developing POC** `D` stands in for "an HVN built above", and an offset of `AwayAdrFrac × Atr20d` (0.15 × the 20-day daily ATR) stands in for "the move away".
- *Why.*
  1. The POC is the heaviest node of the profile by definition, it is exact on closed bars, and it needs no node detection, which is unstable early in the session when the histogram has few rows.
  2. Using the stub's own ADR scale for the away offset keeps the three scales (away, stop, band) on one source, `Atr20d`. It avoids a second multi-bar ATR source that production bases do not have.
- *Consequence.* The volume centre moves more slowly than price, so this rule usually arms later than DV-01, and it can skip a day where price moved away and snapped back with no volume built. It is a deliberate approximation. **Accepted for v1 and labelled as a proxy (decided, §10 D6).** The DV-01 form (an `RthProfile().hvns` node above `P` plus a one-ATR price excursion) is not used.

1. **Formed.** All of: `priorProfileUsable()` (§2.3b: non-null, `pocComplete`, `!isPartial`, no roll), `RthProfile()` non-null, and `A` > 0. Otherwise `warm-up` (or `prior profile crosses roll`).
2. **First test not yet used.** Since today's RTH open, no closed bar has had `Low ≤ P` (LE). If one did before the arm (step 3) was met, the day is done (`touched before arm`, rev 1.6). Later bars of a finished day write nothing.
3. **Away and volume built above.** `D ≥ P + AwayAdrFrac × A`, and `Session.rthLow > P`. Today's volume centre has built above the prior POC and price hasn't touched it yet.
4. **Order.** Once 1–3 hold, place a buy **limit at P** (`FrontRunTicks` above P; default 0), through `RestingEntry` (§2.8, `anchor` = the POC anchor, item 9 there). It is resent each bar until it fills, the cutoff arrives, or step 2 fails (a bar with `Low ≤ P` after which the strategy is still flat means the touch happened without a fill, and that counts as `first test used`; both keys end the day). When it ends unfilled, nothing is sent on the next bar, which cancels it, and `exitDisarm()` is called. The fill *is* the first touch.
5. One entry per day (`MaxEntriesPerSession = 1`, the stub's "first test only").

**SE mirror.**
- `D ≤ P − AwayAdrFrac × A`.
- `Session.rthHigh < P`.
- A sell limit at P (`FrontRunTicks` below).
- First test used = `High ≥ P`.

### 5.3 Stop, target, band
- **Structural stop:** LE `P − StopAdrFrac × A`; SE `P + StopAdrFrac × A`, rounded away from the entry to a whole tick. Then widened (§2.6). **Rev 1.12 (PR #324):** `pocStructuralStop(buy, poc, stopAdrFrac, atr20d)` returns the raw level, and the host rounds it away from the entry with `TickGrid` (`roundPx(EPriceRole.Stop, BUY, ..)`), replacing the helper's local floor / ceiling. The rounded values are unchanged.
- **Band check (stub "≤ 10–20 % of ADR").** The distance is measured from the planned entry (the limit price, `P ± FrontRunTicks`) to the widened stop, the same R as §2.6 item 6 and GX (rev 1.6; with the default `FrontRunTicks` 0 it is the distance from P). If the widened distance is greater than `MaxStopAdrFrac × A`, skip with `stop too wide` (detail `stopTicks maxTicks atr20d`). On ES the 14-tick floor is 3.5 pt, below 0.20 × a typical 2024 Atr20d. It may bind on MES (20 ticks) and MNQ (35 ticks) on quiet days, and the acceptance runs report how often (§7).
- **Target:** `TargetR = 1.0` (stub: "same take profit as stop-loss"). The target is measured from the widened R, because GX plans R from its widened stop.

### 5.4 Strategy-specific skip keys
- `first test used`: the limit rested and price touched P without a fill (step 4).
- `no away move`: `dTicks(<(D−P)/tick>) needTicks(<n>)`.
- `touched before arm`: price touched P before step 3 was met (step 2).
- `prior profile crosses roll` (§2.3b).
- `order pending` (§2.8; noteSkip only).

### 5.5 Inputs (in addition to §2.11; no order-flow inputs)

| Input | Type | Default | Units | Constraints | Behaviour / rationale |
|---|---|---|---|---|---|
| `AwayAdrFrac` | double | 0.15 | × Atr20d | > 0 | How far today's developing POC must sit beyond the prior POC. A **proxy** for the stub's "HVN above + one 5-bar ATR away" (§5.2). It reuses the stub's ADR scale. Decided, §10 D6. |
| `StopAdrFrac` | double | 0.15 | × Atr20d | 0.10–0.20 | Middle of the stub's 10–20 %. DV-01 sandbox uses the same value (L15). Decided, §10 D6. |
| `MaxStopAdrFrac` | double | 0.20 | × Atr20d | ≥ `StopAdrFrac` | Stub upper bound. Skip if the floor pushes the stop beyond it. Decided, §10 D6. |
| `FrontRunTicks` | int | 0 | ticks | ≥ 0 | 0 = limit exactly at the POC (stub "when price hits POC"). Decided, §10 D6. |
| `TargetR` | double | 1.0 | R | > 0 | Stub: TP = SL. Decided, §10 D5. |
| `MaxEntriesPerSession` | int | 1 | entries | 0–1 | Stub "first test only". Decided, §10 D9. |

### 5.6 Lifecycle walkthrough (LE)
1. **After each completed RTH session,** the Own RTH profile engine has yesterday's profile and its POC. A partial or roll-crossing prior profile is skipped.
2. **During today's RTH session,** the strategy watches the developing profile.
   - If today's POC (a proxy for "an HVN built above") has built at least 0.15 daily ATRs above yesterday's POC and price hasn't come back down to it yet, it places a buy limit at yesterday's POC.
   - The stop is 0.15 daily ATRs below, widened to the cost floor if needed. The trade is skipped if the stop would be wider than 0.20 daily ATRs.
   - The target is the same distance above.
3. **One touch.** If price touches the POC before the setup is complete, the day is done.
4. **Exit.** GX handles the stop and target and is flat by the RTH flat-by.

---

## 6. `_DeltaDivRevFuturesSESX`: bearish delta-divergence reversal (mirror of the existing LELX)

**Source.** Stub L10–21: Volume Profile Book 1 ch. 6.1. Price stalls at a local high while cumulative delta gains bearish momentum. The stop goes above the local high, and the target is a reward factor of 1.5–3 (HVN/VAH exits "TBD").

**Mirror of `_DeltaDivRevFuturesLELX`.** The pivot, stall and divergence rules mirror LELX L442–592 one for one. Three things were listed as differences for the standing rules; sizing (b) is no longer one of them (status update 2026-12-15):
- (a) delta comes from the T-OF1 host, not a Data2 delta chart (decided, §10 D4);
- (b) size comes from the #159 sizer. LELX is on the same sizer now (`proposeSize`, #159 ThreeCap); the old `riskBasedPositionSize` + `capByNotional` path is gone from LELX, so sizing is no longer a difference (status update 2026-12-15);
- (c) the exit is embedded GX with the floor, not raw stop/limit orders.

### 6.1 Data
- **Data1:** 1-minute (stub: 1–30 min). Acceptance runs 1m.
- **Data2:** daily.
- **Data3:** optional HTF VWAP. LELX's `ConfluenceDataStream2/3` targets are not used.
- **CVD reset:** `CvdReset = Session` (the Globex session; T-OF §A.2 item 4). `Rth` is selectable. The exact meaning of "same period" is in §6.2 item 4.
- **Profile:** only when `TargetMode == Structural`, the Own RTH profile setup of §2.2 step 3 applies (§6.3). The `RMultiple` default reads no profile.

### 6.2 Pivot and divergence (SE), on the close of Data1 bar t
Let `k = PivotStrength`.

1. **Swing high confirmed at `ago = k`.** `High[k]` is ≥ every `High[i]` for `i` in 0…2k. This mirrors LELX L452–467. A duplicate or out-of-order swing is ignored, as in L469–479.
2. **Chain.** The first swing only arms the chain (LELX L481–487). A divergence needs a previous swing `(prevBar, prevHigh)`.
3. **Stall or higher high.** `High[k] ≥ prevHigh − EqualHighTicks × tick`. A clearly lower high is not a reversal setup (mirror of L525–531).
4. **Same CVD period.** The comparison is never across a CVD reset (RB-41's rule). The period of a bar is its `Footprint(ago).ResetKey`, a non-nullable `DateTime` stamped when the bar closes (`_CustomSignal` L2679–2686; `_OrderFlow` L136, L171):
   - `CvdReset = Session`: the key is the Globex date of the bar (`flowSessionKey`), so every bar of one Globex date shares it. This is the same test as `LelxRules.sameGlobexSession` (L128–131).
   - `CvdReset = Rth` (L2680): the key is the Globex date for **RTH** bars and the Globex date **plus one tick** for every other bar. So an RTH swing never compares with an ETH swing, and the pre-RTH and post-RTH ETH bars of one Globex date share one period.
   - **Precise rule.** The swing at `ago = k` and the previous swing at `ago = prevAgo` are in the same period if and only if `Footprint(k) != null`, `Footprint(prevAgo) != null` and `Footprint(k).ResetKey == Footprint(prevAgo).ResetKey` (a `DateTime` equality).
   - **A missing footprint** (`Footprint(ago)` returns null, for example the bar has left the retained ring, or the stored footprint's bar number does not match, `_CustomSignal` L2789–2794) is not a reset: skip with `flow quality`, detail `footprint(<ago>) null`. **Unequal keys** skip with `cvd across reset`.
   - `CumDelta` itself sums back only to the reset (`_OrderFlow` L514–531 at `19a9970`), is Unavailable when any bar of the period has no usable split (L523), and reports `Truncated` when the ring dropped bars of the same key (L529), so item 5's `IsAvailable` and `!Truncated` checks also cover a period longer than the ring. **Rev 1.7:** since `cdb28a5` (#206) a zero-tick shortfall (up + down below the bar total) is still a usable split, `BarUpDown` / `Low` (§2.9). Only up + down above the total, a Tick Count basis or IOG history without a magnifier leaves a bar unusable.
5. **CVD.** Read `c_s = CumDelta(k)`, `c_p = CumDelta(prevAgo)` and `c_0 = CumDelta(0)`. Each must be `IsAvailable`, `!Truncated` (L64–66), not `Developing`, and `Quality ≤ MinFlowQuality`. Otherwise skip with `flow quality`; the detail names the failing value as `cvd(swing)`, `cvd(prev)` or `cvd(now)` and adds ` truncated` or ` developing` when set (rev 1.6, §2.9).
   - **Bearish divergence:** `c_s ≤ c_p − MinDeltaFall`. Higher price, lower CVD.
   - **Momentum:** `c_0 < c_s`. CVD is still falling after the swing, mirroring L566–571.
   - `MinDeltaFall` is **self-calibrated**: `DeltaFallMult × Percentile(0.5)` of the `absDelta` calibrator (a `SessionPercentile`, §2.5), which holds `|BarDelta(0).Value|` of closed RTH bars with `Quality ≤ MinFlowQuality` over the last `CalibSessions` **completed** sessions. Warm-up detail: `calibrator(absDelta) sessions(<k>/<need>)`. This replaces LELX's fixed `MinDeltaRise = 0` contracts, which doesn't scale across ES / MES / NQ / MNQ.
6. **No chase.** `Close[0] ≤ High[k]` and `High[k] − Close[0] ≤ MaxEntryDistanceTicks × tick` (mirror of L573–584).
7. **Bearish close** when `RequireBearishClose` is on: `Close[0] < Open[0]` (mirror of L585–589).
8. Flat; RTH; cutoff; `MaxEntriesPerSession`; not a roll day; no `RecalcPending` (§2.2). **Evaluation order (rev 1.6):** items 3–7 (the signal) are evaluated first and these gates after them. An ETH swing therefore writes its signal skip (for example `flow quality`), and `not RTH` appears only when the setup passed every signal rule. The order decides which key is written, never whether a trade is taken. The swing state (item 1–3) advances in the state phase on every closed bar and is rebuilt from StartCalc at a recalculation, so a replayed bar cannot register a swing twice.

The swing is remembered whether or not it traded (mirror of L511).

### 6.3 Order, stop, target
- **Entry:** sell short market next bar (LELX uses `MarketNextBar`, created at L275 at `19a9970`). The planned entry is `Close[0]`. A market order fills on the next bar, so there is no resting order to cancel (the unfilled safety net is §2.8 item 10). `exitPlan` is called on the signal bar as in §2.6 item 5.
- **Structural stop:** `High[k] + StopBufferTicks × tick` (header text of the stub, L20, is corrected to "above", §2.1). Then widened (§2.6). The strategy sends no stop of its own; GX does (§2.2 "GX call order").
- **Target.** `TargetMode` input, `EDdrTarget { RMultiple = 0, Structural = 1 }`:
  - `RMultiple` (**default**, decided §10 D5 / D8): GX single target at `TargetR` R.
  - `Structural`: the nearest level **below** the entry whose distance is ≥ `TargetR` × R. Sources: `PriorRthProfile()` POC, VAL and HVN peaks (only when `priorProfileUsable()` passes, §2.3b), and today's `RthProfile()` POC and VAL (null → omitted). This mode needs the **Own RTH profile setup of §2.2 step 3**; without it there is no prior-profile source and the mode would never find a target. An unusable source is left out of the candidate set. GX `FinalTargetUnit = Points`. **Unit (rev 1.12, corrected):** on the embedded GX path, GX measures `Points` from the **planned entry**, the same anchor the level is chosen against (`Close[0]`). The engine sets `FinalLevel = PlanTrigger(.., plannedEntry, ..)`, which is `TriggerLevel(longSide, plannedEntry, d, tick)` (`_GenericExit.Strategy.CS`), and the embedded path passes the planned entry that `exitPlan` stored (`m_gxPlanEntry`, `_CustomSignal.Strategy.CS`). The standalone `_GenericExit` wrapper is different: when it has no valid plan it falls back to the fill (`pe = fill`, `_GenericExit.Strategy.CS:2220–2225`). The D-10 hosts use the embedded path. So the target sits on the chosen level (rounded away from the entry with the `Target` role, rev 1.12), whatever the fill. Rev 1.6 said GX measures `Points` from the **fill**, so that on a next-bar open gap of g points the target sits g points off the chosen level; that was stale, and so was its acceptance of the gap offset ("as in `_PS_10` L230–232: the mode is opt-in (D8) and gaps inside RTH 1-minute bars are rare"). No GX absolute-price target is needed for the level to be honoured. If none qualifies, skip with `no target clears hurdle`. This is the SESX counterpart of LELX's `trySelectTarget` hurdle (L688–700), simplified to the profiles the base already exposes. It answers the stub's "HVN/VAH exits" TBD, but stays opt-in (decided, §10 D8).

### 6.4 Strategy-specific skip keys
- `higher low not stall` → SE `lower high not stall`.
- `cvd across reset`.
- `no divergence`: `cS cP need(<MinDeltaFall>)`.
- `cvd not falling`.
- `chase`.
- `close not bearish`.
- `no target clears hurdle`.

Each is written once per reason per day. The per-swing Debug traces mirror LELX's.

### 6.5 Inputs (in addition to §2.11)

| Input | Type | Default | Units | Constraints | Behaviour / rationale |
|---|---|---|---|---|---|
| `PivotStrength` | int | 3 | bars | ≥ 1 | Same as LELX (L235). |
| `EqualHighTicks` | int | 1 | ticks | ≥ 0 | Mirror of `EqualLowTicks` (L236). |
| `DeltaFallMult` | double | 1.0 | × median \|bar delta\| | ≥ 0 | Self-calibrated threshold. Decided, §10 D3. |
| `MaxEntryDistanceTicks` | int | 8 | ticks | ≥ 1 | Same as LELX (L238). |
| `StopBufferTicks` | int | 1 | ticks | ≥ 0 | Same as LELX (L239). |
| `RequireBearishClose` | bool | true | n/a | n/a | Mirror of `RequireBullishClose` (L240). |
| `TargetMode` | `EDdrTarget` | `RMultiple` | n/a | n/a | §6.3. `Structural` also switches on the Own RTH profile setup (§2.2 step 3). |
| `TargetR` | double | 2.0 | R | > 0 | Same as LELX `ProfitFactor` (L234). Decided, §10 D5. |
| `MaxEntriesPerSession` | int | 0 | entries | ≥ 0 | 0 = unlimited. LELX default `OneTradePerGlobexDay = false` (L243). Decided, §10 D9. |
| `MinFlowQuality` | FlowQuality | `Medium` | n/a | n/a | TickRule or better. BarUpDown only when set to `Low` for research. Decided, §10 D3. |
| `CvdReset` | ResetMode | `Session` | n/a | n/a | §6.1. |
| `CalibSessions` | int | 20 | completed RTH sessions | ≥ 5 | §2.5. |

LELX's `AllowOutsideRth`, `AllowAsia`, `FlatMinutesBeforeClose`, `TargetScanCount`, `ProfileLookback`, `HvnStrengthFloor` and `TargetAtTouch` are **not** carried over:
- RTH-only entries and GX `FlatBy` replace the first three.
- `TargetMode = Structural` replaces the target-scan set.

### 6.6 Lifecycle walkthrough
1. **On each closed 1-minute bar,** the strategy checks whether the bar three bars back is a swing high.
2. **When it is,** the strategy compares the swing with the previous swing high in the same CVD period. The new high must be equal or higher, CVD at the new high must be lower than at the old one by at least one typical bar's delta, and CVD must still be falling now. Price must not have dropped more than 8 ticks from the high, and the bar must close down.
3. **Entry.** It sells short at the next bar's open. The stop is one tick above the swing high, widened to the cost floor, and the target is 2 R.
4. **Next swing.** Whatever happens, the new swing becomes the reference for the next one.

---

## 7. Tests and acceptance

### 7.1 Headless (Coder; CI suites)
1. **`tests/OrderFlowTests`.** `SessionPercentile` (§2.5).
   - **Marker placement is mandatory.** The class goes **inside the `// <order-flow>` … `// </order-flow>` region of `_OrderFlow.Function.CS`** (L30–1310). `tests/OrderFlowTests/gen.sh` (L7) extracts only that region, and so does `tests/VpHelperTests/gen.sh` (L12). A class outside the markers compiles in MultiCharts but is invisible to the tests.
   - Cases:
     - nearest-rank on a known list;
     - NaN before `Ready` (fewer than `ceil(sessions / 2)` completed sessions);
     - the window is in sessions: with 100 values per session and `sessions = 20`, the oldest completed session is dropped after the 21st session roll, and not before;
     - the current session is excluded: a value added now does not move `Percentile` until the next session roll;
     - sorted-copy caching: `Percentile` is stable between rolls;
     - `Clear` resets everything.
2. **Pure rule helpers.**
   - The shared pure rules of each pair live as `public static` **methods** inside a `// <rb-pure>` … `// </rb-pure>` region in the pair's LE file (`_AbsorptionRevFuturesLELX`, `_StackedImblContLELX`, `_POCPullbackLELX`), and in `_DeltaDivRevFuturesSESX` for the SE-only rules. They take a `buy` / side flag so the SE class reuses them, and they use no MultiCharts types. This is the existing convention (`_DeltaDivRevFuturesLELX` L131–172 at `19a9970`), where the region holds **static helpers only** and `gen.sh` wraps them in a class.
   - Add one `emit` line per file to `tests/RootStrategyTests/gen.sh`: `emit AbsRules _AbsorptionRevFuturesLELX.Strategy.CS`, `emit SicRules _StackedImblContLELX.Strategy.CS`, `emit PpbRules _POCPullbackLELX.Strategy.CS`, `emit DdrSeRules _DeltaDivRevFuturesSESX.Strategy.CS`. Without the markers the regions extract as empty.
   - **No new file.**
   - Cases, each with its exact mirror for the other side:
     - the zone-distance and entering-from-above checks (§3.3 items 4–5);
     - the stack-zone selection (buy run required for LE), the Fresh / Active replacement rule, the away flag with a per-bar ATR, the consecutive inside count and its reset, Arm A / Arm B timing, validity `min(EntryValidBars, remaining zone life)`, and the mid-zone tick rounding (§4.2–4.3);
     - the prior-profile usability helper: null, incomplete, partial, and a roll bar after `startBar` through `profileCrossesRoll` (§2.3b);
     - the POC armed / first-test-used / band logic (§5.2–5.3);
     - the bearish divergence, chase and momentum checks, and the same-period rule for equal keys, unequal keys and a null footprint (§6.2);
     - `RestingEntry` sequencing (§2.8): `Look` → send and `On = true` → `Resend`; a fill; expiry → `Done`; a new `anchor` after `Done`; a `RecalcPending` pause that keeps `On` and does not count as a sent bar; the POC anchor across the 18:00 ET boundary;
     - floor widening for both sides (§2.6);
     - skip-key strings are fixed: no measured values. The only keys with a digit are the sizer's `size 0 (<bind>)` and `profile stream not data1` (§2.9).
3. **`tests/SandboxCompile` / `GxMcCompile` / `RepoLintTests` green.** Lint: no `Enum.Parse`, no `typeof(...).GetProperty("…")`, no `[Input]` class type, `[IOGMode(IOGMode.Disabled)]` present on the seven classes, and no `static` mutable field in the seven classes (§2.2 step 7).

### 7.2 MiniPC native acceptance (Analyst, after Coder's PR; 2024 data only)

**Ground rules for these runs:**
- MultiCharts Offline.
- Charts not saved.
- No QuoteManager Edit Data.
- Bar Magnifier off (overview L93).
- Data through 2024-12-31 only.
- Report bar times, order names, counts and the **sign** of net P&L only. No prices, no equity, no dollars.

**Tier A: mechanics on minute history** (any 2024 range; `@ES`, `@NQ`, `@MES`, `@MNQ` 1-minute exist there).

| # | Chart | Study / settings | Pass |
|---|---|---|---|
| A-1 | each of the four roots, Data1 per §3–§6, Data2 daily, 2024-01-02 → 2024-12-31 | each of the 7 studies, defaults, `FlowSource = None` | **F7 compiles.** StartCalc has no exception. One `INSTR` line with the correct root, tick 0.25, bpv (ES 50 / MES 5 / NQ 20 / MNQ 2) and floor (14 / 20 / 19 / 35), and no `Error`, `mismatch:tick`, `mismatch:bigPointValue` or `cost-class-mismatch`. One `CFG` line (§2.10) listing every input. |
| A-2 | `@ES` 1m with Build Volume On = **Tick Count** (Format Instrument, not saved) | `_AbsorptionRevFuturesLELX` | The Error line from `VolumeBasisError` and the study stops (exception). Restore Trade Volume afterwards. |
| A-3 | as A-1 | Absorption ×2, StackedImbl ×2 with `FlowSource = None` | **0 entries.** The skip summary shows `flow quality` (src BarUpDown) and no other entry reason. No `unknown-field:cost` Error. |
| A-4 | as A-1 | DeltaDiv SESX, `FlowSource = None`, `MinFlowQuality = Medium` | 0 entries, `flow quality`. Then rerun with `MinFlowQuality = Low` (**mechanics only, labelled BarUpDown**). **Pass: ≥ 1 `Se` entry on at least one of the four roots** (not on each root: `CumDelta` is Unavailable for a whole reset period when any bar in it has no usable buy/sell split, `_OrderFlow` L523 at `19a9970`, so a root can legitimately show none; since `cdb28a5` (#206) a zero-tick shortfall no longer makes a bar unusable, §2.9 rev 1.7). Every short's initial stop distance ≥ the floor (GX ARM journal). Only sells and buy-to-cover appear, never a long. **Fallback if all four roots show 0 entries:** rerun once as a **forced-condition sandbox check**, labelled mechanics only, with `PivotStrength = 1`, `EqualHighTicks = 20`, `DeltaFallMult = 0`, `MaxEntryDistanceTicks = 40`, `RequireBearishClose = false` (all inside the §6.5 ranges). Pass = ≥ 1 `Se` entry on at least one root with the same stop and side checks. If it is still 0, record A-4 as **"not evidenced on minute history"** (not a pass) with the skip summary by key; the headless `DdrSeRules` cases (§7.1) are then the only evidence for the rule logic. |
| A-5 | `@ES` / `@MES` 10m + daily | POC LE and SE, full 2024 | ≥ 1 entry each side on each root. Per session, at most 1 entry, filled at the prior-RTH POC (bar time and order name). The stop distance is never below the floor. `stop too wide` count reported per root. No entry after the cutoff. Every trade flat by the RTH flat-by. |
| A-6 | as A-5 | POC LE, `ExitControl = FixedBars` | On 10m Data1, GX journals `CONTROL-BARS tf(<label>) mapped(M5) bars(12)` (`_GenericExit` L533; nearest listed timeframe at or below), and every exit comes at ≤ 12 bars or the stop. |
| A-7 | any above | all | Sizing: every `SIZE Info` sized line has `q ≥ 1` and a bind name, with no forced 1. `SizingMode = FixedContracts` 2 → every entry qty 2. A `size 0 (…)` skip names its cap. |
| A-8 | all | all | Skip lines: each `SKIP <key>: …` appears at most once per key per trading day. Each host skip detail contains `risk$/ct(` and `rule(`; the sizer's `size 0 (<bind>)` line contains `risk$/ct(` (D12, #196) and its own `bind(` in place of `rule(`. The per-day summary lines exist. Report where the logs end if a run truncates. |

**Tier B: order-flow acceptance without a tick download** (Absorption, StackedImbl, DeltaDiv). **Decided (§10 D2): no dxFeed tick download.** Analyst runs no acceptance with `FlowSource = DataLoader`, because that makes DataLoader 1-tick Trade/Bid/Ask history requests to dxFeed.

1. **No window check that requests ticks.** The earlier plan ran `_AbsorptionRevFuturesLELX` with `FlowSource = DataLoader` to find the first 2024 session with High-quality footprints. That is dropped.
2. **What is known without a request.** The programme overview records `@ES` bid/ask from **2024-10-28** (L116). The dxFeed window is about 2 years and may **slide** (live-check Check 4 L112), so as of 2026-12-08 little or no 2024 tick history may remain. The start for NQ, MES and MNQ is not recorded.
3. **Signal-tier runs are not part of the 2024 acceptance.** Running Absorption, StackedImbl and DeltaDiv at default quality needs tick history from dxFeed, which decision D2 rules out. If good bid/ask sessions are ever known from records already on hand, a signal-tier run would still need a new decision from Ettienne; this spec does not plan one.
4. **Mechanics-only 2024 check (the expected case, too few good bid/ask sessions remain in 2024):** the three order-flow strategies (Absorption LE/SE, StackedImbl LE/SE, DeltaDiv SESX) get a **mechanics-only 2024 check**. That is Tier A with `FlowSource = None` (A-1, A-3, A-4, A-7, A-8): compile, StartCalc, the `INSTR` and `CFG` lines, 0 entries at default quality with the `flow quality` skip, the A-4 fallback, sizing and skip-log checks. Report it as **"mechanics-only, signal tier not tested on 2024"**. Do **not** substitute 2025–2026 data.

These are mechanics and behaviour checks. They are not edge evidence: the catalogue requires W-T with K-SH placebos (L1507), which 2024-only data cannot supply.

---

## 8. Coding plan (Coder)

| Order | PR | Content |
|---|---|---|
| 1 | D10-1 | `SessionPercentile` in `_OrderFlow.Function.CS` inside the `<order-flow>` markers, with its tests, and the `gen.sh` `emit` lines (§7.1). POC pair (§5; no order flow, so testable on full 2024). Header rewrite of all seven files (§2.1), including the RB-45 leftover and the `_DeltaDivRevFuturesSESX` L20 fix. |
| 2 | D10-2 | DeltaDiv SESX (§6) and `DdrSeRules`. |
| 3 | D10-3 | Absorption pair (§3) and StackedImbl pair (§4). |

- **Status (updated 2026-12-15, rev 1.7).** All D-10 code is on main, and every merge was Ettienne's. D10-1 #193 and D12 #196 were merged into main on 2026-12-14. D10-2 #194 and D10-3 #195, with their follow-ups #206 (zero-tick rule, §2.9) and #207, were merged into the stacked branches `cursor/d10-1` … `cursor/d10-3`. Landing PR #211 (`cursor/d10-landing`, head `96a9350`) brought them to main on 2026-12-15 at 09:40 ET (merge `8674c23`). #210 (D4, `_DeltaDivRevFuturesLELX` on the M-INSTR cost floor, plus the K7 journal arm `4a7d0c1`) was merged on 2026-12-15 at 10:30 ET (merge `cdcd7ce`). The rev 1.6 status update #212 was merged on 2026-12-15 at 19:50 ET (merge `d671566`). #213 (VP first-calc-bar hook retry for a connected but empty Data1 profile stream, found during the #210 check) was merged on 2026-12-15 at 19:50 ET (merge `19a9970`, current main). §11 answers the spec questions on #193–#196.
- No csproj change in any of them, because the names are kept (decided, §10 D1).
- Each PR: headless suites green; then Analyst Tier A on the MiniPC. For D10-2/3 the order-flow acceptance is the mechanics-only 2024 check of §7.2 Tier B (decided, §10 D2: no dxFeed tick download).
- **Follow-up work, outside the first D-10 PRs:** (a) bring `_DeltaDivRevFuturesLELX` up to the standing rules so the pair is symmetric (decided, §10 D4). **Sizing** is done: LELX is on the #159 shared ThreeCap sizer, size = min(capital allocation from the account, RiskPct 0.01 risk at the stop including the point value, volume cap MaxAdvPct 0.2 of ADV20). **Cost floor** is done: #210, merged 2026-12-15 (`cdcd7ce`). The stop is min(swing stop, entry − floor), sized on that widened stop, which is the one sent. A wrong-side stop gives a rate-limited `stop wrong side` skip, logged through `logSkip` with `risk$/ct` and `rule`. **Still outstanding: GX exits and host CVD.** Rev 1.7 specifies both in **§12**, for one Coder PR (D10-4, §12.9). (b) Add dollar risk to the shared `SIZE … skipped` line (`_PortSize.Line`, decided §10 D12). Done in #196 (rev 1.6).
- Coder does not merge. Ettienne merges.

---

## 9. Conflicts and gaps found

1. **RB-45 is only partly applied.** `_StackedImblContSESX.Strategy.CS` L19 still says "without breaking the extreme **low**" (the SE rule is the high). L18 and L21 are correct, and `_AbsorptionRevFuturesSESX` L20 is fixed. `_DeltaDivRevFuturesSESX` L20 also has the same kind of error ("Stop loss goes below the local high"; for a short it is above), fixed in the header rewrite (§2.1).
2. **The absorption definitions differ.** The stub uses a bar **volume percentile** (L17). The host `Absorption()` uses footprint edge volume against the bar's mean level volume (L532–564). The catalogue OF-04 uses volume z ≥ 2 with |Δprice| ≤ 2 ticks (L1558). §3 requires both the host test and the percentile (decided, §10 D7).
3. **The edge direction is disputed.** Catalogue OF-04 grades absorption *fades* B(−) and expects continuation (L1554–1557). The stub trades the reversal. The spec follows the stub, and §7 tests mechanics only.
4. **DeltaDiv LE/SE asymmetry.** `_DeltaDivRevFuturesLELX`:
   - reads CVD from a Data2 MC cumulative-delta chart (`deltaStreamReady` L444–482 at `19a9970`, which throws if `DeltaType.None`; read at L595–598). §12.4 moves it to the host CVD;
   - is already on the #159 shared ThreeCap sizer (`proposeSize(+1, close, stopPrice)`, `SizingMode` ThreeCap): size = min(capital allocation from the account, RiskPct 0.01 risk at the stop including the point value, volume cap MaxAdvPct 0.2 of ADV20). The legacy `riskBasedPositionSize` + `capByNotional` / `MaximumEquityPerPosPercent` sizing is gone;
   - applies the M-INSTR floor since #210 (merged 2026-12-15, `cdcd7ce`): stop = min(swing stop, entry − floor), sized on that widened stop, which is the one sent. A wrong-side stop gives a rate-limited `stop wrong side` skip, logged through `logSkip` with `risk$/ct` and `rule`;
   - places raw stop/limit orders, not GX.

   The new SESX follows the standing rules and therefore differs in the CVD source, the cost floor and GX. The cost floor is closed by #210. The remaining LELX work is GX exits and host CVD (decided, §10 D4), specified in §12 (rev 1.7).
5. **2024 order-flow data may not exist.**
   - Footprint-quality (tick + bid/ask) history starts at 2024-10-28 for @ES (overview L116). The start for NQ, MES and MNQ is not recorded.
   - The dxFeed window is about 2 years and may slide (`base-class-spec.md` L500; live-check L112). As of 2026-12-08 it may begin around 2024-12.
   - Absorption needs High quality (L541), and stacks need a ladder (L185), so on minute-only history they **cannot trade**. Hence the Tier A / B split (§7.2).
6. **Tick requests and the download rule.** Order flow with `FlowSource = DataLoader` makes DataLoader 1-tick Trade/Bid/Ask requests to dxFeed. **Decided (§10 D2): no dxFeed tick download**, so Analyst runs no acceptance with `FlowSource = DataLoader` (§7.2 Tier B).
7. **The sizer code differed from the overview text (resolved in rev 1.3, rev 1.4 and rev 1.5).**
   - Overview §7.8.1 item 5 says the risk cap qR uses the **structural** stop, and the floor never changes q, with a separate 1 % widened-risk skip.
   - `_PortSize.Propose` computes qR from the **widened** distance whenever it is wider (`_PortMM` L750–763), and has no separate 1 % skip. That skip exists only in the legacy `sizeForRisk` L5697–5701.
   - The code is the stricter of the two (risk at the floor stop ≤ RiskPct).
   - The code's own doc comment (`_PortMM` L737–738) cites this behaviour as **"Confirmed by Ettienne 2026-12-07 (item 6)"**: the risk cap is measured on the widened stop when it is valid, and the trade is skipped only when the floored q is 0. So this is the current, confirmed behaviour.
   - This spec uses the code as it is. **Decided (§10 D13):** Ettienne confirmed qR on the cost-floor-widened stop with no separate 1 % skip. Rev 1.3 aligns the overview `specs/strategies/00-programme-overview.md` §7.8.1 item 5 with the code, and rev 1.4 aligns the four other passages that stated the old 1 % widened-risk skip: §4 "Cost floor" (L91), §7.5 (L192), §7.8.1 items 7 and 8 (L288–289) and the §7.8.2 item 3 table (L304, L306); rev 1.5 aligns §7.8.1 item 4 (L285), §7.8.2 item 3 consequence (a) and its lead sentence (L308), and the §7.8.3 rows (L315, L317, L318).
8. **The `SIZE … skipped` line has no dollar risk.** `_PortSize.Line` (L797–810) prints the stop distance and the bind, but not risk $, which the standing skip-log rule asks for. The D-10 host skip lines add `risk$/ct`. Changing the shared line is outside D-10 and is follow-up work in a separate PR (decided, §10 D12). **Rev 1.6:** done in #196, on the skipped line only (`risk$/ct(<0.00|NA>)` appended last, no value or quantity depends on it); the sized line is unchanged byte for byte.
9. **The `_OF_01` sandbox doesn't follow the input rules.** It uses a `Cfg` object for strategy parameters (L163–169), and its `AdvDataStream` default is 0 (unset), which fails ThreeCap at StartCalc unless a daily stream is configured (L5811–5812). This spec doesn't copy either. It is noted because `_OF_01` is the nearest model.
10. **The stub data lines are stale.**
    - `_DeltaDivRevFuturesSESX` L14 requires a Data2 delta chart, which the host makes unnecessary.
    - The POC stub's "span = 138 bars" (L12) assumes a full Globex day, while the decided rule uses RTH (§10 D6).
    - Every stub omits the daily Data2 that the sizer now requires.
11. **The base classes declare inputs.** `_VolumeProfileBase` declares VWAP-slot `[Input]`s (L508–519). That's fine and nothing new, but it means the VWAP confluence in §3 is configured through inherited inputs, not strategy inputs.

---

## 10. Decisions (Ettienne 2026-12-08)

**Source.** Ettienne accepted all 13 recommendations as listed. Coder relayed his words: *"Accept all 13 D-10 recommendations as listed"*. Coder has also approved rev 1.2. The numbering D1–D13 keeps the old Q1–Q13 numbering. Body text refers to these as "decided, §10 Dn".

| # | Topic | Decision |
|---|---|---|
| D1 | Names | The seven existing file and class names stay, with header "Catalogue ID: none (owner variant of …)" (§2.1). No csproj change. |
| D2 | Tick data | **No dxFeed tick download.** If too few good bid/ask sessions remain, the three order-flow strategies (Absorption, StackedImbl, DeltaDiv) get a **mechanics-only 2024 check** (§7.2 Tier B). |
| D3 | Flow quality and DeltaDiv threshold | `MinFlowQuality` = **High** for Absorption and StackedImbl, **Medium** for DeltaDiv. `DeltaFallMult` = **1.0 × median \|bar delta\|**. |
| D4 | DeltaDiv source and LELX parity | The DeltaDiv short (SESX) uses the **host CVD** from the order-flow helpers (`CumDelta` on Data1). LELX is already on the #159 ThreeCap sizer. Bringing the long (LELX) up to the cost floor is done (#210, merged 2026-12-15). Its move to GX and to the host CVD is specified in **§12** (rev 1.7) and goes in a later PR (D10-4); follow-up work (§8). |
| D5 | Reward | `TargetR` = **2.0** for Absorption, StackedImbl and DeltaDiv; **1.0** for POC pullback. |
| D6 | POC pullback | Prior **RTH** profile. Stop and target **0.15 × Atr20d**; the trade is skipped above **0.20 × Atr20d**; the limit goes **exactly at the POC** (`FrontRunTicks` 0). The **developing-POC proxy is accepted for v1 and labelled as a proxy** (§5.2). |
| D7 | Absorption thresholds | **90th** volume percentile (`VolPctl`), **4-tick** zone (`ZoneTicks`), limit valid for **3 bars** (`EntryValidBars`), **20-session** calibration (`CalibSessions`). |
| D8 | Stack and target details | Zone life **36 bars** (`ZoneMaxBars`), **2-tick** stop buffer (`StopBufferTicks`). **Structural targets opt-in only** (`TargetMode = Structural` on DeltaDiv; R targets elsewhere in v1). State machine as recommended (§4.2–4.3): an **overlapping** bar counts as inside; the Arm B count is **consecutive**; only a **Fresh** (untouched) zone is replaced by a new stack. |
| D9 | Entries per session | `MaxEntriesPerSession`: Absorption **2**, StackedImbl **2**, POC **1**, DeltaDiv **0 = unlimited**. |
| D10 | News blackout | **None in v1.** |
| D11 | `AdvDataStream` | Default **2** in these seven files, with a daily Data2 required. |
| D12 | Shared SIZE skip line | Dollar risk goes on the shared `SIZE … skipped` line in a **separate PR**; follow-up work (§8). Implemented in #196 on the skipped line only; the sized line is unchanged (rev 1.6). |
| D13 | Sizer and the overview | **Confirmed:** qR sizes on the **cost-floor-widened stop**, with **no separate 1 % skip** (`_PortMM` L737–763; the code comment L737–738 cites Ettienne 2026-12-07 item 6). The programme overview `specs/strategies/00-programme-overview.md` is aligned with the code: §7.8.1 item 5 in rev 1.3; §4 "Cost floor" (L91), §7.5 (L192), §7.8.1 items 7 and 8 (L288–289) and the §7.8.2 item 3 table (L304, L306) in rev 1.4; §7.8.1 item 4 (L285), §7.8.2 item 3 consequence (a) and its lead sentence (L308), and the §7.8.3 "What this supersedes" rows (L315, L317, L318) in rev 1.5. Each cites D13 and keeps the legacy `sizeForRisk` note where it applies. The M-PORT book-level `maxTradeRisk` per-trade budget in Portfolio Trader (`_PortMM` L1456) and the chart add-risk skip (`SKIP add-risk`, L238) are separate rules and are unchanged. |

---

## 11. Rev 1.6: answers to Coder's spec questions on #193–#196 (Analyst, 2026-12-08)

**Who decides.** These are Analyst's answers as the owner of the spec text. They resolve silences and ambiguities in rev 1.5. **No Ettienne decision (§10 D1–D13) is changed.** Each answer is one of: **Confirm** (the code's reading is right; the spec is amended only to say so), **Code** (Coder changes the code), **Amend** (the spec changes). Where the body above was edited, the section is named. Code reviewed at `0084f71` (#193), `34ea934` (#194), `aaf3157` (#195) and `1cdf1ee` (#196).

### 11.1 #193 D10-1 (5 questions)

| # | Question | Answer | Reason |
|---|---|---|---|
| 1 | Key `profile stream not data1` has a digit, but §2.9 / §7.1 said `size 0 (<bind>)` is the only one | **Confirm + Amend** (§2.9, §7.1) | The key is fixed text, so it groups per day like any other. The digit rule now names both keys. |
| 2 | `first test used` vs `touched before arm` | **Confirm + Amend** (§5.2 items 2 and 4, §5.4) | Two causes, two keys: a touch before the arm is `touched before arm`; a touch while the limit rests unfilled is `first test used`. Both end the day. §5.4 already listed both keys. |
| 3 | Out-of-range inputs: Error then throw | **Confirm + Amend** (new §2.11 rule) | Spec gave ranges but no behaviour. A run that quietly trades nothing would read as "0 entries" evidence. `NoEntryMinutesBeforeFlat` stays unchecked (negative = 0). |
| 4 | Band distance measured from the planned entry | **Confirm + Amend** (§5.3) | It is the R GX and the sizer use (§2.6 item 6). With `FrontRunTicks` 0 it equals the distance from P. |
| 5 | Entry counter is the host's `TradesToday` | **Confirm + Amend** (§2.8) | It counts per `tradingDayKey`, includes a trade that opens and closes in one bar, and is what `RestingEntry` reads. |

### 11.2 #194 D10-2 (6 questions)

| # | Question | Answer | Reason |
|---|---|---|---|
| 1 | Out-of-range inputs, incl. `CalibSessions` < 5 | **Confirm** (§2.11 rule, as #193 Q3) | Same rule. |
| 2 | Signal evaluated before the gates (ETH swing logs its signal skip, not `not RTH`) | **Confirm + Amend** (§6.2 item 8, §2.9 `not RTH`) | §6.2 lists the signal (items 3–7) before the gates (item 8). The order changes which key is written, never whether a trade is taken. |
| 3 | `flow quality` detail prefixed `cvd(swing/prev/now)` plus `truncated` / `developing` | **Confirm + Amend** (§6.2 item 5, §2.9) | Three CVD values are checked, so the detail must name the one that failed. |
| 4 | Structural target: GX `Points` is measured from the fill, the level from the planned entry | **Confirm + Amend** (§6.3) | The spec says `Points` and `_PS_10` does the same. Opt-in mode (D8), gaps rare. A level-anchored target needs a GX change, outside D-10. Listed in 11.5 as a judgement call. **Rev 1.12:** the "measured from the fill" claim is superseded; see §6.3 and §11.5 item 3. |
| 5 | Unfilled market entry: `exitDisarm()` on the next closed bar | **Confirm + Amend** (new §2.8 item 10, §6.3) | Safety net only. When the trade fills and exits in its fill bar, `exitBar()` has already run, so the call is a no-op. |
| 6 | Mechanics run at `MinFlowQuality = Low` | **Confirm** (no text change; §7.2 A-4 already says it) | At `Medium` every bar is rejected under `FlowSource = None` (A-4: 0 entries and `flow quality`). `Low` is labelled "mechanics only, BarUpDown". |

### 11.3 #195 D10-3 (10 questions)

| # | Question | Answer | Reason |
|---|---|---|---|
| 1 | Out-of-range inputs, incl. `CalibSessions` < 5 | **Confirm** (§2.11 rule) | Same rule as #193 Q3. |
| 2 | StackedImbl order names `ID+"A"` (stop) and `ID+"B"` (limit) | **Confirm + Amend** (§2.2 Create) | No clash with a GX name (`LS SS LT1 ST1 LT ST LX SX LF SF`). Single-entry classes use the bare ID. |
| 3 | `midZone` half-tick rounds away from zero for both sides | **Code (SE) + Amend** (§4.3) | Half a tick occurs whenever the zone spans an odd number of ticks, about half the time. Rounding both sides up is not a mirror: LE gets an easier fill, SE a harder one. Rule: LE rounds up (toward `zHi`), SE rounds down (toward `zLo`), toward the side price arrives from. |
| 4 | `no away move` logged only under `ReturnTest` | **Confirm + Amend** (§4.5) | Under `Both` the same bar is an Arm B inside bar, so a line would be noise and misleading. |
| 5 | Zone-end keys (`zone broken`, `zone expired`) written by the state phase | **Confirm + Amend** (§2.8 item 7) | One writer per key; the decision phase sees `Done` and only disarms. |
| 6 | `flow quality` `src` comes from the footprint source (BarUpDown under `FlowSource = None`) | **Confirm + Amend** (§2.9) | A-3 expects `src BarUpDown`. §2.9 said `src(<FlowSource>)`, which would print `None`. |
| 7 | Absorption zone test uses the nearest level | **Confirm + Amend** (§3.3 items 4–5) | Item 4 already says "the nearest such ℓ". Items 4 and 5 now use the same ℓ. Differs from "any level in the zone" only in rare multi-level cases. Listed in 11.5. |
| 8 | `warm-up` `atr14(0)` logged while a zone is live and ATR is 0 | **Confirm + Amend** (§4.5, §2.9) | §4.3 already defines this skip; the key detail was missing from §2.9. |
| 9 | Drop `zone already has entry` (Coder recommendation 1) | **Agree + Amend** (§4.3 "Both arms", §4.5) | §4.2 item 5 ends the zone on a fill, so no later setup can see a zone with an entry; an unfilled expired order is not an entry. The key can never fire. Rule "one entry per zone" stays as the invariant. Code is correct as written (the zone ends on a fill, also inside one bar). |
| 10 | `levelVol` calibrator fed ladder rows regardless of quality | **Confirm + Amend** (§2.5) | §2.5 says "a ladder for StackedImbl". BarUpDown has no ladder, so only TickRule or better feeds it. The signal still needs `Quality ≤ MinFlowQuality`. |

### 11.4 #196 D12 (1 question)

| # | Question | Answer | Reason |
|---|---|---|---|
| 1 | Dollar risk on the skipped line only; sized line unchanged (Coder recommendation 2) | **Agree + Amend** (§2.9 `size 0` row, §7.2 A-8, §8, §9 item 8, §10 D12; overview §7.8.1 item 3) | §10 D12, §8 follow-up (b) and §9 item 8 all say the skipped line. The standing rule is about skipped entries. A sized line has q ≥ 1, so nothing was skipped. Code matches: `risk$/ct` is appended last only when `p.Skipped`, `NA` when no valid stop, format `0.00` invariant, the sized line is byte-identical. |

D13 check: all four PRs size through `proposeSize(side, entry, structural, widened)`, so qR is measured on the cost-floor-widened stop with no separate 1 % skip. The overview D13 passages need no change. Only overview §7.8.1 item 3 was extended for D12.

### 11.5 Needs Ettienne, code corrections, judgement calls

- **Needs Ettienne: none.** None of the 21 questions or D12 changes risk, the cost model or the default trading rules beyond clarifying rev 1.5.
- **Code corrections for Coder (one): done in #195 `aaf3157`.** `SicRules.midZone` now takes a side flag: a half tick rounds **up** for LE and **down** for SE, with tests for odd-tick zones on each side (§4.3). `_StackedImblContSESX` uses it for the Arm B limit price. The exact-mirror test (SE == LE with only the side flag swapped) must allow this one difference.
- **Judgement calls Analyst made that touch trades only in edge cases** (no action needed unless Ettienne prefers the other option):
  1. Arm B half-tick rounding (Q3 above). Option B: round both sides toward the stop (more conservative, harder fill). **Superseded (rev 1.12):** Ettienne's 2026-12-29 2:27 PM CT decision that entries round the harder way applies; the Arm B limit is the raw zone middle rounded with the `LimitEntry` role, LE down and SE up (§4.3, PR #324).
  2. Absorption nearest level (Q7). Option B: take any level in the zone that also passes the entering test (more entries).
  3. DeltaDiv `Structural` target measured from the fill (§6.3). Option B: a GX absolute-price target (needs a GX change, a separate PR). **Superseded (rev 1.12):** the code check for §6.3 shows GX measures `Points` from the planned entry on the embedded path, so the target sits on the chosen level and no GX absolute-price target is needed (§6.3).
  4. Invalid inputs stop the study with a throw rather than a quiet no-trade run (§2.11). Option B: Error plus no trades, as `_PS_02` does.

---

## 12. Rev 1.7: `_DeltaDivRevFuturesLELX` on GX exits and the host CVD (D10-4; Analyst, 2026-12-15)

### 12.0 Scope, base and standing rules

- **Why.** §10 D4 decided that the long (LELX) is brought up to the standing rules so the DeltaDiv pair is symmetric. The sizer (#159) and the cost floor (#210) are done (§8). This section specifies the last two items: **GX exits** (§12.3) and **host CVD** (§12.4). Coder implements both in one PR, D10-4 (§12.9).
- **Base.** `origin/main` @ `19a9970`. Every `file:line` in §12 was read there. "LELX" means `_DeltaDivRevFuturesLELX.Strategy.CS` and "SESX" means `_DeltaDivRevFuturesSESX.Strategy.CS`. SESX is the model for every mechanical step, and §12 cites the SESX line Coder should copy.
- **Long only.** LELX sends only a **Buy** entry, and its only exits are GX's long-side sell exits. It never sells short and never reverses. No short-side code is added to this class. The short side of the idea is SESX (§6). Where §12 states a rule for the long, the SESX counterpart is written out in brackets, as "[SESX: …]". It is there only to state the symmetry and is not code for this class.
- **Files.** Only `_DeltaDivRevFuturesLELX.Strategy.CS` and the tests (§12.8) change. **No new `.CS` file** and no `PLStudies.csproj` change are expected. If Coder does add a study or function file, it must be added to `PLStudies.csproj` as a `Compile Include` in the same PR (standing rule), and that is the only csproj change allowed. PowerLanguage Editor's automatic csproj rewrites are never committed.
- **Unchanged shared code.** `_CustomSignal`, `_OrderFlow`, `_GenericExit`, `_PortMM`, the VP bases and the PriceAction library are not touched. The order-flow engine already runs only when a strategy sets `OrderFlowEnabled = true` (`_CustomSignal` L1974, L2021), so it runs only in strategies that use it.
- **`LelxRules` stays.** Both regions (`// <lelx-rules>` L26–174 and `// <rb-pure>` L131–172) stay, because `_DeltaDivRevFuturesLELX2` and `tests/VpHelperTests` also use `LelxRules`. New LE rule helpers are added to the `// <rb-pure>` region (§12.8 item 1).
- **Unchanged rules.** These rules keep their current behaviour: the swing-low pivot and chain (LELX L484–569), the stall-or-lower-low test (L571–580), the no-chase and close tests (L627–646), the #159 sizer call, the #210 floor widening, and the wrong-side stop skip (L713–747).
- **Standing rules applied:**
  - **Percent inputs** are fractions from 0 to 1. Only the three sizer fractions exist: `AllocationPct` (0 = the class default 0.5 for futures), `RiskPct` 0.01 and `MaxAdvPct` 0.2. §12 adds no percent input and no `/100`.
  - **Sizing** stays on the #159 ThreeCap sizer: q = min(allocation, RiskPct 0.01 risk at the **widened** stop including `BigPointValue`, MaxAdvPct 0.2 of ADV20).
  - **Skipped entries** log at Info through `logSkip`, with the reason (the key), the dollar risk (`risk$/ct(<x|NA>)`) and the rule or cap (`rule(<input>=<value>)`) (§2.9, §12.5).
  - **Build Volume On:** a futures chart on Tick Count logs an Error and throws at StartCalc (§12.4.1). It is never worked around.
  - **Typed API only:** no `Enum.Parse` by name, no reflection by member name, no strings for MultiCharts enums or members. Every member named in §12 already compiles in SESX or `_CustomSignal` on main.
  - **Logs** are written per line through the base `trace` / `logSkip` (per-line `File.AppendAllText`), never with a held-open `StreamWriter`.
  - **Inputs** are individual native `[Input]` properties, each documented in header §17 (§12.6). There are no input classes.

### 12.1 Decisions this section uses

- **Decided:**
  - §10 D3: `MinFlowQuality` Medium for DeltaDiv.
  - §10 D4: host CVD, GX, cost floor.
  - §10 D5: `TargetR` 2.0.
  - §10 D8: structural targets opt-in only.
  - §10 D9: DeltaDiv `MaxEntriesPerSession` 0, which means unlimited.
  - §10 D2: no dxFeed tick download.
  - §10 D13: qR is sized on the widened stop.
  - GX spec §4.6: flat-by in the exchange zone, early closes and holiday halts.
  - GX spec §4.9: `ControlExitBars` per timeframe.
  - GX spec §4.10: same-bar precedence.
  - GX spec §4.12: fill-bar stop.
  - D-10 §2.2–§2.11.
- **Decided (Ettienne, 2026-12-15 20:31 ET, *"Looks good"*):** P-1 … P-9 of §12.10, each with its recommended option. The P-labels in the text below point to these decided rows.
- **Decided (Ettienne, 2026-12-15 20:51 ET, *"Both sounds good"*):** P-10 and P-11 of §12.10, each with its recommended option. **All of P-1 … P-11 are decided, so Coder may implement D10-4 as specified in §12.**

### 12.2 Class, lifecycle and what is removed

- **Attribute and base:** `[IOGMode(IOGMode.Disabled)] public class _DeltaDivRevFuturesLELX : _VolumeProfileFuturesBase`. The base is kept, and the attribute is added (SESX L295–296). Embedded GX is a closed-bar engine. The old intra-bar protective resend (`maintainProtection` / `resendProtection`, L374–431) goes away.
- **Constants:** `private const string ID = "DDRLE";` (it exists, L223) and `private const bool BUY = true;` [SESX L400–401: `DDRSE`, `false`].
- **Constructor:** sets every `[Input]` default, as in SESX L450–470. The defaults move out of `Create()` (today L257–272), so none is implied by enum member order.
- **`Create()`**, as SESX L472–481:
  1. `base.Create();`
  2. `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` **New for LELX:** its `RollDetection` is the `_CustomSignal` default `Off` (L3633) today. See **P-11**.
  3. `GxOrderPrefix = ID; createGxOrders();`
  4. `m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, <entry name>, EOrderAction.Buy));`, where `<entry name>` is `ID` = `DDRLE` (decided, P-7).
  5. `OrderFlowEnabled = true;`
  - `m_lxStop`, `m_lxTgt` and `m_lxFlat` (`LXStp`, `LXTgt`, `DdrFlat`, L276–278) are deleted. `UsesConfluenceZones = true` (L255) is deleted with the confluence target scanner (P-1).
- **`StartCalc()`**, in this order (SESX L483–511):
  1. Input check: `ddrLeInputProblem(...)` (§12.6). A problem writes `DDRLE Error: input out of range - <input>(<value>) must be <range> (D-10 spec §12.6); no trades` through `traceAlways(ETraceLevel.Error, …)` and throws `ArgumentException` (§2.11). This replaces `validateInputs()` (L345–367).
  2. `sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));`
  3. `FlowTickSource = FlowSource; FlowCfg.ResetMode = CvdReset;`
  4. When `TargetMode == EDdrTarget.Structural`: `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` (§2.2 step 3).
  5. `if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;`
  6. `base.StartCalc();` This runs the Tick Count guard and the INSTR build. They are loud and must not be caught.
  7. Reset all per-run state:
     - `m_lastBar = -1`, `m_cfgDone`, `m_floorTicks = 0`; (`m_floorBad` was removed by #216, rev 1.9)
     - `m_streamBad = TargetMode == Structural && DevProfileDataStream != 1`, `m_streamErrDone`, `m_cutoffLogDay`;
     - `m_absDelta = new _OrderFlow.SessionPercentile(CalibSessions)`;
     - the swing and candidate fields, `m_prevPosition = 0`, `m_armed = false`.
     - No `static` mutable state.
- **`CalcBar()`**, in this order (SESX L513–530):
  1. `base.CalcBar();`
  2. Closed bars only.
  3. The `m_lastBar` guard.
  4. `exitBar();`
  5. The CFG line once (§12.5).
  6. **State phase.**
     - The market-entry safety net: `if (m_armed && pos == 0 && m_prevPosition == 0) { exitDisarm(); m_armed = false; }`, then `if (pos != 0) m_armed = false; m_prevPosition = pos;` (§2.8 item 10).
     - `advanceSwing()`: confirm a swing **low** at `ago = PivotStrength` and keep the candidate (`m_candBar`, swing bar, previous bar, `prevAgo`, the swing low and the previous low). Every swing is remembered, whether or not it trades (LELX L559 and L562–569 today) [SESX L538–572: swing high].
  7. **Decision phase:** `if (pos == 0 && m_candBar == Bars.CurrentBar) decide();`
  8. `feedCalibrator();` comes last, after this bar's signal is evaluated (SESX L575–581).
- **`StopCalc()`:** only `base.StopCalc()`.
- **Deleted from LELX:**
  - `maintainProtection`, `resendProtection`, `clearTicket`;
  - `inFlatWindow`, `sessionAllowsEntry`, `blockedByDayLimit`;
  - `deltaStreamReady` and every `BarsOfData(2)` delta read (L444–482, L590–612);
  - `trySelectTarget`, `consider`, `collectCompletedProfiles`, `considerCompletedProfile`, `walkCompletedProfiles`, `ExitCandidate`, `profitDollars` and the other target-scanner helpers (P-1);
  - the `m_stopPrice`, `m_targetPrice`, `m_qty`, `m_armBar`, `m_seenLong`, `m_data2Missing`, `m_data2ReadyTraced`, `m_unconnectedWarned` and `m_entryGlobexDate` fields;
  - the `journalArm("LEDDR", …)` call before the entry send (L772). It is replaced by the K7 rule below.
- **K7 journal (kept).** `exitPlan` arms the journal for the entry name with the planned entry and the stop, but with **no target** (`journalArm(m_gxEntryOrder, plannedEntry, stop, double.NaN)`, `_CustomSignal` L7172). A later `journalArm` call for the same name replaces the arm (L4792–4811). The journal matches an arm to a trade by the **entry order name** (`m_journalArms.TryGetValue(entryName …)`, `_CustomSignal` L4892). `exitPlan` arms under `m_gxEntryOrder`, which is the `entryOrderName` it was given (L7162, L7172). The GX fallback fills an arm with `target = double.NaN` **only when no arm exists** for that name (L4889–4891). So `exitPlan(BUY, entry, structural, q, market(structural), <entry name>)` and the later `journalArm` must both use the **entry order name**, `DDRLE` (decided, P-7; `ID` is the same string), and the `journalArm` call must **carry the target** itself, because nothing fills it in afterwards. Immediately after `exitPlan` returns, LELX calls `journalArm(<entry name>, entry, widened, plannedTarget)` **once**:
  - `RMultiple`: `plannedTarget = entry + TargetR × (entry − widened)`, rounded up to the next tick (GX §4.2 rounds a target away from the reference). **Rev 1.12 (PR #324):** the host rounds it with `roundPx(EPriceRole.Target, BUY, entry + TargetR × (entry − widened))`, on the absolute tick grid, instead of `ExitSession.RoundAway`.
  - `Structural`: `plannedTarget` = the chosen level. **Rev 1.12:** the level is first rounded with `roundPx(EPriceRole.Target, BUY, level)`, and `targetPts` is measured to the rounded level.
  - This keeps all four K7 columns filled (plannedEntry, initialStop, target, riskTicks; §12.8, K-L11). SESX has the same gap (its journal target is empty). That is noted here, not changed (out of scope for D10-4).

### 12.3 GX exits

**Where.** `decide()` ends exactly as SESX L651–668, with LE values:

1. `entry = Close[0]` (the planned entry of a market-next-bar order).
2. `structural = ddrLeStructuralStop(swingLow, StopBufferTicks, tick)`, which is `swingLow − StopBufferTicks × tick`.
3. `stopBeyondEntry(true, entry, structural)` fails → skip with `stop wrong side`. **Rev 1.12:** the structural stop is first rounded with `roundPx(EPriceRole.Stop, BUY, ..)`, and `stopOk(BUY, entry, structural, tick)` (at least 1 tick beyond the entry, §2.6 item 7) replaces `stopBeyondEntry`; after widening, the widened stop is rounded and checked with `stopOk` too.
4. `ensureFloor()` (no cost row → one startup `Warning` naming the symbol and that no cost floor applies; the strategy continues and the stop is not widened. Has a cost row → floor as before; if that floor is still unknown, `requireCostFloor(1)` writes one `Error` with `unknown-field:cost` and throws. No skip in either case; rev 1.10).
5. `widened = _POCPullbackLELX.widenStop(true, entry, structural, m_floorTicks, tick)`, which is min(structural, entry − floorTicks × tick) (#210).
6. `risk = riskPerContract(entry, widened, BigPointValue)`.
7. `targetPts = double.NaN;` then, if `TargetMode = Structural`, choose the level (§12.3.1) and set **`targetPts = level − entry`**, the distance from the planned entry to the level above it (SESX L661 sets `entry - level` for the short). `armExit` passes it as `GxConfig.FinalTargetValue` with `ETriggerUnit.Points`.
8. `RecalcPending` → `noteSkip("flow recalc pending")`.
9. `q = proposeSize(+1, entry, structural, widened)`. When q < 1 the sizer has already logged `size 0 (<bind>)`, so return.
10. `m_le.Send(q); armExit(entry, structural, q, targetPts); m_armed = true;` `armExit` calls `exitPlan(…, <entry name>)` and then ends with the K7 `journalArm(<entry name>, entry, widened, plannedTarget)` of §12.2. The journal is armed **after** the entry send, not before it as today (L772–773).

**`armExit` sets `GxConfig` before `exitPlan(BUY, entry, structural, q, market(structural), ID)`** (SESX L735–752; `market()` as SESX L754–769):

| Component | `GxConfig` member = value | Effect on the long [SESX] |
|---|---|---|
| Initial stop | `InitialStop = EInitialStop.EntryProvided` | GX takes `structural` and widens it to `FloorTicks`, which GX fills from the same M-INSTR profile (`exitPlan`, `_CustomSignal` L7133). The initial stop therefore **equals the #210 widened stop**: min(structural, entry − floor). The host still computes `widened` itself for the sizer and the skip details. The GX ARM journal's initial stop must equal it. A difference is a bug (K-L4). [above the entry: max(structural, entry + floor)] |
| Fill-bar stop | `FillBarDisasterStop` stays `true` (GX default) | `exitPlan` also sends GX's built-in fill-bar stop, measured from the fill (GX §4.12). The strategy sends **no** stop or target of its own. |
| Target | `TargetMode = ETargetMode.SingleTarget`. `RMultiple` (**default**): `FinalTargetUnit = ETriggerUnit.RMultiple`, `FinalTargetValue = TargetR` (2.0). `Structural`: `FinalTargetUnit = ETriggerUnit.Points`, `FinalTargetValue = level − entry` | One limit for the whole position. R is the planned R, entry − widened (GX §4.2). `Structural`: the nearest level **above** the entry whose distance is ≥ TargetR × R (§12.3.1). **Rev 1.12:** as corrected in §6.3, GX measures `Points` from the planned entry, so the target sits on the chosen level. [level below the entry, `entry − level`] |
| Scale-out | `SingleLotMode = ESingleLotMode.ExitAtT1`. The `T1*` members are not set (ignored in `SingleTarget`) | **None.** The stub says "no scale-out" (LELX L10). P-6. |
| Break-even | `BreakEven = EBreakEven.Off` | None (stub: "no breakeven"). P-6. |
| Trailing | `TrailMode = ETrailMode.None` | None. P-6. |
| Time stop | `TimeStopBars`, `TimeStopMinutes` left at 0 (off) | None in the baseline. |
| Control arm | `ExitControl = ExitControl` (input, default `None`), `ControlExitBarsM1/M5/M15/H1/D1 =` the inputs (30/12/8/6/5) | `FixedBars` closes after N Data1 bars, N taken from the nearest listed timeframe at or below the chart's (GX §4.9). On 1-minute Data1 that is **30 bars** (`CONTROL-BARS tf(1 min) mapped(M1) bars(30)`). The stop stays active. `RandomBars` is allowed as GX defines it. |
| Session end | `SessionExit = ESessionExit.FlatBy`, `FlatByHHMM = flatByExchangeHhmm(-1)` (`_CustomSignal` L5294 returns −1) | GX resolves the regular-session value end minus 5 minutes **in the instrument's exchange time zone** (GX spec §4.6). For the CME equity index roots (`@ES`, `@NQ`, `@MES`, `@MNQ`, exchange zone Chicago) the RTH value end is 16:00 ET = 15:00 CT, so the flat-by is **14:55 CT, which is 15:55 ET**. It works the same on Exchange-time and Local-time charts (GX converts). It is logged once as `GX FLATBY resolved(HHMM) tz(zone) source(…)`. |
| Hold limit | `MaxHoldDays = 0` | Intraday only. |
| Roll | `RollExit = ERollExit.FlattenBeforeSplice` | Flat before a continuous-contract splice. Entries on a roll day are skipped (`roll day`). |

**Entry cutoff.** No entry is sent while `gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)` is true (`_CustomSignal` L7381; SESX `entryCutoff` L725–732). That logs `noteSkip("entry window (flat-by)")` and, once per trading day at Journal, `entry blocked: ` + `gxEntryCutoffNote(-1, NoEntryMinutesBeforeFlat)`. With the default of 25 minutes (P-3), the last entry signal on a regular CME day is the bar before 14:30 CT (15:30 ET), and the fill bar must end before the cutoff (L7376). This replaces LELX's own RB-40 flat window (`FlatMinutesBeforeClose` 5, `DdrFlat`), which blocked entries only in the last 5 minutes.

**Holidays and early closes.** GX's flat-by is per trading date (GX spec §4.6, 1.1 amendment 2026-11-22). The cutoff is the earliest of three times, each the session end minus 5 minutes: the regular flat-by, that date's holiday halt, and that date's early RTH close. They come from the profile calendar (`InstrumentFlatCalendar`, which reads `_CmeHolidays` for `CmeEquityIndex`).
- On an early-close day the trade is flattened at that day's earlier cutoff. The `EXIT CLOSE` journal line ends with ` - flat-by early close: <day>, session ends HH:MM <CT|ET>`.
- The entry cutoff uses the same date-aware cutoff (`gxPastFlatCutoff` reads `gxFlatDay`, L7387–7389), so no entry is sent within `NoEntryMinutesBeforeFlat` of an early close either.
- A full-close holiday has no session, so there is nothing to manage. A missing bar needs no calendar, because the first bar at or after the deadline flattens.
- LELX adds no holiday code of its own.

**Carry-over.** The GX deadline is the first cutoff strictly after the entry (GX §4.6). LELX entries are RTH-only and stop `NoEntryMinutesBeforeFlat` before the cutoff, so every LELX trade is flat the same trading day. Nothing is held overnight.

**Same-bar multiple exits** (GX §4.10, fixed, not an input). When several exits could fire on one bar, GX decides in this order:
1. MM `ForceClosePosition`;
2. the protective stop (intrabar);
3. the target limit (intrabar; when the order of the two is ambiguous, **the stop first**);
4. news (off);
5. the session-end flatten;
6. the roll flatten;
7. invalidation (LELX has none);
8. the time stop (off);
9. the control exit.

One exit reason is journalled. Every GX exit is sized to the open position, so two exits filling on one bar cannot leave the account short (GX E3: no overshoot). This matters here because LELX is long-only. On the fill bar only the fill-bar stop is working. The working stop and target start from the bar after the fill (`exitBar`). A trade that opens and closes inside one bar still counts in `TradesToday`.

**Order names after D10-4.** The entry is `DDRLE` (P-7; `LEDDR` today). The exits are GX's long-side orders `DDRLE` + `LS`, `LT1`, `LT`, `LX`, `LF`, exactly as `createGxOrders()` names them (§2.2). `LXStp`, `LXTgt` and `DdrFlat` disappear. Reports and saved charts that look for the old names must change.

**Exit logging.** LELX writes no exit lines of its own. GX writes its existing lines: the ARM journal (planned entry, initial stop, target, riskTicks), `GX FLATBY resolved(…)`, `CONTROL-BARS …`, `FILLBAR-STOP`, `EXIT CLOSE … <reason>` with the early-close suffix, and the T1-SKIPPED rule for a `SingleTarget` already passed at the fill (GX §4.2). The flat-by is also covered by the cutoff note above.

#### 12.3.1 `Structural` target (opt-in, §10 D8; P-1)

- **Level set,** the mirror of §6.3:
  - from `PriorRthProfile()`: POC, **VAH** and the HVN peaks, only when `priorProfileUsable()` passes (§2.3b);
  - from `RthProfile()`: today's POC and **VAH** (null → left out).
- **Choice:** the nearest level **above** the entry whose distance is ≥ `TargetR` × (entry − widened). It is computed by `structuralTargetLong(entry, riskDistance, targetR, levels)` (§12.8). [SESX: `structuralTarget`, below the entry]
- **Skips:**
  - `DevProfileDataStream != 1` → `profile stream not data1` (Error once, then Info).
  - No level qualifies → `no target clears hurdle`, detail `levels(<n>) needTicks(<n>)`, `risk$/ct(<x>)`, rule `TargetR=<v>`.
- **Profiles used:** the base's Own RTH profiles only. No MultiCharts volume profile on Data1 is needed in either target mode. The `RMultiple` default reads no profile at all.
- **Behaviour change (P-10, decided):** today LELX takes a structural target from its confluence scanner (`trySelectTarget`, L785–856) and skips the entry with `no target clears hurdle` when no level clears `ProfitFactor` × the risk. With P-1's default `RMultiple`, the target is always 2 R, so `no target clears hurdle` can fire only in `Structural` mode, and setups skipped today are taken.

### 12.4 Host CVD (Data1), replacing the Data2 cumulative-delta chart

#### 12.4.1 Source

- **Engine.** The T-OF1 host flow engine on Data1: `OrderFlowEnabled = true` in `Create()`, with `Footprint(ago)`, `BarDelta(ago)` and `CumDelta(ago)` (`_CustomSignal` L2914–2935). It reads Data1 only.
- **Per-bar delta** = buy − sell. MultiCharts .NET exposes no trade aggressor side, so buy and sell are approximations, taken from the first source in this chain that works (`_CustomSignal` L1966–1972; `_OrderFlow` L408–434):
  - `Quote`, quality High: Lee-Ready on 1-tick Trade/Bid/Ask DataLoader streams, only with `FlowSource = DataLoader`;
  - `TickRule`, quality Medium;
  - `BarUpDown`, quality Low: `Bars.UpTicks[0]` and `Bars.DownTicks[0]` against the bar total `Bars.Ticks[0]`, under Build Volume On = Trade Volume, with the zero-tick rule of §2.9;
  - `Unavailable`.
- **McBidAsk** stays `Off` (the `FlowCfg` default, `_OrderFlow` L87). §12 does not use it, so `RecalcPending` stays false for the whole run (§2.8 item 8). The guard is still coded (step 8 of §12.3).
- **Build Volume On.** `_VolumeProfileBase.StartCalc` reads the typed `Bars.Info` volume basis. A **futures** Data1 on **Tick Count** writes the `VolumeBasisError` Error (`Futures data stream … Build Volume On must be Trade Volume …`, `_OrderFlow` L488–492) and throws at StartCalc. LELX must not catch it or work around it. On a non-futures chart Tick Count is not refused and logs no warning. `BarUpDown` then has no usable split, so the CVD values are `Unavailable` and the setups skip with `flow quality`. LELX is a futures study, so that case is a misuse, not a mode.
- **Inputs** (§12.6): `FlowSource` (`EFlowTickSource`, default `DataLoader`), `MinFlowQuality` (`_OrderFlow.FlowQuality`, default `Medium`, D3), `CvdReset` (`_OrderFlow.ResetMode`, default `Session`), `CalibSessions` (20). These are the same four inputs and defaults as SESX (§6.5).
  - With `FlowSource = DataLoader` on history the host requests 1-tick Trade/Bid/Ask data from the feed. §10 D2 rules that out for Analyst's 2024 acceptance, so every native run uses `FlowSource = None` (§12.8).

#### 12.4.2 Reset and the same-period rule

- **Default `CvdReset = Session`.** The CVD period is the Globex trading day (`flowSessionKey` = `tradingDayKey`, with the boundary at 18:00 ET = 17:00 CT). That is the same period LELX's RB-41 test uses today (`LelxRules.sameGlobexSession`, L583), so the default "same period" meaning does not change.
- **`Rth`:** RTH bars form one period and the ETH bars of that Globex date another (§6.2 item 4).
- **Rule** (copied from §6.2 item 4; helper `_DeltaDivRevFuturesSESX.samePeriod`, SESX L317):
  - The swing at `ago = k` and the previous swing at `ago = prevAgo` are compared only when `Footprint(k)` and `Footprint(prevAgo)` are non-null and their `ResetKey`s are equal.
  - A null footprint skips with `flow quality`, detail `footprint(<ago>) null`.
  - Unequal keys skip with `cvd across reset`, detail `swingKey(…) prevKey(…)`, rule `CvdReset=<v>`. This replaces the `GlobexDate` comparison at L583–588.

#### 12.4.3 Reading and the divergence test (long)

`decide()` runs these steps in order. Each failure writes its skip and returns:

1. **Stall or lower low:** `stallOrLowerLow(swingLow, prevLow, EqualLowTicks, tick)`, i.e. swingLow ≤ prevLow + EqualLowTicks × tick. Failure → `higher low not stall` (as today). [SESX: `stallOrHigherHigh`]
2. **Same period,** §12.4.2.
3. **CVD values:** `cS = CumDelta(k)`, `cP = CumDelta(prevAgo)`, `c0 = CumDelta(0)`. Each must pass `_DeltaDivRevFuturesSESX.cvdUsable(IsAvailable, Truncated, Developing, (int)Quality, (int)MinFlowQuality)`, meaning available, not truncated, not developing, and quality ≤ the minimum. Otherwise skip with `flow quality`: `cvd(swing|prev|now) src(<Source>) q(<Quality>) min(<MinFlowQuality>)`, plus ` truncated` or ` developing` when set (SESX `cvdOk` L671–677).
4. **Calibrator ready**, else `warm-up` with `calibrator(absDelta) sessions(<k>/<need>)`.
5. **Bullish divergence:** `minRise = _DeltaDivRevFuturesSESX.minDeltaFall(DeltaRiseMult, m_absDelta.Percentile(0.5))` (the formula is side-neutral), then `bullishDivergence(cS, cP, minRise)`, i.e. **cS ≥ cP + minRise**: an equal or lower price low with a higher CVD. Failure → `no divergence`, detail `cS(…) cP(…) need(<cP + minRise>)`, rule `DeltaRiseMult=<v>`. The boundary is inclusive, as today (L613 rejects only `cS < cP + MinDeltaRise`). [SESX: cS ≤ cP − minFall]
6. **Momentum:** `cvdRising(c0, cS)`, i.e. c0 > cS. Failure → `cvd not rising` (as today, L620). [SESX: c0 < cS]
7. **No chase:** `noChaseLong(close, swingLow, MaxEntryDistanceTicks, tick)`: close ≥ swingLow, else `close below swing`, and close − swingLow ≤ MaxEntryDistanceTicks × tick, else `chase`. Both keys are kept.
8. **Bullish close:** when `RequireBullishClose` is set, close > open, else `close not bullish`.
9. **Gates,** after the signal (§6.2 item 8 order), as SESX L640–650, in this order:
   1. `!IsRth()` → `not RTH`;
   2. Data2 daily missing (`!IsExist(2)`) → `logMissingData("Data2 daily")`;
   3. `ensureFloor()` (first call) → no cost row: one startup `Warning` naming the symbol and that no cost floor applies; the strategy continues and the stop is not widened. Has a cost row: floor as before; if that floor is still unknown, `requireCostFloor(1)` writes one `Error` with `unknown-field:cost` and throws (no skip in either case; rev 1.10);
   4. `MaxEntriesPerSession` with `TradesToday` → `session entry limit`;
   5. `rollOn(1)` → `roll day` (only with `RollDetection = Table`, P-11);
   6. `entryCutoff()` → `entry window (flat-by)`.
10. **Stop, floor, size, target and GX**, in this order (LELX L720–775 today; §12.3):
    1. `entry = Close[0]`;
    2. `structural = ddrLeStructuralStop(swingLow, StopBufferTicks, tick)`;
    3. `stopBeyondEntry(true, entry, structural)` fails → `stop wrong side`; **rev 1.12:** `stopOk(BUY, entry, structural, tick)` on the rounded structural stop, and `stopOk` again on the rounded widened stop after item 6 (§2.6 item 7);
    4. **BigPointValue missing or not positive** → `point value missing` (kept from today, L726–732; SESX has no such check);
    5. `ensureFloor()` again (returns at once when the floor is known, or when the symbol has no cost row) → no cost row: the `Warning` was already written once at startup, no cost floor applies, the strategy continues and the stop is not widened. Has a cost row: floor as before; if that floor is still unknown, `requireCostFloor(1)` writes one `Error` with `unknown-field:cost` and throws (no skip in either case; rev 1.10);
    6. `widened = _POCPullbackLELX.widenStop(true, entry, structural, m_floorTicks, tick)`; `risk = riskPerContract(entry, widened, BigPointValue)`;
    7. **`m_streamBad`** (`TargetMode = Structural` and `DevProfileDataStream != 1`) → `profile stream not data1`, inside the structural-target choice (SESX `structuralLevel` L684–691). Otherwise choose the level; none qualifies → `no target clears hurdle`; set `targetPts = level − entry`;
    8. `RecalcPending` → `noteSkip("flow recalc pending")`;
    9. `q = proposeSize(+1, entry, structural, widened)`; q < 1 → return (the sizer logged `size 0 (<bind>)`);
    10. `m_le.Send(q); armExit(…);` then the K7 `journalArm`.

**Threshold (P-2).** The fixed `MinDeltaRise` (default 0, in delta-chart contract units, L194) is replaced by the self-calibrated `DeltaRiseMult` (default 1.0) × the median |bar delta| of the `absDelta` calibrator. This is the same rule and default as SESX `DeltaFallMult` (D3), and it scales across ES, MES, NQ and MNQ. `DeltaRiseMult = 0` gives exactly today's default test (cS ≥ cP).

**Calibrator** (SESX L575–581). On every closed RTH Data1 bar that is not a roll bar, after the decision phase: if `BarDelta(0)` is available, not developing and its quality is ≤ `MinFlowQuality`, add |delta| under `tradingDayKey(Bars.Time[0])`. It is ready after ceil(`CalibSessions` / 2) completed sessions (§2.5).

#### 12.4.4 Warm-up

- **Pivot:** `2 × PivotStrength` bars.
- **Calibrator:** ceil(`CalibSessions` / 2) completed RTH sessions, which is 10 at the default. `CalibSessions` ≥ 5 is enforced, so at least 3 completed sessions are always needed.
- **First, possibly partial, CVD period of a run:** it can never trade. Any swing in it fails the calibrator readiness check (step 4), because a period cannot be both the first one seen and come after 3 completed sessions. No extra rule is needed.
- **Ring:** `FlowCfg.MaxBars` keeps 5000 closed bars, about 3.6 Globex days of 1-minute bars. A swing whose period began before the oldest kept bar reads `Truncated` and is skipped with `flow quality … truncated`. A previous swing older than the ring has a null footprint and is skipped with `flow quality … footprint(<ago>) null`. The one-day `Session` period is always inside the ring on 1-minute bars.
- **Recalc:** StartCalc rebuilds every counter, the calibrator and the swing state (§2.2 step 7), so a replayed bar cannot register a swing twice.

#### 12.4.5 The Data2 requirement (P-5, P-4)

- **Recommended: remove the Data2 cumulative-delta chart entirely.**
  - LELX no longer calls `BarsOfData(2)` for delta and no longer checks `Info.Resolution.DeltaType`.
  - The `delta unavailable` key, the "Data2 is not setup as a cumulative delta chart." Error and throw, and `logMissingData("Data2 cumulative delta")` are deleted.
  - **Data2 becomes the daily series** for ADV20, with `AdvDataStream` default **2** (`DEFAULT_ADV_DATA_STREAM` 3 → 2, as §10 D11 for the seven D-10 files).
  - A missing Data2 is `data series missing` (`logMissingData("Data2 daily")`), and ThreeCap already stops at StartCalc without a daily stream.
  - **Migration note for saved charts:** a chart with the delta chart at Data2 and the daily at Data3 must drop the delta series and move the daily to Data2. Setting `AdvDataStream = 3` on such a chart is **not** enough: Data2 would then be an unused delta series.
- **Alternative, not recommended:** keep an optional `CvdCrossCheckStream` input (int, default 0 = off). When ≥ 2 it reads `BarsOfData(n).Close[…]` at the three swing points and writes one Debug line per evaluated swing with both values. It never changes a decision. This keeps permanent code for a one-time check, so the recommendation is to do the parity check with a scratch probe instead (K-L12).

### 12.5 Skip keys, CFG line and logs (LELX after D10-4)

All host skips go through `logSkip(ETraceLevel.Info, "<key>", skipDetail(body, risk$/ct, rule))`, so every detail ends with ` risk$/ct(<x|NA>) rule(<input or rule>=<value>)`. Errors use the Error overload. Keys are fixed strings with no measured values. They are rate-limited per key per trading day and counted in the daily summary (§2.9). `NA` is used before a stop exists. The skips after widening (`no target clears hurdle`, the sizer's `size 0 (<bind>)`) print the dollar risk per contract on the widened stop.

| Key | Status in D10-4 | Detail (besides risk$/rule) / rule |
|---|---|---|
| `higher low not stall` | kept | `low(…) prevLow(…) stallLimit(…)` / `EqualLowTicks=` |
| `flow quality` | **new** | §12.4.3 step 3, or `footprint(<ago>) null` / `MinFlowQuality=` |
| `cvd across reset` | kept, new detail | `swingKey(…) prevKey(…)` / `CvdReset=` |
| `warm-up` | **new** | `calibrator(absDelta) sessions(<k>/<need>)` / `CalibSessions=` |
| `no divergence` | kept, new rule | `cS(…) cP(…) need(…)` / `DeltaRiseMult=` |
| `cvd not rising` | kept | `c0(…) cS(…)` / `c0>cS` |
| `close below swing`, `chase`, `close not bullish` | kept | as today |
| `not RTH` | kept, new detail | `time(<bar time>)` / `RTH only` |
| `data series missing` | **new** (Error) | `logMissingData("Data2 daily")` |
| `no-cost-floor` | **removed** (rev 1.9, #216) | an unknown floor is no longer a skip. Rev 1.10: a symbol with no cost row writes one startup `Warning` naming the symbol and that no cost floor applies, and keeps running with stops not widened; an unknown floor on a symbol that has a cost row still makes `requireCostFloor(1)` write one `Error` with `unknown-field:cost` and throw |
| `session entry limit` | kept, new detail | `entries(<n>)` / `MaxEntriesPerSession=` |
| `roll day` | **new** | `Data1 is on a roll: no entry` / `RollDetection=` |
| `entry window (flat-by)` | kept, now `noteSkip` | GX cutoff (§12.3) |
| `stop wrong side` | kept | `entry stop side` / `StopBufferTicks=`. **Rev 1.12:** `entry(<e>) <structural\|widened>(<s>) not 1 tick below the entry`, `risk$/ct(<x\|n/a: reason>)`, rule `StopBufferTicks=` (structural) or `CostFloorTicks=` (widened) (§2.9) |
| `flow recalc pending` | **new** (`noteSkip`) | none |
| `size 0 (<bind>)` | kept (written by the sizer) | the `SIZE … skipped` line with `risk$/ct` |
| `no target clears hurdle` | kept, `Structural` only | `levels(<n>) needTicks(<n>)` / `TargetR=` |
| `profile stream not data1` | **new**, `Structural` only | `DevProfileDataStream(<n>) must be 1` |
| `point value missing` | kept | as today (L726–732) |
| `delta unavailable`, `position open`, `order pending` | **removed** | There is no Data2 delta any more. The decision runs only when flat, and the market entry has no ticket. |

- **CFG line** (§2.10), once on the first closed bar, as SESX `writeCfg` (L772–): `CFG DDRLE _DeltaDivRevFuturesLELX side(long) tf(…) data2(daily|missing) data3(…) profile(own-rth|default …) htfVwap(…) flow(on src=<FlowSource> minQ=<MinFlowQuality> reset=<CvdReset>) floor(<ticks>|unknown) sizer(…) gx(target=<TargetR>R|level control=<ExitControl>/<N> <mapped>)`, followed by every input as name=value. **Rev 1.12:** ` tick(<t>) tickDp(<d>)` follows `tf(..)` (§2.10).
- **Debug traces:** the per-swing Debug lines stay (`pivot …`, `swing confirm …`, `div pass … cS cP c0 need`), each guarded with `traceOn(ETraceLevel.Debug)`.

### 12.6 Inputs after D10-4 (each its own `[Input]`; header §17 documents each)

| Input | Type | Default | Units | Constraints | Behaviour |
|---|---|---|---|---|---|
| `PivotStrength` | int | 3 | bars | ≥ 1 | Swing low confirmed at `ago = k`. Unchanged. |
| `EqualLowTicks` | int | 1 | ticks | ≥ 0 | Stall tolerance above the previous swing low. Unchanged. |
| `DeltaRiseMult` | double | 1.0 | × median \|bar delta\| | ≥ 0 | Replaces `MinDeltaRise` (P-2). 0 = cS ≥ cP. |
| `MaxEntryDistanceTicks` | int | 8 | ticks | ≥ 1 | No chase. Unchanged. |
| `StopBufferTicks` | int | 1 | ticks | ≥ 0 | Structural stop = swing low − buffer. Unchanged. |
| `RequireBullishClose` | bool | true | n/a | n/a | Unchanged. |
| `TargetMode` | `EDdrTarget` | `RMultiple` | n/a | n/a | `RMultiple` or `Structural` (§12.3.1). The enum is the existing `EDdrTarget` (SESX L9), and LELX is in the same namespace. Decided through P-1 (the SESX `TargetMode` of §6.5; §10 D5 / D8: `TargetR` 2.0, structural targets opt-in). |
| `TargetR` | double | 2.0 | R | > 0 | GX single-target distance, and the `Structural` hurdle. Replaces `ProfitFactor` (same default, D5). |
| `MaxEntriesPerSession` | int | 0 | entries per Globex day | ≥ 0 | 0 = unlimited (D9). It counts `TradesToday`. Replaces `OneTradePerGlobexDay` (false = unlimited). P-3. |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | not checked (negative = 0) | Entry cutoff before the GX flat-by (§12.3). P-3. |
| `ExitControl` | `EExitControl` | `None` | n/a | n/a | GX control arm (§12.3). Shared D-10 input, decided in §2.7 / §2.11. |
| `ControlExitBarsM1` / `M5` / `M15` / `H1` / `D1` | int | 30 / 12 / 8 / 6 / 5 | bars | not range-checked (≤ 0 = off) | GX §4.9. On 1-minute Data1, `M1` = 30 applies. Shared D-10 inputs, decided in §2.7 / §2.11 (owner-approved 2026-11-11). |
| `FlowSource` | `EFlowTickSource` | `DataLoader` | n/a | n/a | Copied to `FlowTickSource`. `None` = BarUpDown only, with no tick requests. |
| `MinFlowQuality` | `_OrderFlow.FlowQuality` | `Medium` | n/a | n/a | D3. `Low` admits BarUpDown (mechanics only). |
| `CvdReset` | `_OrderFlow.ResetMode` | `Session` | n/a | n/a | §12.4.2. |
| `CalibSessions` | int | 20 | completed RTH sessions | ≥ 5 | §2.5 calibrator window. |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as today | ThreeCap, 0 (class default 0.5), **0.01**, **0.2**, 2, **2** (P-4; 3 today) | fraction 0–1 (1 = 100%) for the three Pct inputs; contracts; Data index | the sizer's own handling (§2.11) | The #159 sizer. These six may share one §17 block. |

- **Removed:**
  - `ProfitFactor` (→ `TargetR`) and `MinDeltaRise` (→ `DeltaRiseMult`);
  - `AllowOutsideRth` and `AllowAsia` (entries are RTH-only through `IsRth()`; today's defaults are already RTH-only, false / false);
  - `OneTradePerGlobexDay` (→ `MaxEntriesPerSession`);
  - `FlatMinutesBeforeClose` (→ the GX `FlatBy` and `NoEntryMinutesBeforeFlat`);
  - `TargetScanCount`, `ProfileLookback`, `HvnStrengthFloor` and `TargetAtTouch` (P-1).
  - Saved workspaces that set removed inputs lose those values when the signal is re-inserted.
- **`TraceLevel`** stays the base input. There are no input classes, and the inherited VP base inputs are not redeclared.
- **Out of range:** `ddrLeInputProblem(pivotStrength, equalLowTicks, deltaRiseMult, maxEntryDistanceTicks, stopBufferTicks, targetR, maxEntriesPerSession, calibSessions)` returns the first problem as `"<Input>(<value>) must be <range>"`, or null. It mirrors SESX `ddrInputProblem` (L385–397). StartCalc logs the Error and throws (§12.2). Nothing is clamped.
- **Header.** Replace LELX's `/// <summary>` block (L8–25) with the 22-section header of §2.1:
  - §1: `Catalogue ID: none (owner variant of OF-05)` and `Rules version: D-10 spec rev 1.7 §12`;
  - §4: the walkthrough of §12.7;
  - §8 Data: Data1 1-minute with Build Volume On = Trade Volume, and Data2 daily; no delta chart;
  - §17: the seven-line block for every input above;
  - §21: the §12.5 keys;
  - §22: the old Data2-delta / raw-order design, marked "superseded by D-10 spec rev 1.7 §12".
  - Keep the "Long only" statement in §1 or §6.

### 12.7 Lifecycle walkthrough (header §4 text)

1. **On each closed 1-minute bar,** GX first manages any open trade (stop, target, flat-by). The strategy then checks whether the bar three bars back is a swing low.
2. **When it is,** the strategy compares it with the previous swing low in the same cumulative-delta period (the same Globex day by default). The new low must be equal or lower. Cumulative delta, which the strategy builds from Data1's own bars, must be higher at the new low than at the old one by at least one typical bar's delta, and must still be rising now. Price must be no more than 8 ticks above the low, and the bar must close up.
3. **Entry.** In RTH only, and not in the last 25 minutes before the flat-by or on a roll day, it buys at the next bar's open. The size comes from the three-cap sizer.
4. **Exit.** The stop is one tick below the swing low, widened to the instrument's cost floor. The target is 2 R. GX holds both, so there is no break-even, trail or partial exit. Anything still open is closed five minutes before the regular session ends (14:55 Chicago time for the CME index futures, earlier on early-close days).
5. **Next swing.** Whatever happens, the new swing becomes the reference for the next one. The strategy never sells short.

### 12.8 Tests

**Headless (Coder; CI suites):**

1. **`tests/RootStrategyTests`, rule helpers.** Add MC-free `public static` LE helpers inside LELX's existing `// <rb-pure>` region (extracted as `LelxSession` by `gen.sh` L31; no `gen.sh` change):
   - `swingLowAt(double[] lows, int k)`;
   - `stallOrLowerLow(swingLow, prevLow, equalLowTicks, tick)`;
   - `bullishDivergence(cS, cP, minRise)`;
   - `cvdRising(c0, cS)`;
   - `noChaseLong(close, swingLow, maxTicks, tick)`, which returns which test failed;
   - `bullishClose(close, open)`;
   - `ddrLeStructuralStop(swingLow, bufferTicks, tick)`;
   - `structuralTargetLong(entry, riskDistance, targetR, levels)`, which returns NaN when no level qualifies;
   - `ddrLeInputProblem(...)`.

   Cases:
   - a truth table for each helper, including the equality boundaries (cS = cP + minRise passes; c0 = cS fails; close − low = max × tick passes);
   - explicit mirror checks against `DdrSeRules` where a mirror exists, e.g. `bullishDivergence(a, b, m) == bearishDivergence(−a, −b, m)` and `stallOrLowerLow(l, p, e, t) == stallOrHigherHigh(−l, −p, e, t)`;
   - `structuralTargetLong` takes the nearest qualifying level above the entry and ignores levels below the entry or inside the hurdle;
   - each out-of-range input names that input.

   `samePeriod`, `cvdUsable` and `minDeltaFall` are reused from SESX and are already tested.
2. **`tests/RootStrategyTests`, source pins to update.** These pins describe the old LELX and must change in the same PR:
   - L241–244 (RB-14): LELX has exactly **1** `Contracts.UserSpecified` order (the entry) and no `m_lxStop`, `m_lxTgt`, `m_lxFlat`, `OrderCreator.Stop` or `OrderCreator.Limit`. LELX2 keeps its 5.
   - L543–553 (RB-40 / RB-41 LELX pins): retire the LELX parts and keep LELX2's. Replace them with pins for `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = flatByExchangeHhmm(-1)`, `gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)`, and `samePeriod(` over `ResetKey`.
   - L782: LELX contains no `BarsOfData(2)`, no `DeltaType` and no `"Data2 cumulative delta"`, and does contain `logMissingData("Data2 daily")`.
   - L1237: the LELX `AdvDataStream` default is 2 (decided, P-4). The same row drives T9 (L1251, `DEFAULT_ADV_DATA_STREAM = 2;`) and T10 (L1252, the header-17 text `AdvDataStream 2` and `… at Data2.`), so LELX's header §17 must say `AdvDataStream 2` and name Data2.
   - L1688: retire this pin (it guarded the D10-2 PR and fails on any LELX comment that mentions D10-2).
   - **L1694–1698 (D4 order in `enterLong`):** L1695 reads `Body(sL, "private void enterLong(")`, and L1697 looks for `LelxRules.MinProfit(` and `m_stopPrice = stopPrice;`. `enterLong` becomes `decide()`, and the hurdle and `m_stopPrice` are deleted (P-1). Replace with a body over `private void decide()` and the order `stopBeyondEntry(true, entry, structural)` → `ensureFloor()` → `widenStop(true, entry, structural, m_floorTicks, tick)` → `proposeSize(+1, entry, structural, widened)` → `m_le.Send(q)` → `armExit(` → `exitPlan(BUY,` → `journalArm(` (§12.4.3 step 10).
   - **L1702:** requires `enL.Contains("m_stopPrice = stopPrice;") && enL.Contains("m_lxStop.Send(stopPrice, qty);")`. Both are deleted. Replace with: `decide()` has no `m_lxStop`, `m_lxTgt` or `m_lxFlat` send, the file has no `OrderCreator.Stop` / `OrderCreator.Limit`, and `armExit` sets `GxConfig.InitialStop = EInitialStop.EntryProvided;` and calls `exitPlan(BUY, entry, structural, q,`.
   - **L1703–1706:** kept (`ensureFloor`, the StartCalc floor reset, no per-bar Info skip traces).
   - **L1707–1708 (skip-key loop):** drop `"delta unavailable"`, `"position open"` and `"order pending"` (§12.5 removes them). Keep `"stop wrong side"`, `"point value missing"`, `"higher low not stall"`, `"cvd across reset"`, `"no divergence"`, `"cvd not rising"`, `"close below swing"`, `"chase"`, `"close not bullish"`, `"not RTH"` and `"session entry limit"`. `"no target clears hurdle"` is kept, but it moves from `enterLong` to the `Structural` target choice. Add the new keys `"flow quality"`, `"warm-up"`, `"roll day"`, `"profile stream not data1"` and the `noteSkip` keys `noteSkip("flow recalc pending")` and `noteSkip("entry window (flat-by)")` (written with `noteSkip` after D10-4, §12.5, as SESX L730), plus `logMissingData("Data2 daily")`. `"no-cost-floor"` is not in the loop: it was removed by #216 (rev 1.9). Rev 1.10: a symbol with no cost row writes one startup `Warning` naming the symbol and that no cost floor applies, and keeps running with stops not widened; it is not a skip. A symbol that has a cost row keeps the floor as before, and an unknown floor on such a symbol still logs an `unknown-field:cost` Error and throws through `requireCostFloor(1)`.
   - L1711–1717: kept (no sizing caps; the `widenStop` / `riskPerContract` / `stopBeyondEntry` value checks).
   - **L1719–1721 (K7):** require `journalArm("LEDDR", close, stopPrice, target.orderPrice)` **before** `m_le.Send(qty);`, once. Replace with the new order of §12.3 step 10: `m_le.Send(q);` comes **first**, then `armExit(`, which calls `exitPlan(BUY,`, and then exactly one `journalArm(<entry name>, entry, widened,` with the entry order name (`DDRLE`, decided P-7). The file contains exactly one `journalArm(` call and no `journalArm("LEDDR"`.
   - **L1722–1723:** `enL.Contains("m_stopPrice = stopPrice;")`, `enL.Contains("double stopPrice = _POCPullbackLELX.widenStop(true, close, structural, m_floorTicks, tick);")` and the index before `iArm`. Replace with: `decide()` contains `double widened = _POCPullbackLELX.widenStop(true, entry, structural, m_floorTicks, tick);`, and `journalArm(<entry name>, entry, widened,` comes after it, so the journal's initialStop is the widened stop.
   - L1724–1733: kept (the `_CustomSignal` journal-arm source and the widenStop value checks use no LELX text).
3. **New pins:**
   - `[IOGMode(IOGMode.Disabled)]\s*public class _DeltaDivRevFuturesLELX : _VolumeProfileFuturesBase`;
   - `OrderFlowEnabled = true` in `Create()`;
   - `FlowTickSource = FlowSource;` and `FlowCfg.ResetMode = CvdReset;` before `base.StartCalc()`, and `sizerNeeds(` before `base.StartCalc()`;
   - `exitBar();` after the closed-bar guard in `CalcBar`;
   - the `GxConfig` lines of §12.3 (`EntryProvided`, `SingleTarget`, `EBreakEven.Off`, `ETrailMode.None`, `ERollExit.FlattenBeforeSplice`);
   - **no `EOrderAction.SellShort` and no `EOrderAction.Sell` entry** in LELX (long only);
   - no `Enum.Parse`, no `GetProperty("`, no `StreamWriter`, no `static` mutable field;
   - every `logSkip("` line uses `skipDetail(` or `skip(`;
   - no key contains a digit except the two named in §2.9.
4. **`tests/OrderFlowTests`, host-CVD parity, headless.** New cases DDR-H1 … H5, written in `Program.cs` against `FlowEngine` with `VolumeBasis.TradeVolume` and `Regime.BarsOnly` (the `FlowSource = None` path). No change to `_OrderFlow`.
   - **H1 (reference definition):** over a Globex day of known up/down bars, `CumDelta(ago)` equals the running Σ(up − down) since the reset at every `ago`. That is what a MultiCharts up/down cumulative-delta series would show. The real Data2 chart is compared natively (K-L12).
   - **H2:** `Session` vs `Rth` reset keys over two days. RTH bars share the Globex date key, and the ETH bars of the date share key + 1 tick. `samePeriod` gives 3 across keys.
   - **H3:** a zero-tick bar inside the period keeps `CumDelta` available at `Low` with `Unbooked` > 0 (§2.9). The LE divergence helpers then give the expected answer on those values.
   - **H4:** `MaxBars` 10 with a 15-bar period gives `Truncated`, and `cvdUsable` is false.
   - **H5:** one bar with up + down above the total makes the period `Unavailable`, and `cvdUsable` is false.
5. **Other suites:** `tests/SandboxCompile`, `GxMcCompile`, `RepoLintTests` and `VpHelperTests` stay green. **`tests/VpHelperTests` changes (rev 1.8):** L640 requires `strip("_DeltaDivRevFuturesLELX.Strategy.CS").Contains("UsesConfluenceZones = true;")`, and P-1 (decided) deletes that line (L255). Drop the LELX half of that check and keep the `_VolumeProfileTest1` half. `LelxRules` itself is unchanged, so the `LelxRules` cases (L12–78) need no edit.

**MiniPC native K-items (Analyst, after Coder's PR).**

Ground rules:
- MultiCharts Offline; charts, workspaces and studies not saved; no QuoteManager Edit Data; no download.
- Bar Magnifier off. Build Volume On = Trade Volume on every series. Time zone Exchange.
- **`FlowSource = None` on every run**, because D2 rules out DataLoader tick requests.
- Data through 2024-12-31 only.
- Report bar times, order names, counts and the **sign** of net P&L only. No prices, equity or dollar values.
- After the compile, the signal is removed and inserted fresh (old builds stay on charts), and `TraceLevel` and the inputs are set again.

Charts:
- **Main chart:** Data1 `@ES` 1-minute, 2024-01-02 → 2024-12-31; Data2 `@ES` daily. No MultiCharts volume profile is needed in `RMultiple` mode. For K-L1 the same chart is repeated on `@NQ`, `@MES` and `@MNQ`.
- **Parity chart** (K-L12): Data1 `@ES` 1-minute, 2024-11-05 → 2024-12-31; Data2 `@ES` 1-minute cumulative delta (the #210 recipe series); Data3 daily. Bid/ask history starts 2024-10-28.

| # | Settings | Pass |
|---|---|---|
| K-L1 | defaults except `FlowSource = None` | It compiles. StartCalc has no exception. One `INSTR` line per root (tick 0.25; floor ES 14 / NQ 19 / MES 20 / MNQ 35 ticks) with no `mismatch` or `unknown-field`. One `CFG DDRLE` line listing every §12.6 input, with `flow(on src=None minQ=Medium reset=Session)` and `gx(target=2R control=None/30 …)`. `GX FLATBY resolved(1455)` in the Central zone. 0 Errors. No `Data2 cumulative delta` text anywhere. |
| K-L2 | `@ES` Data1 Build Volume On = **Tick Count** (Format Instrument, not saved) | The `VolumeBasisError` Error line, and the study stops at StartCalc. Trade Volume is restored afterwards. |
| K-L3 | as K-L1 (`MinFlowQuality = Medium`) | **0 entries.** The skip summary shows `flow quality` with `src(BarUpDown) q(Low)` and no `delta unavailable`. |
| K-L4 | `MinFlowQuality = Low` (**mechanics only, BarUpDown**), each root | ≥ 1 `DDRLE` entry on at least one root. Only Buy entries and GX sell exits, and the position is never negative. Every GX ARM initial stop is ≥ the floor and equals the host's widened stop. The target is TargetR × the planned R, measured from the **planned entry** and rounded away from it: planned target = plannedEntry + TargetR × (plannedEntry − widened), rounded up to the next tick (GX `RoundAway`, `_GenericExit` L750–760; the R target is planned from the planned entry and the planned R, L835 and L861). This is the same value as the K7 journal target (§12.2). The stop, by contrast, is re-anchored on the fill (`HandoverStop`, `_CustomSignal` L7621; `_GenericExit` L737), so the stop distance equals the planned stop distance unless the fill differs from the planned entry. Check the target level indirectly: the target-exit order names and fill bar times, with no prices reported. Every `SIZE` sized line has q ≥ 1 and a bind name. If all roots show 0, rerun once with the §7.2 A-4 style forced settings (`PivotStrength 1`, `EqualLowTicks 20`, `DeltaRiseMult 0`, `MaxEntryDistanceTicks 40`, `RequireBullishClose false`), labelled as forced. If that still shows 0, record "not evidenced". |
| K-L5 | as K-L4 | Each `EXIT CLOSE` reason is a stop, target, flat-by or fill-bar stop. No position is open after 14:55 CT on a regular day. On the calendar's early-close days in the window (CME 2024-11-29 and 2024-12-24), any open trade closes at that day's early cutoff with the ` - flat-by early close:` suffix, and no entry fills after the early cutoff minus 25 minutes. If no trade is open on those days, report "not exercised" (GX's own early-close tests cover it). |
| K-L6 | as K-L4 | No entry fills at or after cutoff − 25 minutes (14:30 CT on a regular day). The `entry window (flat-by)` count is reported and the Journal cutoff note is present. |
| K-L7 | as K-L4 + `ExitControl = FixedBars` | `CONTROL-BARS tf(1 min) mapped(M1) bars(30)`. Every exit comes ≤ 30 bars after the fill, or earlier by the stop or the flat-by. |
| K-L8 | any run | Report any bar where the stop and the target were both in range: the reason is the stop (GX §4.10), and the position never goes below 0. |
| K-L9 | `SizingMode = FixedContracts`, 2 | Every entry quantity is 2. A `size 0 (<bind>)` line names its cap and `risk$/ct(`. |
| K-L10 | all runs | Each `SKIP <key>` appears at most once per key per trading day. Each host detail contains `risk$/ct(` and `rule(`. **Exempt** are the `noteSkip` keys `entry window (flat-by)` and `flow recalc pending`: `noteSkip` writes no line (`_CustomSignal` L5643–5647; §2.9 lists them as "noteSkip only" or "noteSkip"), so they appear only in the daily summaries. The sizer's `size 0 (<bind>)` line has `risk$/ct(` and its own `bind(` (A-8). The daily summaries exist. |
| K-L11 | `TraceLevel = Journal` | One journal row per entry, with plannedEntry, initialStop (= the widened stop), target and riskTicks filled (the K7 columns, from `exitPlan` plus the replacing `journalArm`, §12.2). |
| K-L12 | parity chart, scratch probe (P-5, P-8) | A **scratch** strategy, `_ScratchDdrCvdParity` (MiniPC only, never committed, deleted afterwards). It is `: _VolumeProfileFuturesBase` with `OrderFlowEnabled = true` and `FlowTickSource = None`, and on every closed Data1 bar it appends one CSV line with per-line `File.AppendAllText`: the bar time, the host `BarDelta(0)`, the host `CumDelta(0)` value, source and quality, and Data2 `Close[0]` and `Close[0] − Close[1]` (same session). Report only counts and ratios: bars compared; the share of bars whose per-bar delta has the same sign (host vs the Data2 change); the share with equal values; the correlation; whether the Data2 series resets at the 17:00 CT Globex open; and, for the LELX swings in the window, how many bullish-divergence decisions (step 5) agree. **Report-only** (P-8). Differences are expected wherever the Data2 chart classifies buy and sell from bid/ask while the host uses up/down ticks. |

#### 12.8.1 MiniPC native results, 2026-12-21 (Analyst; EttienneMiniPC, Offline, 2024 data only)

Counts, bar times and ratios only. No prices, equity or dollar values.

**R1 vs R3 on `@NQ`, `@MES`, `@MNQ` (`_DeltaDivRevFuturesLELX`, `FlowSource = None`; log `MCSignal20261221-144152-23968.csv`).** Data1 1-minute, 2024-11-05 → 2024-12-31, Build Volume On = Trade Volume; Data2 daily, 2024-07-01 → 2024-12-31.

| Run | Root | `MinFlowQuality` | Cost floor (`INSTR`) | Entries | Result |
|---|---|---|---|---|---|
| R1 | `@NQ` | Medium | 19 ticks | 0 | Sessions gated on `flow quality` (`BarUpDown`, `Low`), as K-L3 expects. |
| R1 | `@MES` | Medium | 20 ticks | 0 | Same as above. |
| R1 | `@MNQ` | Medium | 35 ticks | 0 | Same as above. |
| R3 | `@NQ` (run `fc0563ea`) | Low | 19 ticks | 0 | Flow gate open; setups removed by the chase, close and warm-up gates. |
| R3 | `@MES` | Low | 20 ticks | 4 | Flow gate open; 4 `size 0` skips; other candidates removed by chase (26), close (17) and warm-up (11). |
| R3 | `@MNQ` (run `139d2e04`) | Low | 35 ticks | 0 | Flow gate open; setups removed by the chase, close and warm-up gates. |

- All 6 runs: 0 Errors. The `INSTR` floors match the M-INSTR table (NQ 19, MES 20, MNQ 35 ticks). Under R1, 37 sessions were gated on flow quality.
- **K-L3** (R1, `MinFlowQuality = Medium`): 0 entries on all three roots, as required. **K-L4** (R3, `MinFlowQuality = Low`, mechanics only, `BarUpDown`): `@MES` has 4 `DDRLE` entries, so the "≥ 1 entry on at least one root" condition is met on `@MES`; `@NQ` and `@MNQ` show 0 without forced settings. The K-L4 stop, target and side checks and K-L5 … K-L11 are not recorded here.
- **Operational note:** Data2 daily needs at least 50 bars. With Data2 daily starting 2024-11-05 (about 40 daily bars) MultiCharts raised `Not enough series length. Bars reference value : 49` and turned the signal off. Start Data2 daily at 2024-07-01 or earlier.

**K-L12 parity (`DdrCvdParity_probe.csv`).** Data1 `@ES` 1-minute, 2024-11-05 → 2024-12-31, Trade Volume; Data2 `@ES` 1-minute MultiCharts Cumulative Delta (Up Tick vs Down Tick); Data3 `@ES` daily, 2024-07-01 → 2024-12-31; `FlowSource = None`.

- 53,291 valid bars, host `cumSource=BarUpDown`, `cumQuality=Low`.
- Per-bar delta: correlation r = 0.8619; same-sign share 0.7469 over 52,316 non-zero pairs; 2,089 bars with equal values.
- Cumulative delta: correlation r = 0.7840.
- Not recorded in this run: whether the Data2 series resets at the 17:00 CT Globex open, and the bullish-divergence decision agreement on the LELX swings.
- **P-8 flag:** the same-sign share 0.7469 is below the 0.9 flag level, so this result is flagged to Ettienne. K-L12 is report-only and does not gate the PR.

### 12.9 Coding plan (Coder)

| Order | PR | Content |
|---|---|---|
| 4 | D10-4 (`cursor/d10-4-lelx-gx-cvd`, draft) | §12.2–§12.6 in `_DeltaDivRevFuturesLELX.Strategy.CS`, plus the §12.8 headless tests and pin updates. No csproj change. No shared-code change. |

- Analyst runs K-L1 … K-L12 on the MiniPC against the PR head and reports.
- All of P-1 … P-11 are decided (§12.10), so Coder may implement D10-4. The code PR stays a draft until the native check has passed.
- Coder does not merge. Ettienne merges.

### 12.10 Decisions (P-1 … P-11)

**Decided:** Ettienne approved P-1 … P-9 as recommended (*"Looks good"*, 2026-12-15 20:31 ET). Ettienne approved P-10 and P-11 as recommended (*"Both sounds good"*, 2026-12-15 20:51 ET). No proposal is open.

| # | Topic | Status | Recommended / decided option | Alternative |
|---|---|---|---|
| P-1 | LELX target | **Decided (Ettienne, 2026-12-15): recommended option** | Mirror SESX: `TargetMode` `RMultiple` (default, `TargetR` 2.0) or `Structural` (prior-RTH POC / VAH / HVN, today's POC / VAH above the entry). **Delete** LELX's confluence target scanner and its four inputs. The default no longer needs a MultiCharts volume profile on Data1, which is the dependency behind the #213 retry. | Keep the confluence scanner as LELX's target (the order price passed to GX as `Points`), which keeps the four inputs and the Data1 profile dependency, and keeps the pair asymmetric. |
| P-2 | Divergence threshold | **Decided (Ettienne, 2026-12-15): recommended option** | `DeltaRiseMult` 1.0 × the median \|bar delta\| (self-calibrated, the same as SESX D3) replaces `MinDeltaRise` 0. | Keep `MinDeltaRise` in contracts, default 0. |
| P-3 | Session and re-entry | **Decided (Ettienne, 2026-12-15): recommended option** | RTH-only through `IsRth()`. `AllowOutsideRth` and `AllowAsia` are removed. `NoEntryMinutesBeforeFlat` 25 (the SESX default) replaces the 5-minute entry block. `MaxEntriesPerSession` 0 replaces `OneTradePerGlobexDay`. | Keep `NoEntryMinutesBeforeFlat` at 5, the same as today's flat window. |
| P-4 | Daily stream | **Decided (Ettienne, 2026-12-15): recommended option** | Data2 = daily, `AdvDataStream` default 2 (D11 parity). | Keep the daily at Data3 (`AdvDataStream` 3), with Data2 left empty or unused. |
| P-5 | Data2 delta chart | **Decided (Ettienne, 2026-12-15): recommended option** | Remove it. Parity is a one-time scratch probe (K-L12). | Optional `CvdCrossCheckStream` diagnostic input (§12.4.5). |
| P-6 | Scale-out, break-even, trail | **Decided (Ettienne, 2026-12-15): recommended option** | All off in v1 (the stub says "no scale-out, no breakeven"; the same as SESX §2.7). If ever enabled, it is GX's symmetric rule on both classes in one PR: break-even long = entry + offset ticks [short = entry − offset]; the trail long sits below the highest high and only moves up [short: above the lowest low, only moves down]. | Expose GX `BreakEven`, `TrailMode` and `T1*` inputs on both DeltaDiv classes now. |
| P-7 | Entry order name | **Decided (Ettienne, 2026-12-15): recommended option** | `DDRLE` (the class ID, §2.2 rule; SESX uses `DDRSE`). | Keep `LEDDR`. |
| P-8 | Parity outcome | **Decided (Ettienne, 2026-12-15): recommended option** | Report-only. Analyst flags the result to Ettienne if same-sign agreement is < 0.9 or divergence-decision agreement is < 0.8. No gate on the PR. | A hard pass threshold. |
| P-9 | Default trading behaviour | **Decided (Ettienne, 2026-12-15): recommended option** | Accept that, with the decided defaults (`FlowSource = DataLoader`, `MinFlowQuality = Medium`), LELX trades only where the host gets tick-quality flow. On minute-only history it now records `flow quality` skips where the Data2 delta chart used to give values. 2024 acceptance is mechanics-only (D2), the same as SESX. | Default `MinFlowQuality = Low` on LELX, which would make the pair asymmetric and is not recommended. |
| P-10 | Default target: behaviour change | **Decided (Ettienne, 2026-12-15 20:51 ET): recommended option** | Accept the change: with the decided P-1 default `RMultiple`, the target is always 2 R, so LELX also takes setups that today are skipped with `no target clears hurdle` because no structural level clears `ProfitFactor` × the risk (`trySelectTarget`, L785–856). **Plain English:** today the long only enters when it can find a chart level (a profile POC, a high-volume node or a confluence zone) far enough above the entry to pay twice the risk. If none is there, it passes on the trade. With the new default, every qualifying long gets a target at twice its risk, with no level needed, so it will enter more often. The short side (SESX) already works this way. | Keep a hurdle on the default: skip when no structural level clears 2 R, as today. That means keeping a level source, and it makes the pair asymmetric. |
| P-11 | Roll handling: behaviour change | **Decided (Ettienne, 2026-12-15 20:51 ET): recommended option** | Accept the change: `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` (§12.2 `Create()`, as in §2.2 for the D-10 strategies). LELX today uses the default `Off` (`_CustomSignal` L3633). With the table on, entries on a roll day are skipped (`roll day`), and an open trade is flattened before a continuous-contract splice (`RollExit = FlattenBeforeSplice`, §2.7). **Plain English:** a continuous futures chart switches from one contract month to the next on roll dates, and prices can jump at the switch. Turning on the roll table makes the long skip new entries on those dates and close any open trade before the switch, the same as the other D-10 strategies and the short. Today the long ignores rolls, so a trade could be held across a switch and show a price jump that is not a real move. | Leave roll detection off on LELX, as today. Roll days are not skipped and there is no flatten, but the pair is asymmetric. |
