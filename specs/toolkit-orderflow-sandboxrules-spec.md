# Toolkit spec: order flow on `_CustomSignal` (T-OF) and retiring `_SandboxRules` (T-SR) — rev 1.1

**Rev 1.1, Tuesday 2026-12-01 (ET).** All nine decisions (E1–E9) are **Decided** (card t790s3701: *"Mark both ready and go with your recommendations on the nine #162 decisions."*), each as Analyst recommended in Rev 1.0; owner accepted recommendation. The coding plan (§C) is no longer waiting on any decision. Docs only: no code changes in this PR.

**Rev 1.0 (draft), Monday 2026-11-30 (ET).** Prepared by Analyst (Grok Bot) for Coder. Docs only: no code changes in this PR.

**Owner request.** Ettienne (t784u, 2026-11-30, his words):
- *"Why is order flow helpers (F-OF ) on _VolumeFuturesBase? This should be on _CustomSignal to allow ALL signals to perform order flow analysis."*
- *"Why do we have Sandbox related types in _SandboxRules.Function.CS? This either needs to be removed or worked into the current code base … we want to build a robust toolkit that makes it easy to build signals from _CustomSignal and it's sub-classes without having to develop too much code from scratch. If this is a test toolkit we can add it as a permanent addition to the code."*

After reading Analyst's answers (t786u, 2026-11-30 about 21:30 ET, his words): *"Please queue the 1 and 2 points above to spec and implement. We can hold off on 3 for now."*

So point 1 = Part A (T-OF), point 2 = Part B (T-SR), and point 3 = GEX, deferred (Part D).

