# A2-30 · Rising-entropy balance break (leading signal) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `BalanceAtrMult` (1.2) and `StopCapAtrLong` / `StopCapAtrShort` (1.0) are ATR multiples, `StopInsideFracLong` / `StopInsideFracShort` (0.25), `T1RangeFracLong` / `T1RangeFracShort` (0.5) and `TargetRangeLong` / `TargetRangeShort` (1.0) are multiples of the balance range, and `T1ScalePct` (0.5) is a fraction of the position; none of them is a percentage. The 90th-percentile alert threshold is a rank over earlier slopes, not a percentage input.

**Rev 1.0 (draft), Monday 28 Dec 2026 (CT).** First Batch 12 spec for A2-30 (build-order row 36 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after A2-11), written for Coder's technical review and Ettienne's §14 decisions. The Batch 12 scope (A2-30, A2-32, PS-12, rows 36–38) follows Ettienne's "273 is merged, continue with the next batch" of 2026-12-28; its scope confirmation is pending. Checked against `origin/main` @ `e676ead` (PR #273 merged the locked Batch 11 specs, overview rev 1.57): `specs/trading-idea-catalogue.md` (A2-30; §2.3 controls and the A2 generic kill), `specs/strategies/00-programme-overview.md` rev 1.57, `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md` and `specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md` (structure, citation style, `SandboxCompile` checklist), `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-30 port review) and `recheck-vs-stack.md`, `results/sandbox/slot-results.csv` (A2-30 native run), and the live code (`_ProfileStats.Function.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_A2_30_RisingEntropy.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–11 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → `exitBar()` → unfilled-entry disarm → `!IsExist(2)` guard → new-bar detection → setup, with the unfilled-entry disarm before any early return, `sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`; multi-bar and multi-day state reset at the day change and in `StartCalc`; `DailyConfig.dataStream` stated explicitly and re-applied with `NeedsDaily` before `base.StartCalc()`; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `GxInvalidate` cleared when flat; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; roll exclusion through `ResetBars` with `Bars.FullSymbolData.Current`; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). A2-30 enters at market, so no resting-stop `trigger-passed` guard applies. Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A balance about to break shows entropy beginning to rise before price leaves the range (Keller B2 Ch 10.3, as cited in Cat. A2-30).
- **Source.** PS (profile structure) · Analyst 2 Rev 6 · Keller B2 Ch 10.3 (Cat. A2-30).
- **Evidence.** **D/H** · original A2 grade: B/C (Cat. A2-30).
- **Question this host answers:** does the rising-entropy alert add lift to the plain balance breakout, and is that lift more than a volume-surge alert of the same frequency (the Miller–Madow caveat: "entropy rose" must not just mean "volume rose")? **Kill:** no lift over both controls (Cat. A2-30 "Control" and "Kill").
- **Frequency (est.):** 1–3 per month (author estimate, Cat. A2-30).
- **Sweep (Cat. A2-30):** the pre-registered ranges in A2's specification (M2/M3; ≤ 30 configs; W-T ≤ 4). This spec registers only the fixed defaults below; no sweep axis is added.
- **Gate (v2):** the A2-33 verdict for its level type must be positive before the strategy is judged (Cat. A2-30). This gates the §10 performance read, not the build.

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 2-session balance, 30-minute rolling entropy sampled every 5 minutes, 5-minute entry (Cat. A2-30). ES first; NQ as replication.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute** (same symbol, same template; owner rule "Data2 = native timeframe", port header `:42–44`), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` and M-DAILY (daily ATR) as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). **PROPOSED – owner to confirm (§14 item 3):** keep Data2 = 5-minute, because the port reads closed Data2 5-minute bars (`newNativeBar()`, `nativeBar(0, …)`, `HtfClosedBar(2, …)`, `:222–223`, `:288–295`) and `tests/SandboxCompile/Program.cs:319` pins `HtfClosedBar(2,` in `A2_30`. Keep the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard (`:215`), placed after `exitBar()` and the unfilled-entry disarm and before any `HtfClosedBar(2, …)` call. `d2Hosts` is unchanged (§12).
- **Signal stream.** Entropy samples from Data1 RTH bars (`SessionBars`); the 5-minute breakout closes and the 5-minute "back inside" exit from Data2. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). The port gates sampling and entries on `IsRth()` (`:225`, `:233`). A 5-minute Data2 bar counts only when its ET close is strictly after 09:30 and at or before the RTH value end and its ET start is at or after 09:30 (`sessionClock(endTime) − 5 min >= 09:30 ET`, because `HtfClosedBar` returns the end time, `_CustomSignal.Strategy.CS:4037–4040`).
- **Data.** 1m · W-M; trailing 60-session same-time percentile (Cat. A2-30).

## Current code on `main` (checked on `origin/main` @ `e676ead`)
`sandbox/_A2_30_RisingEntropy.Strategy.CS` (class `_A2_30_RisingEntropy`, base `_VolumeProfileFuturesBase`, 322 lines) is a 2026-11-15 sandbox port with later shared fixes (#144 balance rebuild and no-RTH keying; Data2 5-minute reads; the #159 sizer; the flat-by cut-off). It is **not** a full-spec build and does **not** use GX: exits are the host's own `sendExits` (`:226–232`) with host exit orders `A230LX` / `A230SX`, `A230LS` / `A230SS`, `A230LT` / `A230ST` (`:193–198`). Educator review status: **bug** (`batch-00.md`); the recheck marks the balance / holiday keying fixed in #144 and the 5-minute confirmation fixed later (`:220–223`). No file derives from it or names the class outside its own file and the `tests/SandboxCompile/Program.cs` lists (`SizerBatch3`, `:505`; pins `:279`, `:319`, `:907`). Native run (`results/sandbox/slot-results.csv`, `_Test24`, @ES 2023-01-02 to 2024-12-31, PR #152): 5 trades, net 327.5, PF 1.4.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Balance | Prior two RTH sessions' combined range ≤ `BalanceAtrMult` (1.2) × ATR(14, daily); today's price inside that range at 10:30 ET (§14 item 1) | prior two RTH sessions from `Session.priorRthHigh` / `priorRthLow` (`remember()`, `:308–320`); no 1.2 × ATR test; no 10:30 inside test |
| Entropy | Rolling 30-minute H_norm of today's RTH profile, sampled every 5 minutes (§14 item 2) | last 30 minutes of today's RTH bars, sampled on RTH 5-minute boundaries (`:225`, `:257–267`) |
| Slope and alert | H_slope = 15-minute change; alert when H_slope > its 90th percentile over the trailing 60 sessions at the same clock slot, from 10:30 | same (`:271–279`); per-slot history `m_slopes` |
| Entry | Within 60 minutes of the alert, the first 2 consecutive RTH 5-minute closes outside the balance; market, filling at the next 5-minute open (§14 item 4) | same on Data2 closes (`:233–239`, `:251`), through `entryOpen()` |
| Stop | Back inside the range by 0.25 × range, capped at 1.0 × ATR(14, 30m), widened to the cost floor (§14 item 5) | `m_hi − 0.25 × range` (`:244`), no ATR cap, floor from `optionalCostFloor(1)` on the bar (`:245`) |
| Target | 1.0 × balance range from the broken edge; T1 50% at 0.5 × (§14 item 6) | `m_hi + range` (`:250`), single host limit, no T1 |
| Trail / invalidation | Exit on a 5-minute close back inside the balance | host market exit when a 5-minute close is inside (`:224`, `:228`) |
| Exit | Flat-by 15:55 ET | host `mustFlatten() || flatByEarlyCloseDue(-1)` (`:228`) |
| Short side | Mirror, `Side` default `Both` | both sides (`:240`) |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); a balance whose two sessions span a splice is skipped | `rollOn(1)` (`:233`) |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `entryOpen()` (`:210`) |
| PortfolioFamily | `"A2"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 9)
- Keep the file and class name `sandbox/_A2_30_RisingEntropy.Strategy.CS` / `_A2_30_RisingEntropy` and rebuild it in place. No derived class depends on it.
- Move the exits to the embedded GX: add `GxOrderPrefix = "A230"; createGxOrders();` in `Create()` and call `exitBar()`; drop the host exit orders `m_lx`, `m_sx`, `m_lxStp`, `m_sxStp`, `m_lxLmt`, `m_sxLmt` (`:159–160`, `:193–198`) and the local `sendExits`. Drop the port's `FlatBy = new TimeSpan(15, 55, 0);` (`:190`); GX `FlatByHHMM = -1` governs. Drop the unused `m_rest*` fields (`:171`).
- Keep `m_slopes.Clear()` in `StartCalc` (`:205`; pinned `tests/SandboxCompile/Program.cs:279`), `HtfClosedBar(2,` (`:319`) and the no-RTH keying `if (IsNoRthDay(day)) m_hi = m_lo = double.NaN; else remember();` (`:218`; pinned `:907`), or update those checks in the same PR, naming A2-30.

