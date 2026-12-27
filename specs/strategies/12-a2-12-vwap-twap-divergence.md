# A2-12 · VWAP − TWAP divergence as an inventory signal — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `DeltaMinLong` / `DeltaMinShort` (0.25 / 0.5) and `StopAtrLong` / `StopAtrShort` (1.0) are ATR multiples, not percentages.

**Rev 1.4 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.4 locks §14 item 8 with Ettienne's answer of 2026-12-27: A2-12's 30-minute ATR30 buckets use **RTH-only bars** (ET close time in (09:30, 16:00]), so thin overnight Globex buckets do not shrink ATR30 and inflate D. The body (§3, §4 step 1, the current-code table and the §12 checklist) now states RTH-only as locked, with no pending wording. All eight §14 items are locked; **0 open questions remain.** Docs only.

**Rev 1.3, Sunday 27 Dec 2026 (CT).** Rev 1.3 applies Coder's conditional-pass re-check of Rev 1.2 (`73a14a1`) on Draft PR #253. **R1 (must fix):** Rev 1.2 stopped updating both sVWAP and sTWAP at the decision bar (`et.TimeOfDay <= decisionTime`), which would freeze sVWAP and break the post-11:00 VWAP-cross exit (§5). Now **sTWAP stops at the decision bar**, while **sVWAP keeps accumulating from ET close time > 09:30 through 16:00 ET**, so the exit compares each bucket-ending close with the live sVWAP, as the `ChartSession` comparison cell does (§3, §4 step 1, §5, §10, §12). **R2 (nit):** because the decision can land on the first bar at or after `DecisionHHMM` when the 11:00 bar is missing (§4 step 2), the sTWAP window end and the sVWAP value used for D are taken at **that decision bar's ET close time**, not at a literal 11:00. The seven items Ettienne locked on 2026-12-27 stay locked. **1 open question remains (§14 item 8, ATR30 session scope).** Docs only.

