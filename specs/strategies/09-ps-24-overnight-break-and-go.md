# PS-24 · Overnight high/low break-and-go at RTH — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `WickRetestCloseLocLong` / `WickRetestCloseLocShort` 0.25. No 0–100 values and no /100 formulas. ATR multiples (`MinOutsideAtrLong` / `MinOutsideAtrShort`, `StopAtrLong` / `StopAtrShort`, `DeltaAtrLong` / `DeltaAtrShort`, `WickRetestTolAtrLong` / `WickRetestTolAtrShort`) and the target multiple `TargetRLong` / `TargetRShort` are multiples, not percentages.

**Rev 1.3 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.3 applies Coder's conditional-pass re-check of Rev 1.2 (`5ad2a53`) on Draft PR #252, which found every earlier finding (B1–B6, I1–I12, nits 1–10) resolved. R1: the `HigherLow` / `WickRetest` pending stop keeps the `armed && !GxArmed` fill check first and calls `exitPlan` again on a pending resend whenever `q != m_restQty || !GxArmed` (`PS-01:1075`), so GX's planned exit quantity and the Portfolio Trader plan never diverge if `proposeSize` changes `q` (§5). R2: `GxMinutesToNews = minutesToNews()` before every `exitBar()`, through a private helper as in `PS-25:706,1062` / `PS-02:859,1173`, so `NewsExitMinutes` (0–120) and the news entry gate stay live (§5). Two wording polishes from the same re-check: a gate that blocks a resend bar cancels the resting variant stop and calls `exitDisarm()` (§5), and a back-inside 5-minute close after acceptance but before the variant stop is armed cancels that acceptance and allows a new acceptance (§4 steps 9–10, §5). Ettienne's six Rev 1.1 decisions stay locked; 0 open questions remain. Coder needs no further re-check; Draft PR #252 is ready for Ettienne's go-ahead to mark it ready and merge. Docs only.