**Sources.** Code at `origin/main` **e9aff23** (the #159 merge). Every file:line below was read there. The analysis is in Analyst's write-up of 2026-11-30 (box `/workspace/toolkit-review/q1-q3-2026-11-30.md`), carried into §A.1 and §B.1.

## Changelog
| Rev | Date | Change |
|---|---|---|
| 1.1 | 2026-12-01 | E1–E9 decided: owner accepted recommendation (card t790s3701). Each outcome is the Rev 1.0 recommendation. |
| 1.0 (draft) | 2026-11-30 | First draft. T-OF (order flow as an opt-in `_CustomSignal` component), T-SR (promote / converge / delete `_SandboxRules`), coding plan, GEX deferral note, open decisions §E. |

## 0. Ground rules (both parts)
1. **No behaviour change is intended**, except the changes decided in §E (E5: regular-session rows in M-INSTR for every signal on CL, GC, ZN, 6E, YM, RTY, stocks and ETFs, widened 2026-12-06). Every move is proven by an identical journal and trade list (T-OF) or identical clock outputs (T-SR) before the old code is deleted.
2. **Same public and protected names.** No subclass of `_VolumeProfileFuturesBase` (15 root, 201 sandbox) and no sandbox host (207 files using `_SandboxRules`) has to change in the same PR as the move. Sandbox hosts move off the forwarders later, in the #159 migration PRs (§C).
3. **Lazy and opt-in.** A signal that does not enable a component pays nothing for it: no object, no DataLoader request and no per-bar work.
4. **No new `[Input]` on a base class** (base-class-spec rev 2; Ettienne 2026-11-29 for the sizer: Inputs are declared per strategy). New settings are protected config objects, like `FlowCfg`, `TickConfig` and `GxConfig`.
5. `sandbox/` stays out of `PLStudies.csproj` (RepoLint check 7). Production code must never reference a sandbox type. New production files need one `Compile Include` line each (decision E1).
6. Holdout: any native test uses data through 2024-12-31 only, and reports no prices or dollar P&L.

---

## Part A — T-OF: order flow (F-OF / VPF-5) as an opt-in component of `_CustomSignal`

### A.1 Why it is on the futures base today
- VPF-5 was a work item of the base-class spec's **VPF** section, which is the `_VolumeProfileFuturesBase` section (`specs/base-class-spec.md` L277–287; Rev 2.5 heading L384, "VPF-5 order-flow helpers in `_VolumeProfileFuturesBase`").
- Its first consumers were the futures stubs `_StackedImblCont*`, `_AbsorptionRev*` and `_DeltaDivRev*` (L286, "Impact").
- Code history: `64dcfb4` and `6979580`, merged in PR #5 (2026-10-20). Later additions: the MC-BidAsk tier in `72b4013` (PR #19) and `CumDelta.Truncated` in `8c1cdda` (PR #48).
- The **engine** (`_OrderFlow.Function.CS`, 1,191 lines, MC-free, `tests/OrderFlowTests`) does not depend on futures. The caller supplies the reset keys (L43, `BarInput.SessionKey` L135).
- Only the **host wiring** (`_VolumeProfileFuturesBase.Strategy.CS` L581–1630, about 1,050 lines) is CME-specific:

| Coupling | Where (e9aff23) |
|---|---|
| Session key = Globex date; RTH reset via the CME value window | `updateOrderFlow` L1450–1451 (`globexDateEt`, `IsRthValueBarEt`) |
| Tick-chunk plan by Globex day and CME closed days | `planTickChunks` L974–1001 (`_OrderFlow.PlanGlobexDays(…, ck.IsGlobexClosedDay, …)`), `tickChunkWait` L1531–1548 |
| Chart volume basis lives one class up | `_VolumeProfileBase.ChartVolumeBasis` L1426, set L1502 |
| VP-3 ladder hook and M-TOD delta hook | `footprintForLadder` L1560 (virtual on `_VolumeProfileBase` L3236); `todDelta` L503 (virtual on `_CustomSignal` L964, NaN by default) |
| Lifecycle | `StartCalc` L133–134, `CalcBar` L138–149, `StopCalc` L700, `OnRecalcLastBarAfterEvent` L1095 |

**Who gains:**
- The 49 root and 13 sandbox strategies that derive directly from `_CustomSignal`, including `_BreakoutBase`, `_EpisodicPivotBase`, `_TrendLine`, `_TimeRangeSignal`, `_A2_63_RegimeGate` and the A2-36/37/38/40/49/50/56/57/58/69 and TS-01/03 sandbox files. None of them can call F-OF today.
- Stock and ETF studies. 43 sandbox files tagged "both" or "stock-only" reach F-OF only through the futures base, with Globex keys.

**Precedent:** M-TICK (PR #142) already runs a lazy DataLoader 1-tick Trade stream on `_CustomSignal` (L1425–1660), using instrument-agnostic session-gap chunking (`TickChunkFeed.PlanSessions`).

### A.2 Target design
1. **Component, not more base-class bulk.**
   - The MC-free state (loader bookkeeping, chunk scheduler, McBidAsk cache and recalc gate, queue) moves into `_OrderFlow.Function.CS` as an `OrderFlowHostState` class. That file is already in `PLStudies.csproj` and already MC-free, so it stays testable in `tests/OrderFlowTests`.
   - The MC calls (DataLoader requests, `ExecControl`, `Bars.*`) move into a single `// ---- F-OF host ----` region of `_CustomSignal`, the same split M-TICK uses (`_TickStream` + `_CustomSignal` L1425ff).
   - No new production file is needed for T-OF (decision E2).
2. **Lazy.** `OrderFlowEnabled` defaults to `false`. While it is false, `startOrderFlow()` returns before creating the engine or issuing any request (today's L692 behaviour), and every helper returns `Unavailable` / empty. The fields are allocated only on the first enable.
3. **Unchanged API, moved up.** These members move to `_CustomSignal` with identical signatures and accessibility, so `_VolumeProfileFuturesBase` subclasses compile unchanged:
   - `OrderFlowEnabled`, `FlowCfg`, `Flow`, `FlowTickSource`, `EFlowTickSource`, `IogMagnifierOneTick`
   - `Footprint`, `BarDelta`, `CumDelta`, `DiagonalImbalances`, `StackedImbalances`, `Absorption`
   - `EFlowTickSource` is nested in `_VolumeProfileFuturesBase` today (L583). It moves to be nested in `_CustomSignal`, so derived classes still see it unqualified. No `.CS` file on e9aff23 spells it `_VolumeProfileFuturesBase.EFlowTickSource`.
4. **Generic session hooks on `_CustomSignal`; CME specifics from the futures base.**

| Hook (protected virtual on `_CustomSignal`) | Default (any instrument) | `_VolumeProfileFuturesBase` override |
|---|---|---|
| `flowSessionKey(DateTime barEt)` | `tradingDayKey(barTime)` (L3563) | `globexDateEt(et)` (today's L1450) |
| `flowIsRthBar(DateTime barEt)` | `isRthBar(barTime)` (L931; M-INSTR RTH split) | `IsRthValueBarEt(et)` (today's L1451) |
| `flowPlanChunks(firstBar, lastBar, …)` | `TickChunkFeed.PlanSessions` (session-gap plan, as M-TICK) | `_OrderFlow.PlanGlobexDays(…, IsGlobexClosedDay, …)` (today's L974–1001) |
| `ChartVolumeBasis` | moves from `_VolumeProfileBase` L1426 to `_CustomSignal` (set in `_CustomSignal.StartCalc` from `Bars.Info.BVO`) | n/a |
| `todDelta(out tier)` | implemented in `_CustomSignal` from the closed footprint (today's futures body, L503–515) | override deleted |
| `footprintForLadder(bar)` | stays on `_VolumeProfileBase`, which now reads the base engine | override deleted |

5. **CalcBar placement: the main risk.** The recalc check must stay the **last statement** of the CalcBar that hosts it, because `ExecControl.Recalculate()` unwinds (Recalc spec §4.3, P-RC4). Today's order in the futures base (L138–149) is: `noteCalcThread` → `drainFlowQueue` → `base.CalcBar()` (VP base, then `_CustomSignal`) → `updateSessionStats` → `stepRollDetector` → `updateOrderFlow` → `mcRecalcCheck` → `flowIdleArm`. It must be preserved exactly for the 216 futures-base subclasses:
   - `_CustomSignal` gets `protected void flowPreBar()` (drain the queue) and `protected void flowPostBar()` (update, recalc check, idle arm), plus `protected virtual bool flowStepsInCustomSignal => true`.
   - `_CustomSignal.CalcBar` calls `flowPreBar()` at its start and `flowPostBar()` as its **last statement**, only when `flowStepsInCustomSignal` is true.
   - `_VolumeProfileFuturesBase` overrides `flowStepsInCustomSignal => false` and keeps calling the two steps at today's positions, so its order is byte-for-byte the same.
   - `_VolumeProfileBase` (no futures) uses the `_CustomSignal` placement. Coder to confirm that the VP-3 ladder reads still happen after `flowPostBar` there, or move them behind it.
   - `StopCalc` (flush, end loads) and `OnRecalcLastBarAfterEvent` (L1095) move to `_CustomSignal`. `_CustomSignal` does not override `OnRecalcLastBarAfterEvent` today, so there is no conflict. M-TICK does not use it.
6. **Statics.** `s_mcRecalcGuard` (process-wide McBidAsk recalc loop guard, L626) moves with the host. It stays one static per process, keyed as today.
7. **Optional shared tick request (T-OF2, after T-OF1 is proven).** With both M-TICK (`TickConfig.enabled`) and F-OF on, the chart issues two DataLoader 1-tick **Trade** requests for the same symbol. T-OF2 lets the F-OF Trade stream feed `_TickStream` (one request, two consumers). Bid and Ask stay F-OF only. Default: shared when both are on, with an opt-out `FlowCfg.ShareTradeTicksWithTick = true`. It must not change either component's outputs (TickTests and OrderFlowTests goldens unchanged).
   - **Implemented (PR cursor/t-of2-shared-trade-ticks).** `_CustomSignal.tryShareTradeTicks` (first CalcBar) decides with `TradeTickShare.Decline` (`_TickStream.Function.CS`). When shared, M-TICK issues no Trade request; `_CustomSignal.releaseChunks` forwards each released F-OF Trade chunk (and its real-time ticks) to `_TickStream` through `SharedTradeFeed`, which applies M-TICK's own `(reqFrom, planTo]` window; readiness comes from `TickChunkScheduler.TradeReady`. Sharing is declined (one Info line naming the condition, M-TICK requests as before) when: M-TICK or F-OF is off; `FlowCfg.ShareTradeTicksWithTick=false`; the F-OF tick source is not DataLoader; either side is not chunked (`FlowCfg.TickChunkByDay`, `TickConfig.chunkByDay`) or the chart is not FromTo; F-OF would skip late days (`TickChunkLate=Skip` with `TickChunkWaitMs=0`, the F-OF defaults), because a skipped day would leave M-TICK without ticks; or the F-OF loader already started. A `TRADE-REQ` line at StopCalc counts the Trade requests per owner (shared: `of(N) tick(0)`).
8. **Stocks and ETFs.** The session key is the calendar trading day (`tradingDayKey`). `FlowCfg.ResetMode = Session` resets CumDelta at the first bar of the trading day; `Rth` resets at the M-INSTR RTH open (09:30 ET). Chunks follow the session-gap plan. Nothing else differs. Whether MC/dxFeed DataLoader returns historical Bid/Ask ticks and the McBidAsk tier for equities is **unverified**. The engine already degrades per bar (Quote → TickRule → BarUpDown → Unavailable) and journals the first downgrade per session (manual §5.9), so a missing feed shows up as a quality tag, not a wrong value.

### A.3 Data limits (unchanged by the move; restated for new users)
- dxFeed in MC keeps about **2 years of ticks**, and "Only tick-level historical data is available for Ask and Bid fields" (https://www.multicharts.com/trading-software/index.php?title=DxFeed).
- With the 2025–2026 holdout, research footprints exist only from the start of the tick window to 2024-12-31. OF-01 uses @ES from 2024-10-28 (programme overview, OF-01 row).
- Before the tick window there is only `BarUpDown` (Low): never trade on it (manual §5.9 pitfalls).

### A.4 Acceptance
1. **Headless:** `tests/OrderFlowTests`, `TickTests`, `SandboxCompile`, `GxMcCompile` and `RepoLintTests` are all green. OrderFlowTests gains tests for `OrderFlowHostState` (chunk plan by session gap vs by Globex day on the same bar list, queue drain order, recalc gate).
2. **Native regression on the MiniPC (Analyst), main vs the T-OF1 head, same workspace and data:**
   - `sandbox/_OF_01_StackedImbalanceRetest` on @ES (its spec window, ≤ 2024-12-31): stripped Journal and Info lines (OF quality, McBidAsk recalc, chunk lines) and the trade list are **identical**.
   - `_McBidAskProbe` on @ES: identical journal.
   - One non-OF futures-base study (e.g. PS-02) and one direct `_CustomSignal` study (e.g. `_TrendLine`): identical journal and trades, and **no** `VPF-5`/`OF` lines and no DataLoader request (non-OF signals pay nothing).
3. **New SPY probe** (`_McBidAskProbe` variant or a `_Test*` slot on `_CustomSignal`, 1-minute SPY, a few sessions inside the tick window and before 2025):
   - Journal per stream (Trade/Bid/Ask) and record whether history arrives, the earliest tick date, and the per-bar `FlowSource` / `FlowQuality` tally.
   - Check the session key and CumDelta reset at the calendar day / 09:30 ET.
   - The result decides whether equities can use tier ≥ 3 (Quote / McBidAsk). Record it in the catalogue's F-OF row.
4. **T-OF2 only:** with both M-TICK and F-OF on, one Trade request is journaled instead of two, and the TICK and OF outputs are identical to separate requests.

### A.5 Risks
- **CalcBar order and recalc unwinding (§A.2 item 5).** Mitigated by keeping the futures-base positions and by the native identical-journal gate.
- **Threading:** the DataLoader callbacks, `m_flowLock` and the queue move unchanged. Do not merge the M-TICK and F-OF locks in T-OF1.
- **Ladder timing on non-futures `_VolumeProfileBase` charts** (the only VP-base subclasses on main are `_VolumeProfileFuturesBase` plus 2 root and 1 sandbox file). Check them in the native pass.
- **`_CustomSignal` size:** it is already 5,592 lines. The MC-free half goes to `_OrderFlow.Function.CS`, and the host region in `_CustomSignal` should be about 600 lines.

---

## Part B — T-SR: turn `_SandboxRules.Function.CS` into permanent toolkit pieces, then delete it

### B.1 Why it exists
- It was created 2026-11-16 (`4d6284b`, "Apply the 2026-11-15 owner decisions on this batch") while coding the sandbox batches (sandbox coding plan, PR #127). It puts Ettienne's 2026-11-15 decisions in one place instead of 200+ copies: flat-by five minutes before each market's close, the CL/GC/ZN/6E pit table, the gate / exit / side switches and resting entries (`specs/sandbox-coding-plan.md`, "Owner decisions (2026-11-15 20:06 ET)" items 1, 2, 5–7, 9).
- It grew from native-retest fixes: `d4b630d` (`RingAgo`, MaxBarsBack 49), `e59ef31` (calendar), `f302585` (gate needs / not ready), `82fbd74` / `bffe454` (flat-by through GX), `432837a` (fill-bar re-entry `Rest`), `7fb9b16` (A2-28 `MidT1Points`).
- **Users:** 207 sandbox files plus `tests/SandboxCompile` and `tests/ExitEngineTests`. No root strategy uses it.
- Several parts now duplicate base features that matured later: GX flat-by resolution and the date-aware cutoff (#146), `exchangeTimeZoneId`, `_BarRing`, and M-INSTR sessions. Every gate host also repeats about 60 lines of `hostGate` / `applyGateNeeds` boilerplate (e.g. `sandbox/_A2_53_RTHGapFade.Strategy.CS` L250–312).

### B.2 Destination per member (e9aff23 line numbers; user counts = sandbox files)
| # | Member (`_SandboxRules` L) | Users | Overlaps | Action | Destination |
|---|---|---|---|---|---|
| SR-1 | `ESandboxSide`, `Allows` (L6, L272) | 18 / 6 | none | **Promote** | `_CustomSignal`: `public enum ETradeSide { Long, Short, Both }` (same member order) + `protected bool sideAllows(ETradeSide s, bool buy)` |
| SR-2 | `ERest`, `Rest` ×2 (L18, L236–256) | 93 | `TradesToday` L3948; GX arm / disarm L4781, L5216 | **Promote** | `_CustomSignal`: `protected sealed class RestingEntry` owned by the base (state: prev position, seen entries, filled, fill anchor, on). `Step(anchor, windowOpen)` returns `ERestStep { Look, InPosition, Done, Resend }` and reads `StrategyInfo.MarketPosition` and `TradesToday` itself. One instance per setup. It replaces the five `ref` fields every host carries. |
| SR-3 | `ESandboxGate`, `GateAllows`, `GateNeeds`, `GateReadsDaily`, `GateNotReady` (L8, L167–216) | 89–97 | none (`_RegimeGate` is the A2-63 GMM gate, a different thing) | **Promote** | New `_EntryGates.Function.CS` (MC-free static: the four functions, `EEntryGate` with **the same member order and numeric values**) + `_CustomSignal` helpers `protected void entryGateNeeds(EEntryGate g, bool compressionUsesDaily)` (turns on Own RTH / daily / DVP before engines start) and `protected bool entryGateAllows(EEntryGate g, bool buy)`. These gather prior RTH POC, ATR(14), daily SMA200, prior close, session high/low and DVP families themselves, and journal allowed / blocked / not-ready once per day. That removes the copied `hostGate` / `applyGateNeeds` blocks. |
| SR-4 | `ESandboxExit`, `ScaleExit` (L13, L218–227) | 88 | GX `ETargetMode`, `EBreakEven`, partials (`_GenericExit` L14–52, ExitConfig L26) | **Converge** | GX named presets: `public enum EGxPreset { Off, HvnTarget, NakedPoc, BalanceWidth, Partial1R, FixedR, Partial15R, BreakEven3R, FreeRoll }` (same order) and `ExitConfig.ApplyPreset(EGxPreset)`, which sets T1 R, scale %, breakeven and target mode exactly as `ScaleExit` does today. The level-based presets (HvnTarget, NakedPoc, BalanceWidth) keep the host's level as the target input. |
| SR-5 | `ScaleQty` (L229–234) | 88 | #159 sizer | **Delete** | Replaced by the #159 three-cap sizer `q` (or `FixedContracts`) in the migration PRs (M-PORT §5.3c: about 40 hosts arm 1 and send `ScaleQty` = 2). No forwarder after the migration. |
| SR-6 | `RingAgo` (L25) | 60 | `_BarRing.this[ago]` (L68), `_CustomSignal.Ring(ds)` L1852, `ringBarOf` L1869 | **Promote** | `_BarRing.AgoOrNaN(int ago)` (same NaN record) + `_CustomSignal.ringAgo(int ds, int ago)` |
| SR-7 | `RegularCloseEt`, `DaytimeEnd`, `PitWindows`, `ApplyPit` ×2 (L33–50, L143–165) | 0 / 194 / 9 / 186 | M-INSTR `RthSplit.Of` (`_InstrumentProfile` L968–993: chart day session or the ES/MES/NQ/MNQ legacy split only); `configureSessions()` in the futures base | **Converge** | M-INSTR per-root **regular-session rows** (`RthSplit` source `RootTable`): CL 09:00–14:30, GC 08:20–13:30, ZN 08:20–15:00, 6E 08:20–15:00, ES/NQ/MES/MNQ/YM/RTY 09:30–16:00 value end (16:15 flag unchanged), stocks / ETFs 09:30–16:00 ET. The futures base's `configureSessions()` reads them, so every signal on those roots gets the same RTH, not only sandbox hosts (decision E5). **Done (2026-12-06, SR-7 PR).** Ettienne, 2026-12-06 (his words): include YM, RTY, stocks and ETFs; store the rows in EXCHANGE time (CT for CME / CBOT / NYMEX / COMEX roots, ET for NYSE / Nasdaq stocks and ETFs). The rows are `RthRows` in `_InstrumentProfile` (`ERthSource.RootTable`), read by `RthSplit.Of` and by `_CustomSignal.regularSessionRowEt`, which the futures base's `configureSessions()` and the eight self-clocked hosts call. The converged `_SandboxRules` members are deleted (no forwarders). ES / NQ / MES / MNQ stay on `EquityIndexLegacy`; pins unchanged. **Follow-up (2026-12-06, same PR, Ettienne t604u plus widget):** presets and session rows for micros MCL (as CL, 08:00–13:30 CT), MGC (as GC, 07:20–12:30 CT) and MYM (as YM, 08:30–15:00 CT, flag 15:15 CT), and for the CME E-nano equity-index futures NES and NNQ (listed Aug 2026). NES and NNQ are `EquityIndexLegacy` like ES / NQ / MES / MNQ (not `RootTable`), so their regular hours stay 09:30–16:15 ET. N2K and NDOW were not requested and are not added. Contract-name parsing keeps NES ≠ ES, NNQ ≠ NQ, MGC ≠ GC, MCL ≠ CL, MYM ≠ YM. |
| SR-8 | `FlatBy` ×2, `EtToExchangeHhmm`, `PastFlat` ×3, `LagMinutes`, `Token`, `Shift`, `Root` (L53–84, L278–325) | 195 / 1 / 8 | GX `gxResolveFlatBy` (`_CustomSignal` L5014), `gxPastFlatCutoff` (L5096/5108), `exchangeTimeZoneId` (L3366–3390), M-INSTR root parsing | **Delete** | GX resolves flat-by from the regular session (SR-7) when `FlatByHHMM = -1`, in the exchange zone via `exchangeTimeZoneId`. That replaces the hard-coded 60-minute ET→CT lag. Hosts set `GxConfig.FlatByHHMM = -1` and call `gxPastFlatCutoff(-1, minutes)`. An explicit catalogue ET clock uses a new `protected int etToExchangeHhmm(int etHhmm)` on `_CustomSignal`, based on `exchangeTimeZoneId`. **Done (SR-8):** the other members were already gone by the T-SR1 follow-ups, so the work was the last one, `FlatByEtHhmm`, and its 457 uses in 195 hosts. A host with no catalogue clock passes `-1` (GX resolves the regular-session row). An explicit clock goes through `flatByExchangeHhmm(etHhmm)` = `etToExchangeHhmm` (positive) or `-1`. PS-02 compares `etToExchangeHhmm(FlatHHMM)` with `gxRegularFlatByHhmm()`. The old constant 60-minute lag differs from the zone conversion only in ET 03:00-03:59 (March) and 01:00-01:59 (November) on a DST-change Sunday. Roots without an SR-7 row now resolve from the latest session end ("sessions") instead of the removed table; no sandbox host targets one. |
| SR-9 | `SessionEndEt`, `EarlyFlatDue` ×2, `FlatByReason` (L89–140) | 0 / 15 / 1 | GX date-aware flat-by (#146): `gxFlatDay` (L5125ff), `ExitSession.CutoffFor`, `FlatCutoff` (`_GenericExit` L972) | **Converge** | `_CustomSignal`: `protected bool flatByDue(out string reason)` for own-exit files, on the **same** `gxFlatDay` calendar and cutoff as GX, so own-exit and GX exits cannot diverge. Reason text matches GX's `EXIT CLOSE` wording. |
| SR-10 | `MidT1Points` (L261) | 1 | none | **Converge** | GX option `ExitConfig.T1Mode = ET1Mode.MidToTarget` (tick-rounded midpoint, at least 1 tick past entry and 1 short of target; NaN below 2 ticks → T1 off), used by A2-28 (decision E7) |

### B.3 Temporary forwarders (so all 207 files keep compiling)
- PR T-SR1 adds the new homes and turns `_SandboxRules` members into one-line forwarders marked `[Obsolete("use …")]`.
- The sandbox enums become aliases of the new enums. C# has no enum alias, so either keep `ESandboxGate` as its own enum with a `(EEntryGate)(int)` cast inside the forwarder, or change the host Input types in the migration PRs. Keep the numeric values identical either way, so saved workspaces / `.pws` Inputs keep their meaning.
- `SandboxCompile` must treat CS0618 (obsolete) as a warning, not an error, until T-SR3.

### B.4 Lint (RepoLintTests, T-SR3)
1. No file named `_SandboxRules.Function.CS` anywhere in the repo.
2. No `.CS` file references `_SandboxRules.` or `ESandboxSide` / `ESandboxGate` / `ESandboxExit` / `ERest`.
3. No `.CS` file outside `_CustomSignal`, `_InstrumentProfile` and `_GenericExit` declares an exchange-lag or pit-hours table. Heuristic: a method named `LagMinutes` / `PitWindows` / `ApplyPit` / `RegularCloseEt`, or a string array containing both `"NYMEX"` and `"COMEX"`. Each check gets a self-test, as checks 1–7 do.

### B.5 Equivalence before deletion
1. **Golden table test** (new `tests/SandboxRulesParityTests`, MC-free; links the old `_SandboxRules.Function.CS` until T-SR3 and the new homes):
   - For roots ES, NQ, MES, MNQ, YM, RTY, CL, GC, ZN, 6E, SPY and QQQ, the exchange names CME, CBOT, NYMEX, COMEX, XNYM, XCEC and a stock exchange, and every date in `_CmeHolidays.Rules` 2016–2024 plus 20 regular weekdays per year, compare:
     - old `FlatBy(0, …)` vs the new GX resolution: same HHMM;
     - old `PastFlat` / `EarlyFlatDue` / `FlatByReason` vs new `gxPastFlatCutoff` / `flatByDue`: same bool and same reason text;
     - old `PitWindows` / `ApplyPit` vs new M-INSTR RTH: same start, end and value end;
     - old `GateAllows` / `GateNotReady` / `ScaleExit` / `Rest` / `MidT1Points` / `RingAgo` vs new: same outputs over a generated input grid.
   - Any difference fails the test. A difference that is a **wanted** fix needs Ettienne's decision first and is listed in the PR.
2. **Native (MiniPC, Analyst):** one rerun per market (ES, NQ, CL, GC, ZN, 6E, SPY) of one gate host and one own-exit host, data ≤ 2024-12-31. Check:
   - identical `GX FLATBY resolved(…)` and `INSTR` RTH lines;
   - identical gate allowed / blocked journal lines;
   - identical trade lists, apart from the size change the #159 migration itself brings (both run on the same head, so the comparison is old helpers vs new helpers at the same sizing).
3. **M-INSTR pins:** SR-7 adds RTH rows to profiles. `profileHash` / `Canon` pins may move for CL, GC, ZN and 6E; ES / NQ pins must not move. Record old → new pins in the PR, as M-INSTR rev 2.5.13 did (decision E5). **Done (2026-12-06):** the rows are CL 08:00–13:30, GC 07:20–12:30, ZN and 6E 07:20–14:00, YM / RTY / ES / NQ / MES / MNQ 08:30–15:00 (flag 15:15) in CT, and stocks and ETFs 09:30–16:00 in ET. Old → new pins for CL, GC, ZN, 6E, YM, RTY, stocks and ETFs are in the SR-7 PR body; ES, NQ, MES and MNQ pins are unchanged. **Follow-up (2026-12-06):** added MCL, MGC, MYM, NES and NNQ. Existing pins (including ES / NQ / MES / MNQ and the 2026-12-06 SR-7 moves) did not change. New Default-CT Exchange-tz pins: NES `deea4e9dfd1bebee`, NNQ `43614030853bbb69`, MCL `c314a3d164473b4b`, MGC `c5dec000aef36bb4`, MYM `75b22db2744db2fe`. NES and NNQ have no 2024 data (listed Aug 2026), so a native 2024 recheck cannot cover them.

### B.6 Sequencing with the #159 migration
- The #159 coding plan migrates every sandbox host in 6–8 stacked PRs of about 30 files each (`specs/sandbox-coding-plan.md`, implementation note 3), and every slot baseline is rerun once.
- T-SR rides on those PRs, so no file is touched twice and baselines are rerun once:
  - **T-SR1** (before the first migration PR): new homes + forwarders + parity tests. No host changes.
  - **T-SR2** is folded into each migration PR. For the PR's ~30 files, switch from `_SandboxRules` to the new homes in the same edit that replaces `ScaleQty` / `equityAvailable(0.01)` with the sizer `q`.
  - **T-SR3** (after the last migration PR): delete `_SandboxRules.Function.CS` and the parity test's old-file link (keep its golden CSV), and enable lint §B.4.

---

## C. Coding plan (Coder) — PR order and effort
| Order | PR | Content | Code effort | Analyst native |
|---|---|---|---|---|
| 1 | **T-OF1** | Order-flow host into `_CustomSignal` (+ `OrderFlowHostState` in `_OrderFlow.Function.CS`), generic hooks, futures-base overrides, ordering per §A.2 item 5; tests §A.4.1 | 3–5 days | 1–2 days (§A.4.2, §A.4.3) |
| 2 | **T-SR1** | New homes SR-1…SR-4, SR-6…SR-10 (`_EntryGates.Function.CS`, `_CustomSignal` helpers, GX presets and T1 mode, `_BarRing.AgoOrNaN`, M-INSTR RTH rows), `[Obsolete]` forwarders, `tests/SandboxRulesParityTests` | 2–3 days | 0.5 day (pins, one ES/CL spot check) |
| 3 | #159 sizer PRs (already planned) | three-cap `proposeSize` + margin rows (sandbox coding plan note 2) | (as planned) | (as planned) |
| 4… | **#159 migration PRs + T-SR2** | per ~30 files: sizer `q` and the `_SandboxRules` → new-homes switch in one edit (SR-5 deleted on the way) | +0.5 day per PR on top of the migration (≈ 2–3 days total) | the planned baseline reruns + §B.5.2 per market |
| last | **T-SR3** | delete `_SandboxRules.Function.CS`, lint §B.4 | 0.5 day | none |
| optional, after 1 | **T-OF2** | shared Trade-tick request between M-TICK and F-OF | 1–2 days | 0.5 day |

**Totals:** T-OF about 4–7 days of code plus 1.5–2.5 days native. T-SR about 5–7 days of code, mostly overlapping the #159 migration.

T-OF1 and T-SR1 are independent and can be built in parallel. The #159 sizer PRs keep their own order (sandbox coding plan, "Suggested order"). T-SR2 only rides on the migration step.

## D. Deferred
- **M-GEX (gamma exposure): deferred by Ettienne 2026-11-30** (t786u, his words: *"We can hold off on 3 for now."*). The research is kept in Analyst's write-up (box `/workspace/toolkit-review/q1-q3-2026-11-30.md`, Q3): data sources, the instrument mapping (MES/MNQ/MCL share the parent's GEX) and the offline daily-file design. There is no code and no spec work until Ettienne reopens it. A2-36 stays a non-trading stub.

## E. Decisions (all decided 2026-12-01)

Decided by Ettienne 2026-12-01, card t790s3701: *"Mark both ready and go with your recommendations on the nine #162 decisions."* Each outcome below is the Rev 1.0 recommendation; **owner accepted recommendation**.

1. **E1 — csproj lines for new production files.** T-SR1 adds `_EntryGates.Function.CS`, which needs one `Compile Include` line in `PLStudies.csproj` (precedent: GX-1 `c3adc4c`). **Decided (2026-12-01, owner accepted recommendation):** allow Coder to add exactly that one line in T-SR1, and nothing else in the csproj.
2. **E2 — where the order-flow host code lives.** Options: (a) an MC-free state class in `_OrderFlow.Function.CS` plus a host region in `_CustomSignal` (no new file), or (b) a new `_OrderFlowHost.Function.CS` component. **Decided (2026-12-01, owner accepted recommendation):** (a), the M-TICK pattern, with no csproj change.
3. **E3 — shared Trade-tick request with M-TICK.** **Decided (2026-12-01, owner accepted recommendation):** yes, but as a separate follow-up PR (T-OF2) after T-OF1 is proven identical, on by default when both are enabled, with an opt-out.
4. **E4 — stock / ETF order-flow defaults.** **Decided (2026-12-01, owner accepted recommendation):** session key = calendar trading day, and `ResetMode` default stays `Session` (resets at the first bar of the day). Equities are allowed tier ≥ 3 only after the SPY probe (§A.4.3) shows Bid / Ask history.
5. **E5 — pit hours into M-INSTR for all signals.** This changes RTH for **every** signal on CL, GC, ZN and 6E, not just sandbox hosts, and may move those roots' `profileHash` pins. **Decided (2026-12-01, owner accepted recommendation):** yes. One source of truth, logged as a BACKTEST CHANGE for those four roots, with ES / NQ pins required unchanged. **Widened (owner, 2026-12-06, his words):** include YM, RTY, stocks and ETFs as well, and store the rows in exchange time (CT for CME / CBOT / NYMEX / COMEX roots, ET for NYSE / Nasdaq stocks and ETFs). Their baseline backtests change and he accepts that. ES / NQ / MES / MNQ stay unchanged.
6. **E6 — enum identity for saved workspaces.** **Decided (2026-12-01, owner accepted recommendation):** keep the member order and numeric values of `ESandboxGate` / `ESandboxExit` / `ESandboxSide` in `EEntryGate` / `EGxPreset` / `ETradeSide`, so `.pws` / `.wsp` Inputs keep their meaning.
7. **E7 — `MidT1Points`.** **Decided (2026-12-01, owner accepted recommendation):** make it a GX option (`ET1Mode.MidToTarget`) rather than keeping it local to A2-28, so other hosts can use it.
8. **E8 — delete vs keep `_SandboxRules`.** **Decided (2026-12-01, owner accepted recommendation):** delete it after the migration (T-SR3) and block reintroduction with lint §B.4. Keep nothing sandbox-only that a production signal could also use.
9. **E9 — order of work.** **Decided (2026-12-01, owner accepted recommendation):** T-OF1 and T-SR1 first (in parallel), then the #159 sizer PRs, then the migration PRs with T-SR2 folded in, then T-SR3. T-OF2 is optional, at any point after T-OF1.