**Rev 1.2, Sunday 27 Dec 2026 (CT).** Rev 1.2 folds in Coder's read-only technical review of Draft PR #253 (`2a906a2`), checked against the live code on `cursor/batch4-specs` @ `16bfc05`: blocker B2, important gaps I1–I4, nits N1, N5 and N8, and Coder's verification notes on `GxInvalidate` and the host exit orders. **B2:** only sVWAP and sTWAP reset at the first RTH bar of each trading day; the 30-minute ATR30 buckets are carried across sessions and `m_atr` is never reset daily, as in the port's `stepAtr` (`sandbox/_A2_12_VwapTwapDivergence.Strategy.CS:222,251–262`), so `m_atrCount >= AtrLength` is reachable by 11:00 (§4 step 1). **I1:** the 30-minute buckets are keyed on the bar's ET close time minus 1 minute, so a bucket holds the bars stamped (:00, :30] or (:30, :00] and ends on the bar stamped :00 or :30, matching the exit check `et.Minute % 30 == 0`; the port keys on the bar end time (`:253–254`), so the bar stamped 11:00 opens the 11:00 bucket, one minute off the exit buckets (§2, §3). New **§14 item 8 (open, from Coder's technical review):** whether ATR30 uses RTH-only bars (recommended, written in the body as pending) or all 24 Globex hours (port behaviour). **I2:** sVWAP and sTWAP both use an explicit ET close-time test, > 09:30 and <= the decision time, not `IsRth()`, whose `InWindow` uses `t >= start` (`_CmeSessionClock.Function.CS:423`) and includes the bar stamped 09:30. **I3:** the local sVWAP uses F-VWAP's `Ticks` fallback when `Volume <= 0` (`_VpVwapEngine.Function.CS:362–366`). **I4:** A2-12's accumulator lives inside `_A212Rules` as `A212RthVwapAccumulator`; `Vw01RthVwapAccumulator` is `internal sealed` in VW-01's file (`sandbox/_VW_01_TrendDayFirst.Strategy.CS:465`) and is neither referenced nor reused. **N1:** A2-12 is listed in `SizerBatch1` (`tests/SandboxCompile/Program.cs:479`), not `SizerBatch2`. **N5:** warm-up is `m_atrCount >= AtrLength` with Wilder `(n − 1) / n`, and the decision is the first bar at or after `DecisionHHMM`. **N8:** dropping the unused Data2 requirement of A2-12 and DV-23 moves `d2Hosts` from 104 to 102, which still passes `>= 100` (`:1315`); the port's header §8 Data2 lines are rewritten (§2). The seven items Ettienne locked on 2026-12-27 stay locked. **1 open question remains (§14 item 8).** Docs only.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all seven §14 items with Ettienne's approval of 2026-12-27 ("Looks good"), which also confirmed the Batch 4 scope (A2-12, PS-19, DV-23, build-order rows 12–14): the strategy arm is built and the event study runs offline before any performance acceptance; sVWAP is a local RTH accumulator from 09:30 ET; ATR30 is the port's Wilder ATR(14) of 30-minute ranges; the short side is the mechanical mirror with `Side` default `Both`; the VWAP-cross exit is checked only on bucket-ending bars after the entry fill; no Data2 is required; rebuild `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS` in place. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Awaiting Coder's technical review on Draft PR #253. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 4 spec for A2-12 (build-order row 12 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `21621c5` (after PR #252 merged the Batch 3 specs): `specs/trading-idea-catalogue.md` (A2-12, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.29, `specs/strategies/09-ps-24-overnight-break-and-go.md` rev 1.3 and `specs/strategies/03-vw-01-trend-day-vwap-pullback.md` rev 1.9 (format and the RTH VWAP anchor), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_VpVwapEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS`, `sandbox/_VW_01_TrendDayFirst.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3 review lessons (Coder's B1–B6, I1–I12, nits 1–10, and the conditional-pass re-check R1 / R2) are built in. Rules the sources did not settle were marked **PROPOSED** and listed in §14; Rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** If VWAP ≈ TWAP, volume carried no price information. A large gap means volume concentrated away from the time-centre, i.e. one-sided participation (Cat. A2-12, "Why it might work"). It is the cheapest direct test of whether volume weighting carries any information in these markets.
- **Source.** A2 original, derived from the Telonics placebo design (Cat. A2-12).
- **Evidence.** **H** · Lit: Author (A2) · original A2 grade **C** (Cat. A2-12).
- **Question this host answers:** does the sign and size of D = (sVWAP − sTWAP) / ATR30 at 11:00 ET predict the afternoon return, and does trading it beat the event-study null?
- **Frequency (est.):** event study every session; strategy a minority of days (Cat. A2-12).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 1m → 30m (Cat. A2-12). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout (as the sandbox port).** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream` for `ThreeCap` (§6). The port also requires a Data2 (`IsExist(2)`) but never reads it; its header says "Data2 = 30-minute" on one line and "Data2: Not applicable" on another, and the slot run noted the same (`results/sandbox/slot-results.csv`, `_Test18`). **Locked (§14 item 6):** the rebuild needs no Data2; the 30-minute buckets are built from Data1, as the port's `stepAtr` already does. The rebuild drops the port's `IsExist(2)` / `logMissingData("Data2")` check (`:218`) and rewrites the port's header §8 Data lines so they agree: "Chart: Data1 = 1-minute." and "Data2: Not applicable. 30-minute buckets are built from Data1." (the port's header line 42 says "Data2 = 30-minute" and line 44 "Data2: Not applicable"). Dropping the Data2 requirement from A2-12 and DV-23 moves the `SandboxCompile` `d2Hosts` count from 104 to 102, which still passes `d2Hosts >= 100` (`tests/SandboxCompile/Program.cs:1315`) (N8, Coder Batch 4 review).
- **Signal stream.** Data1. The decision is taken on the first closed Data1 bar whose ET time is at or after 11:00 (`DecisionHHMM`; N5, Coder Batch 4 review).
- **Bar time.** MultiCharts stamps a minute bar with its **end** time, so the bar stamped 11:00 covers 10:59–11:00 and the decision uses data through 11:00 ET. A 30-minute bucket ends on bars stamped :00 or :30. **Rev 1.2 (I1):** the buckets are keyed on the bar's ET close time minus 1 minute, so the bucket for the half-hour ending at :00 or :30 holds the bars stamped (:30, :00] or (:00, :30] and closes on the bar stamped :00 or :30, the same bars on which the VWAP-cross exit is checked (`et.Minute % 30 == 0`). The port's `stepAtr` keys on the bar end time itself (`sandbox/_A2_12_VwapTwapDivergence.Strategy.CS:253–254`), so the bar stamped 11:00 opens the 11:00 bucket and its buckets are one minute off the exit buckets.
- **GX `ExitMarket.BarMinutes`.** Data1 minutes, `barMinutes(1)` (1 on this chart; `barMinutes(int ds)` is a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`, not a base-class member).
- **Data.** 1m · W-M (Cat. A2-12).