**Rev 1.2, Sunday 27 Dec 2026 (CT).** Rev 1.2 folds in Coder's read-only technical review of Draft PR #252 (B1–B6, I1–I12 and nits 1–10, checked against the live code on this branch). For PS-24: `FinalTargetUnit = ETriggerUnit.RMultiple` with `FinalTargetValue = TargetRLong` / `TargetRShort` (B2); every Long/Short pair is named `XLong` / `XShort` (B4), and `ClosesNeeded` and `EntryValidBars` become pairs (I10); the §12 checklist lists the `SandboxCompile` count updates (`flatBy` / `gx` 133 → 134) and keeps the own-entry `entryOpen()` cut-off pattern (B6); the `HigherLow` / `WickRetest` pending stop-entry lifecycle is defined (I4); `GxMinutesToNews` is set before `exitBar()` (I6); the five variant ambiguities are settled (I7); market and variant stop entries get distinct order names (I8); the off-MC test layout follows PS-25 (I11); the roll gate is `IsRollWindow(day) || rollOn(1)` (I12); `barMinutes(1)` is a private per-strategy helper (nit 1); the window uses the 5-minute bar close time (nit 2); enum inputs get explicit ranges (nit 4); the back-inside cancel uses `<=` / `>=` (nit 6). Ettienne's six Rev 1.1 decisions stay locked; Rev 1.2 adds no new open question for PS-24. Docs only.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all six §14 items with Ettienne's approval of 2026-12-27 ("Yes, the above looks good"): primary target `TargetR` = 1.5 (sweep {0.75, 1.5}); δ = max(2 ticks, 0.10 × ATR5); ATR5 = the port's simple mean of the last 14 closed 5-minute true ranges; one attempt per session, both sides together; the `WickRetest` wick candle read on the 5-minute signal bars; rebuild `sandbox/_PS_24_OvernightBreak.Strategy.CS` in place. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Pending Coder's technical review. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 3 spec for PS-24 (build-order row 9 on the *Strategy-planning phase* Page), written for Coder's technical review. Checked against `origin/main` @ `69fc5b1` (after PR #251 merged): `specs/trading-idea-catalogue.md` (PS-24 §3.1, §2.1–2.3), `specs/video-ideas-2026-11-10-additions.md` (PS-24 cited variant), `specs/strategies/00-programme-overview.md` rev 1.24, `specs/strategies/07-ps-25-dvp-rail-continuation.md` rev 1.3 (format), `docs/engines-manual.md` §3.14 (example 11), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. Rules the sources did not settle were marked **PROPOSED** and listed in §14; rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Overnight extremes are thin-liquidity prices with resting stops. Once RTH participation takes price through them, stops and breakout orders add fuel (Cat. PS-24, "Why it might work"). Keller B3 §4.2: ON high/low are violated in RTH more often than RTH extremes.
- **Source.** Keller B3 §4.2; R4 C3 (Cat. PS-24). Cited variant: SMB Market Memory Model setup 3 "Breakout Pullback" (https://youtu.be/y_ujkIcs6so), `specs/video-ideas-2026-11-10-additions.md`.
- **Evidence.** **B (+)** for run-through at real levels (Telonics); **D** for the setup. Lit: Indep + Book (Cat. PS-24).
- **Question this host answers:** does the ON-extreme break beat the same rule at the prior RTH extreme (Keller says the ON extreme should be better), and beat fake ON extremes (Cat. PS-24 Test · Kill)?
- **Frequency (est.):** 6–10 per month (Cat. PS-24). **Fails when:** a flat V-score; the break occurs right after a news release.

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 1m/5m (Cat. PS-24). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout (as the sandbox port and manual example 11).** Data1 = @ES 1-minute, Data2 = @ES 5-minute (same symbol, 24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream` for `ThreeCap` (§6). Signal bars are the closed 5-minute Data2 bars, read with `HtfClosedBar(2, ago, …)` once per new closed 5-minute bar (the port compares the Data2 closed-bar time with `m_last5`).
- **Signal stream `ds`.** `ds = 2` (the 5-minute Data2). The GX `ExitMarket.BarMinutes` is the **Data1 minutes** (`barMinutes(1)`, 1 on this chart; `barMinutes(int ds)` is a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`, not a base-class member), not the 5-minute signal-bar length, because GX uses `BarMinutes` for the flat-by pre-close cutoff and the news window (spec 07 rev 1.3, PR #250). The port's 5-minute ATR is computed from closed Data2 bars (§3).
- **Data.** 1m · W-M, and needs ETH bars (verify E5) (Cat. PS-24). The overnight extreme is `Session.ethHigh` / `Session.ethLow` (Globex open to the RTH open, `_VolumeProfileFuturesBase.Strategy.CS:391`).

## Current code on `main` (checked on `origin/main` @ `69fc5b1`)
`sandbox/_PS_24_OvernightBreak.Strategy.CS` (class `_PS_24_OvernightBreak`, base `_VolumeProfileFuturesBase`, 304 lines) is the 2026-11-15 port of engines-manual example 11 with later shared fixes (#159 sizer, T-C3 floor migration, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No sandbox file derives from it (`tests/SandboxCompile/Program.cs` `SizerInheritors2` lists none). It is in `SizerBatch2` (`:486–489`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Level | ON extreme (primary); `PriorRthExtreme` as cited-variant axis | `s.ethHigh` / `s.ethLow` only |
| Window | 09:45–11:30 ET | `Cfg.from` 09:45, `Cfg.to` 11:30 |
| Filter | ON extreme ≥ 0.5 × ATR5 outside the RTH open; V-score not opposed | same; V unknown or opposed resets the run and logs `logSignal(…, false)` |
| δ | max(2 ticks, 0.10 × ATR5) (Cat. §2.1 units) — locked, §14 item 2 | `deltaTicks = 1` |
| Signal | 2 consecutive closed 5m closes beyond level ± δ | `closesNeeded = 2`, consecutive (`m_runUp`/`m_runDn` reset on a non-qualifying close) |
| Entry | market next bar (primary); HL and WickRetest variants | market next bar `PS24LE` / `PS24SE` |
| Stop | 0.5 × ATR5 back inside the level, floored | `level − side × 0.5 × atr`, widened by `optionalCostFloor(1)` |
| Target | primary 1.5 R (locked, §14 item 1); sweep {0.75, 1.5} | `Cfg.targetR = 1.0` (not a sweep value) |
| ATR5 | simple mean of the last 14 closed 5m true ranges (locked, §14 item 3) | simple mean of the last 14 closed-5m true ranges (`atr5()`), length 14 although named "ATR5" |
| Exits | embedded `_GenericExit` (`exitPlan` / `exitBar`) | local `sendExits()` stop + limit + 15:55 flat |
| Attempts | one attempt per session, both sides together (locked, §14 item 4) | `m_tradedToday` set on arm or size-0 skip |
| Side | long and short, `Side` input | long and short, no `Side` input |
| Rolls | no entry on a roll-window day | `rollOn(1)` sets `m_tradedToday` (roll day only) |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` in `StartCalc`, `proposeSize(side, entry, stop)` |
| PortfolioFamily | `"PS"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 6)
- Keep the file and class name `sandbox/_PS_24_OvernightBreak.Strategy.CS` / `_PS_24_OvernightBreak` and rebuild it in place, as PS-25 did (spec 07 rev 1.2 item 1). No derived class depends on it, but the name is keyed by `SandboxCompile` `SizerBatch2` and by `results/sandbox/slot-results.csv`.
- Replace the local `sendExits()` with the embedded `_GenericExit`, drop nothing that `SandboxCompile` requires of a `SizerBatch2` host (sizer inputs, `sizerNeeds` first in `StartCalc`, `Contracts.UserSpecified` entries).

## 3. Engines
- **F-SESS** (`_VolumeProfileFuturesBase`): `SessionStats Session` with `ethHigh`, `ethLow`, `rthOpen`, `priorRthHigh`, `priorRthLow`, `priorRthClose` (`_VolumeProfileFuturesBase.Strategy.CS:388–404`); `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey` (= `GlobexDate`).
- **F-PROF V-score:** `int? ValueMigrationScore(int stream, int n = 3, double minChangeAtrFraction = 0.10, int atrLen = 20, bool includeDeveloping = true, double dailyAtr = 0)` (`_VolumeProfileBase.Strategy.CS:1237`); null = unknown. The port calls `ValueMigrationScore(1)` and sets `DevelopingSource = EDevelopingSource.Own`, `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and again in `StartCalc` (saved chart inputs replace `Create()` values). Keep both.
- **M-MTF:** `HtfClosedBar(int ds, int ago, …)` (`_CustomSignal.Strategy.CS:4037`) for closed 5-minute bars; the port sets `HtfStreams = new[] { 2 }`.
- **PRICEACTION** only for the `HigherLow` entry variant (layer-0 confirmed pivots on Data1: `PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 1`, `PriceActionEngine`, `NewPivotLow` / `LastLow(0)`, `NewPivotHigh` / `LastHigh(0)`, `EPivotLabel.HL` / `EPivotLabel.LH`, `IsWarm`). Not enabled for the primary `CloseBeyond` entry or for `WickRetest` (engines run only when used). `PriceActionConfig.enabled` is set in `StartCalc` from `EntryMode` (`true` only for `HigherLow`), after `sizerNeeds(...)` and before `base.StartCalc()` (I7).
- **ATR5 (locked, §14 item 3).** Every ATR5 in this spec (δ, the distance filter, the stop, the WickRetest tolerance) is the port's simple mean of the last 14 closed 5-minute Data2 true ranges (`atr5()` in `sandbox/_PS_24_OvernightBreak.Strategy.CS`), not Wilder ATR(14).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`; **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit` (`GxConfig`, `exitPlan`, `exitBar`) for the stop, target and session exit. `_GenericExit` is not changed.
- **IOG:** keep `[IOGMode(IOGMode.Disabled)]`; closed-bar evaluation only.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar; the signal logic runs once per new closed 5-minute Data2 bar.
1. **Level.** `Level = OvernightExtreme` (primary): `L` = `Session.ethHigh`. `Level = PriorRthExtreme` (cited variant): `L` = `Session.priorRthHigh`. `Level` and `EntryMode` are independent: every `EntryMode`, including `WickRetest`, works with either level (I7). Skip while the level or `Session.rthOpen` is not positive.
2. **Window.** The 5-minute bar's ET close time is in [09:45, 11:30) (Cat. PS-24). This differs from the port, which tests the Data1 bar's `tod` (`sandbox/_PS_24_OvernightBreak.Strategy.CS:229,247`); the 5-minute close time is the signal bar's own time. Outside it the consecutive-close counters reset. The 09:45 start already satisfies the shared 09:30–09:45 block.
3. **Signal.** `ClosesNeededLong` = 2 consecutive closed 5-minute closes > `L + δ`. A close that is not beyond resets the count.
4. **δ (locked, §14 item 2).** δ = max(`DeltaMinTicksLong` × tick, `DeltaAtrLong` × ATR5) = max(2 ticks, 0.10 × ATR5), the catalogue §2.1 definition of δ. The port's fixed 1 tick is not used.
5. **Distance filter.** `L − Session.rthOpen ≥ MinOutsideAtrLong × ATR5` (0.5). The same filter applies to `Level = PriorRthExtreme`, with `L` = `Session.priorRthHigh` (I7). Otherwise the run is reset (port behaviour) and the skip is logged `level-too-close`.
6. **V-score filter.** `vs = ValueMigrationScore(1)`; long allowed when `vs` has a value and `vs ≥ 0` ("V-score not opposed"). Unknown or negative: skip `vscore` (unknown logged as `vscore-unknown`).
7. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day` = `tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:893`; `IsRollWindow` returns `false` when no roll window is built, `_CustomSignal.Strategy.CS:3502`; G0-c), during `EventBlackout`, inside the `NewsExitMinutes` window, or inside the `NoEntryMinutesBeforeFlat` window; while a position is open; or when the session's attempt is used (§5).
8. **Entry (primary `CloseBeyond`).** Market next bar `PS24LE` (`m_le`) at the close of the second qualifying 5-minute bar (Cat. PS-24 "Entry: market"). `exitPlan` is called in the same `CalcBar` as the entry `Send`. The attempt is consumed when the order is sent, or when the sizer returns q = 0 at that point.
9. **Entry variant `HigherLow` (Cat. PS-24 sweep axis).** After the 2-close acceptance, wait for the first confirmed 1-minute pivot low labelled `EPivotLabel.HL` that holds above `L`; buy-stop `PS24LESTP` (`m_leStp`) 1 tick above the high of the confirming bar (Cat. §2.2 "Higher low (HL) entry"), valid `EntryValidBarsLong` = 2 five-minute bars (counted in new closed 5-minute bars, as spec 11), re-sent on every closed Data1 bar while pending with `proposeSize` on every pending bar. The stop is level-based, as for the primary: `L − StopAtrLong × ATR5`, cost-floored, not the HL pivot (I7). Cancel if a 5-minute close falls back to or below `L` (close `<= L`; short `>= L`, the same operator as spec 11). A back-inside 5-minute close after the 2-close acceptance but before the HL stop is armed cancels that acceptance and allows a new acceptance later in the window, because the attempt is not consumed until the entry stop is armed or skipped at arm (§5). The pending-stop lifecycle is in §5.
10. **Entry variant `WickRetest` (cited variant).** Works with either `Level`: with `Level = PriorRthExtreme` the level is PDH; with `Level = OvernightExtreme` the same rules use the overnight high in place of PDH (I7). After 2 closes beyond the level + δ, a pullback to the level ± `WickRetestTolAtrLong` × ATR5 (0.10) that prints a lower-wick candle (lower wick ≥ `WickFractionLong` 0.5 × range, close in the top `WickRetestCloseLocLong` = 0.25 of the range) → buy-stop `PS24LESTP` (`m_leStp`) at its high + 1 tick, valid `EntryValidBarsLong` five-minute bars; stop at the wick low − 1 tick, floored (`specs/video-ideas-2026-11-10-additions.md`). The wick candle is read on the 5-minute signal bars (locked, §14 item 5). Cancel if a 5-minute close falls back to or below the level (close `<= L`; short `>= L`). As for `HigherLow`, a back-inside 5-minute close after the 2-close acceptance but before the `WickRetest` stop is armed cancels that acceptance and allows a new acceptance later in the window, because the attempt is not consumed until the entry stop is armed or skipped at arm (§5). The pending-stop lifecycle is in §5.
11. **Side.** `Side` (`ESide { Both, LongOnly, ShortOnly }`, default `Both`); a blocked side is skipped `side-off`.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `L − StopAtrLong × ATR5` (0.5), i.e. 0.5 × ATR5 back inside the broken level; widened to `optionalCostFloor(1)` ticks from the entry when shorter. `PS24LS`. | Cat. PS-24 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor (ES 14 ticks). | Ettienne 2026-12-20 |
| **Target** | Limit `PS24LT` at entry + `TargetRLong` × R, R = entry − stop. Catalogue sweep b ∈ {0.75, 1.5}; primary `TargetRLong` = 1.5 (locked, §14 item 1). Whole position, no partial. | Cat. PS-24 |
| **Break-even / trail** | None in the catalogue rule. | Cat. PS-24 |
| **Time exit** | Flat by **15:55 ET** (`GxConfig.SessionExit = ESessionExit.FlatBy`), early close RTH close − 5 min. No overnight hold. | Cat. §2.1 |
| **Attempts** | One attempt per session (the port's `m_tradedToday`), both sides together (locked, §14 item 4). The attempt is consumed when the entry is armed: the market `Send` (primary), or the first variant stop `Send` with its `exitPlan`, or a size-0 skip at that point. A cancelled or expired variant stop does not give the attempt back. | Port; Prog §7.7 |
| **Pending stop-entry lifecycle (`HigherLow`, `WickRetest`; I4)** | On each pending bar, first run the fill check: while flat, `armed && !GxArmed` means the resting stop filled and was stopped out on the same bar (`PS-01:837`): the attempt is used and nothing is re-armed. Then `proposeSize` runs for the pending bar. `exitPlan` is called in the same `CalcBar` as the first stop `Send`, and on a pending resend it is called again whenever `q != m_restQty \|\| !GxArmed`, matching `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:1075` (`if (m_needPlan \|\| q != m_restQty \|\| !GxArmed)`, which stores the planned `q` in `m_restQty`, `:1093`); calling `exitPlan` on every resend, as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:833–851` does, is equally acceptable, so GX's planned exit quantity and the Portfolio Trader plan never diverge if `proposeSize` changes `q` (R1). While pending, the stop is re-sent on each closed Data1 bar through `(entryOpen() ? m_leStp : null)?.Send(trigger, m_q)`. Cancel (back-inside 5-minute close `<= L`, short `>= L`), expiry (`EntryValidBarsLong` five-minute bars), the 11:30 ET end, or a gate that blocks a resend bar (§4 step 7: roll-window day, `EventBlackout`, the `NewsExitMinutes` window or the `NoEntryMinutesBeforeFlat` window): cancel the resting order, stop re-sending, and call `exitDisarm()` when `GxArmed` (`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:788,1048`), logged `back-inside` / `expired` or the gate's own skip key, as PS-07 and PS-08 do. No re-acceptance after a back-inside cancel, expiry, 11:30 cancel or gate-blocked cancel of an armed stop, because the attempt is already used. A back-inside 5-minute close after the 2-close acceptance but before the variant stop is armed cancels that acceptance and allows a new acceptance later in the window, because the attempt is not consumed until the entry stop is armed or skipped at arm. A variant stop is never sent at or after 11:30 ET: on the first closed Data1 bar at or after 11:30 ET, any unfilled resting variant stop is no longer re-sent and `exitDisarm()` is called, logged `expired`. | Coder review I4; PS-01 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | The exit settings are `protected ExitConfig GxConfig` (`_CustomSignal.Strategy.CS:7526`). `BarKind` and `BarMinutes` are on the `ExitMarket mkt` passed to `exitPlan` (`_GenericExit.Strategy.CS:129–143`): `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes` = Data1 minutes (`barMinutes(1)`). `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple` (the default, `_GenericExit.Strategy.CS:53`, set explicitly), `GxConfig.FinalTargetValue = TargetRLong` (short `TargetRShort`): GX measures R from the planned entry to the widened stop (`PlannedRPrice`, `_GenericExit.Strategy.CS:835`), so the value is the multiple itself, not a price distance. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.TimeStopBars = 0`, `GxConfig.NewsExitMinutes = NewsExitMinutes`. Order prefix `GxOrderPrefix = "PS24"`. Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()` (R2), with a private helper matching `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062` and `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:859,1173`: `minutesToNews()` returns `double.NaN` when `NewsExitMinutes <= 0` or no event calendar is available, otherwise `EventCalendar.MinutesTo(EEventTier.T1)`. `NaN` means no news exit (`_CustomSignal.Strategy.CS:7531–7532`), which is right only while `NewsExitMinutes` is 0 (the default); setting `GxMinutesToNews = double.NaN` unconditionally would turn off the news exit and make `NewsExitMinutes` (0–120) and the news entry gate a no-op. `GxConfig.NewsExitMinutes = NewsExitMinutes` as above. | Prog §7.1; spec 07 §5 |
| **Orders** | Entry: `PS24LE` / `PS24SE` market next bar (primary, `m_le` / `m_se`); `PS24LESTP` / `PS24SESTP` stop (variants, `m_leStp` / `m_seStp`), distinct from the market names. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7568`): `PS24LS` / `PS24SS` stop, `PS24LT` / `PS24ST` target, `PS24LX` / `PS24SX` market exits; the host creates no exit orders of its own. Every entry order is `Contracts.UserSpecified` and its `Send` carries the quantity (`tests/SandboxCompile/Program.cs:609–621`). Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Level | `OvernightExtreme`: `L` = `Session.ethLow`. `PriorRthExtreme`: `L` = `Session.priorRthLow`. |
| Signal | `ClosesNeededShort` = 2 consecutive closed 5-minute closes < `L − δ`, δ = max(`DeltaMinTicksShort` × tick, `DeltaAtrShort` × ATR5). |
| Distance filter | `Session.rthOpen − L ≥ MinOutsideAtrShort × ATR5`. |
| V-score | Allowed when `vs` has a value and `vs ≤ 0`. |
| Entry | Market next bar `PS24SE` (`m_se`). `HigherLow` mirror: first confirmed 1-minute pivot high labelled `EPivotLabel.LH` below `L`, sell-stop `PS24SESTP` (`m_seStp`) 1 tick below the confirming bar's low, valid `EntryValidBarsShort` five-minute bars; stop level-based (`L + StopAtrShort × ATR5`, floored). `WickRetest` mirror (either `Level`; PDL, or the overnight low): 2 closes below the level − δ, pullback to PDL ± 0.10 × ATR5 printing an upper-wick candle (close in the bottom 25%), sell-stop `PS24SESTP` at its low − 1 tick, stop at the wick high + 1 tick (`specs/video-ideas-2026-11-10-additions.md`). |
| Stop | `L + StopAtrShort × ATR5`, widened upward by the cost floor. `PS24SS`. |
| Target | `PS24ST` at entry − `TargetRShort` × R. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` with the cost-floor-widened stop. No separate `portfolioArm` (it would double-arm in Portfolio Trader).
- **Skipped entries** logged at Info with reason, risk$ and binding cap; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }` (m-port-spec §`pm.family`: catalogue family). PS-24 never adds (`AddPolicy` default `Refuse`).

## 7. Session, news, holiday and roll handling
- **Window.** Entries only from 5-minute bars closing in [09:45, 11:30) ET (Cat. PS-24). No new entries after the 15:30 ET cut-off (`NoEntryMinutesBeforeFlat` 25), which the 11:30 end already precedes. The cut-off keeps the port's own-entry pattern: `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and every entry `Send` through `(entryOpen() ? m_x : null)?.Send(` (§12, B6).
- **Flatten.** 15:55 ET, early close RTH close − 5 min.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries; `NewsExitMinutes` (default 0 = off; when > 0, GX exits before a tier-1 release through `GxMinutesToNews = minutesToNews()`, §5, and the news window blocks new entries and cancels a pending variant stop, §5). The catalogue lists "the break occurs right after a news release" as a failure mode.
- **Holidays.** Early closes from `_CmeHolidays`.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `PS-02:893`), replacing the port's roll-day-only `rollOn(1)`.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `Level` | enum `EPs24Level { OvernightExtreme, PriorRthExtreme }` | OvernightExtreme | — | OvernightExtreme, PriorRthExtreme | Fixed (cited variant) | Broken level |
| `EntryMode` | enum `EPs24Entry { CloseBeyond, HigherLow, WickRetest }` | CloseBeyond | — | CloseBeyond, HigherLow, WickRetest | Sweep axis | Entry trigger |
| `ClosesNeededLong` / `ClosesNeededShort` | int | 2 | closes | ≥ 1 | Fixed | Consecutive 5m closes beyond level ± δ |
| `DeltaMinTicksLong` / `DeltaMinTicksShort` | int | 2 | ticks | ≥ 0 | Fixed (Cat. §2.1) | δ floor |
| `DeltaAtrLong` / `DeltaAtrShort` | double | 0.10 | × ATR5 | ≥ 0 | Fixed (Cat. §2.1) | δ ATR term |
| `MinOutsideAtrLong` / `MinOutsideAtrShort` | double | 0.5 | × ATR5 | ≥ 0 | Fixed | Level distance from the RTH open |
| `StopAtrLong` / `StopAtrShort` | double | 0.5 | × ATR5 | > 0 | Fixed | Stop back inside the level |
| `TargetRLong` / `TargetRShort` | double | 1.5 (locked) | × R | > 0 | Sweep axis {0.75, 1.5} | Target multiple |
| `EntryValidBarsLong` / `EntryValidBarsShort` | int | 2 | 5m bars | ≥ 1 | Fixed | Life of variant stop entries, counted in new closed 5-minute bars |
| `WickRetestTolAtrLong` / `WickRetestTolAtrShort` | double | 0.10 | × ATR5 | ≥ 0 | Fixed | Pullback tolerance to the level |
| `WickFractionLong` / `WickFractionShort` | double | 0.5 | fraction of range | 0–1 | Fixed | Wick length test |
| `WickRetestCloseLocLong` / `WickRetestCloseLocShort` | double | 0.25 | fraction of range | 0–1 | Fixed | Close location in the wick candle |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                                   // default Both
public enum EPs24Level { OvernightExtreme, PriorRthExtreme }                       // default OvernightExtreme
public enum EPs24Entry { CloseBeyond, HigherLow, WickRetest }                     // default CloseBeyond
```

Registered sweep = entry ∈ {CloseBeyond, HigherLow} × b ∈ {0.75, 1.5} → 4 cells (Cat. PS-24). The cited `PriorRthExtreme` level is the catalogue's comparison test, not a primary.

### 8.2 Long / Short input pairs
Every numeric input that shapes an entry, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12; Batch 2 locked the same, Ettienne 2026-12-26; naming as `PS-25:552–559` and `PS-02:667–706`): `ClosesNeededLong` / `ClosesNeededShort`, `DeltaMinTicksLong` / `DeltaMinTicksShort`, `DeltaAtrLong` / `DeltaAtrShort`, `MinOutsideAtrLong` / `MinOutsideAtrShort`, `StopAtrLong` / `StopAtrShort`, `TargetRLong` / `TargetRShort`, `EntryValidBarsLong` / `EntryValidBarsShort`, `WickRetestTolAtrLong` / `WickRetestTolAtrShort`, `WickFractionLong` / `WickFractionShort`, `WickRetestCloseLocLong` / `WickRetestCloseLocShort`. `ClosesNeeded` and `EntryValidBars` are paired as PS-02 pairs `AcceptClosesLong` / `AcceptClosesShort` (`PS-02:667–668`). The enum inputs (`Side`, `Level`, `EntryMode`) and the session inputs (`NewsExitMinutes`, `NoEntryMinutesBeforeFlat`) are shared by both sides.

## 9. Logging
Prog §8, prefix `PS-24`. Per-line append through the base trace.
- `PS-24 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `Level`, `EntryMode`.
- `PS-24 LEVEL day() onHigh() onLow() priorRthHigh() priorRthLow() rthOpen() atr5()` once per session at 09:45.
- `PS-24 SIGNAL side() level() closes() close() delta()` on acceptance; `journalArm` / `logSignal("PS-24", …)` for every accepted setup, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `level-too-close`, `vscore`, `vscore-unknown`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `expired`, `back-inside`, `warmup`. Detail carries the values, risk$ and cap/rule when known.
- `PS-24 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Gates.** G0-a on every result; G0-d for ONH/ONL (Cat. §5.1 `_Test4`). Verify ETH bars (E5).
- **Windows.** W-M (Prog §5.2): development to 31 Dec 2022, validation 2023–2024, holdout from 2025-01-01 unseen.
- **Test (Cat. PS-24).** K-FL (fake ON extremes), plus the same rule at the prior RTH high. **Kill:** ON ≤ RTH-extreme version.
- **Off-MC tests** (new `tests/Ps24Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _Ps24Rules` outside `#if !PS24_OFFMC` and the strategy class inside it (`PS-25:525`, checked for PS-25 in `SandboxCompile`); `tests/Ps24Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: 2 consecutive closes, reset on a non-qualifying close; δ formula; distance filter on both levels; V-score unknown/opposed; window edges 09:45 and 11:30 on the 5-minute close time; stop and target; short mirror; one attempt per session; variant stop cancel, expiry and 11:30 disarm. The `PortfolioFamily` = PS and no-cost-row Warning-once checks are source checks in `tests/SandboxCompile/Program.cs`, not off-MC tests.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + 5-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-24 kill: ON ≤ RTH-extreme version. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_24_OvernightBreak.Strategy.CS` in place (§14 item 6); keep `[IOGMode(IOGMode.Disabled)]`.
- [ ] Closed 5-minute signal bars through `HtfClosedBar(2, …)`; `mkt.BarMinutes` = `barMinutes(1)` (private helper copied into the strategy, `PS-25:1099`).
- [ ] Level, window, 2 consecutive closes, δ, distance filter, V-score filter, gates (§4).
- [ ] Market entry (primary, `PS24LE` / `PS24SE`); HL and WickRetest variants behind `EntryMode` (`PS24LESTP` / `PS24SESTP`); pending-stop lifecycle per §5 (I4): `exitDisarm()` on cancel, expiry, at 11:30 ET and when a gate blocks a resend bar; `armed && !GxArmed` = attempt used, checked first on every pending bar; `exitPlan` again on a resend whenever `q != m_restQty || !GxArmed` (R1); no re-acceptance after an armed stop is cancelled; a back-inside close after acceptance but before the variant stop is armed allows a new acceptance.
- [ ] Stop 0.5 × ATR5 back inside, `optionalCostFloor(1)`; target through GX with `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple`, `GxConfig.FinalTargetValue = TargetRLong` / `TargetRShort`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()` (R2); flat by 15:55 ET (`GxConfig.SessionExit = ESessionExit.FlatBy`).
- [ ] `Side` input (nested `ESide`); Long/Short pairs named `XLong` / `XShort` (§8.2); `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`; `PriceActionConfig.enabled` from `EntryMode` in `StartCalc`, after `sizerNeeds` and before `base.StartCalc`.
- [ ] Keep `SizerBatch2` requirements (`tests/SandboxCompile/Program.cs`): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); the DVP `Verbose` line before `base.StartCalc()` (`:389`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). `McStubs` needs no additions.
- [ ] Keep the own-entry cut-off pattern exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and send every entry through `(entryOpen() ? m_x : null)?.Send(`, so the study stays in `cutOwn` and `cutOwn >= 35` (`:372–380`; 38 today) needs no change.
- [ ] `SandboxCompile` counts to update in the PS-24 PR: `:981` `flatBy == 133` → `134` and `:982` `gx == 133` → `134` (with the `:982` message), because the rebuild selects `ESessionExit.FlatBy` and calls `exitBar()`. `:444` `books >= 85` is unchanged (PS-24 has no `sandboxBook()`).
- [ ] Add a dedicated PS-24 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `FinalTargetUnit`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Trigger: 2 consecutive closed 5-minute closes beyond the overnight high (short: low) + δ between 09:45 and 11:30 ET, the extreme ≥ 0.5 × ATR5 outside the RTH open, V-score not opposed. Entry: market next bar. Stop: 0.5 × ATR5 back inside the extreme, cost-floored. Target: `TargetRLong` × R (primary 1.5). Flat by 15:55 ET.

## 14. Locked decisions (Ettienne, 2026-12-27)
0 open questions remain. Rev 1.2 (Coder's technical review) and Rev 1.3 (Coder's conditional-pass re-check: R1, R2 and the wording polishes) add no new open question for PS-24; the six decisions below stay as locked. Ettienne approved all six recommended defaults on 2026-12-27 ("Yes, the above looks good").
1. **Target multiple — locked: primary 1.5 R.** Primary `TargetRLong` / `TargetRShort` = 1.5; 0.75 is the other sweep cell (sweep {0.75, 1.5}). (§5, §8.1.)
2. **δ — locked: catalogue δ.** δ = max(2 ticks, 0.10 × ATR5) (Cat. §2.1), not the port's fixed 1 tick. (§4 step 4.)
3. **ATR5 — locked: simple mean.** ATR5 is the port's simple mean of the last 14 closed 5-minute true ranges, not Wilder ATR(14). (§3 ATR5 bullet, current-code table.)
4. **Attempts — locked: one per session.** One attempt per session, both sides together (port). (§5.)
5. **WickRetest bars — locked: 5-minute.** The `WickRetest` wick candle is read on the 5-minute signal bars; 1-minute only as a later sensitivity. (§4 step 10.)
6. **File — locked: rebuild in place.** Rebuild `sandbox/_PS_24_OvernightBreak.Strategy.CS` in place, keeping the file and class name. (Current code.)

## 15. Sources
Cat. PS-24 (§3.1), §2.1–2.3, §5.1; `specs/video-ideas-2026-11-10-additions.md` (SMB setup 3); `docs/engines-manual.md` §3.14; `specs/strategies/00-programme-overview.md` rev 1.24 §3–§8; `specs/m-port-spec.md`; code on `origin/main` @ `69fc5b1`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`; rev 1.2 re-checked the same files on `cursor/batch3-specs` @ `ced0f33` for Coder's technical review.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Window 09:45–11:30 | §4 step 2; §7 |
| ON extreme ≥ 0.5 × ATR5 outside RTH open | §4 step 5 |
| V-score not opposed | §4 step 6; §5a |
| 2 closes beyond ON extreme + δ | §4 steps 3–4 |
| Market entry; first 1m HL variant | §4 steps 8–9 |
| Stop 0.5 × ATR5 back inside, floored | §5 |
| Target b sweep | §5; §8.1; §14 item 1 |
| K-FL and prior-RTH-high comparison; kill | §10; §11 |
| Cited `PriorRthExtreme` / `WickRetest` variant | §4 steps 1, 10; §5a; §8.1 |
| Pending variant stop lifecycle; attempt consumption | §4 steps 8–10; §5 |
| GX `FinalTargetUnit`, order names, `SandboxCompile` counts | §5; §12 |
