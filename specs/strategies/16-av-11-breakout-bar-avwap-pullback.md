# AV-11 · Breakout-bar AVWAP first pullback — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `BalanceOverlap` 0.6 (the PS-01 balance overlap). No 0–100 values and no /100 formulas. `ZoneSigmaLong` / `ZoneSigmaShort`, `StopSigmaLong` / `StopSigmaShort` and `StopVahFracLong` / `StopVahFracShort` are σ or W multiples, and `TargetWLong` / `TargetWShort` is a W multiple, not percentages.

**Rev 1.2 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.2 locks the Batch 5 scope and all eight §14 recommended defaults with Ettienne's confirmation of 2026-12-27 ("Yes this looks good"): every §14 item is marked **Locked (Ettienne, 2026-12-27)** with the confirmed default, and the body's locked markers for those items now read locked; **0 open questions remain.** Docs only.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.1 folds in Coder's read-only technical review of Draft PR #255 (`cursor/batch5-specs` @ `8f1c644`), checked against the live code on `origin/main` @ `a3cd555`. **B1:** AV-11 declares `[Input] public ETradeSide Side` today (`sandbox/_AV_11_BreakAvwapPullback.Strategy.CS:179`), and the live `:1350` Side check sits at its exact threshold (12 / 14 against `>= 12` / `>= 14`): in build order the AV-11 PR lowers `:1350` to `>= 10` / `>= 12`, with nested `ESide` side-off source checks in the AV-11 block (§12). **B2:** AV-11 counts in the `:255` resting-book check (`books >= 35`, live 35; files with `m_resting.Step(` and `m_resting.On = true`), so dropping `sandboxBook()` lowers it: lower `:255` to `>= 34` (§12). **B3:** AV-11 counts in the `:985` `mustFlatten` check (`mf >= 13`, live 13) through `(mustFlatten() || flatByEarlyCloseDue(-1))` (`:243`), which the GX move removes: lower `:985` to `>= 12`; A2-12 also counts there, so whichever rebuild merges second lowers it to `>= 11` (§12). **B4:** `"AV_11"` is removed from the `:296` array, and `:338` is replaced by direct pending-stop checks (§12). **I1:** `Create()` enables the event calendar as `PS-24:650`, with a `newsWindow()` helper as `PS-25:1069–1074` (§3, §7). **I2:** `IsBalanced` already requires `CompositeSessions` completed profiles (`_VolumeProfileBase.Strategy.CS:1317`) (§3, §4 step 1). **I4:** a 5-minute close inside ±δ before acceptance keeps the first break's anchor and AVWAP and resets the acceptance count, and δ is recomputed on each 5-minute close as `PS-01:1339` (§4 steps 2–3). **I5:** a break on a side blocked by `Side` is ignored and does not consume the day, as the port (`:266–272`) (§4 step 2). **I6:** the just-closed 5-minute bar is read and `GxInvalidate` set before `exitBar()` on that Data1 bar, and the same new-bar flag drives the entry logic (§4, §5). **I8:** `MinVScoreLong` / `MinVScoreShort` range is 0 to `CompositeSessions` (§8.1). **Nits:** the §5 order list names `LT1`, `ST1`, `LF` and `SF`; the current-code table notes that the port does not check invalidation while a stop rests (`:257–263`) and that its AVWAP uses raw volume. The §14 recommended defaults are unchanged. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 5 spec for AV-11 (build-order row 16 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `a3cd555` (after PR #253 merged the Batch 4 specs and PR #254 merged the PS-24 rebuild): `specs/trading-idea-catalogue.md` (AV-11 with merged DV-13, PS-01, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.34, `specs/strategies/02-ps-01-balance-break-pullback.md` rev 1.8 (the PS-01 break, acceptance and target), `specs/strategies/10-ps-07-open-drive-first-pullback.md` rev 1.4 (pending stop-entry lifecycle), `specs/strategies/12-a2-12-vwap-twap-divergence.md` rev 1.4 (format), `docs/engines-manual-v4.md` §3.35 (example 28), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PriceActionEngine.Function.CS`, `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS`, `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3 and Batch 4 review lessons (explicit `FinalTargetUnit`, `BreakEven = Off`, `GxMinutesToNews = minutesToNews()`, `barMinutes(1)`, `GxInvalidate` for host signal exits with no host LX/SX orders, `XLong` / `XShort` pairs, the pending stop-entry lifecycle with the `armed && !GxArmed` fill check, `IsRollWindow(day) || rollOn(1)`, and `SandboxCompile` counts read from the live file) are built in. Rules the sources did not settle were marked **PROPOSED** and listed in §14; Rev 1.2 locks them (Ettienne, 2026-12-27). Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** The AVWAP from the bar that broke balance is the breakout cohort's cost. A pullback that holds there means the breakout buyers are still in profit and defending (Cat. AV-11, "Why it might work").
- **Source.** Author idea; fits final-synthesis Spec 1 (anchor at the balance-break bar). Merged DV-13 (Trader Dale video: accumulation-end AVWAP pullback, anchor = rotation breakout bar) (Cat. AV-11).
- **Evidence.** **H** (on top of PS-01's C-family) · Lit: Author; DV-13 grade E (Cat. AV-11).
- **Question this host answers:** does waiting for the first pullback to the break-anchored AVWAP do better than PS-01's HL-anywhere entry on the same accepted breaks?
- **Frequency (est.):** a subset of PS-01, roughly 1/2–2/3 of its trades (Cat. AV-11).
- **Catalogue placement.** "Runs **inside the PS-01 slot** as a `Variant`" (Cat. AV-11). This spec proposes a standalone rebuild of the AV-11 port instead (§14 item 8), so PS-01's locked code is not changed.

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL, GC; 5m (Cat. AV-11). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout (as the sandbox port).** Data1 = @ES 1-minute, Data2 = @ES 5-minute (same symbol, 24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream` for `ThreeCap` (§6). Signal bars are the closed 5-minute Data2 bars, which the port reads through `takeNative()` (`sandbox/_AV_11_BreakAvwapPullback.Strategy.CS:216–224`); the rebuild may read the same closed bar with `HtfClosedBar(2, ago, …)` (`_CustomSignal.Strategy.CS:4037`). Data2 is required and read, so the `IsExist(2)` / `logMissingData("Data2")` check (`:218`) stays and `d2Hosts` does not change.
- **Signal stream `ds`.** `ds = 2`; `PriceActionConfig.dataStream = 2`, as the port, so the HL / LH pivots are 5-minute pivots. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)` (a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`).
- **Bar time.** MultiCharts stamps a minute bar with its **end** time. Windows are tested on the 5-minute bar's ET close time.
- **Data.** 1m · W-M (Cat. AV-11).

## Current code on `main` (checked on `origin/main` @ `a3cd555`)
`sandbox/_AV_11_BreakAvwapPullback.Strategy.CS` (class `_AV_11_BreakAvwapPullback`, base `_VolumeProfileFuturesBase`, 337 lines) is the 2026-11-15 port of engines-manual example 28 with later shared fixes (#159 sizer, the flat-by entry cut-off, the short resend in `sandboxBook()`). It is **not** a full-spec build and does **not** use GX: it sends its own exits. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it in `SizerBatch1`, `:476`, and checks its short resend, `:296,338`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Context | PS-01 filter: `IsBalanced(1, CompositeSessions, BalanceOverlap)` and V-score `>= 1` (long) / `<= −1` (short) (locked, §14 item 2) | `IsBalanced(1, 3, 0.6)` and `(ValueMigrationScore(1, 3, 0.10, 20, false) ?? 0) >= 1`, applied to both sides |
| Composite | PS-01 composite, `CompositeSessions` = 3 | `Cfg.n = 3` |
| Break | First closed 5m close beyond composite VAH + δ (long) / VAL − δ (short), 09:45–14:30 ET | same |
| Acceptance | `AcceptClosesLong` = 2 consecutive closes beyond the edge + δ, as PS-01 (locked, §14 item 1) | none: one close anchors |
| Anchor | The first break bar; AVWAP and volume-weighted σ accumulated from that bar on 5-minute typical price, volume `max(1, v)` | same, from the first close beyond; the port's AVWAP uses raw volume `BarsOfData(2).Volume[0]` (`:276–277`), not `max(1, v)` |
| Pullback | Bar trades into AVWAP ± `ZoneSigma` × σ (0.25) | same (`m_touched`) |
| Trigger | First PA layer-0 pivot low labelled `HL` (short `LH`) confirmed after the touch | same |
| Entry | Buy-stop 1 tick above the confirming 5m bar's high | `AV11LE` / `AV11SE` stop, through `entryOpen()` |
| Stop | AVWAP − `StopSigma` × σ (1.0), cost-floored from the trigger | `Math.Min(av − 1.0 × sig, trig − optionalCostFloor(1) × tick)` |
| Target | VAH + `TargetW` × W (1.0), as PS-01's T1 | same |
| Invalidation | 5m close back inside the edge − δ, before and after the fill, through `GxInvalidate` after the fill | own `AV11LX` / `AV11SX` exits; also cancels the setup before entry. While a stop rests (`!double.IsNaN(m_trigger)`, `:257–263`) the port returns before reading the 5m bar, so it does not check invalidation while a stop rests; the rebuild cancels a pending stop on invalidation (§5) |
| Exits | Embedded `_GenericExit`, flat by 15:55 ET | own stop, target, flat-by (`mustFlatten() \|\| flatByEarlyCloseDue(-1)`) and invalidation orders; no `exitPlan` / `exitBar()` |
| Attempts | One attempt per anchor per day | `sandboxBook()` sets `m_done` |
| Side | Long and short, `Side` input (nested `ESide`) | long and short, `ETradeSide Side` |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); composite across a splice skipped | `rollOn(1)` |
| PortfolioFamily | `"AV"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 8)
- Keep the file and class name `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS` / `_AV_11_BreakAvwapPullback` and rebuild it in place. No derived class depends on it.
- Move the exits to GX, drop the `Cfg` class in favour of native inputs, and replace `sandboxBook()` with the direct pending-stop lifecycle of the PS-01 / PS-24 rebuilds (§5).

## 3. Engines
- **F-COMP.** `VpExtra Composite(int stream, int n)` (`_VolumeProfileBase.Strategy.CS:1288`), completed Own RTH profiles on the futures base (`_VolumeProfileFuturesBase.Strategy.CS:539–547`), `crossesRoll` set when any merged profile crosses a splice (`_VolumeProfileBase.Strategy.CS:1302–1303`). `IsBalanced(int stream, int n, double minVaOverlap = 0.6)` (`:1314`). `Composite()` itself merges whatever completed profiles exist, but AV-11 needs no separate warm-up check: `IsBalanced` already returns `false` when fewer than `max(2, n)` completed profiles exist (`if (src.Count < Math.Max(2, n)) return false;`, `_VolumeProfileBase.Strategy.CS:1317`), so a day without `CompositeSessions` completed profiles is not balanced and gives no setup (`not-balanced`). Keep `DevelopingSource = EDevelopingSource.Own` and `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and again in `StartCalc`.
- **F-PROF V-score.** `ValueMigrationScore(1, CompositeSessions, 0.10, 20, false)` returns `int?`, as the port and PS-01 (`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:867`).
- **M-PA.** PRICEACTION engine on Data2 (`PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 2`), layer-0 `NewPivotLow` / `NewPivotHigh` and `LastLow(0)` / `LastHigh(0)` with `label` (`_PriceActionEngine.Function.CS:195–196,295–296`). Set in `Create()` and again in `StartCalc` after `sizerNeeds`.
- **AVWAP.** Accumulated in the host from the anchor bar on 5-minute typical price (H + L + C) / 3 and volume, with volume-weighted σ = sqrt(max(0, Σtp²v / Σv − av²)), as the port. The M-AVWAP Breakout anchor is a PA break-of-structure event, not a composite-edge break (example 28 pitfall), so it is not used.
- **ATR5** (for δ). `averageTrueRange(BarsOfData(2), 14)`, the simple mean of the last 14 closed 5-minute true ranges, as PS-01.
- **F-SESS.** `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey`. **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `EventBlackout` is `false` while `EventConfig.enabled == false` (`_CustomSignal.Strategy.CS:1672,1700`), so `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`: `EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;` (Prog §7.6). The `NewsExitMinutes` entry window is tested with a private `newsWindow()` helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069–1074`: `private bool newsWindow() { if (NewsExitMinutes <= 0) return false; double m = minutesToNews(); return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1); }`. **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit`. `_GenericExit` is not changed.
- **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar; the signal logic runs once per new closed 5-minute Data2 bar.

**Intra-bar order (on each closed Data1 bar).** (1) Detect whether a new 5-minute Data2 bar has closed (`HtfClosedBar(2, …)`, or the port's `takeNative()`) and keep that result in one new-bar flag for this Data1 bar. (2) If it has, read the just-closed 5-minute bar and run the invalidation test (and the acceptance and setup updates); while in position, set `GxInvalidate = true` when the close is back inside the edge − δ. (3) Then run `exitBar()`, so GX acts on this bar's invalidation on this bar. (4) Then run the entry and pending-stop logic, reusing the same new-bar flag rather than detecting the closed 5-minute bar again. The port checks invalidation only inside its exit function after `sandboxBook()` and does not check it while a stop rests (`:253–263`).

1. **Context.** At the first bar of each trading day, read `comp = Composite(1, CompositeSessions)`. The day is a long candidate when `comp` is not null, `!comp.crossesRoll`, `comp.vah − comp.val > 0`, `IsBalanced(1, CompositeSessions, BalanceOverlap)` and `(ValueMigrationScore(1, CompositeSessions, 0.10, 20, false) ?? 0) >= MinVScoreLong` (1) (locked, §14 item 2). W = `comp.vah − comp.val`.
2. **Break.** δ = max(`DeltaMinTicksLong` × tick, `DeltaAtrLong` × ATR5) = max(2 ticks, 0.10 × ATR5), the catalogue §2.1 δ used by PS-01. δ is recomputed on each closed 5-minute bar from the current ATR5, as PS-01 does (`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:1339`), and is not frozen at the break. The break bar is the first closed 5-minute bar with close `> comp.vah + δ` whose ET close time is in [09:45, 14:30] (example 28). The AVWAP starts on the break bar, including that bar. **Blocked side:** a break on a side that `Side` blocks is ignored: it does not anchor, does not start a setup and does not consume the day, so a later break on the allowed side can still anchor, as the port does (`wantLong` / `wantShort` from `sideAllows(Side, …)`, `:266–272`). It is not a `side-off` skip that uses the day.
3. **Acceptance (locked, §14 item 1).** The break is accepted after `AcceptClosesLong` (2) consecutive closed 5-minute closes `> comp.vah + δ`, as PS-01 (`AcceptStep`, `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:382–385`: any close that is not beyond the edge + δ resets the count). The pullback search starts on the acceptance bar. If a 5-minute close lands inside ±δ (between `comp.vah − δ` and `comp.vah + δ`, inclusive of neither break nor failure) before acceptance, keep the first break's anchor and its AVWAP (which keeps accumulating from the anchor bar) and let the acceptance count reset to 0; acceptance then needs `AcceptClosesLong` new consecutive closes `> comp.vah + δ`. If a close `< comp.vah − δ` occurs before acceptance, the setup ends for the day (`setup-failed`). Alternative: the port's single close anchors and arms.
4. **AVWAP.** From the break bar on, for each new closed 5-minute bar: Σtp·v, Σtp²·v, Σv, with v = max(1, volume) so a zero-volume bar still counts once (PROPOSED, matching the TS-06 port's `Math.Max(1, volume)`); AVWAP = Σtp·v / Σv.
5. **Pullback.** A closed 5-minute bar after acceptance whose low `<= AVWAP + ZoneSigmaLong × σ` and high `>= AVWAP − ZoneSigmaLong × σ` marks the touch (`ZoneSigmaLong` 0.25; sweep {0.25, 0.5}).
6. **Trigger.** After the touch, the first closed 5-minute bar on which the PA engine is warm and confirms a layer-0 pivot low (`NewPivotLow`) with `LastLow(0).label == EPivotLabel.HL`, while the 5-minute close time is `<= 14:30`. Planned entry = that confirming bar's high + 1 tick.
7. **Invalidation before entry.** A closed 5-minute close `< comp.vah − δ` after the break ends the setup for the day (`setup-failed`), as the port.
8. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day` = `tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:893`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`, §3), or inside the `NoEntryMinutesBeforeFlat` window (`!entryOpen()`); while a position is open; when the day's attempt is used; or when `Side` blocks the side (`side-off`). A blocked side is normally already ignored at the break (step 2), so `side-off` here only guards a `Side` change.
9. **Entry.** Buy-stop `AV11LE` (`m_leStp`) at the planned entry, re-sent on every closed Data1 bar while pending (§5 pending lifecycle). The attempt is consumed when the stop is first armed (`exitPlan` + first `Send`), or when the sizer returns q = 0 at that point.
10. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | `StopMode = AvwapSigma` (primary): AVWAP − `StopSigmaLong` × σ (1.0) at the trigger bar, widened to `optionalCostFloor(1)` ticks from the planned entry when shorter. Variant `StopMode = VahMinusW`: `comp.vah − StopVahFracLong × W` (0.25), cost-floored. `AV11LS`. | Cat. AV-11 (two stops); example 28 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `AV11LT` at `comp.vah + TargetWLong × W` (1.0), PS-01's T1 level, as a single target for the whole position (locked, §14 item 5). `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = \|target − plannedEntry\|`. If the target is not above the planned entry, skip (`no-target`) and use the attempt. | Cat. AV-11 "as PS-01"; example 28 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Coder Batch 3 review B3 |
| **Invalidation after the fill** | A closed 5-minute close `< comp.vah − δ` while in position: the host sets `GxInvalidate = true` before `exitBar()`; GX exits at market next bar with reason `INVALIDATE` (`_CustomSignal.Strategy.CS:7534–7536`, after stop and target in GX's precedence). The host does **not** send `AV11LX` / `AV11SX`. `GxInvalidate = false` whenever the position is flat, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:823`. | Example 28; PS-01 failed-break exit |
| **Time exit** | Flat by **15:55 ET** (`GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`), early close RTH close − 5 min. | Cat. §2.1 |
| **Attempts** | One attempt per anchor per day. A cancelled or expired stop does not give it back. | Port |
| **Pending stop-entry lifecycle** | On each pending bar, first run the fill check: while flat, `armed && !GxArmed` means the resting stop filled and was stopped out on the same bar (`PS-01:837`): the attempt is used and nothing is re-armed. Then `proposeSize` runs for the pending bar. `exitPlan` is called in the same `CalcBar` as the first stop `Send`, and on a pending resend it is called again whenever `q != m_restQty \|\| !GxArmed`, matching `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:1075`; calling `exitPlan` on every resend, as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:833–851` does, is equally acceptable. While pending, re-send on each closed Data1 bar through `(entryOpen() ? m_leStp : null)?.Send(trigger, q)`. Cancel when the 5-minute close time passes `EntryValidUntilHHMM` (14:30), when a closed 5-minute close `< comp.vah − δ` invalidates the setup, or when a gate blocks the resend: stop re-sending and call `exitDisarm()` when `GxArmed` (`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:788,1048`), logged `expired` / `setup-failed`. The first qualifying HL locks the trigger and stop. | Coder Batch 3 review I4, R1; PS-01 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = \|target − plannedEntry\|`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. Order prefix `GxOrderPrefix = "AV11"`; the port does not call `createGxOrders()`, so the rebuild adds `GxOrderPrefix = "AV11"; createGxOrders();`. Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()` (helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062`: `double.NaN` when `NewsExitMinutes <= 0` or no event calendar, otherwise `EventCalendar.MinutesTo(EEventTier.T1)`). `exitBar()` runs on every closed Data1 bar after the invalidation test of that bar's newly closed 5-minute bar and before any entry decision (§4 intra-bar order). | Prog §7.1 |
| **Orders** | Entry: buy-stop `AV11LE` (`m_leStp`) / sell-stop `AV11SE` (`m_seStp`). Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7570`): `AV11LS` / `AV11SS` stop, `AV11LT1` / `AV11ST1` first-target limits, `AV11LT` / `AV11ST` final-target limits, `AV11LX` / `AV11SX` market exits (invalidation via `GxInvalidate`, flat-by, news), and the `AV11LF` / `AV11SF` protective stops (`Contracts.Default`, `OrderExit.FromAll`); `createGxOrders` creates `LT1`, `ST1`, `LF` and `SF` as well (`_CustomSignal.Strategy.CS:7563–7570`), and with `SingleTarget` the `LT1` / `ST1` orders are not used. The host creates no exit orders; the port's own `AV11LX` / `AV11SX` market exits and `AV11LS` / `AV11SS` / `AV11LT` / `AV11ST` stop and limit exits are dropped, to avoid the `LX` / `LS` / `LT` name clashes with GX's orders. Every entry order is `Contracts.UserSpecified` and its `Send` carries the quantity. Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Context | `IsBalanced(...)` and V-score `<= −MinVScoreShort` (1). |
| Break | First closed 5-minute close `< comp.val − δ`, 09:45–14:30; accepted after `AcceptClosesShort` (2) consecutive such closes. |
| Pullback | Bar trades into AVWAP ± `ZoneSigmaShort` × σ. |
| Trigger | First confirmed layer-0 pivot high labelled `EPivotLabel.LH`; sell-stop `AV11SE` 1 tick below the confirming bar's low. |
| Stop | AVWAP + `StopSigmaShort` × σ, cost-floored; variant `comp.val + StopVahFracShort × W`. `AV11SS`. |
| Target | `AV11ST` at `comp.val − TargetWShort × W`. |
| Invalidation | Closed 5-minute close `> comp.val + δ`, before entry (cancel) and after the fill (`GxInvalidate`). |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`, on the arming bar and every pending bar. No separate `portfolioArm`.
- **Skipped entries** logged at Info with reason, risk$ and binding cap; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "AV"; } }`. AV-11 never adds.

## 7. Session, news, holiday and roll handling
- **Window.** Breaks and triggers on 5-minute bars closing in [09:45, 14:30] ET. The rebuild keeps the own-entry pattern `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and sends every entry through `(entryOpen() ? m_x : null)?.Send(`, as the port already does.
- **Flatten.** 15:55 ET, early close RTH close − 5 min.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries, with the calendar enabled in `Create()` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`, `PS-24:650`); the `NewsExitMinutes` window is `newsWindow()` (`PS-25:1069–1074`) (§3). `NewsExitMinutes` (default 0 = off).
- **Holidays.** Early closes from `_CmeHolidays`.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), replacing the port's roll-day-only `rollOn(1)`; a composite across a splice gives no setup (§4 step 1).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with the seven fields Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `StopMode` | enum `EAv11Stop { AvwapSigma, VahMinusW }` | AvwapSigma | — | AvwapSigma, VahMinusW | Variant (Cat. AV-11) | Stop rule (§5) |
| `CompositeSessions` | int | 3 | sessions | 3 or 5 (PS-01) | Fixed (PS-01) | Composite length |
| `BalanceOverlap` | double | 0.6 | fraction of the narrower VA | (0, 1] | Fixed (PS-01) | `IsBalanced` overlap |
| `MinVScoreLong` / `MinVScoreShort` | int | 1 | V-score points | 0 to `CompositeSessions` (`ValueMigrationScore` returns `[-n, +n]`, `n = CompositeSessions`, `_VolumeProfileBase.Strategy.CS:1235`) | Fixed (PS-01) | Context filter |
| `AcceptClosesLong` / `AcceptClosesShort` | int | 2 | 5m closes | ≥ 1 | Fixed (PS-01) | Acceptance count (§4 step 3) |
| `DeltaMinTicksLong` / `DeltaMinTicksShort` | int | 2 | ticks | ≥ 0 | Fixed (Cat. §2.1) | δ floor |
| `DeltaAtrLong` / `DeltaAtrShort` | double | 0.10 | × ATR5 | ≥ 0 | Fixed (Cat. §2.1) | δ ATR term |
| `ZoneSigmaLong` / `ZoneSigmaShort` | double | 0.25 | × σ | > 0 | Sweep axis {0.25, 0.5} | Pullback zone around the AVWAP |
| `StopSigmaLong` / `StopSigmaShort` | double | 1.0 | × σ | > 0 | Fixed (Cat. AV-11) | Stop distance below the AVWAP |
| `StopVahFracLong` / `StopVahFracShort` | double | 0.25 | × W | ≥ 0 | Variant | Stop below VAH (above VAL) for `VahMinusW` |
| `TargetWLong` / `TargetWShort` | double | 1.0 | × W | > 0 | Fixed (PS-01 T1) | Target beyond VAH (below VAL) |
| `EntryValidUntilHHMM` | int | 1430 | ET HHMM | valid HHMM, 0945 < value ≤ 1530 | Fixed | Unfilled stop cancelled after this time |
| `WindowStartHHMM` | int | 0945 | ET HHMM | valid HHMM, 0930 ≤ value < 1430 | Fixed (example 28) | Break window start |
| `WindowEndHHMM` | int | 1430 | ET HHMM | valid HHMM, 0945 < value ≤ 1530 | Fixed (example 28) | Break and trigger window end |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }          // default Both
public enum EAv11Stop { AvwapSigma, VahMinusW }          // default AvwapSigma
```

Registered sweep = `ZoneSigmaLong` / `ZoneSigmaShort` ∈ {0.25, 0.5} → 2 cells (Cat. AV-11). The merged DV-13 sweep (confluence required / not, 2 × bracket) is a future variant and has no input.

### 8.2 Long / Short input pairs
Every numeric input that shapes a level, entry, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12): `MinVScoreLong` / `MinVScoreShort`, `AcceptClosesLong` / `AcceptClosesShort`, `DeltaMinTicksLong` / `DeltaMinTicksShort`, `DeltaAtrLong` / `DeltaAtrShort`, `ZoneSigmaLong` / `ZoneSigmaShort`, `StopSigmaLong` / `StopSigmaShort`, `StopVahFracLong` / `StopVahFracShort`, `TargetWLong` / `TargetWShort`. The enum inputs (`Side`, `StopMode`), `CompositeSessions`, `BalanceOverlap`, the HHMM inputs and the session inputs are shared by both sides.