## Current code on `main` (checked on `origin/main` @ `21621c5`)
`sandbox/_A2_12_VwapTwapDivergence.Strategy.CS` (class `_A2_12_VwapTwapDivergence`, base `_VolumeProfileFuturesBase`, 264 lines) is the 2026-11-15 sandbox port with later shared fixes (#159 sizer, the flat-by entry cut-off, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it only in `SizerBatch1`, `:479`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Decision time | 11:00 ET, the first closed Data1 bar at or after 11:00 (N5) | `tod != new TimeSpan(11, 0, 0)` returns |
| sVWAP | RTH-anchored local accumulator from 09:30 ET (locked, §14 item 2) | `CurrentVwap1` with `Vwap1Type = EVwapType.Session`, which resets at the chart session start (18:00 ET on a Globex chart, `_VpVwapEngine.Function.CS:173–194`; spec 03 §2) |
| sTWAP | Equal-weight mean of 1-minute closes of bars whose ET close time is > 09:30 and <= the decision bar's ET close time (I2; R2) | same (`m_twapNum / m_twapN` while `IsRth()`, which also counts the bar stamped 09:30) |
| ATR30 | Wilder ATR(`AtrLength`) of 30-minute true ranges built from Data1 (locked, §14 item 3); buckets keyed on ET close time − 1 minute (I1), carried across sessions (B2), RTH-only bars (locked, §14 item 8) | `stepAtr`, `(m_atr * 13 + tr) / 14`; buckets keyed on the bar end time; every Globex bar; never reset daily |
| D | (sVWAP − sTWAP) / ATR30 | same |
| Long rule | D > `DeltaMinLong` and close > sVWAP | `d > thr && Close > vwap`, `thr` 0.25 or 0.5 from `DeltaMin` |
| Short rule | Mirror (locked, §14 item 4) | none (long only) |
| Entry | Market next bar | `A212LE` market next bar |
| Stop | 1 × ATR30 from the decision close, cost-floored | `Close − max(ATR30, optionalCostFloor(1) × tick)` |
| Target | None | none |
| Signal exit | 30-minute close across sVWAP, through `GxInvalidate` | own `A212LX` market order when `bucketEnd && Close < vwap` |
| Session exit | Flat by 15:55 ET through GX | own `mustFlatten() || flatByEarlyCloseDue(-1)` |
| Exits engine | Embedded `_GenericExit` | local `sendExits()`; "GX exitPlan is not called" (header §22) |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`) | `rollOn(1)` (roll day only) |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` in `StartCalc`, `proposeSize(1, close, stop)` |
| PortfolioFamily | `"VW"` (Cat. A2-12 family VW) | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 7)
- Keep the file and class name `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS` / `_A2_12_VwapTwapDivergence` and rebuild it in place, as PS-25 and the Batch 3 specs do. No derived class depends on it; the name is keyed by `SandboxCompile` `SizerBatch1` and by `results/sandbox/slot-results.csv`.
- Replace the local `sendExits()` and its own `A212LX` / `A212LS` orders with the embedded `_GenericExit`, and keep everything `SandboxCompile` requires of a sizer-batch host (§12).