## 3. Engines
- **Balance (strategy-local, from the session stats).** At the first Data1 bar of each Globex date, `remember()` shifts `Session.priorRthHigh` / `priorRthLow` (`_VolumeProfileFuturesBase.Strategy.CS:396`) into the two-session history; a no-RTH Globex date (`IsNoRthDay(day)`, `_VolumeProfileFuturesBase.Strategy.CS:697`) clears the balance instead (`:218`). The balance is `hi = max` and `lo = min` of the prior two RTH sessions, `W = hi − lo`. Record the older session's first RTH value bar as `m_balFirstBar = Bars.FullSymbolData.Current` on that session (the `FullSymbolData` numbering `ResetBars` stores, `_CustomSignal.Strategy.CS:4377`).
- **M-DAILY (daily ATR, ADV20).** `NeedsDaily = true` and **`DailyConfig.dataStream = 3`** (the daily series is Data3, §2), `DailyConfig.atrLength = 14` (Cat. A2-30 "ATR(14, daily)") and `atrRestartOnRoll = false`, set in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()`. `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`, NaN until `atrLength` true ranges) is then the Wilder ATR(14, daily). `ThreeCap` reads ADV20 from the same daily series (`AdvDataStream = 3`).
- **Entropy.** `ProfileStats.enabled = true` (port `:189`). `SessionBars(day, true)` (`_VolumeProfileBase.Strategy.CS:3738`) gives today's RTH Data1 bars; `_ProfileStats.Histogram(win, null, tickSize(), 2, out p, out v)` (`_ProfileStats.Function.CS:437`) builds the dense histogram of the last 30 minutes; `_ProfileStats.Entropy(v, EEntropyRows.DenseRange, win.Count)` (`_ProfileStats.Function.CS:193`) gives `Hnorm`.
- **5-minute closes.** Closed Data2 bars through `HtfClosedBar(2, 0, …)` (`_CustomSignal.Strategy.CS:4037`), detected once per new Data2 bar.
- **30-minute ATR (stop cap).** ATR(14, 30m) from RTH 30-minute bars built from closed Data1 bars (complete bars only), simple mean of the true ranges, as the port's `nativeAtr` does for Data2 (`:296–306`).
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `ResetBars` (`:4518`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION is not used.

## 4. Entry rules (long shown, upside break; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517`).** (0) Day reset and balance (step 1). (1) Entropy sample on a 5-minute boundary (step 3). (2) Set `GxMinutesToNews = minutesToNews()`; if flat, set `GxInvalidate = false` (the host clears it when flat, `_CustomSignal.Strategy.CS:7534–7535`); set `GxInvalidate = true` when the in-trade 5-minute close back inside is pending (§5); run `exitBar()`. (3) Unfilled-entry disarm: a market entry sent on the previous bar that did not fill → `exitDisarm()` when `GxArmed` while flat, logged `unfilled` — **before** any early return (`sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`). (4) `if (!IsExist(2)) { logMissingData("Data2"); return; }`. (5) New closed 5-minute Data2 bar detection (once per Data1 bar). (6) Setup and entry.

