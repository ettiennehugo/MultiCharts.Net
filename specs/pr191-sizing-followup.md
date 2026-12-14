# Three-cap sizing implementation spec: every trading signal defaults to the #159 shared sizer (follow-up to PR #191)

> **Percent inputs are fractions (0–1), per PR #200.** §1 describes the #159 sizer as it was at `98b4944`, before PR #200, and keeps those values as history: `AllocationPct` 50 / 30, `RiskPct` 1, `MaxAdvPct` 20 and the /100 formulas there = 0.5 / 0.3, 0.01, 0.2 and no /100 now. §3 onwards gives the current defaults as fractions.

**Rev 2.2 (final, owner decisions and spec-owner decisions on #199 review notes 4, 7, 12 recorded), Tuesday 2026-12-08 (ET).** Prepared by Analyst (Grok Bot) for Coder. Coder reviews this spec and then implements it. This spec is not committed. Docs only: it changes no code and does not touch `PLStudies.csproj`. Ettienne merges.

**Request.** Owner correction (t886u, 2026-12-08 8:41 PM), firm: *"NO NO NO NO NO, it already uses a 1% risk as part of the three cap checks, so the 1% risk is just one of the caps added to the risk control. From the sound of it the strategies are correct and reworked in that case. The first cap is the allocation of capital from the account, the second cap is the 1% risk sizing and the third cap (mostly for stocks) is the volume cap."* Owner at 8:42 PM: *"_TrendLine has its own scripting for the risk control so leave it out of this."*

**Target design.** The default sizing for every trading signal is the **#159 shared three-cap sizer**: `ThreeCap` = `min(qA allocation, qR 1 % risk including BPV, qV ADV / volume)`, exactly as the 135 sandbox hosts already use it. There is **no standalone risk-only default**.

**Base.** PR #191, branch `cursor/super-smoother-overflow` @ `98b4944`. #191 is stacked on #190 (`cursor/rb48-ass-se` @ `b996693`). Every `file:line` below was read at `98b4944` unless marked otherwise. `sandbox/` files are not compiled (`PLStudies.csproj` lists only root files).

## Changelog
| Rev | Date | Change |
|---|---|---|
| 2.3 | 2026-12-13 | Owner decision 2026-12-13 (wrong-side stop): fixed-size breakouts (`AbsoluteSize > 0`) also skip an entry whose protective stop is on the wrong side of the entry, with the same Info `logSkip("stop on wrong side of entry", …)` as the sizer path. (§3.2, §4.3, §7 T5, T12) |
| 2.2 | 2026-12-08 | Spec-owner decisions on #199 review notes 4, 7, 12. **(4)** Normal warm-up and zero-size skips in the hosts (the `_ParabolicShortSESX` zero-size traces, the EP LELX size-0 Warning) are logged at **Debug**; the sizer's own SKIP Info line already records each skip's reason, risk and cap, so "0 Errors" means no Errors from normal operation (§4.5, §8). **(7)** A breakout stop on the wrong side of the entry (for example after a gap) is a normal market state: the breakout host checks before `proposeSize` and skips with an **Info** line, reason `stop on wrong side of entry`, with the side and the relation between entry and stop, no prices; no sizing call; no return to the old absolute-distance sizing; `SIZE Error` stays reserved for misconfiguration and broken invariants; a test covers it (§3.2, §4.3, §7 T12). **(12)** Skip reasons `risk not positive` (EP LELX, `StopLossBuffer` 0 before the open) and A2-09 `size 0 (no ATR20)` added to the §8 list as **Info** skips. Also recorded: A2-09 and A2-54 entries use `Contracts.UserSpecified`; A2-09 `atrRestartOnRoll = false` (PR #46 rule); A2-54 one sizing attempt per day (§4.7). Native pass criteria unchanged (§8). §10 gains the review-note decisions table. |
| 2.1 (final) | 2026-12-08 | Ettienne answered the three open questions (card, 8:59 PM ET). **Q1:** the 10 legacy `SignalObject` signals stay unchanged in this PR; those still in use are re-based later, in a separate follow-up (out of scope). **Q2:** a daily series is required; `AdvDataStream` on each moved host defaults to the daily series index (2, or 3 where Data2 is taken); per-signal table and the sizer's missing / not-daily behaviour added (§3.3); each strategy's header §17 documents the requirement (§5). **Q3:** the old sizing-only inputs are removed on the moved signals; charts must re-insert those studies fresh (§3.5). Open-questions section → "Decisions (2026-12-08)" (§10). Backup: `pr191-sizing-followup.rev2.0.bak.md`. |
| 2.0 (draft) | 2026-12-08 | Owner correction (t886u): the default is the **#159 three-cap sizer**, not a risk-only default. The 135 sandbox sizer hosts are **compliant** and unchanged. The rev 1.2 `defaultRiskSize` helper is dropped. Root non-compliant trading signals move onto the #159 sizer with its default `ThreeCap` settings. `_TrendLine` excluded (owner 8:42 PM). Test / probe signals excluded. Legacy `SignalObject` signals listed as one owner question. Stacking checked: the #159 sizer is present at `98b4944`. Branch `cursor/threecap-all-signals`. |
| 1.2 (draft) | 2026-12-08 | Widened to every signal; proposed a risk-only default with a shared `defaultRiskSize` helper. **Superseded by rev 2.0.** Backup: `pr191-sizing-followup.rev1.2.bak.md`. |
| 1.1 (draft) | 2026-12-08 | Super smoother family: risk-based default, equity opt-in with `close × BPV`. Superseded. |
| 1.0 (draft) | 2026-12-08 | First draft. |

---

## 0. Scope and standing rules

**In scope (move onto the #159 sizer, default `ThreeCap`):**
- Super smoothers (5): `_AdaptiveSuperSmootherLE`, `_AdaptiveSuperSmootherSE`, `_AdaptiveSuperSmootherCross`, `_SuperSmootherCross`, `_SuperSmoother`.
- Breakouts: `_BreakoutBase` (shared by `_BreakoutLELX`, `_BreakoutSESX`, `_BreakoutAutoLELX`).
- Episodic Pivot (4): `_EpisodicPivotLE`, `_EpisodicPivotHighVolumeLE`, `_EpisodicPivotLELX`, `_EpisodicPivotHighVolumeLELX`.
- `_ParabolicShortSESX`.
- `_DeltaDivRevFuturesLELX`, `_DeltaDivRevFuturesLELX2` (§3.4: not equivalent to `ThreeCap`).
- Sandbox fixed-1 trading files `_A2_09_NoiseBandLong`, `_A2_54_UpGapPullback`.

**Excluded, unchanged:**
- **`_TrendLine`**: owner 8:42 PM, it has its own scripting for risk control.
- **Test / probe signals**: `_A2_63_RegimeGate` (pre-registered), `_TestGate0` (canary), `_TestPortArm`, `_TestPortThrottle` (throw-away), sandbox `_GX_00_TestHost`.
- **The 135 sandbox sizer hosts** (128 hosts + 7 inheriting a sizer parent): compliant.
- N/A files (abstract bases, inert slots, placeholders, templates, exit-only, probes, portfolio money managers, modules).

**Out of scope (Q1 decided):** the 10 legacy `SignalObject` signals (§6). Unchanged in this PR; the ones still in use are re-based later, in a separate follow-up.

**Standing rules applied.**
- No new `.CS` file. `PLStudies.csproj` is not edited. (Standing rule: every new `.CS` file needs a `PLStudies.csproj` `Compile Include`; it does not apply here because no new file is added.)
- The six #159 sizer inputs are declared on each moved host, exactly as sandbox hosts declare them (programme overview §7.8.1 item 9: *"The Inputs live on each strategy"*). These are the sizer's existing inputs, not new sizing designs. No other new inputs.
- Typed MultiCharts APIs only; no reflection or strings for API access.
- Logging: the #159 sizer's own `SIZE Info` lines through the existing `trace` / `logSkip` path.
- Existing bespoke options stay only as opt-in where they already exist (`AbsoluteSize`); dead bespoke sizing paths and the old sizing-only inputs are **removed** (Q3, §3.5). Studies already on charts are re-inserted fresh.
- A separate **daily** data series for ADV20 is **required** on every moved host's chart (Q2, §3.3).
- Data: 2024 only. Reports show contract counts and the binding cap, not dollars.

---

## 1. The #159 shared sizer at `98b4944`

| Item | Where | Content |
|---|---|---|
| Pure sizer | `_PortMM.Function.CS` `_PortSize` L656, `Propose` L740 | `q = min(qA, qR, qV)`, every cap floored, never forced to 1 |
| qA allocation | L653 | `floor(AllocationPct/100 × E / unitCost)`; `unitCost` = maintenance margin per contract on futures (`UnitCost` L727), entry × BPV on stocks / ETFs |
| qR risk | L653, L763 | `floor(RiskPct/100 × E / (stopDistance × BPV))`; `stopDistance` = widened stop when valid, else structural stop (item 6, 2026-12-07) |
| qV volume | L653 | `floor(MaxAdvPct/100 × ADV20)`; ADV20 from a **separate daily data series**; fewer than 20 completed days → q = 0 (`AdvWarmup`) |
| Modes | `ESizingMode` L630 | `ThreeCap` (default), `FixedContracts` (mechanics only, no caps, no risk check, default 2) |
| Defaults | L661–665 | `RiskPctDefault = 1` (1 %), `MaxAdvPctDefault = 20`, `FixedContractsDefault = 2`, `AllocationPctClassDefault = 0` → class default 50 % futures / 30 % stocks (`_PortArm.AllocPctFuture/Stock` L601) |
| Host API | `_CustomSignal.sizerNeeds(SizerInputs)` L5889, `proposeSize(side, entry, structuralStop, widenedStop)` L6009 | `sizerNeeds` at the top of `StartCalc`, **before** `base.StartCalc()` |
| Config line | `_CustomSignal` L5948, written once L4368 | `SIZE Info: config <strategy@instrument> mode(ThreeCap) AllocationPct(...) RiskPct(...) MaxAdvPct(...) FixedContracts(...) adv(DataN daily, 20 days) margin(...) equity(chart|pm.book)` |
| Sized / skip lines | `proposeSize` L6020–6037, `_PortSize.Line` | `SIZE Info: <id> [skipped] side(±1) qA(..) qR(..) qV(..) q(..) bind(Allocation|Risk|Adv|AdvWarmup|Invalid) mode(..) E(..) src=.. unit(..) stop(structural|widened ..) adv(..)`; skips rate-limited per reason per trading day |
| Equity base | `sizerEquity` L5984–6000 | Chart: `equityBase()` = `InitialCapital + NetProfit`. Portfolio Trader: `pm.book`, else `InitialCapital + Portfolio.NetProfit` |
| Loud failures | `startSizer` L5910–5946 | `AdvDataStream` 0 / missing / not 1-day / Data1 → `SIZE Error` and throw. Futures without a margin row → Error. Class without a unit cost → Error |

**Config line.** The #159 sizer **already logs a once-per-run config line** (`SIZE Info: config …`). The rev 1.1 `SIZING config` line is **not added**; moved hosts get the sizer's line for free.

**Stacking.** The #159 sizer is present at `98b4944`: `_PortMM.Function.CS` (`_PortSize`, `Propose`) and `_CustomSignal.proposeSize` / `sizerNeeds`, both compiled in `PLStudies.csproj` (L378, L559). `origin/cursor/sizer-159` is an ancestor of `98b4944`, of `origin/main` (`aa37fa0`) and of #190 `b996693`. What lives on the D-10 branches is the D-10 **use** of the sizer in the seven D-10 strategies (placeholders at `98b4944`), not the sizer itself. **The PR does not need to stack on a D-10 branch.** It stacks on #191.

### 1.1 How a sandbox host wires the sizer (pattern to copy)
`sandbox/_A2_04_OvernightInventory.Strategy.CS`:
1. Declare the six inputs: `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` (L204–209).
2. Defaults in the constructor (L212): `SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;`
3. `sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));` at the top of `StartCalc` (L227), before `base.StartCalc()`.
4. At entry: `m_q = … ? proposeSize(1, Bars.Close[0], stop) : 0;` then `if (m_q < 1) skip; Send(m_q);` (L289–293). `proposeSize` logs, and arms M-PORT in Portfolio Trader.
5. Header §17 block for the six inputs (L111–118).

**Rev 2.1:** the sandbox hosts copy `AdvDataStream = _PortSize.AdvDataStreamDefault` (0 = unset). The moved hosts instead set their own default from the §3.3 table (2 or 3, Q2); the shared constant stays 0.

D-10 root example (`origin/cursor/d10-3` `_AbsorptionRevFuturesLELX`): the same six inputs (L383–388), defaults L426–431, with **`AdvDataStream = 2`** because *"Data2: daily, same symbol: ADV20 for the sizer"* (D-10 §10 D11, decided).

---

## 2. Audit at `98b4944` (rev 2.0 verdicts; rev 2.1: legacy = out of scope)

### 2.1 Compliance definition (rev 2.0, unchanged in rev 2.1)
A trading signal is **compliant** when, with default inputs, its entry size is the #159 `ThreeCap` proposal `q = min(qA, qR, qV)` with the sizer defaults (`SizingMode = ThreeCap`, `AllocationPct` class default, `RiskPct = 0.01`, `MaxAdvPct = 0.2`), or it uses an equivalent computation. The rev 1.2 "compliant\*" label is **dropped**: extra caps are part of the design.

| Verdict | Meaning |
|---|---|
| Compliant | Default = #159 `ThreeCap` |
| Move | Non-compliant; this PR moves it onto the #159 sizer |
| Excluded | Owner excluded it, or test / probe |
| Out of scope (legacy, Q1 decided) | Legacy `SignalObject`; unchanged now, re-based later if still used |
| N/A | Sends no entries |

### 2.2 Summary counts

| Group | Files | Compliant | Move | Excluded | Out of scope (legacy) | N/A |
|---|---:|---:|---:|---:|---:|---:|
| Root, compiled | 101 | 0 | 15 | 5 | 10 | 71 |
| Sandbox, not compiled | 223 | 135 | 2 | 1 | 0 | 85 |
| **Total** | **324** | **135** | **17** | **6** | **10** | **156** |

- **Compliant (135, unchanged):** the sandbox #159 sizer hosts (128) and the 7 that inherit a sizer parent (`_A2_15_LegSkew`, `_TS_04_CLGCPit`, `_A2_25_PocStabilityGate`, `_A2_78_DailyKillSwitch`, `_MT_03_CompositeValueGate`, `_MT_07_HtfDetrendedRail`, `_RG_07_ExclusionGate`).
- **Move (17):**
  - Super smoothers (5): `_AdaptiveSuperSmootherLE`, `_AdaptiveSuperSmootherSE`, `_AdaptiveSuperSmootherCross`, `_SuperSmootherCross`, `_SuperSmoother`.
  - Breakouts (3): `_BreakoutLELX`, `_BreakoutSESX`, `_BreakoutAutoLELX` (change in `_BreakoutBase`).
  - Episodic Pivot (4): `_EpisodicPivotLE`, `_EpisodicPivotHighVolumeLE`, `_EpisodicPivotLELX`, `_EpisodicPivotHighVolumeLELX`.
  - `_ParabolicShortSESX`.
  - DeltaDiv (2): `_DeltaDivRevFuturesLELX`, `_DeltaDivRevFuturesLELX2`.
  - Sandbox (2): `_A2_09_NoiseBandLong`, `_A2_54_UpGapPullback`.
- **Excluded (6):** `_TrendLine` (owner 8:42 PM: own risk-control scripting); `_A2_63_RegimeGate`, `_TestGate0`, `_TestPortArm`, `_TestPortThrottle`, sandbox `_GX_00_TestHost` (test / probe).
- **Out of scope (10 legacy `SignalObject`, Q1 decided):** `_BuyAndHold`, `_SineWave`, `_PriceActionPivots`, `_KAMA`, `_PriceAction`, `_PriceActionPullback`, `_EhlersFilter`, `_EconomicCalendar`, `_StructuralTargetPatterns`, `_ChartTrading_Advanced`.

### 2.3 Root audit table (101 files)

| # | File (`.Strategy.CS`) | Class : base | Current default sizing | Stop for the risk cap | Verdict |
|---:|---|---|---|---|---|
| 1 | `_AdaptiveSuperSmootherLE` | : `_CustomSignal` | Equity-based `equityBasedPositionSize(IInstrument)` (no BPV); `RiskBasedPositionSizing=false` (L44) | No stop order (signal exits only). Sizing distance `dist = max(|close − MA|, MinStopAtrMult × ATR(14))` in `riskSizeWithMinStop` L94–116 | **Move** |
| 2 | `_AdaptiveSuperSmootherSE` | : `_CustomSignal` | same (L43) | same | **Move** |
| 3 | `_AdaptiveSuperSmootherCross` | : `_CustomSignal` | same (L53) | same | **Move** |
| 4 | `_SuperSmootherCross` | : `_CustomSignal` | same (L74) | same | **Move** |
| 5 | `_SuperSmoother` | : `_CustomSignal` | same (L43) | same | **Move** |
| 6 | `_BreakoutLELX` | : `_BreakoutBase` | `_BreakoutBase.positionSize()` L372–394: `min(equitySize, riskSize, volumeSize)` including zeros; equity leg `trunc(E × MaxEquityPercent / Close)` no BPV; risk leg with BPV | Protective stop `m_stopLossExit` at `m_projectedStopLossPrice` (L404) | **Move** |
| 7 | `_BreakoutSESX` | : `_BreakoutBase` | same | same (short) | **Move** |
| 8 | `_BreakoutAutoLELX` | : `_BreakoutAutoBase` : `_BreakoutBase` | same | same | **Move** |
| 9 | `_EpisodicPivotLE` | : `_CustomSignal` | `pickSize` L403–410: min of the positive equity, risk and volume sizes; risk = price distance, no BPV; equity fallback when risk size 0 | Stop `IntradayLow − StopLossBuffer` (RB-11, "the stop that is actually sent") | **Move** |
| 10 | `_EpisodicPivotHighVolumeLE` | : `_CustomSignal` | same | same | **Move** |
| 11 | `_EpisodicPivotLELX` | : `_EpisodicPivotBase` | same; `AbsoluteSize` opt-in | RTH: `IntradayLow − StopLossBuffer`; pre-/post-market: `entry − StopLossBuffer` (RB-05) | **Move** |
| 12 | `_EpisodicPivotHighVolumeLELX` | : `_EpisodicPivotBase` | same; `AbsoluteSize` opt-in | same | **Move** |
| 13 | `_ParabolicShortSESX` | : `_CustomSignal` | `entryPositionSize` L405–424 `min(equity, risk, volume)`; `RiskBasedEntryPercent` 0.0075; no BPV; `AbsoluteSize` opt-in | Protective stop at `entryDayHigh` (L464, L476) | **Move** |
| 14 | `_DeltaDivRevFuturesLELX` | : `_VolumeProfileFuturesBase` | Risk-based 1 % with BPV (L676), then `capByNotional` at `close × BPV`, `MaximumEquityPerPosPercent = 1.0` (L678–680) | Protective stop `swingLow − StopBufferTicks × tick` (L655) | **Move** (§3.4) |
| 15 | `_DeltaDivRevFuturesLELX2` | : `_VolumeProfileFuturesBase` | same pattern (L181–183); `AbsoluteSize` opt-in | Protective stop `low` = `Low.Lowest(LowLookbackLength)` (L155, L197) | **Move** (§3.4) |
| 16 | `_TrendLine` | : `_CustomSignal` (nested `Entry`) | Own entry / exit instruction scripting; `EquityPercent` 1.0, `MaxRiskBasedEquityPercent` 1.0 | Own | **Excluded** (owner 8:42 PM) |
| 17 | `_A2_63_RegimeGate` | : `_CustomSignal` | Fixed 1 (`HostConfig.contracts = 1`), pre-registered | — | **Excluded** (test / pre-registered) |
| 18 | `_TestGate0` | : `_VolumeProfileFuturesBase` | Fixed 1, canary | — | **Excluded** |
| 19 | `_TestPortArm` | : `PortfolioSignalObject` | Throw-away PT test, size 1 or coded 3 | — | **Excluded** |
| 20 | `_TestPortThrottle` | : `_CustomSignal` | Throw-away PT test, `sizeForRisk` 0.5 %, fallback 1 | — | **Excluded** |
| 21 | `_BuyAndHold` | : `SignalObject` | `InitialCapital / Close`, no BPV; STOCKS ONLY | No stop | **Out of scope** (§6) |
| 22 | `_SineWave` | : `SignalObject` | Exposure ladder, blocks of 10 | No stop | **Out of scope** |
| 23 | `_PriceActionPivots` | : `SignalObject` | `trunc((InitialCapital + NetProfit) / Close)` | Pivot stop `m_StopLossPrice` (L98) | **Out of scope** |
| 24 | `_KAMA` | : `SignalObject` | `Contracts.Default` or fixed-ratio MM | Signal exits only | **Out of scope** |
| 25 | `_PriceAction` | : `SignalObject` | same; entry flags never set (`openLongTrade = false`, TODO L228) | — | **Out of scope** (sends no entries) |
| 26 | `_PriceActionPullback` | : `SignalObject` | same static / fixed-ratio | Pivot trailing stop | **Out of scope** |
| 27 | `_EhlersFilter` | : `SignalObject` | `RiskManager` + `StaticSizing` 100000 | Library exits | **Out of scope** |
| 28 | `_EconomicCalendar` | : `SignalObject` | same, static 100000 | Own exit strategies incl. stop-loss | **Out of scope** |
| 29 | `_StructuralTargetPatterns` | : `SignalObject` | `Contracts.Default` | Stop `_LX_SL` / `_SX_SL` | **Out of scope** |
| 30 | `_ChartTrading_Advanced` | : `SignalObject` | Manual toolbar, absolute 100 default | UI stop | **Out of scope** |
| 31–37 | `_AbsorptionRevFuturesLELX`, `_AbsorptionRevFuturesSESX`, `_DeltaDivRevFuturesSESX`, `_POCPullbackLELX`, `_POCPullbackSESX`, `_StackedImblContLELX`, `_StackedImblContSESX` | : `_VolumeProfileFuturesBase` | D-10 placeholders, no entries (on `origin/cursor/d10-3` they use the #159 sizer, `ThreeCap`) | — | N/A |
| 38–67 | `_Test1` … `_Test30` | : `_CustomSignal` | Inert test slots | — | N/A |
| 68–70 | `_AutocorrelationReversals`, `_ReversalLELX`, `_Simple` | : `SignalObject` | RB-17 templates, no entries | — | N/A |
| 71–77 | `_ExitStatic`, `_ExitHalfRiskHalfRoll`, `_FlattenPosition`, `_StpOrLim_Exit`, `_GenericExit`, `_EpisodicPivotBase`, `_EpisodicPivotLX` | various | Exit-only | — | N/A |
| 78–79 | `_StopsAndTargets`, `_Stops_And_Targets` | : `SignalObject` | Superseded by GX | — | N/A |
| 80–91 | `_CheckData`, `_RootDump`, `_RateOfChange`, `_MarketBreadth`, `_CmeSessionClockTest`, `_DvpEngineTest`, `_EventCalendarTest`, `_McBidAskProbe`, `_MtfProbe`, `_RollEvidenceProbe`, `_TradeManagerTest`, `_VolumeProfileTest1` | various | Probes / engine tests | — | N/A |
| 92–94 | `_PortfolioRiskManager`, `_PortfolioRiskManager_ScaledBook`, `_TestPortThrottleMM` | : `PortfolioSignalObject` | M-PORT money managers | — | N/A |
| 95–101 | `_BreakoutAutoBase`, `_BreakoutBase`, `_CustomSignal`, `_QullamaggieBase`, `_TimeRangeSignal`, `_VolumeProfileBase`, `_VolumeProfileFuturesBase` | abstract | Bases (`_BreakoutBase` is edited for its three children) | — | N/A |

### 2.4 Sandbox audit table (223 files, not compiled)

| Group | Files | Current default sizing | Verdict |
|---|---:|---|---|
| #159 sizer hosts | 128 | `SizingMode = ThreeCap`; `RiskPct = _PortSize.RiskPctDefault` (0.01 = 1 %), `_PS_02` `RiskFractionPct = 0.01` | **Compliant**, unchanged |
| Inherit a sizer parent | 7 | listed in §2.2 | **Compliant**, unchanged |
| Fixed 1, trades | 2 | `_A2_09_NoiseBandLong` (`Contracts.Default`), `_A2_54_UpGapPullback` (`m_restQty = 1`); 1 % budget skip | **Move** |
| Fixed 1, test | 1 | `_GX_00_TestHost` | **Excluded** |
| Fixed-1 declared, no orders | 16 | `_A2_29_EntropyDayType`, `_A2_31_KlGate`, `_A2_34_VtTarget`, `_A2_36_GammaFilter`, `_A2_37_DislocationFilter`, `_A2_38_MetaorderDrift`, `_A2_40_CostModel`, `_A2_43_ConfluentHvn`, `_A2_48_PoorHighsLows`, `_A2_50_OpeningRvGate`, `_A2_59_KaufmanCostUnables`, `_A2_61_EfficiencyRatioSession`, `_A2_72_ProgressiveExposureLadder`, `_KD_05_HTFDetrendedRail`, `_KD_08_ForwardConeDiagnostic`, `_PF_03_XmktBetaMonitor` | N/A |
| Modules, no orders | 69 | none | N/A |

---

## 3. Design

### 3.1 Default for every moved signal
Wire the #159 sizer exactly as the sandbox hosts do (§1.1), with the default `ThreeCap` settings:

```
SizingMode    = ThreeCap
AllocationPct = 0    -> class default (0.5 = 50 % futures on margin, 0.3 = 30 % stocks / ETFs on price × BPV)
RiskPct       = 0.01 -> 1 % of E, stop distance × BPV
MaxAdvPct     = 0.2  -> 20 % of ADV20 from a separate daily series
FixedContracts= 2   -> mechanics mode only (opt-in via SizingMode = FixedContracts)
```

At each entry: `q = proposeSize(side, entry, structuralStop[, widenedStop])`; send only when `q >= 1`. `proposeSize` writes the sizer's `SIZE Info` line with `bind(...)` (the binding cap) and the rate-limited skip line `size 0 (<cap>)`.

**No new sizing helper.** The rev 1.2 `defaultRiskSize` is dropped. Nothing new is added to `_CustomSignal`; moved hosts call `proposeSize` directly.

### 3.2 Stop distance the sizer expects
`proposeSize(side, entry, structuralStop, widenedStop = NaN)` requires a `structuralStop` on the loss side of `entry` (long: stop < entry; short: stop > entry). Otherwise the proposal is `Invalid` (Error line, q = 0). The risk cap uses the widened stop when one is valid and wider.

**Breakouts, stop on the wrong side of the entry (rev 2.2, #199 review note 7).** A breakout's protective stop can end up on the wrong side of the entry (long: stop ≥ entry; short: stop ≤ entry), for example after a gap. That is a **normal market state, not an error**. The breakout host checks for it **before** calling `proposeSize` and skips the entry with an **Info** line: reason `stop on wrong side of entry`, plus the side and the relation between entry and stop, **with no prices** (§4.3). No sizing call is made, and the host must **not** go back to the old absolute-distance sizing (`Math.Abs(IntradayClose − m_projectedStopLossPrice)`). The sizer itself is unchanged: if it were called with such a stop it would still return `Invalid` and log an Error. `SIZE Error` stays reserved for misconfiguration and broken invariants. A test covers this (§7 T12). **Rev 2.3 (owner decision 2026-12-13):** the check applies on **every** sizing path of `_BreakoutBase.positionSize()`, including the fixed-size opt-in `AbsoluteSize > 0` (and `SizingMode = FixedContracts`, which already goes through the sizer path). A fixed-size breakout with the stop on the wrong side of the entry skips the entry too, with the same Info `logSkip` (same reason, same `+1: stop >= entry` / `-1: stop <= entry` detail, rate-limited once per day per reason) and returns 0 instead of `AbsoluteSize`.

| Signal | Natural stop | Stop passed to `proposeSize` |
|---|---|---|
| Breakouts | Protective stop `m_projectedStopLossPrice` | `structuralStop = m_projectedStopLossPrice`; entry = `IntradayClose`; side = `m_longPosition ? +1 : −1` |
| Episodic Pivot | Stop `IntradayLow − StopLossBuffer` (RB-11), pre-/post-market `entry − StopLossBuffer` (RB-05) | that stop; side +1 |
| `_ParabolicShortSESX` | Protective stop `entryDayHigh` (L464) | `IntradayHigh` (the price the current `risk` uses, L310 / L391); side −1 |
| DeltaDiv LELX | Protective stop `swingLow − StopBufferTicks × tick` | that stop; side +1 |
| DeltaDiv LELX2 | Protective stop `low` | that stop; side +1 |
| A2-54 | Protective stop `m_stop` (RTH high / low ± tick, cost-floor widened) | that stop; side from the entry direction |
| **Super smoothers** | **No stop order** (signal exits only) | The existing sizing distance: `stop = close ∓ dist`, `dist = max(|close − MA|, MinStopAtrMult × ATR(14))` (as `riskSizeWithMinStop` computes it today). Keep the existing `min stop ATR not ready` skip before ATR(14) is warm. |
| **A2-09** | **No stop order** (market entry, market exit; `journalArm` gets NaN stop) | Follow the `_A2_69_KaufmanThreeDay` convention (*Confirmed by Ettienne 2026-12-07*, T-SR2): `stop = planned − side × 1 × daily ATR20` from M-DAILY (`NeedsDaily = true`), a sizing distance only. No valid ATR20 yet → skip, logged. |

So for no-stop signals the hosts already use a **sizing distance** in place of a stop: the super smoothers' ATR-floored min stop (intraday ATR(14)), and A2-69's 1 × daily ATR20. Moved no-stop signals keep / adopt one of these; no stop order is added.

### 3.3 ADV daily series (`AdvDataStream`) — decided (Q2)

**Decision (Ettienne, 2026-12-08):** a daily series is **required**. On every moved signal that has no daily series today, `AdvDataStream` defaults to the daily series index: **Data2**, or **Data3** where Data2 is already used for something else (cumulative delta, a higher-timeframe or second-instrument series). The chart must carry that daily series (same instrument as Data1).

**What the #159 sizer does today when the daily series is missing or not daily** (read at `98b4944`):
- The shared default is **0 = unset**: `_PortSize.AdvDataStreamDefault = 0` (`_PortMM.Function.CS` L668–670, *"Confirmed by Ettienne 2026-12-07 (P5): the AdvDataStream input has no default. 0 = not set, and ThreeCap refuses to run"*).
- `startSizer()` (`_CustomSignal.Strategy.CS` L5896) runs from `_CustomSignal.StartCalc` (L4296). For `ThreeCap` only (L5912), it checks `AdvDataStream` in this order and each failure is loud:
  1. **Unset (0):** `sizerFail(… "AdvDataStream is not set (0). ThreeCap reads ADV20 from a separate daily data series; set AdvDataStream to its Data index")` (L5936–5937).
  2. **Missing** (index < 1, > `MaxDataStream`, or `!IsExist(ds)`): `sizerFail(… "AdvDataStream(N) is not a data series on the chart: ThreeCap reads ADV20 from a separate daily series")` (L5938–5939).
  3. **Not 1-day** (`BarsOfData(ds).Info.Resolution` is not `EResolution.Day` with size 1): `sizerFail(… "AdvDataStream(DataN) is not a 1-day series: ADV20 is never built from intraday bars")` (L5940–5942).
  4. **Data1:** `sizerFail(… "AdvDataStream(Data1) is the traded series: ADV20 needs a separate daily series")` (L5943–5944).
- `sizerFail` writes `SIZE Error: …` with `traceAlways` and throws `ArgumentException` (L5961–5966), so the study stops at `StartCalc`. There is no silent fallback and no size computed from intraday bars.
- **FixedContracts mode skips these checks** (they sit inside `if (s.mode == ESizingMode.ThreeCap)`).
- The sizer does **not** check that the daily series is the same instrument as Data1; the chart layout must use the traded instrument's daily series.
- Warm-up is not a failure: with fewer than 20 completed daily bars, q = 0 with `bind(AdvWarmup)` (`_PortSize.Propose` L764–767; `AdvDays = 20`, L659).
- Every base in the moved hosts' chains calls `base.StartCalc()` (`_VolumeProfileBase` L1495, `_VolumeProfileFuturesBase` L131, `_EpisodicPivotBase` L119, `_BreakoutBase` L158, `_BreakoutAutoBase` L69), so a host that calls `sizerNeeds(...)` before its own `base.StartCalc()` reaches `startSizer`.

**Per-signal `AdvDataStream` default (all 17 moved signals).** The default is set on each moved host's own `AdvDataStream` input (constructor / `Create()`). The shared `_PortSize.AdvDataStreamDefault` (0) and the 135 sandbox sizer hosts are **not** changed.

| # | Moved signal (`.Strategy.CS`) | Data streams used today (at `98b4944`) | `AdvDataStream` default | Chart must add |
|---:|---|---|---:|---|
| 1 | `_AdaptiveSuperSmootherLE` | Data1 only (no `BarsOfData`) | **2** | daily Data2 |
| 2 | `_AdaptiveSuperSmootherSE` | Data1 only | **2** | daily Data2 |
| 3 | `_AdaptiveSuperSmootherCross` | Data1 only | **2** | daily Data2 |
| 4 | `_SuperSmootherCross` | Data1 only | **2** | daily Data2 |
| 5 | `_SuperSmoother` | Data1 only | **2** | daily Data2 |
| 6 | `_BreakoutLELX` | Data2 = daily timeframe (`_BreakoutBase` L187 `m_dailyTimeframe = BarsOfData(2)`; header "2 - Daily") | **2** | none (Data2 already daily) |
| 7 | `_BreakoutSESX` | same as `_BreakoutLELX` | **2** | none |
| 8 | `_BreakoutAutoLELX` | Data2 = daily (`_BreakoutBase` L187); Data3 = optional market daily series for the market-mode filter (`_BreakoutAutoBase` L79–87, only if `IsExist(3)`) | **2** | none. Do not point it at Data3 when Data3 is another instrument. |
| 9 | `_EpisodicPivotLE` | Data2 = daily (`BarsOfData(2)`, L105) | **2** | none |
| 10 | `_EpisodicPivotHighVolumeLE` | Data2 = daily (`BarsOfData(2)`, L123) | **2** | none |
| 11 | `_EpisodicPivotLELX` | Data2 = daily (`_EpisodicPivotBase` L128) | **2** | none |
| 12 | `_EpisodicPivotHighVolumeLELX` | Data2 = daily (`_EpisodicPivotBase` L128) | **2** | none |
| 13 | `_ParabolicShortSESX` | Data2 = secondary intraday, Data3 = daily (`BarsOfData(3)`, L191; header "Daily timeframe") | **3** | none (Data3 already daily) |
| 14 | `_DeltaDivRevFuturesLELX` | Data2 = cumulative delta (header L13). Data3+ = optional higher-timeframe price for confluence (`ConfluenceDataStream2/3`, default -1 = off) | **3** | daily Data3 (Data4 if Data3 is used for confluence) |
| 15 | `_DeltaDivRevFuturesLELX2` | Data2 = cumulative delta (header L15, `BarsOfData(2)` L99). Data3+ = optional confluence | **3** | daily Data3 (Data4 if Data3 is used for confluence) |
| 16 | `sandbox/_A2_09_NoiseBandLong` | Data1 = 1-minute, Data2 = 30-minute (header §8 L42–44) | **3** | daily Data3 |
| 17 | `sandbox/_A2_54_UpGapPullback` | Data1 only (header §8 L42–44: "Data2: Not applicable unless CalcBar reads it") | **2** | daily Data2 |

Totals: **13 signals default to 2** (five super smoothers, three breakouts, four Episodic Pivot, A2-54) and **4 default to 3** (`_ParabolicShortSESX`, two DeltaDiv, A2-09). Nine of the 17 need a daily series added to the chart: the five super smoothers, both DeltaDiv, A2-09 and A2-54.

**Notes for Coder.**
- `_BreakoutBase` already requires Data2 to be on the chart (`BarsOfData(2)`, L187) and only checks that Data1 is a shorter timeframe than Data2 (L189–195). The sizer adds the strict check that the `AdvDataStream` series is 1-day (L5940–5942).
- DeltaDiv: if a chart points `ConfluenceDataStream2/3` at Data3 for a non-daily higher-timeframe series, add the daily ADV series as Data4 and set `AdvDataStream = 4` on that chart. The default stays 3.
- A2-09's sizing distance uses M-DAILY `DailyContext.Atr20d` (`NeedsDaily = true`, §3.2). M-DAILY builds its daily context from Data1 by default (`DailyConfig.dataStream = 0` = aggregate Data1 per trading day, `_DailyContext.Function.CS` L22), so it does not need the ADV series. The ADV20 cap still reads the separate daily series named by `AdvDataStream`.
- Header §17 of each strategy documents the daily requirement (§5).

### 3.4 DeltaDiv: is its notional cap the allocation cap?
**No.**
- DeltaDiv cap: `capByNotional(qty, close × BPV, MaximumEquityPerPosPercent = 1.0)` = `floor(1.0 × E / (close × BPV))`: **100 % of equity in full contract notional**.
- #159 qA on futures: `floor(50 % × E / maintenance margin per contract)`. ES margin row 25,524.04 (`_InstrumentProfile.Function.CS` L491).
- Example on ES at about 5,000 (notional about 250,000) and E = 1,000,000: DeltaDiv cap ≈ 4 contracts; qA ≈ floor(500,000 / 25,524) ≈ 19. The DeltaDiv notional cap is much tighter, and at small capital it can give 0.
- DeltaDiv also has no ADV cap.

So the two DeltaDiv signals are **not equivalent** to `ThreeCap` and are moved onto the #159 sizer like the others.

### 3.5 Opt-in, and old sizing inputs — decided (Q3)

**Decision (Ettienne, 2026-12-08):** **remove** the old sizing-only inputs (for example `RiskBasedPositionSizing` and the old percent or equity inputs) on the moved signals. Removing an `[Input]` changes the study's saved input list, so **charts must re-insert those studies fresh**.

| Existing option | Where | Rev 2.1 |
|---|---|---|
| `AbsoluteSize` (fixed, > 0 overrides) | `_BreakoutBase`, `_EpisodicPivotLELX`, `_EpisodicPivotHighVolumeLELX`, `_ParabolicShortSESX`, `_DeltaDivRevFuturesLELX2` | **Keep as opt-in**: `AbsoluteSize > 0` → send `AbsoluteSize` (as today); else `proposeSize`. Not a default-sizing input. |
| `SizingMode = FixedContracts` | #159 sizer input (added to moved hosts) | Fixed opt-in for mechanics tests (default 2), as in the hosts. |
| `RiskBasedPositionSizing` | Super smoothers (5) | Bespoke mode switch. **Remove** it and the equity-based branch; the default is `ThreeCap`. |

**Old sizing-only inputs to remove (checked at `98b4944`).** Each input below is used only in its declaration, default, validation and the old sizing call / size trace, unless noted.

| Moved signal | Remove | Keep (used outside sizing) |
|---|---|---|
| Super smoothers (5) | `RiskBasedPositionSizing`, `MaxRiskEquityPerPosPercent` | `MinStopAtrMult` (sets the sizing distance) |
| Breakouts (`_BreakoutBase`) | `MaxEquityPercent`, `MaxRiskBasedPercent`, `MaxVolumePercent`, `UseRoundLots` | `AbsoluteSize` (opt-in) |
| `_EpisodicPivotLE`, `_EpisodicPivotHighVolumeLE` | `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`, `MaximumVolumeBasedPercent`, `UseRoundLots` | `RequiredClosePercentile` (close-percentile entry filter, `_EpisodicPivotLE` L161); `VolumeLength`, `MinimumDailyVolumePercentile`, `AbsoluteAboveAverageVolume`, `RequiredVolumePercentile` (volume entry filters, `_EpisodicPivotHighVolumeLE` L160, L172) |
| `_EpisodicPivotLELX`, `_EpisodicPivotHighVolumeLELX` | `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`, `MaximumVolumeBasedPercent`, `UseRoundLots` | `AbsoluteSize` (opt-in); `RequiredClosePercentile` (`_EpisodicPivotLELX` L176) and the high-volume entry filters (`_EpisodicPivotHighVolumeLELX` L161, L188) |
| `_ParabolicShortSESX` | `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`, `MaximumVolumeBasedPercent`, `UseRoundLots` | `AbsoluteSize` (opt-in); `ClosePercentile` (L388), `VolumePercentile` (L368) (entry filters) |
| `_DeltaDivRevFuturesLELX` | `RiskPercent`, `MaximumEquityPerPosPercent` | `ProfitFactor` (target hurdle, L691) |
| `_DeltaDivRevFuturesLELX2` | `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent` | `AbsoluteSize` (opt-in) |
| `sandbox/_A2_09_NoiseBandLong`, `sandbox/_A2_54_UpGapPullback` | none (only input is `NoEntryMinutesBeforeFlat`, L156) | — |

**DeltaDiv LELX `RiskPercent`.** Used for sizing (L656 `riskEquity = equityAvailable(RiskPercent)`, L676 `riskBasedPositionSize`) and in log text only (`budget$(…)`, L660, L668, L693, L698). The target hurdle uses the actual risk of the sized qty (`LelxRules.RiskDollars(dollarRiskPerContract, qty)`, L690), not `RiskPercent`. So it is removed; drop it from those log lines.

**Base sizing helpers.** `_CustomSignal.equityBasedPositionSize`, `riskBasedPositionSize`, `stopLossBasedPositionSize`, `volumeBasedPositionSize`, `capByNotional` (L6167–6311) and `_EpisodicPivotBase.pickSize` (L403) are **not deleted**: other signals (legacy, excluded, D-10 placeholders) and tests still use them.

**Tests that assert removed inputs** must be updated (§7): the RB-48 source checks for `RiskBasedPositionSizing` / `MaxRiskEquityPerPosPercent` and the RB-26 source check that the four Episodic Pivot entry files contain `pickSize(` and `RiskBasedEntryPercent > 0` (`tests/RootStrategyTests/Program.cs` L436). The `pickSize` value tests (L431–434) stay.

**Equity-based path.** After the move, no default path in a moved signal uses `equityBasedPositionSize`. The rev 1.1 divisor fix (`close × BPV`) is not applied; no equity-based opt-in remains in the moved signals. Legacy `SignalObject` exposure formulas are out of scope (§6).

---

## 4. Changes per file

Every moved host gets the same wiring (§1.1): six #159 inputs declared, `ThreeCap` defaults in `Create()` / constructor, `AdvDataStream` default per §3.3, `sizerNeeds(...)` before `base.StartCalc()`, and `proposeSize(side, entry, stop)` at each entry. The host's old sizing call is replaced by `q`, and the order sends `q` when `q >= 1`. Each host removes its old sizing-only inputs (§3.5) and documents the daily ADV series in its header §17 (§5).

### 4.1 `_CustomSignal.Strategy.CS`
**No change.** `sizerNeeds`, `proposeSize`, the config line and the skip lines are already there.

### 4.2 Super smoothers (5 files)
| File | Change |
|---|---|
| `_AdaptiveSuperSmootherLE` (call site L76), `_AdaptiveSuperSmootherSE` (L75), `_AdaptiveSuperSmootherCross` (L101, L111), `_SuperSmootherCross` (L144, L149), `_SuperSmoother` (L103, L108) | Replace `int size = RiskBasedPositionSizing ? riskSizeWithMinStop(ma, isLong) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);` with: compute `dist` as today (`atrWarm` / `minStopDistance`; not warm → existing `min stop ATR not ready` skip, no entry); `stop = close ∓ dist`; `size = proposeSize(isLong ? +1 : −1, close, stop);`. Add the six sizer inputs (`AdvDataStream` default **2**; the chart needs a daily Data2). Remove `RiskBasedPositionSizing` and `MaxRiskEquityPerPosPercent`; keep `MinStopAtrMult` (it sets the sizing distance). Remove the private `riskSizeWithMinStop` sizing call and its `size 0 (risk too small for min stop)` skip (the sizer's `size 0 (<cap>)` replaces it). Keep the pure `minStopDistance`. Remove `riskSizeForMinStop` where present (LE, SE, Cross, `_SuperSmoother`; not in `_SuperSmootherCross`) and `skipEquityFields` (its only strategy use is the removed skip at LE/SE L111, Cross L163, `_SuperSmoother` L141, `_SuperSmootherCross` L183); update the tests that call them (§7). |

### 4.3 Breakouts (`_BreakoutBase` + 3 children)
| File | Change |
|---|---|
| `_BreakoutBase.Strategy.CS` | `positionSize()` L372–394 is rewritten to keep `AbsoluteSize > 0 → AbsoluteSize`, else `proposeSize(m_longPosition ? +1 : −1, IntradayClose, m_projectedStopLossPrice)`. Remove `equitySize`, `riskSize`, `volumeSize` and the min. Add the six sizer inputs (`AdvDataStream` default 2). **Remove** the old inputs `MaxEquityPercent`, `MaxRiskBasedPercent`, `MaxVolumePercent`, `UseRoundLots` (sizing only; validated at L165–167). **Rev 2.2 (#199 review note 7):** on the sizer path, before `proposeSize`, check whether `m_projectedStopLossPrice` is on the wrong side of `IntradayClose` (long: stop ≥ close; short: stop ≤ close). If so: `logSkip("stop on wrong side of entry", …)` at **Info** (the default `logSkip` level), where the detail gives the side (`+1` / `−1`) and the relation (long: `stop >= entry`; short: `stop <= entry`), with no prices; return 0; do **not** call `proposeSize`; do **not** size on the absolute distance. `AbsoluteSize > 0` is checked first, as today (that opt-in does not call the sizer). **Rev 2.3 (owner decision 2026-12-13):** the wrong-side check runs **before** the `AbsoluteSize > 0` return, so `AbsoluteSize > 0` with a wrong-side stop also calls `logSkip("stop on wrong side of entry", m_longPosition ? "+1: stop >= entry" : "-1: stop <= entry")` at Info and returns 0. With the stop on the loss side, `AbsoluteSize > 0` still returns `AbsoluteSize` as before. Test: §7 T12. |
| `_BreakoutLELX` (L93), `_BreakoutSESX` (L90), `_BreakoutAutoLELX` (L154) | Call sites unchanged in shape (`int size = positionSize();`), plus their `filterTally("positionSize=0", …)`. |

### 4.4 Episodic Pivot (4 files + base)
| File | Change |
|---|---|
| `_EpisodicPivotLE` (L177–180), `_EpisodicPivotHighVolumeLE` (L197–200) | Replace the three-sizer block and `pickSize` call with `size = proposeSize(+1, close, IntradayLow − StopLossBuffer)`. Add the six sizer inputs (`AdvDataStream` default **2**). Remove `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`, `MaximumVolumeBasedPercent`, `UseRoundLots`. |
| `_EpisodicPivotLELX` (L216–225), `_EpisodicPivotHighVolumeLELX` (L244–253) | Keep `AbsoluteSize > 0`. Else `proposeSize(+1, entryPrice, stop)` with the RTH / pre-market stop (§3.2). Add the six sizer inputs (`AdvDataStream` default **2**). Remove `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`, `MaximumVolumeBasedPercent`, `UseRoundLots`. |
| `_EpisodicPivotBase.Strategy.CS` | `pickSize` stays (tests at `tests/RootStrategyTests/Program.cs` L431–433 use it) but is no longer called by the entry strategies. |

### 4.5 `_ParabolicShortSESX`
Keep `AbsoluteSize > 0` (L411). Else `size = proposeSize(−1, close, IntradayHigh)` (L415–419 block replaced). Add the six sizer inputs (`AdvDataStream` default **3**). **Remove** `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent` (0.0075), `MaximumVolumeBasedPercent`, `UseRoundLots`.

**Log level of zero-size skips (rev 2.2, #199 review note 4).** Normal warm-up and zero-size skips in the hosts are logged at **Debug**: the two `_ParabolicShortSESX` zero-size traces (`entryFirstBearishBarShort`, `entryFirstLowerHigh`) and the EP LELX size-0 Warning. The sizer's own rate-limited SKIP Info line (`SKIP size 0 (<cap>): SIZE Info: …`) already records each skip's reason, risk and cap, so a second host-level Error or Warning would only duplicate it and break "0 Errors". So **"0 Errors" means no Errors from normal operation** (§8).

### 4.6 DeltaDiv (2 files)
| File | Change |
|---|---|
| `_DeltaDivRevFuturesLELX` | Replace L676–680 (`riskBasedPositionSize` + `capByNotional`) with `qty = proposeSize(+1, close, stopPrice)`, `stopPrice = swingLow − StopBufferTicks × tick` (L655). Keep the existing `close <= stopPrice` skip (L658). Add the six sizer inputs (`AdvDataStream` default **3**; the chart needs a daily Data3). **Remove** `RiskPercent` (drop `budget$(…)` from its log lines) and `MaximumEquityPerPosPercent`, with their validation (L301–302, L315–316). |
| `_DeltaDivRevFuturesLELX2` | Keep `AbsoluteSize > 0` (L172). Else replace L181–183 with `size = proposeSize(+1, refPrice, low)`. Add the six sizer inputs (`AdvDataStream` default **3**; the chart needs a daily Data3). **Remove** `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`. |

### 4.7 Sandbox fixed-1 (2 files, not compiled)
| File | Change |
|---|---|
| `sandbox/_A2_09_NoiseBandLong` | Entry `(entryOpen() ? m_le : null)?.Send()` (L242, `Contracts.Default`) → `q = proposeSize(+1, Bars.Close[0], Bars.Close[0] − atr20)` with `atr20` = M-DAILY `DailyContext.Atr20d` (`NeedsDaily = true`); no ATR20 yet → skip, logged; `Send(q)` when `q >= 1`. Add the six sizer inputs (`AdvDataStream` default **3**; Data2 is the 30-minute series, so the chart needs a daily Data3). Update the `// Size:` and `// Risk limit:` header lines and header §17 (§5). No old sizing input to remove. **Rev 2.2:** the entry order `m_le` uses `Contracts.UserSpecified` (it was `Contracts.Default`, which ignores `Send(n)`), so `Send(q)` sends q. `DailyConfig.atrRestartOnRoll = false` next to `NeedsDaily = true`, per the owner's PR #46 rule for any host that reads `Atr20d` (carry the 20-day ATR over the roll). No valid ATR20 yet → skip, logged at Info as `size 0 (no ATR20)` (§8). |
| `sandbox/_A2_54_UpGapPullback` | Replace `m_restQty = 1` (L154, L204) with `m_restQty = proposeSize(side, entryPrice, m_stop)`; `m_stop` as at L198–201. Add the six sizer inputs (`AdvDataStream` default **2**; the chart needs a daily Data2). Update header lines and header §17 (§5). No old sizing input to remove. **Rev 2.2:** the entry orders `m_le` / `m_se` use `Contracts.UserSpecified` (they were `Contracts.Default`, which ignores `Send(px, n)`), so `Send(m_restPx, m_restQty)` sends the sized qty. **One sizing attempt per day:** when q is 0, `m_done = true` for that day (as A2-04), so the day's setup is not retried; `m_done` resets on the next day. |

### 4.8 Excluded or out of scope, unchanged
`_TrendLine` (owner 8:42 PM), `_A2_63_RegimeGate`, `_TestGate0`, `_TestPortArm`, `_TestPortThrottle`, `sandbox/_GX_00_TestHost`, the 135 sandbox sizer hosts, all N/A files. **Out of scope (Q1):** the 10 legacy `SignalObject` signals (§6).

### 4.9 Files touched
`_AdaptiveSuperSmootherLE/SE/Cross`, `_SuperSmootherCross`, `_SuperSmoother`, `_BreakoutBase`, `_EpisodicPivotLE`, `_EpisodicPivotHighVolumeLE`, `_EpisodicPivotLELX`, `_EpisodicPivotHighVolumeLELX`, `_ParabolicShortSESX`, `_DeltaDivRevFuturesLELX`, `_DeltaDivRevFuturesLELX2`, `sandbox/_A2_09_NoiseBandLong`, `sandbox/_A2_54_UpGapPullback`, `tests/RootStrategyTests/Program.cs`. Not `_CustomSignal`, not `_TrendLine`, no `PLStudies.csproj`.

---

## 5. Inputs and header §17

Each moved host gets the sandbox host's §17 block (copy of `sandbox/_A2_04_OvernightInventory.Strategy.CS` L111–118), with two changes for this PR: the host's own `AdvDataStream` default (§3.3) and a **Required chart data** line stating the daily series requirement (Q2).

```
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream <2 or 3, this strategy's default in §3.3>
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Required chart data: a separate DAILY series (1-day bars) of the traded instrument at Data<N = AdvDataStream default>. ThreeCap needs it for ADV20; without it, or if it is not 1-day, the study stops at StartCalc with SIZE Error.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); AbsoluteSize > 0 (where it exists) overrides the sizer.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
```

**Where the §17 block goes.**
- Sandbox files (`_A2_09_NoiseBandLong`, `_A2_54_UpGapPullback`): inside the existing `// ## 17. Parameters` section (A2-09 / A2-54 L91). Update their `// Size:` / `// Risk limit:` lines (§4.7) and add the daily series to header `## 8. Data`.
- Root files: add a `// ## 17. Parameters` comment block with the lines above. Precedent in a root file: `_GenericExit.Strategy.CS` L1724 (`// ## 17. Parameters. One [Input] each. …`). Put it directly above the six sizer `[Input]` declarations (as in `_GenericExit`). Where the file has a `/// <summary>` header above the class that lists its data feeds, also add one line there naming the daily series (for example `Data2: daily, same instrument: ADV20 for the #159 sizer`).

The removed old sizing inputs (§3.5) are deleted from header §17 / header comments where they are listed.

`AbsoluteSize` where kept: `Purpose: fixed-contract opt-in; 0 = #159 ThreeCap default`.

Super smoothers: `MinStopAtrMult` stays, `Purpose: floor on the sizing stop distance, × ATR(14)`.

---

## 6. Legacy `SignalObject` signals: out of scope (Q1 decided)

None derives from `_CustomSignal`, so none can call `proposeSize` without a re-base.

| Signal | Can take the #159 sizer with a re-base? | Note |
|---|---|---|
| `_PriceActionPivots` | Yes, moderate | Pivot stop exists; `: SignalObject` → `: _CustomSignal` |
| `_PriceActionPullback` | Yes, moderate | Pivot trailing stop exists |
| `_StructuralTargetPatterns` | Yes, larger (1,387 lines) | Stop exits exist |
| `_KAMA` | Yes, but no protective stop | Needs the ATR20 sizing distance (§3.2) |
| `_EhlersFilter` | Hard | Uses the PriceAction-library `RiskManager` (static 100000 / fixed-ratio) |
| `_EconomicCalendar` | Hard (1,408 lines, own nested strategy classes) | Library `RiskManager` |
| `_SineWave` | No clean fit | Scale-in exposure ladder in blocks of 10, no stop, ETF |
| `_BuyAndHold` | No clean fit | Buy-and-hold, `InitialCapital / Close`, no stop, STOCKS ONLY |
| `_PriceAction` | Not needed | Entry flags never set (TODO L228): sends no entries |
| `_ChartTrading_Advanced` | No | Manual chart-trading toolbar; the user picks the size |

**Decision (Ettienne, 2026-12-08, Q1):** *"Leave all ten unchanged for now; re-base the ones still in use later."* All 10 are **unchanged in this PR (out of scope)**. Those still in use are re-based onto `_CustomSignal` and the #159 sizer later, in a **separate follow-up**.
Analyst's earlier recommendation, as input for that follow-up (not decided): re-base only those still in use among `_PriceActionPivots`, `_PriceActionPullback`, `_StructuralTargetPatterns` and `_KAMA`. Leave `_SineWave`, `_BuyAndHold`, `_EhlersFilter`, `_EconomicCalendar`, `_PriceAction` and `_ChartTrading_Advanced` as legacy.

---

## 7. Tests (MC-free, `tests/RootStrategyTests`)

Existing source tests assert the old bespoke sizing and must be updated: `riskSizeWithMinStop` / `RiskBasedPositionSizing` (L805–818, L1037, L1194, L1207), `skipEquityFields` (L1032–1034, L1192). `pickSize` value tests (L431–434) stay, because `pickSize` stays in `_EpisodicPivotBase`; the RB-26 **source** check on the four Episodic Pivot entry files (L436: contains `pickSize(` and `RiskBasedEntryPercent > 0`) must be updated, because both go away there (Q3).

| # | Case | Expect |
|---|---|---|
| T1 | Source: each moved host declares the six #159 inputs and sets `SizingMode = ESizingMode.ThreeCap`, `AllocationPct = _PortSize.AllocationPctClassDefault`, `RiskPct = _PortSize.RiskPctDefault`, `MaxAdvPct = _PortSize.MaxAdvPctDefault` | pass |
| T2 | Source: each moved host calls `sizerNeeds(` before `base.StartCalc()` in `StartCalc` | pass |
| T3 | Source: each moved entry calls `proposeSize(` and no longer calls `equityBasedPositionSize(`, `riskBasedPositionSize(`, `stopLossBasedPositionSize(`, `volumeBasedPositionSize(`, `capByNotional(` or `pickSize(` on the default path | pass |
| T4 | Source: the super smoothers no longer declare `RiskBasedPositionSizing`; `minStopDistance` still used for the sizing distance | pass |
| T5 | Source: `AbsoluteSize > 0` still returns `AbsoluteSize` before `proposeSize` in `_BreakoutBase` (rev 2.3: after the wrong-side-stop check, T12), `_EpisodicPivotLELX`, `_EpisodicPivotHighVolumeLELX`, `_ParabolicShortSESX`, `_DeltaDivRevFuturesLELX2` | pass |
| T6 | Source: `_TrendLine`, the test / probe signals, the sandbox sizer hosts and the 10 legacy `SignalObject` signals are unchanged versus `98b4944` | pass |
| T7 | Existing `_PortSize.Propose` tests (allocation, risk, ADV, warm-up) | unchanged, pass |
| T8 | Super smoother sizing distance: `stop = close ∓ minStopDistance(close, ma, atr, 1.0)` is below the close for a long and above it for a short, so `proposeSize` is not `Invalid` | pass |
| T9 | Source: each moved host sets `AdvDataStream` to its default in the §3.3 table (2 for the super smoothers, breakouts, Episodic Pivot, A2-54; 3 for `_ParabolicShortSESX`, DeltaDiv, A2-09); `_PortSize.AdvDataStreamDefault` is still 0 | pass |
| T10 | Source: each moved host's header §17 block names its `AdvDataStream` default and has the `Required chart data:` line for the daily series (§5) | pass |
| T11 | Source: none of the moved hosts declares the old sizing-only inputs listed in §3.5 (super smoothers: `RiskBasedPositionSizing`, `MaxRiskEquityPerPosPercent`; breakouts: `MaxEquityPercent`, `MaxRiskBasedPercent`, `MaxVolumePercent`, `UseRoundLots`; Episodic Pivot and `_ParabolicShortSESX`: `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`, `MaximumVolumeBasedPercent`, `UseRoundLots`; `_DeltaDivRevFuturesLELX`: `RiskPercent`, `MaximumEquityPerPosPercent`; `_DeltaDivRevFuturesLELX2`: `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`); kept inputs (`AbsoluteSize`, entry-filter inputs, `MinStopAtrMult`, `ProfitFactor`) are still declared | pass |
| T12 | Breakout wrong-side stop (rev 2.2, #199 review note 7). Source: `_BreakoutBase.positionSize()` checks the stop side before `proposeSize`, and on a wrong-side stop calls `logSkip("stop on wrong side of entry"` (Info) and returns 0 without calling `proposeSize`; no `Math.Abs(IntradayClose − m_projectedStopLossPrice)` sizing distance remains. Value / behaviour: long with stop ≥ entry and short with stop ≤ entry → skip, no sizing call, Info line with the side and the relation and no prices; stop on the loss side → `proposeSize` as before. **Rev 2.3 (owner decision 2026-12-13):** the same for `AbsoluteSize > 0`: source, the wrong-side check comes before the `AbsoluteSize > 0` return; behaviour, `AbsoluteSize > 0` with long stop ≥ entry or short stop ≤ entry → 0 and the same Info skip line (not `AbsoluteSize`); with the stop on the loss side → `AbsoluteSize` | pass |

All `tests/*/run.sh` must pass, and `GxMcCompile` must compile the touched root studies as C# 7.3. Sandbox files are not compiled; they are checked by source tests only.

---

## 8. Native retest (Analyst, MiniPC, Offline, 2024 only)

**Setup.** @ES 2024-01-01 to 2024-12-31, Default session. **Initial Capital 1,000,000**, set by Ettienne. Each chart needs the daily ADV series named by `AdvDataStream` (§3.3): add a daily @ES series as Data2 (or Data3 where Data2 is used). Leave volume-profile indicators untouched. Stage the build as for `pr191-98b4944` (Backup, StagePR, Verify, WaitCompile, WhichDll), and restore afterwards. **Insert each signal fresh** (Q3: the old sizing inputs are removed, so a saved study instance keeps the old input list). Check that the `SIZE Info: config` line shows `adv(DataN daily, 20 days)` with N = the signal's `AdvDataStream` default (§3.3).

| # | Signal | Chart | Why |
|---:|---|---|---|
| R1 | `_SuperSmootherCross`, `_AdaptiveSuperSmootherLE`, `_AdaptiveSuperSmootherSE`, `_AdaptiveSuperSmootherCross` | @ES 5m and 60m | Super smoother family moved to `ThreeCap`; sizing distance instead of a stop |
| R2 | `_BreakoutLELX` | @ES 5m | `_BreakoutBase` change |
| R3 | `_DeltaDivRevFuturesLELX` | @ES 5m | Notional cap replaced by qA / qV |
| R4 | `_EpisodicPivotLE` | liquid stock, if data exists; else @ES | Episodic family; stock allocation and ADV caps |
| R5 | `_ParabolicShortSESX` | same as R4 | Short side (−1) |
| R6 | `_SuperSmoother` | @ES 60m | Fifth super smoother |

Sandbox files are not compiled; A2-09 and A2-54 are checked by source tests unless loaded into a root `_TestN` slot. Excluded signals and the 10 legacy `SignalObject` signals (out of scope, Q1) are not retested.

**Record per run:** insert result, toast text, trade count, contract sizes, the `SIZE Info: config` line, the `bind(...)` values from the `SIZE Info` lines, skip reasons and counts, Error count.

**Pass criteria.**
- Insert succeeds; no `SIZE Error` (a missing daily ADV series or margin row would cause one).
- One `SIZE Info: config … mode(ThreeCap) … RiskPct(0.01) … adv(DataN daily, 20 days) …` line per run, with N = the signal's `AdvDataStream` default (§3.3).
- Trade count > 0; every entry size is a whole number of contracts ≥ 1.
- Every sized `SIZE Info` line shows `qA`, `qR`, `qV`, `q` and `bind(...)`; `q = min(qA, qR, qV)`.
- Risk at the stop ≤ 1 % of E: `q × stopDistance × BPV ≤ 0.01 × E` (E = `InitialCapital + NetProfit`). Report as a percentage.
- Skips only with a named sizer reason (`size 0 (Allocation|Risk|Adv|AdvWarmup|Invalid)`) or a named host skip: the existing `min stop ATR not ready`, and (rev 2.2, #199 review note 12) `risk not positive` (EP LELX with `StopLossBuffer` 0 before the open) and A2-09 `size 0 (no ATR20)`, both **Info** skips, not Errors; plus (rev 2.2, #199 review note 7) the breakout `stop on wrong side of entry` **Info** skip (§3.2, §4.3). **Every skip is logged with its reason.**
- 0 Errors, no Overflow, no red toasts. Normal warm-up and zero-size skips in the hosts are Debug (rev 2.2, #199 review note 4; §4.5), and the sizer's own SKIP Info line records each skip's reason, risk and cap, so **"0 Errors" means no Errors from normal operation**.

**Rev 2.2: the native pass criteria are unchanged:** 0 Errors, no Overflow, trades > 0 on @ES 2024 at 1,000,000 Initial Capital with a daily series, and every skip logged with its reason.

---

## 9. Branch and PR

- **Branch:** `cursor/threecap-all-signals`, cut from `98b4944`.
- **PR base:** `cursor/super-smoother-overflow` (#191). Separate PR.
- **Stacking:** the #159 sizer is already at `98b4944` (and in `origin/main` and #190), so **no D-10 branch is needed** (§1).
- #198 (`cursor/er-functions-align`) is also stacked on #191 and touches `tests/RootStrategyTests/Program.cs`; appending tests at the end may need a trivial rebase.

---

## 10. Decisions (2026-12-08)

Ettienne answered the three open questions of rev 2.0 on the card "Three-cap rollout: three decisions" (2026-12-08, 8:59 PM ET). **No open questions remain.**

| # | Question (rev 2.0) | Ettienne's answer | Where applied |
|---|---|---|---|
| Q1 | Legacy `SignalObject` signals (10): move to the #159 sizer? (§6) | *"Leave all ten unchanged for now; re-base the ones still in use later"* → **out of scope** for this PR; separate follow-up later. | §0, §2, §4.8, §6, T6 |
| Q2 | `AdvDataStream` default for moved hosts without a daily series today (super smoothers, DeltaDiv, A2-09, A2-54) (§3.3) | *"Yes, require a daily series and default the input to it"* → daily series required; default 2, or 3 where Data2 is taken. Per-signal defaults in §3.3 (13 × 2, 4 × 3). | §3.3, §4, §5 (header §17), §8, T9, T10 |
| Q3 | Remove the bespoke sizing inputs (`RiskBasedPositionSizing`, old percent inputs) or keep them declared but unused? | *"Remove them; re-insert studies fresh"* → old sizing-only inputs removed on the moved signals; charts re-insert those studies fresh. | §3.5, §4, §8, T11 |

**Spec-owner decisions on #199 review notes (rev 2.2).** Coder's PR #199 description lists 15 review notes; three needed a spec-owner call before the native retest.

| # | #199 review note | Spec-owner decision (Analyst, rev 2.2) | Where applied |
|---|---|---|---|
| 4 | Zero-size log levels: Parabolic's two zero-size Error traces and the EP LELX size-0 Warning (§4.5, §8) | **Accepted:** normal warm-up and zero-size skips in the hosts are logged at Debug; the sizer's SKIP Info line already records each skip. | §4.5, §8 |
| 7 | Breakout stop on the wrong side of the close became a sizer `Invalid` Error skip (§4.3, §3.2) | **Changed:** normal market state, not an error. Pre-sizer **Info** skip `stop on wrong side of entry` (side and relation, no prices); no sizing call; no absolute-distance sizing; a test covers it. `SIZE Error` stays for misconfiguration and broken invariants. | §3.2, §4.3, §7 T12, §8 |
| 12 | New skip reasons `risk not positive` (EP LELX) and A2-09 `size 0 (no ATR20)` (§8) | **Accepted:** both added to the §8 skip list as Info skips. | §8 |

---

## 11. API status

| Member | Status |
|---|---|
| `_CustomSignal.sizerNeeds(SizerInputs)`, `proposeSize(int, double, double, double)` | Present at `98b4944` (L5889, L6009) |
| `_PortSize.Propose`, `ESizingMode`, `ESizeBind` | Present at `98b4944` (`_PortMM.Function.CS` L630–800) |
| `InitialCapital`, `NetProfit`, `Portfolio.NetProfit` | Verified in the repo |
| `Bars.Info.BigPointValue` | Verified in the repo |
| M-DAILY `DailyContext.Atr20d` (`NeedsDaily`) | Used by `_A2_69` and `_A2_63_RegimeGate` |