## 3. Engines
- **F-SESS** (`_VolumeProfileFuturesBase`): `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey`.
- **sVWAP (locked, §14 item 2).** A local RTH accumulator in the strategy, built the same way as VW-01's RTH accumulator: Σ(typical price × volume) / Σ volume over the bars whose ET close time is > 09:30 (I2), typical price (H + L + C) / 3. **Rev 1.3 (R1):** sVWAP keeps accumulating on every such bar through 16:00 ET, so the post-11:00 VWAP-cross exit (§5) uses the live sVWAP; at the decision bar, D uses the sVWAP accumulated through that decision bar's ET close time (R2). **Rev 1.2 (I4):** the accumulator is A2-12's own `internal sealed class A212RthVwapAccumulator`, declared inside the pure `_A212Rules` class of `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS` (§10). It does not reference or reuse `Vw01RthVwapAccumulator`, which is `internal sealed` inside VW-01's own file (`sandbox/_VW_01_TrendDayFirst.Strategy.CS:465`), so the single-file off-MC `gen.sh` copy and the slot copies compile on their own. **Rev 1.2 (I3):** each bar's weight is its `Volume`, or its `Ticks` when `Volume <= 0`, the same fallback F-VWAP uses (`_VpVwapEngine.Function.CS:362–366`), so `RthLocal` and the `ChartSession` comparison cell stay comparable on zero-volume feeds; VW-01's accumulator treats `Volume <= 0` as 0, which would make a local sVWAP NaN there. The F-VWAP `Session` slot is not used for the primary, because it resets at the chart session start (`_VpVwapEngine.Function.CS:178–185`), 18:00 ET on the Globex template, while sTWAP starts at 09:30; D would then compare an overnight-inclusive VWAP with an RTH TWAP. `VwapAnchor = ChartSession` keeps the port's `CurrentVwap1` as a comparison cell.
- **sTWAP.** Equal-weight mean of the 1-minute closes of the bars whose ET close time is > 09:30 and <= the decision bar's ET close time (port, with the window made explicit; R2). sTWAP is used only for D at the decision, so it stops there. **Rev 1.2 (I2), corrected in Rev 1.3 (R1):** sVWAP and sTWAP both start with the explicit ET close-time test `et.TimeOfDay > 09:30`; sTWAP also requires `et.TimeOfDay <=` the decision bar's ET close time, while sVWAP continues through 16:00 ET. Neither relies on `IsRth()`: its `InWindow` test uses `t >= start` (`_CmeSessionClock.Function.CS:423`), so `IsRth()` also counts the bar stamped 09:30, which covers 09:29–09:30 and closes before the RTH open.
- **ATR30 (locked, §14 item 3).** The port's Wilder ATR(`AtrLength`, default 14) over 30-minute buckets built from Data1 (`stepAtr`): buckets keyed on the bar's ET close time minus 1 minute (I1), true range using the previous bucket close, Wilder update `(m_atr × (AtrLength − 1) + tr) / AtrLength` (the port's `(m_atr * 13.0 + tr) / 14.0`, `:260`). **Carried across sessions (B2):** the buckets, `m_atr`, `m_atrCount` and the previous bucket close are never reset at the daily reset; only `StartCalc` initialises them (`:207`), as the port does. **Session scope (locked, §14 item 8, Ettienne 2026-12-27): RTH-only bars.** Only bars whose ET close time is in (09:30, 16:00] feed the buckets, so thin overnight Globex buckets do not shrink ATR30 and inflate D; the port feeds every bar of the 24-hour Globex session (`stepAtr(et)` runs on every closed bar, `:224`). Kept in member variables; no deep `Bars[k]` reads (Data1 `MaxBarsBack` 49).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`; **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit` (`GxConfig`, `exitPlan`, `exitBar`) for the stop, the signal exit and the session exit. `_GenericExit` is not changed.
- **IOG:** keep `[IOGMode(IOGMode.Disabled)]`; closed-bar evaluation only.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar.
1. **Accumulators.** On each closed Data1 bar whose ET close time is > 09:30 and <= 16:00 ET (explicit ET test, not `IsRth()`; I2), update sVWAP (§3), including after the decision, so the VWAP-cross exit (§5) reads the live sVWAP (R1). Update sTWAP only on bars whose ET close time is > 09:30 and <= the decision bar's ET close time; sTWAP stops at the decision bar (R1, R2). Update the 30-minute ATR30 buckets on each closed Data1 bar in the ATR30 session scope (§3; RTH-only bars, locked, §14 item 8). At the first RTH bar of each trading day (`GlobexDate`), reset **only sVWAP and sTWAP**. The 30-minute ATR30 buckets, `m_atr`, `m_atrCount` and the previous bucket close are **carried across sessions** and never reset daily, as in the port, whose day change resets only the TWAP sums (`sandbox/_A2_12_VwapTwapDivergence.Strategy.CS:222`) while `stepAtr` (`:251–262`) keeps running. A daily ATR reset would leave fewer than 14 completed buckets between 09:30 and 11:00 (3 hours, about 6 buckets), so `m_atrCount >= AtrLength` could never be reached by 11:00 and A2-12 would never trade (B2, Coder Batch 4 review).
2. **Decision bar.** The first closed Data1 bar whose ET time is at or after 11:00 ET (`DecisionHHMM`, default 1100) in that session, so a missing 11:00 bar moves the decision to the next bar instead of losing the day (N5); the port tests `tod != new TimeSpan(11, 0, 0)` (`:235`). One decision per session: the day is marked decided whether or not a trade follows.
3. **Warm-up.** Skip `warmup` unless at least `AtrLength` completed 30-minute buckets exist (`m_atrCount >= AtrLength`; the port hard-codes `m_atrCount < 14`, `:236`), ATR30 > 0, at least one bar is accumulated in the sVWAP / sTWAP window and sVWAP is not NaN (N5).
4. **D.** D = (sVWAP − sTWAP) / ATR30 at the decision bar, using the sVWAP and sTWAP accumulated through the decision bar's ET close time (R2; 11:00 when that bar exists).
5. **Long rule.** D > `DeltaMinLong` (0.25; sweep {0.25, 0.5}) **and** decision close > sVWAP (Cat. A2-12). Otherwise skip `setup-not-met`.
6. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day` = `tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:893`; `IsRollWindow` returns `false` when no roll window is built, `_CustomSignal.Strategy.CS:3502`), during `EventBlackout`, inside the `NewsExitMinutes` window, or inside the `NoEntryMinutesBeforeFlat` window; while a position is open; or when `Side` blocks the side (`side-off`).
7. **Entry.** Market next bar `A212LE` (`m_le`) at the decision close. `exitPlan` is called in the same `CalcBar` as the entry `Send`. The day's attempt is consumed when the order is sent, or when the sizer returns q = 0 at that point.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`, locked, §14 item 4).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = decision close − `StopAtrLong` × ATR30 (1.0), widened to `optionalCostFloor(1)` ticks from the entry when shorter (port). `A212LS`. | Cat. A2-12 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | None (Cat. A2-12 names no target). `GxConfig.TargetMode = ETargetMode.None`. | Cat. A2-12 |
| **Signal exit** | Exit when a 30-minute bucket closes across sVWAP: on the Data1 bar that ends a bucket (ET minute :00 or :30) after the entry fill, if its close < sVWAP (long), the host sets `GxInvalidate = true` before `exitBar()`; GX exits at market next bar with reason `INVALIDATE` (`_CustomSignal.Strategy.CS:7534–7536`, in GX's precedence after stop and target). The `A2-12 EXIT` line labels that close `VWAP-CROSS`. The host does **not** send `A212LX` / `A212SX`: `createGxOrders` already creates those names when `GxOrderPrefix = "A212"` (`_CustomSignal.Strategy.CS:7567–7568`), and a host exit would bypass GX state. The host sets `GxInvalidate = false` whenever the position is flat, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:823` does, so a stale flag cannot close the next trade. The sVWAP used is the anchor chosen in §3, read live on each bucket-ending bar: for `RthLocal`, sVWAP keeps accumulating through 16:00 ET after the decision (R1, Rev 1.3); `ChartSession` keeps updating as well. | Cat. A2-12; Coder Batch 3 review B1 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`: the default `AfterT1` (`_GenericExit.Strategy.CS:58`) with no T1 falls back to `AtTrigger` at +1 R (`:610–611`). `GxConfig.TrailMode = ETrailMode.None`. | Coder Batch 3 review B3 |
| **Time exit** | Flat by **15:55 ET** (`GxConfig.SessionExit = ESessionExit.FlatBy`), early close RTH close − 5 min. `GxConfig.FlatByHHMM` stays at its default. | Cat. A2-12; Cat. §2.1 |
| **Attempts** | One decision per session (port `m_done`). No re-entry after an exit. | Port; Prog §7.7 |
| **Pending entries** | None: the entry is a market order, so there is no pending stop-entry lifecycle. | — |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | The exit settings are `protected ExitConfig GxConfig` (`_CustomSignal.Strategy.CS:7526`). `BarKind` and `BarMinutes` are on the `ExitMarket mkt` passed to `exitPlan` (`_GenericExit.Strategy.CS:129–143`): `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.None`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.TimeStopBars = 0`, `GxConfig.NewsExitMinutes = NewsExitMinutes`. `FinalTargetUnit` is not read with `TargetMode = None`; set it explicitly to `ETriggerUnit.RMultiple` anyway so no default is relied on. Order prefix `GxOrderPrefix = "A212"`. Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()`, with a private helper matching `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062` and `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:859,1173`: `minutesToNews()` returns `double.NaN` when `NewsExitMinutes <= 0` or no event calendar is available, otherwise `EventCalendar.MinutesTo(EEventTier.T1)`. `NaN` means no news exit (`_CustomSignal.Strategy.CS:7531–7532`), which is right only while `NewsExitMinutes` is 0 (the default); setting `GxMinutesToNews = double.NaN` unconditionally would turn off the news exit and make `NewsExitMinutes` (0–120) a no-op. `exitBar()` runs on every closed Data1 bar before any entry decision. | Prog §7.1; Coder Batch 3 re-check R2 |
| **Orders** | Entry: `A212LE` (`m_le`) / `A212SE` (`m_se`), market next bar. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7568`): `A212LS` / `A212SS` stop, `A212LX` / `A212SX` market exits (signal exit via `GxInvalidate`, flat-by, news). The host creates no exit orders of its own: the port's own `A212LX` market exit and `A212LS` stop (`sendExits()`) are dropped, to avoid the `LX` / `LS` / `LT` name clashes with GX's orders (Coder Batch 4 verification). Every entry order is `Contracts.UserSpecified` and its `Send` carries the quantity (`tests/SandboxCompile/Program.cs:609–621`). Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (locked mirror, §14 item 4)
The short side is the mechanical mirror of the long rule, flagged "SHORT SIDE UNCONFIRMED — testing must confirm short-side trades" in the header and short branch until the 20-trade short review (Prog §7.9 item 11; locked, §14 item 4).
| Item | Short rule |
|---|---|
| Decision | Same 11:00 ET decision bar, same sVWAP, sTWAP and ATR30. |
| Rule | D < −`DeltaMinShort` (0.25) **and** decision close < sVWAP. |
| Entry | Market next bar `A212SE` (`m_se`). |
| Stop | Decision close + `StopAtrShort` × ATR30, widened upward by the cost floor. `A212SS`. |
| Signal exit | On a bucket-ending bar after the fill, close > sVWAP → `GxInvalidate = true`; GX exits with `A212SX`. |
| Time exit | Flat by 15:55 ET. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` with the cost-floor-widened stop. No separate `portfolioArm`.
- **Skipped entries** logged at Info with reason, risk$ and binding cap; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "VW"; } }` (m-port-spec §`pm.family`: catalogue family; Cat. A2-12 family VW). A2-12 never adds.

## 7. Session, news, holiday and roll handling
- **Decision.** 11:00 ET only. The 15:30 ET cut-off (`NoEntryMinutesBeforeFlat` 25) is kept through the own-entry pattern `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and every entry `Send` through `(entryOpen() ? m_x : null)?.Send(` (§12).
- **Flatten.** 15:55 ET, early close RTH close − 5 min.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the 11:00 entry; `NewsExitMinutes` (default 0 = off; when > 0, GX exits before a tier-1 release through `GxMinutesToNews = minutesToNews()`, §5, and the news window blocks the entry).
- **Holidays.** Early closes from `_CmeHolidays`. A session that ends before 11:00 has no decision bar.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), replacing the port's roll-day-only `rollOn(1)`.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both (locked) | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `DecisionHHMM` | int | 1100 | ET HHMM | valid HHMM, 0930 < value < 1530 | Fixed (Cat. A2-12) | Decision bar |
| `DeltaMinLong` / `DeltaMinShort` | double | 0.25 | × ATR30 | > 0 | Sweep axis {0.25, 0.5} | D threshold |
| `StopAtrLong` / `StopAtrShort` | double | 1.0 | × ATR30 | > 0 | Fixed (Cat. A2-12) | Stop distance from the decision close |
| `AtrLength` | int | 14 | 30m buckets | ≥ 1 | Fixed | Wilder length of ATR30 |
| `VwapAnchor` | enum `EA212VwapAnchor { RthLocal, ChartSession }` | RthLocal (locked) | — | RthLocal, ChartSession | Comparison cell | sVWAP anchor (§3) |
| `VwapCrossExit` | bool | true | — | true, false | Fixed (Cat. A2-12) | 30-minute close across sVWAP exits (`GxInvalidate`) |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