1. **Day reset.** On the first Data1 bar of a new Globex date, rebuild the balance (clearing it on a no-RTH date), clear today's H_norm samples, the alert, the outside-close counts, the 10:30 inside flag and the day's attempt flag. `StartCalc` clears the same state, the per-slot slope history (`m_slopes.Clear()`) and the balance history.
2. **Balance filter (§14 item 1).** The day is a balance day only if both prior RTH sessions exist, `W <= BalanceAtrMult × DailyContext.Atr20d` (1.2; ATR NaN → `warmup`), and the balance does not span a roll (some `ResetBars` entry `r` with `m_balFirstBar < r <= Bars.FullSymbolData.Current` → `balance-crosses-roll`). At the 10:30 ET sample, today's price (the close of the Data1 bar ending 10:30) must be strictly inside `(lo, hi)`; otherwise no setup today (`not-inside-1030`, Info once). A failed balance test skips the day (`not-balance`, Info once).
3. **Entropy sample and alert (§14 item 2).** On each RTH 5-minute boundary (Data1 ET close minute divisible by 5, strictly after 09:30), compute H_norm of the last 30 minutes of today's RTH bars (fewer than 10 bars → no sample). Store it by clock slot. H_slope = H_norm(slot) − H_norm(slot − 15 min); no earlier sample → no slope. Compare with the same slot's stored slopes of the previous sessions **before** adding today's slope: with 60 stored slopes, alert when H_slope > the 90th percentile (index `(int)(0.9 × (count − 1))` of the sorted copy, as the port `:278`); fewer than 60 → `warmup` for that slot. Alerts only from 10:30 ET, and only on a balance day with the 10:30 inside test passed. The alert time is the sample time; a new alert while one is active restarts the 60-minute window (**PROPOSED**). Samples are taken flat or not, so the same-slot history is complete (port `:225`).
4. **Breakout (long).** On each new closed RTH 5-minute Data2 bar while an alert is active and the bar's close is within `AlertWindowMinutes` (60) of the alert time, count consecutive closes strictly `> hi`; a close `<= hi` resets the count. When the count reaches 2, the second bar is the signal bar. When the alert window expires, reset the counts.
5. **Entry.** Planned entry = the signal bar's close. Compute the stop and targets (§5), check every gate of step 6, the sizer (q ≥ 1), `stop-beyond-entry`, then `exitPlan` and send market `A230LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(m_q)`; it fills at the next bar's open, the next 5-minute open.
6. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), when `entryOpen()` is false, while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
7. **Attempts.** One attempt per trading day, both sides together. Consumed when the entry is sent, or by a `size-0` / `stop-beyond-entry` / `target-passed` / `side-off` skip at the entry. An `event-blackout`, `news` or `entry-cutoff` skip on the signal bar does **not** consume the day's attempt (as A2-11 Rev 1.1, G11); a later qualifying breakout the same day may still enter.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | `hi − StopInsideFracLong × W` (0.25). If planned entry − that stop > `StopCapAtrLong` (1.0) × ATR(14, 30m), the stop is planned entry − 1.0 × ATR(14, 30m) (the cap). Then widened to `m_floorTicks` ticks from the planned entry when shorter. `A230LS`. If the stop is not at least 1 tick below the planned entry, skip `stop-beyond-entry`. | Cat. A2-30 "back inside the range by 0.25×range, capped at 1.0×ATR(14, 30m)" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every bar as the port does (`:245`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **T1** | `hi + T1RangeFracLong × W` (0.5), only when it is above the planned entry. `GxConfig.T1Unit = ETriggerUnit.Points`, `GxConfig.T1Value = T1 − plannedEntry`, `GxConfig.T1ScalePct = 0.5`. | Cat. A2-30 "T1 50% at 0.5×" |
| **Final target** | `hi + TargetRangeLong × W` (1.0). `GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − plannedEntry`. If the planned entry is already at or above the final target, skip `target-passed` (consumes the attempt). | Cat. A2-30 "1.0× balance range from the broken edge" |
| **Back-inside exit** | On a completed RTH 5-minute Data2 bar while in the trade, if its close is strictly inside `(lo, hi)`, set `GxInvalidate = true` before the next `exitBar()`, which exits at market (`INVALIDATE`). | Cat. A2-30 "Trail on a 5m close back inside" |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Cat. A2-30 "Flat 15:55" |
| **Break-even / trail** | None besides the back-inside exit. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. A2-30 |
| **1-contract case** | `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1` (Prog §7.2). | Prog §7.2 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner`, `GxConfig.T1Unit = ETriggerUnit.Points`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "A230"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: market `A230LE` (`m_le`) / `A230SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `A230LS` / `A230SS`, `A230LT1` / `A230ST1`, `A230LT` / `A230ST`, `A230LX` / `A230SX`, `A230LF` / `A230SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (downside break; mirror)
| Item | Short rule |
|---|---|
| Breakout | 2 consecutive RTH 5-minute closes strictly `< lo` within 60 minutes of the alert. |
| Entry | Market `A230SE` on the second close. |
| Stop | `lo + StopInsideFracShort × W`, capped at planned entry + `StopCapAtrShort` × ATR(14, 30m), cost-floored. `A230SS`. |
| T1 / target | `lo − T1RangeFracShort × W` (50%); `lo − TargetRangeShort × W`. `A230ST1` / `A230ST`. |
| Back-inside exit | 5-minute close strictly inside `(lo, hi)` → `GxInvalidate`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, the daily series on Data3, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5). The stop always exists, so `_PortSize.Propose`'s missing-stop rejection (`_PortMM.Function.CS:817`) does not arise.
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) on the signal bar. A2-30 is in `SizerBatch3` (`tests/SandboxCompile/Program.cs:505`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "A2"; } }`. A2-30 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Samples, breakouts and entries in RTH; entries from 10:30 ET until the entry cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the entry; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** A no-RTH Globex date clears the balance (port `:218`), so the next RTH day has no two-session balance until two RTH sessions have completed (`warmup` / `not-balance`). Early closes move the RTH value end, the flat-by and the entry cut-off; a 5-minute bar cut short by an early close is not counted.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); a balance across a splice is skipped (`balance-crosses-roll`, `ResetBars` test in §4 step 2). The same-slot slope history is not cleared at a roll (entropy is scale-free); logged in `CFG`.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `BalanceAtrMult` | double | 1.2 | × ATR(14, daily) | > 0 | Fixed (Cat. A2-30) | Maximum two-session range for a balance |
| `AlertWindowMinutes` | int | 60 | minutes | > 0 | Fixed (Cat. A2-30) | Breakout window after the alert |
| `StopInsideFracLong` / `StopInsideFracShort` | double | 0.25 | × balance range | > 0 | Fixed (Cat. A2-30) | Stop distance inside the broken edge |
| `StopCapAtrLong` / `StopCapAtrShort` | double | 1.0 | × ATR(14, 30m) | > 0 | Fixed (Cat. A2-30) | Maximum stop distance from the planned entry |
| `T1RangeFracLong` / `T1RangeFracShort` | double | 0.5 | × balance range | > 0 | Fixed (Cat. A2-30) | T1 distance from the broken edge |
| `TargetRangeLong` / `TargetRangeShort` | double | 1.0 | × balance range | > 0 | Fixed (Cat. A2-30) | Final target distance from the broken edge |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

