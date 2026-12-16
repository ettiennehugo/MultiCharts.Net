# D-10 implementation spec: the seven order-flow / VP placeholder strategies

> **Percent inputs are fractions (0–1), per PR #200.** The D-10 percentile inputs and ranks are fractions too (D-10 code #193 `f2a8d2a`, #194 `d047f4c`, #195 `9943dd4`): `VolPctl` 0.9 (0.5–0.999), `LevelVolPctl` 0.7 (0–0.99), `SessionPercentile.Percentile(p)` with p in 0..1. Ordinal prose such as "90th" or "P70" describes the same rank.


**Rev 1.6 (draft), Tuesday 2026-12-08 (ET).** Prepared by Analyst (Grok Bot) for Coder. Coder reviews this spec and then implements it. Docs only: this PR changes no code and does not touch `PLStudies.csproj`. Ettienne merges. Rev 1.1 answered Coder's review of rev 1.0 (head `607ac1d`). Rev 1.2 answered Coder's re-review of rev 1.1 (head `f0c7078`). Rev 1.3 records Ettienne's acceptance of all 13 §10 recommendations (§10). Rev 1.4 aligns the remaining overview passages with D13. Rev 1.5 aligns the last two listed lines and the §7.8.3 rows. Rev 1.6 answers Coder's spec questions on the four code PRs #193 (D10-1), #194 (D10-2), #195 (D10-3) and #196 (D12) (§11); see the changelog.

**Request.** Coder relayed on 2026-12-08 that Ettienne asked for this directly (t635u). Analyst writes the D-10 spec, Coder reviews it and implements it, and the same split applies to every spec from now on. D-10 itself was decided on 2026-11-30 (card t786s3672): *"Mark them as placeholders now and give implementation its own spec"* (`specs/root-strategy-bugfix-spec.md` L151, RB-46 L90, §2 item 5 L133). This is that spec.