`AtrLength` is shared by both sides: it defines ATR30 itself, not a side-specific rule.

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                          // default Both (locked)
public enum EA212VwapAnchor { RthLocal, ChartSession }                  // default RthLocal (locked)
```

Registered sweep = `DeltaMinLong` / `DeltaMinShort` ∈ {0.25, 0.5} → 2 cells (Cat. A2-12).

### 8.2 Long / Short input pairs
Every numeric input that shapes an entry or stop is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12; naming as `PS-25:552–559` and `PS-02:667–706`): `DeltaMinLong` / `DeltaMinShort` (the port's `DeltaMin` enum becomes this numeric pair), `StopAtrLong` / `StopAtrShort`. The enum inputs (`Side`, `VwapAnchor`), `DecisionHHMM`, `AtrLength`, `VwapCrossExit` and the session inputs (`NewsExitMinutes`, `NoEntryMinutesBeforeFlat`) are shared by both sides.

## 9. Logging
Prog §8, prefix `A2-12`. Per-line append through the base trace.
- `A2-12 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `VwapAnchor`, `Side`.
- `A2-12 DECIDE day() svwap() stwap() atr30() D() close() thr()` once per session at 11:00, traded or not. This line is also the event-study record (§10).
- `journalArm` / `logSignal("A2-12", …)` for every decision that meets the rule.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `setup-not-met`, `warmup`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`. Detail carries the values, risk$ and cap/rule when known.
- `A2-12 EXIT reason() px() R() mfe() mae()`, with `INVALIDATE` labelled `VWAP-CROSS`.

## 10. Test plan
- **Event study first (Cat. A2-12).** From the `A2-12 DECIDE` lines of a run with `Side` unchanged, bucket D into quintiles and measure the afternoon return (11:00 close to 15:55 close) by quintile. **Proceed only if** the top-vs-bottom quintile spread > 0.15 ATR with a session-bootstrap CI excluding 0. **Kill:** the event study fails. The study is offline post-processing; it is not a switch in the strategy (locked, §14 item 1).
- **Windows.** W-M (Prog §5.2): development to 31 Dec 2022, validation 2023–2024, holdout from 2025-01-01 unseen.
- **Off-MC tests** (new `tests/A212Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _A212Rules` outside `#if !A212_OFFMC` and the strategy class inside it (`PS-25:525`); `tests/A212Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: RTH accumulator daily reset and typical-price VWAP, with the `Ticks` fallback when `Volume <= 0` (I3); the window excludes the bar stamped 09:30 (I2); sTWAP stops at the decision bar while sVWAP keeps updating through 16:00 ET, so the VWAP-cross exit sees a changed sVWAP after 11:00 (R1); the sTWAP window end and the decision sVWAP follow the decision bar's close time when the 11:00 bar is missing (R2); ATR30 carried across sessions, so warm-up is reached by 11:00 on the second session (B2); TWAP mean; 30-minute bucket edges and Wilder ATR30; D formula; long and short rules at the threshold (strict > / <); bucket-end detection; VWAP-cross exit both sides; stop and cost floor; one decision per session. The `PortfolioFamily` = VW and no-cost-row Warning-once checks are source checks in `tests/SandboxCompile/Program.cs`, not off-MC tests.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6, only after the event-study gate of §10 passes; otherwise the strategy is killed by the catalogue rule. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS` in place (§14 item 7); keep `[IOGMode(IOGMode.Disabled)]`.
- [ ] RTH sVWAP (`A212RthVwapAccumulator` inside `_A212Rules`, `Ticks` fallback when `Volume <= 0`, no reference to `Vw01RthVwapAccumulator`) accumulated on bars with ET close time > 09:30 through 16:00 ET, and sTWAP over bars with ET close time > 09:30 through the decision bar's ET close time (§3, §4 step 1; R1, R2); reset only sVWAP and sTWAP daily and carry the 30-minute buckets and Wilder ATR30 across sessions (§4 step 1, B2); bucket on ET close time − 1 minute (§2, I1); ATR30 on RTH-only bars (locked, §14 item 8); all in member variables; decision on the first bar at or after `DecisionHHMM`.
- [ ] Long rule and short mirror (§4, §5a); market entries `A212LE` / `A212SE`; gates (§4 step 6).
- [ ] Stop 1 × ATR30, `optionalCostFloor(1)`; `GxConfig.TargetMode = ETargetMode.None`; `GxConfig.BreakEven = EBreakEven.Off`; VWAP-cross exit by `GxInvalidate = true`, `GxInvalidate = false` whenever flat (`PS-02:823`), no host `A212LX` / `A212SX` / `A212LS` (drop the port's own exit orders to avoid the `LX` / `LS` / `LT` name clashes with GX); flat by 15:55 ET; `GxMinutesToNews = minutesToNews()` before `exitBar()` and `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`.
- [ ] `Side` (nested `ESide`); Long/Short pairs named `XLong` / `XShort` (§8.2); `PortfolioFamily` = `"VW"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the shared sizer requirements (`tests/SandboxCompile/Program.cs`; A2-12 is listed in `SizerBatch1`, `:479`, N1): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); the DVP `Verbose` line before `base.StartCalc()` (`:389`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). `McStubs` needs no additions.
- [ ] Keep the own-entry cut-off pattern exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`, so the study stays in `cutOwn` and `cutOwn >= 35` (`:380`) needs no change.
- [ ] `SandboxCompile` counts in the A2-12 PR. Baseline on `main` @ `21621c5` (Batch 3 not yet implemented): `:981` `flatBy == 133`, `:982` `gx == 133`, `:444` `books >= 85`. After the Batch 3 rebuilds (specs 09–11 §12: PS-24 → 134, PS-07 → 135 and `books >= 84`, PS-08 → 136) the expected counts are `flatBy` / `gx` 136 and `books >= 84`. A2-12 does not select `ESessionExit.FlatBy` today, so the rebuild, which selects `FlatBy` and calls `exitBar()`, raises both by 1: **136 → 137** after Batch 3 (134 if A2-12 is built before any Batch 3 rebuild). `books` unchanged (A2-12 has no `sandboxBook()`). `:1350` `sideWired` / `sideHosts` unchanged: the nested `ESide` is not counted there (only `ETradeSide` / `ESandboxSide` are).
- [ ] Add a dedicated A2-12 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `GxInvalidate` exit, no host exit orders).
- [ ] Drop the port's `IsExist(2)` / `logMissingData("Data2")` check and rewrite the header §8 Data2 lines (§2); `d2Hosts` falls by 1 (104 → 102 together with DV-23), still `>= 100` (`:1315`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Decision at 11:00 ET: D = (sVWAP − sTWAP) / ATR30. Long when D > `DeltaMinLong` and close > sVWAP (short mirror: D < −`DeltaMinShort` and close < sVWAP). Entry: market next bar. Stop: 1 × ATR30, cost-floored. Exit: 30-minute close across sVWAP (`GxInvalidate`) or flat by 15:55 ET. One decision per session.