`T1ScalePct` 0.5 is a GX constant, not an input. The 90th percentile, the 60-session history, the 30-minute entropy window and the 15-minute slope lag are constants (Cat. A2-30).

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
```

The control runs (plain breakout without the alert; volume-surge alert of the same frequency) are offline controls, not inputs (§14 item 8).

### 8.2 Long / Short input pairs
Every numeric input that shapes a stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `BalanceAtrMult`, `AlertWindowMinutes` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `A2-30`. Per-line `File.AppendAllText` through the base trace.
- `A2-30 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `BalanceAtrMult`, `Side`.
- `A2-30 BALANCE day() lo() hi() W() atr14d() balance(yes/no)` once per trading day when a new RTH session shifts the balance (port `:317–319`).
- `A2-30 ALERT time() slot() h() slope() p90()` on each alert (Journal, on change).
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `not-balance`, `not-inside-1030`, `balance-crosses-roll`, `stop-beyond-entry`, `target-passed`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `position-open`, `unfilled`, `entry-cutoff`.
- `A2-30 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`). Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()` (`:205`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen. Performance read only after the A2-33 gate (Cat. A2-30).
- **Test (Cat. A2-30).** The same breakout without the entropy alert, and with a volume-surge alert of the same frequency (the 30-minute window volume above its same-slot 90th percentile, threshold tuned offline to match the alert count). **Kill:** no lift over both controls. Report longs and shorts separately (K-DR). A2 generic kill also applies (Cat. §2.3). Report the correlation of the alert with PS-25 (KD-01) conditions (Cat. A2-30 overlap note).
- **Off-MC tests** (new `tests/A230Tests`, PS-25 / PS-07 layout): pure `internal static class _A230Rules` outside `#if !A230_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: two-session balance; balance exactly 1.2 × ATR accepted; ATR NaN → warmup; 10:30 close equal to an edge → not inside; no-RTH date clears the balance; 30-minute window histogram and H_norm; slope against the sample 15 minutes earlier; same-slot percentile uses only earlier sessions; slope equal to p90 → no alert; alert before 10:30 ignored; two consecutive 5-minute closes above hi; non-consecutive reset; close equal to hi resets; alert window expiry; 5-minute bar spanning 09:30 not counted; stop 0.25 × range and ATR cap; floor widening; T1 and final target from the broken edge; entry already above the final target → skip; 5-minute close back inside sets `GxInvalidate`; balance across a roll via `ResetBars`; event-blackout / news / cut-off skip keeps the day's attempt; unfilled market entry disarms GX; day reset and `StartCalc` reset; short mirror. Source checks in `tests/SandboxCompile/Program.cs`: `PortfolioFamily`, no-cost-row Warning once, order names, `HtfClosedBar(2,`, `m_slopes.Clear()` in `StartCalc`, no-RTH keying.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. A2-30 kill (no lift over both controls) and the A2 generic kill. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_A2_30_RisingEntropy.Strategy.CS` in place (§14 item 9); keep `[IOGMode(IOGMode.Disabled)]`; move exits to GX (`GxOrderPrefix = "A230"; createGxOrders();`, `exitBar()`); drop the host exit orders, `sendExits`, the unused `m_rest*` fields and `FlatBy = new TimeSpan(15, 55, 0);` (`:190`). Never add the file to `PLStudies.csproj`.
- [ ] `NeedsDaily = true`, `DailyConfig.dataStream = 3`, `atrLength = 14`, `atrRestartOnRoll = false` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; `ProfileStats.enabled = true`; keep Data2 = 5-minute and the `IsExist(2)` guard after `exitBar()` and the unfilled-entry disarm; header §8 Data lines: "Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (daily ATR14 and ADV20, AdvDataStream).", replacing "Further series: Not applicable" (`:45`); RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`; keep `m_slopes.Clear()` and the no-RTH keying in `StartCalc` / day change.
- [ ] Balance filter, entropy samples, same-slot alert, breakout, market entry, stop with ATR cap, T1 / final target, back-inside `GxInvalidate`, short mirror (§3–§5a).
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner`, `T1Unit` / `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxInvalidate = false` when flat.
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"A2"`; roll gate `IsRollWindow(day) || rollOn(1)`; `balance-crosses-roll` via `ResetBars`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Keep `NoEntryMinutesBeforeFlat` (input, constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. A2-30 is already an own-entry study, so `cutHosts` / `cutOwn` are unchanged.
- [ ] `SandboxCompile` counts on `main` @ `e676ead` (counting run, 6073 checks passed): `:203` gate hosts found 78 (`>= 78`), `:233` gate hosts wired 85 (`>= 85`), `:256` resting-book `books` 32 (`>= 32`), `:384` `cutHosts` / `cutOwn` 72 / 42 (`>= 70` / `>= 35`), `:448` `sandboxBook` windows 80 (`>= 80`), `:985–986` `flatBy` / `gx` == 138, `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85 (`>= 85`), `cutHosts` 72 (`>= 72`), `d2Hosts` 103 (`>= 100`). Recompute at PR time. **A2-30 effect:** the port has no `hostGate` / `entryCutoff()` and no `sandboxBook()`, so `:203`, `:233`, `:256`, `:384`, `:448` and `:1321` `gateHosts` / `cutHosts` are unchanged. The `logMissingData("Data2")` guard stays, so `d2Hosts` is unchanged. **`flatBy` / `gx`:** the port has no `ESessionExit.FlatBy` literal (host exits); the rebuild adds `GxConfig.SessionExit = ESessionExit.FlatBy;`, so `flatBy` / `gx` rise from 138 to **139**, and the equality thresholds at `:985–986` must be raised to 139 in the same PR, naming A2-30. `holds` unchanged (intraday). **Exactly at their floors on `e676ead`:** `:203` (78), `:233` (85), `:256` (32), `:448` (80), `:1321` `gateHosts` (85) and `cutHosts` (72). The Batch 6 rebuild still to land (PS-20) and the Batch 10–11 rebuilds will shift these counts, so recompute on the `main` of the day.
- [ ] Add a dedicated A2-30 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, `DailyConfig.dataStream = 3`, `HtfClosedBar(2,`, unfilled-entry disarm before the `IsExist(2)` guard, `GxInvalidate` cleared when flat, `ensureFloor` once, no host exit orders, event calendar enabled, RTH test not `IsRth()`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: prior two RTH sessions' combined range ≤ 1.2 × ATR(14, daily), price inside at 10:30. Alert: 15-minute change of the rolling 30-minute H_norm above its same-slot 90th percentile (60 sessions), from 10:30. Entry: within 60 minutes, 2 consecutive 5-minute closes outside the balance; market at the next 5-minute open. Stop: 0.25 × range back inside, capped at 1.0 × ATR(14, 30m), ≥ floor. T1 50% at 0.5 × range; target 1.0 × range from the broken edge. Exit on a 5-minute close back inside. Flat 15:55 ET. Short mirror.