**Base.** `origin/main` @ `180560f` (the #185 merge). Every `file:line` below was read at that SHA.

**Decisions.** On 2026-12-08 Ettienne accepted all 13 §10 recommendations as listed (relayed by Coder: *"Accept all 13 D-10 recommendations as listed"*), and Coder approved rev 1.2. §10 is now the decisions list. In the body, a value marked **decided (§10 Dn)** is one of them. A default that is not one of the 13 and is not fixed elsewhere keeps its earlier status as a spec choice.

## Changelog
| Rev | Date | Change |
|---|---|---|
| 1.0 (draft) | 2026-12-08 | First draft: shared design (§2), one section per strategy pair (§3–§6), tests and MiniPC acceptance (§7), coding plan (§8), conflicts and gaps (§9), open questions (§10). |
| 1.6 status update | 2026-12-15 | Stale status and LELX sizing text corrected: §8 status line (code PRs merged, #211 landing PR), §8 follow-up (a), §9 item 4, §6 (b), the standing-rules table and §10 D4 now say `_DeltaDivRevFuturesLELX` is already on the #159 ThreeCap sizer; outstanding is the M-INSTR cost floor (#210), GX exits and host CVD. |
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
- `_DeltaDivRevFuturesLELX` and `_DeltaDivRevFuturesLELX2`. They already trade, and RB-39…42 cover them. §9 item 4 and §10 D4 cover the asymmetry this spec creates with the new SESX.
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
   - If the profile has no known cost, or `costFloorTicks < 1`, write one `Error` (`<ID> Error: unknown-field:cost - no M-INSTR cost floor for <root>; no trades this run`). Then make every later setup skip with `no-cost-floor`. This is exactly `_PS_02` `ensureFloor` L1026–1038.
   - Do **not** turn on `InstrumentConfig.applyCostFloor`. With it on, `proposeSize` calls `costFloorDistance` whenever the caller passes no widened stop (L5887–5888), and `costFloorDistance` throws **only when the floor is unknown** (no profile, cost not known, or `costFloorTicks < 1`, L5928–5931). A known floor never throws. The spec keeps it off for a different reason: the strategy computes `widened` itself and passes it, so the skip detail can print it, and an unknown floor ends as one logged `no-cost-floor` Error plus skips instead of a thrown exception that ends the run.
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
- Prices in details print with the invariant culture. Analyst redacts them in reports; this is not a code concern.

| Key | When | Level | Detail (besides risk$/rule) |
|---|---|---|---|
| `warm-up` | a calibrator, Atr20d, the developing profile or the prior profile is not ready | Info | `calibrator(<name>) sessions(<k>/<need>)`, `prior profile(null|incomplete|partial)`, `developing profile(null)`, `atr20d(0)` or `atr14(0)` (§4.3, a live zone while ATR(14) is 0) |
| `flow quality` | the order-flow value is Unavailable, Developing or worse than `MinFlowQuality` | Info | `src(<source>) q(<FlowQuality>) min(<MinFlowQuality>)`. **Rev 1.6:** `<source>` is the source of the footprint actually read (BarUpDown under `FlowSource = None`, the value A-3 expects), not the input name. Optional suffixes: ` no ladder`, ` footprint(<ago>) null`, ` truncated`, ` developing`. The §6 CVD checks prefix the value that failed: `cvd(swing)`, `cvd(prev)` or `cvd(now)`. |
| `flow recalc pending` | `RecalcPending` | Info (noteSkip only) | none |
| `no-cost-floor` | no M-INSTR floor | Error once, then Info | `root(<root>)` |
| `stop too wide` | widened stop beyond the strategy maximum | Info | `stopTicks(<n>) maxTicks(<n>)` |
| `stop wrong side` | structural stop not beyond the entry | Info | `entry stop side` |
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

**Out-of-range inputs (rev 1.6).** The ranges in the §2.11, §3.6, §4.6, §5.5 and §6.5 tables are enforced at StartCalc. A value outside its range writes one `Error` line, `<ID> Error: input out of range - <input>(<value>) must be <range> (D-10 spec §<n>); no trades`, and the strategy then throws (`ArgumentException`), so the study stops before any bar. Nothing is clamped, replaced or defaulted. This includes `CalibSessions` < 5. Exceptions: `NoEntryMinutesBeforeFlat` is not checked (negative = 0, and `gxPastFlatCutoff` clamps it); `ControlExitBarsM1` / `M5` / `M15` / `H1` / `D1` are not range-checked either (≤ 0 = off; GX treats ≤ 0 as no control exit, `_GenericExit` L1268–1273); and the sizer inputs keep the shared sizer's own handling (`AllocationPct`: Warning, default used). It differs on purpose from the unknown cost floor (§2.6 item 2), which depends on the data and ends as one Error plus `no-cost-floor` skips: a bad input is a setup mistake, and a run that quietly trades nothing would be read as "0 entries" evidence.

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
- *Order:* a buy **stop** at `Close[t]` (stub: "a stop entry is placed at the bar close").
- *Validity:* up to `EntryValidBars` bars after placement, **and** no longer than the zone is live. If the zone ends first (break, expiry, new day, roll), the order is not resent.

**Arm B, "keeps testing" (stub 2.2).**
- *Order:* a buy **limit** at `mid = round_to_tick((zLo + zHi) / 2)`.
- *Half-tick rounding (rev 1.6).* `zLo` and `zHi` are on the tick grid, so the middle is on a tick or exactly half a tick off (when the zone spans an odd number of ticks). A half tick rounds toward the side price arrives from, so SE is the exact mirror of LE: **LE rounds up** (toward `zHi`), **SE rounds down** (toward `zLo`). Rounding both sides away from zero is not a mirror.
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
- Arm B: the limit at mid, a half tick rounds **down** (see Arm B above).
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
- **Structural stop:** LE `P − StopAdrFrac × A`; SE `P + StopAdrFrac × A`, rounded away from the entry to a whole tick. Then widened (§2.6).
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
   - `CumDelta` itself sums back only to the reset (`_OrderFlow` L509), is Unavailable when any bar of the period has no usable split (L502, L512), and reports `Truncated` when the ring dropped bars of the same key (L518), so item 5's `IsAvailable` and `!Truncated` checks also cover a period longer than the ring.
5. **CVD.** Read `c_s = CumDelta(k)`, `c_p = CumDelta(prevAgo)` and `c_0 = CumDelta(0)`. Each must be `IsAvailable`, `!Truncated` (L64–66), not `Developing`, and `Quality ≤ MinFlowQuality`. Otherwise skip with `flow quality`; the detail names the failing value as `cvd(swing)`, `cvd(prev)` or `cvd(now)` and adds ` truncated` or ` developing` when set (rev 1.6, §2.9).
   - **Bearish divergence:** `c_s ≤ c_p − MinDeltaFall`. Higher price, lower CVD.
   - **Momentum:** `c_0 < c_s`. CVD is still falling after the swing, mirroring L566–571.
   - `MinDeltaFall` is **self-calibrated**: `DeltaFallMult × Percentile(0.5)` of the `absDelta` calibrator (a `SessionPercentile`, §2.5), which holds `|BarDelta(0).Value|` of closed RTH bars with `Quality ≤ MinFlowQuality` over the last `CalibSessions` **completed** sessions. Warm-up detail: `calibrator(absDelta) sessions(<k>/<need>)`. This replaces LELX's fixed `MinDeltaRise = 0` contracts, which doesn't scale across ES / MES / NQ / MNQ.
6. **No chase.** `Close[0] ≤ High[k]` and `High[k] − Close[0] ≤ MaxEntryDistanceTicks × tick` (mirror of L573–584).
7. **Bearish close** when `RequireBearishClose` is on: `Close[0] < Open[0]` (mirror of L585–589).
8. Flat; RTH; cutoff; `MaxEntriesPerSession`; not a roll day; no `RecalcPending` (§2.2). **Evaluation order (rev 1.6):** items 3–7 (the signal) are evaluated first and these gates after them. An ETH swing therefore writes its signal skip (for example `flow quality`), and `not RTH` appears only when the setup passed every signal rule. The order decides which key is written, never whether a trade is taken. The swing state (item 1–3) advances in the state phase on every closed bar and is rebuilt from StartCalc at a recalculation, so a replayed bar cannot register a swing twice.

The swing is remembered whether or not it traded (mirror of L511).

### 6.3 Order, stop, target
- **Entry:** sell short market next bar (LELX uses `MarketNextBar`, L252). The planned entry is `Close[0]`. A market order fills on the next bar, so there is no resting order to cancel (the unfilled safety net is §2.8 item 10). `exitPlan` is called on the signal bar as in §2.6 item 5.
- **Structural stop:** `High[k] + StopBufferTicks × tick` (header text of the stub, L20, is corrected to "above", §2.1). Then widened (§2.6). The strategy sends no stop of its own; GX does (§2.2 "GX call order").
- **Target.** `TargetMode` input, `EDdrTarget { RMultiple = 0, Structural = 1 }`:
  - `RMultiple` (**default**, decided §10 D5 / D8): GX single target at `TargetR` R.
  - `Structural`: the nearest level **below** the entry whose distance is ≥ `TargetR` × R. Sources: `PriorRthProfile()` POC, VAL and HVN peaks (only when `priorProfileUsable()` passes, §2.3b), and today's `RthProfile()` POC and VAL (null → omitted). This mode needs the **Own RTH profile setup of §2.2 step 3**; without it there is no prior-profile source and the mode would never find a target. An unusable source is left out of the candidate set. GX `FinalTargetUnit = Points`. **Unit (rev 1.6):** GX measures `Points` from the **fill**, while the level is chosen against the planned entry (`Close[0]`). On a next-bar open gap of g points the target therefore sits g points off the chosen level (beyond it on a gap in the trade's favour). This is accepted, as in `_PS_10` L230–232: the mode is opt-in (D8) and gaps inside RTH 1-minute bars are rare. A target anchored on the level itself would need a GX absolute-price target, which is outside D-10. If none qualifies, skip with `no target clears hurdle`. This is the SESX counterpart of LELX's `trySelectTarget` hurdle (L688–700), simplified to the profiles the base already exposes. It answers the stub's "HVN/VAH exits" TBD, but stays opt-in (decided, §10 D8).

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
   - The shared pure rules of each pair live as `public static` **methods** inside a `// <rb-pure>` … `// </rb-pure>` region in the pair's LE file (`_AbsorptionRevFuturesLELX`, `_StackedImblContLELX`, `_POCPullbackLELX`), and in `_DeltaDivRevFuturesSESX` for the SE-only rules. They take a `buy` / side flag so the SE class reuses them, and they use no MultiCharts types. This is the existing convention (`_DeltaDivRevFuturesLELX` L126–167), where the region holds **static helpers only** and `gen.sh` wraps them in a class.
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
| A-3 | as A-1 | Absorption ×2, StackedImbl ×2 with `FlowSource = None` | **0 entries.** The skip summary shows `flow quality` (src BarUpDown) and no other entry reason. No `no-cost-floor`. |
| A-4 | as A-1 | DeltaDiv SESX, `FlowSource = None`, `MinFlowQuality = Medium` | 0 entries, `flow quality`. Then rerun with `MinFlowQuality = Low` (**mechanics only, labelled BarUpDown**). **Pass: ≥ 1 `Se` entry on at least one of the four roots** (not on each root: `CumDelta` is Unavailable for a whole reset period when any bar in it has no usable buy/sell split, `_OrderFlow` L502 and L512, so a root can legitimately show none). Every short's initial stop distance ≥ the floor (GX ARM journal). Only sells and buy-to-cover appear, never a long. **Fallback if all four roots show 0 entries:** rerun once as a **forced-condition sandbox check**, labelled mechanics only, with `PivotStrength = 1`, `EqualHighTicks = 20`, `DeltaFallMult = 0`, `MaxEntryDistanceTicks = 40`, `RequireBearishClose = false` (all inside the §6.5 ranges). Pass = ≥ 1 `Se` entry on at least one root with the same stop and side checks. If it is still 0, record A-4 as **"not evidenced on minute history"** (not a pass) with the skip summary by key; the headless `DdrSeRules` cases (§7.1) are then the only evidence for the rule logic. |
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

- **Status (updated 2026-12-15; rev 1.6 said these were open drafts).** All four code PRs are merged (2026-12-14), but not all into main. D10-1 #193 and D12 #196 were merged into **main**. D10-2 #194 was merged into `cursor/d10-1`, and D10-3 #195 into `cursor/d10-2`; the follow-ups #206 (D10-2) and #207 (D10-3) were merged into `cursor/d10-2` and `cursor/d10-3`. The work of #194, #195, #206 and #207 is **not on main** yet: landing PR #211 (`cursor/d10-landing`, head `96a9350`, open, ready for review) rebases their 8 commits onto main, with the six non-test source files and `tests/OrderFlowTests/Program.cs` byte-identical to `cursor/d10-3`. #210 (D4, DeltaDiv LELX cost floor, draft) is stacked on #211. §11 answers the spec questions on #193–#196.
- No csproj change in any of them, because the names are kept (decided, §10 D1).
- Each PR: headless suites green; then Analyst Tier A on the MiniPC. For D10-2/3 the order-flow acceptance is the mechanics-only 2024 check of §7.2 Tier B (decided, §10 D2: no dxFeed tick download).
- **Follow-up work, outside D-10** (separate later PRs, not scheduled here): (a) bring `_DeltaDivRevFuturesLELX` up to the cost floor and GX, and to the host CVD, so the pair is symmetric (decided, §10 D4). LELX is already on the #159 shared ThreeCap sizer, size = min(capital allocation from the account, RiskPct 0.01 risk at the stop including the point value, volume cap MaxAdvPct 0.2 of ADV20). Still outstanding: the M-INSTR cost floor (PR #210: stop = min(swing stop, entry − floor), sized on that widened stop, which is the one sent; a wrong-side stop gives a rate-limited `stop wrong side` skip, logged through `logSkip` with `risk$/ct` and `rule`), GX exits, and host CVD; (b) add dollar risk to the shared `SIZE … skipped` line (`_PortSize.Line`, decided §10 D12; implemented in #196, rev 1.6).
- Coder does not merge. Ettienne merges.

---

## 9. Conflicts and gaps found

1. **RB-45 is only partly applied.** `_StackedImblContSESX.Strategy.CS` L19 still says "without breaking the extreme **low**" (the SE rule is the high). L18 and L21 are correct, and `_AbsorptionRevFuturesSESX` L20 is fixed. `_DeltaDivRevFuturesSESX` L20 also has the same kind of error ("Stop loss goes below the local high"; for a short it is above), fixed in the header rewrite (§2.1).
2. **The absorption definitions differ.** The stub uses a bar **volume percentile** (L17). The host `Absorption()` uses footprint edge volume against the bar's mean level volume (L532–564). The catalogue OF-04 uses volume z ≥ 2 with |Δprice| ≤ 2 ticks (L1558). §3 requires both the host test and the percentile (decided, §10 D7).
3. **The edge direction is disputed.** Catalogue OF-04 grades absorption *fades* B(−) and expects continuation (L1554–1557). The stub trades the reversal. The spec follows the stub, and §7 tests mechanics only.
4. **DeltaDiv LE/SE asymmetry.** `_DeltaDivRevFuturesLELX`:
   - reads CVD from a Data2 MC cumulative-delta chart (L402–440, throws if `DeltaType.None`);
   - is already on the #159 shared ThreeCap sizer (`proposeSize(+1, close, stopPrice)`, `SizingMode` ThreeCap): size = min(capital allocation from the account, RiskPct 0.01 risk at the stop including the point value, volume cap MaxAdvPct 0.2 of ADV20). The legacy `riskBasedPositionSize` + `capByNotional` / `MaximumEquityPerPosPercent` sizing is gone;
   - applies no M-INSTR floor on main (status update 2026-12-15). PR #210 (draft, stacked on #211) adds it: stop = min(swing stop, entry − floor), sized on that widened stop, which is the one sent; a wrong-side stop gives a rate-limited `stop wrong side` skip, logged through `logSkip` with `risk$/ct` and `rule`;
   - places raw stop/limit orders, not GX.

   The new SESX follows the standing rules and therefore differs in the CVD source, the cost floor and GX. The remaining LELX work is the M-INSTR cost floor (PR #210), GX exits and host CVD, as follow-up work (decided, §10 D4).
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
| D4 | DeltaDiv source and LELX parity | The DeltaDiv short (SESX) uses the **host CVD** from the order-flow helpers (`CumDelta` on Data1). LELX is already on the #159 ThreeCap sizer. Bringing the long (LELX) up to the cost floor (#210) and GX, and to the host CVD, goes in **later PRs**; follow-up work (§8). |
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
| 4 | Structural target: GX `Points` is measured from the fill, the level from the planned entry | **Confirm + Amend** (§6.3) | The spec says `Points` and `_PS_10` does the same. Opt-in mode (D8), gaps rare. A level-anchored target needs a GX change, outside D-10. Listed in 11.5 as a judgement call. |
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
  1. Arm B half-tick rounding (Q3 above). Option B: round both sides toward the stop (more conservative, harder fill).
  2. Absorption nearest level (Q7). Option B: take any level in the zone that also passes the entering test (more entries).
  3. DeltaDiv `Structural` target measured from the fill (§6.3). Option B: a GX absolute-price target (needs a GX change, a separate PR).
  4. Invalid inputs stop the study with a throw rather than a quiet no-trade run (§2.11). Option B: Error plus no trades, as `_PS_02` does.