## 14. Locked decisions (Ettienne, 2026-12-27)
**0 open questions remain.** All eight items are locked by Ettienne on 2026-12-27. Ettienne approved all seven recommended defaults on 2026-12-27 ("Looks good"), and confirmed the Batch 4 scope.
1. **Event-study gate — locked: build the strategy arm; study offline before acceptance.** The strategy arm is built in the rebuild, and the event study runs offline from the `A2-12 DECIDE` lines before any performance acceptance; if the study fails, A2-12 is killed. (§10, §11.)
2. **sVWAP anchor — locked: RTH from 09:30.** A local RTH accumulator from 09:30 ET (as VW-01); `ChartSession` is a comparison cell. (§2, §3.)
3. **ATR30 — locked: port Wilder.** The port's Wilder ATR(14) of 30-minute true ranges built from Data1. (§3.)
4. **Short side — locked: mechanical mirror.** Add the short mirror (D < −threshold and close < sVWAP), `Side` default `Both`, flagged "short side unconfirmed" until the 20-trade short review (Prog §7.9 item 11). (§4 step 8, §5a.)
5. **Signal-exit timing — locked: bucket-ending bars after the fill.** Check the 30-minute close across sVWAP only on bars that end a bucket after the entry fill, as the port does. (§5.)
6. **Data2 — locked: not required.** No Data2 required; 30-minute buckets from Data1. (§2.)
7. **File — locked: rebuild in place.** Rebuild `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS` in place, keeping the file and class name. (Current code.)
8. **ATR30 session scope — locked: RTH-only bars (Ettienne, 2026-12-27), from Coder's technical review (I1).** Should the 30-minute ATR30 buckets use **RTH-only bars** (ET close time in (09:30, 16:00]) or **all 24 Globex hours** (port behaviour, `stepAtr(et)` on every closed bar)? **Recommended: RTH-only**, because thin overnight Globex buckets have small ranges, which shrink ATR30 and inflate D = (sVWAP − sTWAP) / ATR30, and because sVWAP and sTWAP are RTH measures. **Confirmed by Ettienne on 2026-12-27: RTH-only bars.** The body (§3, §4 step 1) states RTH-only. Either way the buckets are carried across sessions (B2).

## 15. Sources
Cat. A2-12, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.29 §3–§8; `specs/strategies/03-vw-01-trend-day-vwap-pullback.md` rev 1.9 (RTH VWAP anchor); `specs/strategies/09-ps-24-overnight-break-and-go.md` rev 1.3 (format); `specs/m-port-spec.md`; code on `origin/main` @ `21621c5`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_VpVwapEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_A2_12_VwapTwapDivergence.Strategy.CS`, `sandbox/_VW_01_TrendDayFirst.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| D = (sVWAP − sTWAP) / ATR30 at 11:00 | §3; §4 steps 2–4 |
| Long D > +0.25 and price > sVWAP | §4 step 5 |
| Short mirror | §5a; §14 item 4 |
| Stop 1 × ATR30 | §5 |
| Exit 15:55 or 30m close across sVWAP | §5 signal exit, time exit |
| Event study and kill | §10; §11; §14 item 1 |
| D threshold sweep | §8.1 |
| GX configuration, order names, `SandboxCompile` counts | §5; §12 |