## 14. Open decisions (Ettienne to confirm)

**9 open questions.** Each carries a recommended default; none is locked yet.
1. **Balance — PROPOSED – owner to confirm: prior two RTH sessions' combined range ≤ 1.2 × ATR(14, daily), and the 10:30 ET close strictly inside the range.** Alternative: the port's two-session range without the ATR and 10:30 tests. (§4 step 2.)
2. **Entropy alert — PROPOSED – owner to confirm: rolling 30-minute H_norm of today's RTH profile sampled every 5 minutes; H_slope = change from the sample 15 minutes earlier; alert when H_slope > its 90th percentile over the trailing 60 sessions at the same clock slot, from 10:30; a new alert restarts the 60-minute window.** (§4 step 3.)
3. **Data2 — PROPOSED – owner to confirm: keep Data2 = 5-minute (read by the port; pinned by `SandboxCompile` `:319`), daily series on Data3, `AdvDataStream = 3`.** Alternative: build 5-minute bars from Data1 and drop Data2. (§2.)
4. **Entry — PROPOSED – owner to confirm: within 60 minutes of the alert, the first 2 consecutive RTH 5-minute closes strictly outside the balance; market, filling at the next 5-minute open.** (§4 steps 4–5.)
5. **Stop — PROPOSED – owner to confirm: 0.25 × range back inside the broken edge, capped so the stop is no farther than 1.0 × ATR(14, 30m) from the planned entry, then widened to the cost floor.** Alternative: cap measured from the broken edge. (§5.)
6. **Targets and back-inside exit — PROPOSED – owner to confirm: T1 50% at 0.5 × range and final target 1.0 × range from the broken edge (`ScaleOutThenRunner`); exit on a 5-minute close back inside through `GxInvalidate`; flat 15:55.** Alternative: single target, no T1. (§5.)
7. **Short side — PROPOSED – owner to confirm: mechanical mirror below the balance low, `Side` default `Both`.** (§5a.)
8. **Controls — PROPOSED – owner to confirm: the plain breakout without the alert and the volume-surge alert of the same frequency run offline with the same rules.** (§10.)
9. **File — PROPOSED – owner to confirm: rebuild in place**, keeping `sandbox/_A2_30_RisingEntropy.Strategy.CS` and the class name, moving the exits from the host's `sendExits` to GX. (Current code.)

## 15. Sources
Cat. A2-30, §2.3; `specs/strategies/00-programme-overview.md` rev 1.57 §3–§8, §7.2, §7.6a, §7.9; `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md`; `specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md`; `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-30); `/workspace/educator-notes/sandbox-studies/recheck-vs-stack.md`; `results/sandbox/slot-results.csv`; the *Strategy-planning phase* Page queue row 36; code on `origin/main` @ `e676ead`: `_ProfileStats.Function.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_A2_30_RisingEntropy.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Prior 2 RTH sessions' range ≤ 1.2 × ATR(14, daily); inside at 10:30 | §4 step 2; §14 item 1 |
| Rolling 30-minute H_norm, 15-minute slope, same-slot 90th percentile | §4 step 3; §14 item 2 |
| Within 60 minutes, 2 consecutive 5m closes outside; next 5m open | §4 steps 4–5; §14 item 4 |
| Stop 0.25 × range inside, capped at 1.0 × ATR(14, 30m) | §5; §14 item 5 |
| T1 50% at 0.5 ×; target 1.0 × range; 5m close back inside; flat 15:55 | §5; §14 item 6 |
| Controls: no alert; volume-surge alert; kill | §10; §11; §14 item 8 |
| `SandboxCompile` counts | §12 |