## 9. Logging
Prog §8, prefix `AV-11`. Per-line append through the base trace.
- `AV-11 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `StopMode`, `Side`.
- `AV-11 CTX day() vah() val() w() balanced() v() crossesRoll()` once per session.
- `AV-11 ANCHOR side() barTime() close() delta()`, `AV-11 ACCEPT side() closes()`, `AV-11 TOUCH side() avwap() sigma()`.
- `AV-11 SIGNAL side() trigger() avwap() sigma() stop() target()`; `journalArm` / `logSignal("AV-11", …)` for every armed trigger, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `no-composite`, `composite-crosses-roll`, `not-balanced`, `v-score`, `setup-failed`, `no-target`, `expired`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `warmup`.
- `AV-11 EXIT reason() px() R() mfe() mae()`; an `INVALIDATE` close is labelled `FAILED-BREAK`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. AV-11).** Compare with PS-01 on the same accepted-break cohort (same composite, δ, window). **Kill:** no better than the HL-anywhere version (PS-01).
- **Off-MC tests** (new `tests/Av11Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _Av11Rules` outside `#if !AV11_OFFMC` and the strategy class inside it (`PS-25:525`); `tests/Av11Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: context filter long and short; break and acceptance count; a close inside ±δ before acceptance keeps the anchor and resets the count; a break on a blocked side is ignored; anchor bar included in the AVWAP; AVWAP and σ; touch zone; HL / LH trigger; stop modes and cost floor; target and `no-target`; invalidation before and after the fill; pending-stop lifecycle (fill-and-stop on the same bar, resize re-plan, expiry, disarm); short mirror; one attempt per day. The `PortfolioFamily` = AV and no-cost-row Warning-once checks are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + 5-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. AV-11 kill: no better than PS-01. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS` in place (§14 item 8); keep `[IOGMode(IOGMode.Disabled)]`; drop `Cfg`.
- [ ] Enable the event calendar in `Create()` as `PS-24:650` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`) and add the `newsWindow()` helper (`PS-25:1069–1074`).
- [ ] Context, break, acceptance, anchor AVWAP, touch, HL / LH trigger, invalidation before entry (§4); δ recomputed on each 5-minute close; a close inside ±δ before acceptance keeps the anchor and resets the acceptance count; a break on a blocked side ignored without consuming the day.
- [ ] Intra-bar order: detect the newly closed 5-minute bar once, read it and set `GxInvalidate` before `exitBar()`, then run the entry logic with the same new-bar flag (§4).
- [ ] Buy-stop `AV11LE` / sell-stop `AV11SE`; pending-stop lifecycle per §5 with the `armed && !GxArmed` fill check first and `exitPlan` again on a resend whenever `q != m_restQty || !GxArmed`; `exitDisarm()` on cancel.
- [ ] Move exits to GX: add `GxOrderPrefix = "AV11"; createGxOrders();`; drop the port's own exit orders and local flat-by; stop per `StopMode`, `optionalCostFloor(1)`; `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = |target − plannedEntry|`; `BreakEven = EBreakEven.Off`; invalidation after the fill by `GxInvalidate = true`, `GxInvalidate = false` whenever flat; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`.
- [ ] `Side` (nested `ESide`); Long/Short pairs named `XLong` / `XShort`; `PortfolioFamily` = `"AV"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep `SizerBatch1` requirements (`tests/SandboxCompile/Program.cs`; AV-11 is listed at `:476`): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). The rebuild drops `sandboxBook()`, so update the checks that read it: remove `"AV_11"` from the `:296` array (`foreach (string k in new[] { "AV_11", "A2_62", "A2_54" })`, which requires `ERestStep.Resend` and `.Send(` in `sandboxBook()`), and replace the `:338` check (`AV_11 resend covers the short side`, which reads `sandboxBook()`) with checks that the direct lifecycle sends both stops through `(entryOpen() ? m_leStp : null)?.Send(` and `(entryOpen() ? m_seStp : null)?.Send(`, calls `exitDisarm()`, runs the `armed && !GxArmed` fill check, and no longer uses `m_resting`. `McStubs` needs no additions.
- [ ] Keep exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; AV-11 stays in `cutOwn` (`:380`, `cutOwn >= 35`, 37 today).
- [ ] `SandboxCompile` counts in the AV-11 PR. AV-11 has no `Gate` input, `hostGate` or `entryCutoff()`, so the gate counts (`:203`, `:232`, `:1315` `gateHosts`) and the `:1315` entry-window `cutHosts` do not change. AV-11 does not select `ESessionExit.FlatBy` or call `exitBar()` today, so moving to GX raises `:981` `flatBy == 134` and `:982` `gx == 134` by 1 (135 on `main` @ `a3cd555`; 138 if built after the PS-07, PS-08 and A2-12 rebuilds, which take them to 137); both checks are equality, so the PR updates them and the `:982` message. Dropping `sandboxBook()` lowers `:444` `books` by 1 from `>= 85` (85 today; `>= 84` after PS-07, `>= 83` after DV-23): lower the threshold only if the count falls below it. Dropping `sandboxBook()` also removes AV-11 from the separate `:255` resting-book check (`books >= 35`, live 35, counting files with `m_resting.Step(` and `m_resting.On = true`; AV-11 qualifies): lower `:255` to `>= 34`. TS-06 (spec 17) also counts there, so if TS-06 is rebuilt first it lowers `:255` to `>= 34`, and the AV-11 PR then lowers it to `>= 33`. Moving AV-11's exits to GX removes its `(mustFlatten() || flatByEarlyCloseDue(-1))` (`:243`), so AV-11 leaves the `:985` `mustFlatten` check (`mf >= 13`, live 13): lower `:985` to `>= 12`. A2-12 (Batch 4) also counts in `:985`, so whichever of the A2-12 and AV-11 rebuilds merges second lowers `:985` to `>= 11`. `:1350` `sideWired` / `sideHosts`: AV-11 declares `[Input] public ETradeSide Side` today (`:179`), and the live check sits at its exact threshold (12 / 14 against `>= 12` / `>= 14`). The nested `ESide` lowers both by 1, so in build order (PS-22 first, which lowers `:1350` to `>= 11` / `>= 13`) the AV-11 PR lowers `:1350` to `>= 10` / `>= 12`; if AV-11 is rebuilt before PS-22, it lowers `:1350` to `>= 11` / `>= 13`. `d2Hosts` unchanged.
- [ ] Add a dedicated AV-11 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `GxInvalidate` exit, no host exit orders, pending-stop lifecycle), with nested `ESide` source checks like `PS-02:1356–1358`: `[Input] public ESide Side`, `public enum ESide { Both, LongOnly, ShortOnly }`, no `[Input] public ETradeSide Side`, and the blocked-side break ignored.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Context: PS-01 balance and V-score. Anchor: the first 5-minute bar closing beyond composite VAH + δ (short: VAL − δ), 09:45–14:30 ET, accepted after 2 closes. Entry: first pullback into AVWAP ± 0.25 σ that prints a 5-minute HL, buy-stop 1 tick above it. Stop: AVWAP − 1 σ, cost-floored. Target: VAH + 1.0 W. Invalidation: 5-minute close back inside VAH − δ. Flat by 15:55 ET.

## 14. Locked decisions (Ettienne, 2026-12-27)
**0 open questions remain.** All eight items are **Locked (Ettienne, 2026-12-27)** with the recommended default, by Ettienne's confirmation of 2026-12-27 ("Yes this looks good"), which also confirmed the Batch 5 scope (PS-22, AV-11, TS-06, build-order rows 15–17).
1. **Acceptance — Locked (Ettienne, 2026-12-27): PS-01 acceptance.** Anchor the AVWAP at the first break close, and start the pullback search only after `AcceptCloses` = 2 consecutive closes beyond the edge + δ (catalogue: "in an accepted PS-01 break"). (§4 steps 2–3.)
2. **Context filter — Locked (Ettienne, 2026-12-27): PS-01 filter.** `IsBalanced(1, 3, 0.6)` and V-score `>= +1` for longs, `<= −1` for shorts (example 28). (§4 step 1.)
3. **δ — Locked (Ettienne, 2026-12-27): catalogue δ** = max(2 ticks, 0.10 × ATR5), as PS-01. (§4 step 2.)
4. **Stop — Locked (Ettienne, 2026-12-27): AVWAP − 1 σ,** cost-floored, with `StopMode = VahMinusW` (VAH − 0.25 W) as a selectable variant. (§5.)
5. **Target — Locked (Ettienne, 2026-12-27): single target at VAH + 1.0 W** for the whole position (example 28). (§5.)
6. **Entry order — Locked (Ettienne, 2026-12-27): buy-stop 1 tick above the HL bar** (example 28 and port). The merged DV-13 limit at the AVWAP is a future variant. (§4 step 9.)
7. **Pending stop life — Locked (Ettienne, 2026-12-27): cancel after 14:30 ET or on a 5-minute close back inside VAH − δ.** (§5.)
8. **File and placement — Locked (Ettienne, 2026-12-27): standalone rebuild in place** of `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS`, not a `Variant` input inside PS-01, so PS-01's locked code stays unchanged. (Current code.)

## 15. Sources
Cat. AV-11 (with DV-13), PS-01, §2.1–2.3; `docs/engines-manual-v4.md` §3.35 (example 28); `specs/strategies/00-programme-overview.md` rev 1.34 §3–§8; `specs/strategies/02-ps-01-balance-break-pullback.md` rev 1.8; `specs/strategies/10-ps-07-open-drive-first-pullback.md` rev 1.4; `specs/m-port-spec.md`; code on `origin/main` @ `a3cd555`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PriceActionEngine.Function.CS`, `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS`, `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Anchor at the break bar of an accepted PS-01 break | §4 steps 2–3; §14 item 1 |
| First pullback to AVWAP ± 0.25 σ with HL | §4 steps 5–6 |
| Stop AVWAP − 1 σ or VAH − 0.25 W | §5; §14 item 4 |
| Target as PS-01 | §5; §14 item 5 |
| Kill vs PS-01 | §10; §11 |
| Zone sweep | §8.1 |
| GX configuration, pending stop, `SandboxCompile` counts | §5; §12 |
