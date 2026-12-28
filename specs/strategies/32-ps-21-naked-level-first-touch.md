# PS-21 · Naked POC / naked VAH–VAL first touch, with a confirming trigger — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `DeltaAtrLong` / `DeltaAtrShort` (0.10) are ATR5 multiples and `TargetRLong` / `TargetRShort` (1.0) are R multiples, not percentages.

**Rev 1.3 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.3 locks the Batch 10 scope (SW-05, VW-06, PS-21, build-order rows 30–32) and all nine PS-21 §14 recommended defaults with Ettienne's approval of 2026-12-27 ("271 looks good, can I merge it?"): every §14 item is marked **Locked (Ettienne, 2026-12-27)**, and the body's former PROPOSED markers for those items now read locked; **0 open questions remain.** No rule changes from Rev 1.2. The overview citation is rev 1.53. Docs only.

**Rev 1.2 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.2 folds in Coder's Rev 1.1 re-check of Draft PR #271 (`2138e9f`): blocker B2 and optional notes R1 and R2, checked against the live code on `cursor/batch10-specs` @ `2138e9f` (base `origin/main` @ `734dac8`). **B2:** an Own RTH profile is completed only when the next Globex day starts: `stepOwnEngine` calls `completeOwnProfile()` when `isNewProfileWindow` is true (`_VolumeProfileBase.Strategy.CS:877`), and on the futures base with `OwnProfileWindow = Rth` that is when `GlobexDate` changes (`_VolumeProfileFuturesBase.Strategy.CS:493–498`), about 18:01 ET, while only RTH value bars are folded in (`:520–524`). The profile therefore appears in `OwnCompletedProfiles` about two hours after its last bar (`e.endBar`, 16:00 ET), and the bars from 16:00 to 18:00 ET (longer on early-close days) would never be tested. §3 now keeps a strategy-local buffer of every closed Data1 bar since the last registration and replays the buffered bars with `barNo > e.endBar` against the new profile's three levels at registration. **R1:** the traded-through test allows a floating-point tolerance, `Bars.Low[0] − eps <= price && price <= Bars.High[0] + eps`, with `eps = tick × 1e-6`, so an exact touch on CL / GC (0.01 / 0.1 ticks, prices built as `k × tick` in `_ProfileMath.ToDense`, `:46`) is never missed. **R2:** the tracked level list, naked flags, used-level keys and the post-RTH bar buffer are cleared in `StartCalc` (and in `resetRun` if the rebuild has one). The 9 §14 items stay open with their recommended defaults. Docs only.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.1 folds in Coder's technical review of Draft PR #271 (`4fe1420`; PS-21: blocker B1, gaps G1, G2, G9 and G10, nit N5), checked against the live code on `cursor/batch10-specs` @ `4fe1420` (base `origin/main` @ `734dac8`). **B1:** `IsLevelNaked(e, level, barNo − 1)` is replaced everywhere by **host-side incremental naked tracking** of the Own RTH profile levels: `IsLevelNaked` reads history through `barPrice`, which returns `0` beyond `ExecInfo.MaxBarsBack` (`_VolumeProfileBase.Strategy.CS:3213`) and the loop skips those bars (`:1188`), so a level traded more than `MaxBarsBack` bars ago still reads as naked, and it rescans from the profile end on every call; `stampNakedPocs` (`:2033`) only tracks MultiCharts extras (`nakedTracked` is never set on Own profiles, `:944`). No shared-engine PR is needed. **G10a:** a touch while in a position or while another touch is pending marks that level used. **G10b:** tracked, naked and used levels are keyed by `(sessionKey, levelKind)`, never by raw price. **G10c:** §10 writes out the K-FL distance-matched fake-level method. **G9:** the ATR5 halt / missing-bar guard is written as a new PS-21 rule, not attributed to PS-19's `atr5()`. **G1 / N5:** the `SandboxCompile` citations are corrected to `:384`, `:448` and `:1320`. **G2:** §12 lists every assertion exactly at its floor on `734dac8`. **G3:** PS-21 raises `flatBy` / `gx` by 1 (`:985–986`). The 9 §14 items stay open with their recommended defaults (item 1 updated). Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 10 spec for PS-21 (build-order row 32 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after VW-06), written for Coder's technical review and Ettienne's §14 decisions. The Batch 10 scope (SW-05, VW-06, PS-21, rows 30–32) follows Ettienne's "Yes" of 2026-12-27 to drafting the Batch 10 strategy specs; it was not yet confirmed as a scope at Rev 1.0; Ettienne approved the Batch 10 scope and specs on 2026-12-27 ("271 looks good, can I merge it?"). Checked against `origin/main` @ `734dac8` (after PR #269 merged the locked Batch 9 Rev 1.2 specs and PR #270 merged the TS-06 rebuild): `specs/trading-idea-catalogue.md` (PS-21; §2.1 units, δ), `specs/strategies/00-programme-overview.md` rev 1.49, `specs/strategies/28-ps-16-lvn-slow-approach-bounce.md` (market entry after a 5-minute rejection, ATR5 loop), `specs/strategies/29-ps-03-confirmed-failed-break-rotation.md` (`profileCrossesRoll` for Own profiles), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-21 port review), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_21_NakedLevelReaction.Strategy.CS`, `sandbox/_PS_16_LVNSlowApproach.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–9 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; closed-bar HTF ATR loops returning `NaN` in warm-up, with the halt / missing-bar guard; the intra-bar order day reset → `exitBar()` → `!IsExist(2)` guard → new-bar detection → setup; multi-bar state reset at the day change; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; `profileCrossesRoll(e)` for roll exclusion of Own profiles; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). PS-21 enters at market, so no HTF pivot stop entry and no `trigger-passed` guard apply. Rules the sources did not settle were marked **PROPOSED** and listed in §14; the locking revision marks them locked by Ettienne's approval of 2026-12-27. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Keller says nPOCs are ranked *targets* only. This entry tests whether *reaction* at the first touch (not the fill) has value when combined with a trigger (Cat. PS-21, "Why it might work").
- **Source.** Keller B1 card 3.4 (nPOCs as ranked targets only); Dale OF #5 (unfinished business); base `IsNakedVah/Val` (Cat. PS-21).
- **Evidence.** **B (0).** K4 nPOC filled 85.9%, but in ES at the same rate as distance-matched controls (EV LABS); Perfiltrade magnets = controls. Lit: Indep (null) (Cat. PS-21).
- **Catalogue role.** Kept as a *control* for EX-02 (Cat. PS-21 "Kill").
- **Question this host answers:** does a first touch ± δ of the nearest naked POC / VAH / VAL ≤ 20 sessions old, confirmed by a 5-minute rejection close, beat distance-matched fake levels? **Kill:** expected; kept as a control for EX-02.
- **Frequency (est.):** 6–12 per month (Cat. PS-21). **Fails when:** null as reported (Cat. PS-21).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, GC, CL; 5m (Cat. PS-21). ES first; NQ, GC and CL as replication. MiniPC dxFeed has no 2024 1-minute `@CL` or `@GC` history (0 bars, checked 2026-12-06).
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute**, dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port header (`:149`) requires the MultiCharts Volume Profile ON (session profiles) because it reads `RecentCompletedProfiles(1, …)` (`:256`). The rebuild reads completed **Own RTH** profiles (`OwnCompletedProfiles`), so MC's Volume Profile is not needed (locked, §14 item 1). The port sets `HtfStreams = new[] { 2 }` (`:213`), which throws at startup when Data2 is missing; the rebuild omits it and keeps `if (!IsExist(2)) { logMissingData("Data2"); return; }` after `exitBar()` (the port checks it before `exitBar()`, `:228`, and has no `exitBar()`).
- **Signal stream.** Touches are detected on Data1 bars; the rejection is the first closed Data2 5-minute bar at or after the touch. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time.
- **RTH bars (Batch 6 B1 lesson).** Touch detection uses Data1 bars with ET close strictly after 09:30 and at or before the RTH value end, never `IsRth()`.
- **Data.** 1m · W-M; naked levels ≤ 20 sessions, multi-day levels reset at rolls (Cat. PS-21 "Data").

## Current code on `main` (checked on `origin/main` @ `734dac8`)
`sandbox/_PS_21_NakedLevelReaction.Strategy.CS` (class `_PS_21_NakedLevelReaction`, base `_VolumeProfileFuturesBase`, 316 lines) is a worked-example port with later shared fixes (Coder 2026-11-22 flat-by entry cut-off and `NoEntryMinutesBeforeFlat`; the #159 sizer). It is **not** a full-spec build and does **not** use GX: it sends its own stop, limit and market exits (`:200–205`, `:237–245`). Educator review status: **minor gaps** ("Close naked-POC first-touch port; 4-tick stop buffer is an example assumption", `batch-02.md`). No file derives from it or names the class outside its own file and the `tests/SandboxCompile/Program.cs` batch lists. No slot result for it was found in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Levels | Naked POC (or VAH / VAL) of the last `MaxAgeSessions` (20; sweep {5, 20}) completed Own RTH profiles, skipping `isPartial` and `profileCrossesRoll(e)` (§14 items 1, 7) | `RecentCompletedProfiles(1, Cfg.maxAgeSessions, barNo − 1)` (MC session profiles, `:256`); skips `e.crossesRoll \|\| e.startBar <= m_lastRollBar` (`:258`) |
| Naked test | Host-side incremental naked tracking of each Own RTH profile's POC, VAH and VAL, updated on every closed Data1 bar; `IsLevelNaked` is not used (§3, Rev 1.1 B1) | `e.IsNakedPoc(barNo − 1)`, `IsNakedVah`, `IsNakedVal` (`:260–261`) |
| Nearest | Nearest naked level to the previous Data1 close, side from the approach | same (`:262–268`) |
| Touch | First touch within δ = max(2 ticks, 0.10 × ATR5) (§14 item 3) | ± `touchTicks` 1 (`:271`) |
| Rejection | First closed 5m bar at or after the touch closes back on the approach side (strict) | same (`:282`) |
| Entry | Market next bar `PS21LE` / `PS21SE` through GX | market next bar, own exits (`:303`) |
| Stop | Level ∓ `StopBufferTicks` (1) × tick, widened to the cost floor (§14 item 4) | level ∓ 4 ticks, floored (`:290–292`) |
| Target | `TargetR` × R (1.0) from the planned entry | 1R (`:300`) |
| Window | Touches on bars with ET close in [09:45, entry cut-off] (§14 item 5) | 09:30–15:30 ET (`:167`, `:252`) |
| Level use | A touched level is used up for good, confirmed or not (§14 item 6); touches while in a position or while a touch is pending also use the level up (Rev 1.1, G10a); keyed by `(sessionKey, levelKind)` (G10b) | same (`:273`, `:279`); `m_used` is a `HashSet<double>` keyed by raw price (`:176`) |
| Session flatten | 15:55 ET (GX `FlatBy`) | own `flatAt` exits (`:240`, `:308–314`) |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 9)
- Keep the file and class name `sandbox/_PS_21_NakedLevelReaction.Strategy.CS` / `_PS_21_NakedLevelReaction` and rebuild it in place. No derived class depends on it.
- Replace the `Ps21Config` class with native `[Input]`s; move exits to embedded GX (`createGxOrders`, `exitPlan`, `exitBar()`); drop the host exit orders `m_lx`, `m_sx`, `m_lxStp`, `m_sxStp`, `m_lxLmt`, `m_sxLmt` and `HtfStreams = { 2 }`. The port already uses `entryOpen()`.

## 3. Engines
- **F-NPOC / F-PROF (Own RTH profiles).** `List<VpExtra> OwnCompletedProfiles(int count)` (`_VolumeProfileBase.Strategy.CS:984–989`) returns completed Own profiles, newest first; with `OwnProfileWindow = Rth` they are RTH sessions. `DevelopingSource` and `OwnProfileWindow` are `[Input]`s, so `Create()` sets `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` and `StartCalc` re-applies both **before** `base.StartCalc()`. Skip profiles with `isPartial` (`_VolumeProfileBase.Strategy.CS:145`).
- **Naked test (Rev 1.1, B1): host-side incremental naked tracking.** The rebuild does **not** call `IsLevelNaked(VpExtra e, double level, int asOfBar)` (`_VolumeProfileBase.Strategy.CS:1175–1192`), `IsNakedVah` / `IsNakedVal` (`:1194–1195`) or `IsNakedPoc`. Why: `IsLevelNaked` walks the stream's bars after `e.endBar` through `barPrice` (`:1185–1189`), and `barPrice` returns `0` for any bar older than `ExecInfo.MaxBarsBack` (`:3213`), which the loop skips (`:1188`). On 1-minute data a level from a profile 20 sessions old (about 27,600 bars) that was traded more than `MaxBarsBack` bars ago therefore still reads as naked; the sweep allows 60 sessions. Each call also rescans from the profile end, O(N) per level per bar. `stampNakedPocs` (`:2033`, cursor at `:2099–2116`) only tracks MultiCharts extras: `nakedTracked` is never set on Own profiles (`buildOwnExtra`, `:944`), so `IsNakedPoc` (`:181`) is always false for them. The shared engines are not changed.
- **Registration.** The strategy keeps its own list of tracked levels. On each closed Data1 bar it reads `OwnCompletedProfiles` and, for each completed Own RTH profile it has not registered yet (newest first, skipping `isPartial`), records `sessionKey` = `e.endBar`, the 1-based Status Bar # of the profile's last bar (`_VolumeProfileBase.Strategy.CS:133`), which is stored on the profile and unique per completed Own RTH session (one profile per RTH session), so no old bar time has to be read back, and registers its three levels `(sessionKey, Poc, e.poc)`, `(sessionKey, Vah, e.vah)` and `(sessionKey, Val, e.val)`, each starting as naked and unused. Levels with price <= 0 are not registered. A bar counts for a level only when it is after the profile's completion bar (`barNo > e.endBar`), so the completion bar itself is never tested.
- **Late registration and the post-RTH buffer (Rev 1.2, B2).** A completed Own RTH profile does not appear in `OwnCompletedProfiles` at 16:00 ET. `stepOwnEngine` completes the open profile only when the next window starts (`if (isNew && m_own.bars > 0) completeOwnProfile();`, `_VolumeProfileBase.Strategy.CS:877`), and on `_VolumeProfileFuturesBase` with `OwnProfileWindow = Rth` a new window starts when `GlobexDate` changes (`:493–498`), i.e. on the first bar after 18:00 ET (about 18:01 ET); only RTH value bars are folded into the profile (`includeBarInProfile`, `:520–524`). So between `e.endBar` (the 16:00 ET bar) and registration, the post-RTH bars, the 17:00–18:00 halt and the first evening bars pass without the profile being tracked. To cover them, the strategy keeps a small buffer of `(barNo, High, Low)` for every closed Data1 bar since the last registration (a ring of at most 400 bars, enough for the post-RTH period of a normal day and of an early-close day). When a newly completed profile is registered, immediately replay every buffered bar with `barNo > e.endBar` against its three levels with the same traded-through test as the update below, then drop from the buffer every bar with `barNo <= ` the latest registered `e.endBar` (the buffer may be cleared at the rollover once replayed). If the buffer ever overflows, the oldest bars are lost; 400 bars is above the longest normal gap between `e.endBar` and the 18:00 ET rollover. No shared-engine change is needed. Entries older than `MaxAgeSessions` RTH sessions (counted in completed Own RTH sessions, at most 60 by the input range) are pruned, together with their used keys.
- **Update.** On every closed Data1 bar, after registration, scan the tracked naked levels (at most 3 × `MaxAgeSessions` entries, O(K) per bar, no history reads and no `MaxBarsBack` dependency) and mark a level no longer naked when this bar traded its price: `Bars.Low[0] − eps <= price && price <= Bars.High[0] + eps`, with `eps = tick × 1e-6` (exact inclusion with a floating-point tolerance, Rev 1.2 R1; profile prices are `k × tick` from `_ProfileMath.ToDense`, `:46`, and can differ from a bar price by rounding on CL / GC). The replayed buffered bars (B2) use the same test. This runs on **every** closed Data1 bar, overnight bars included, **including bars while a position is open or while a touch is pending**.
- **Reset (Rev 1.2, R2).** `StartCalc` clears the tracked level list (with its naked flags), the used-level keys and the post-RTH bar buffer, and resets the last-registered marker, so a recalculation starts clean, as the port clears `m_used` in `StartCalc` (`:216`). If the rebuild adds a `resetRun`, it clears the same state.
- **Keys (G10b).** Every tracked, naked and used level is identified by `(sessionKey, levelKind)` with `levelKind` ∈ {Poc, Vah, Val}, never by the raw `double` price, so two profiles that share the same POC, VAH or VAL price never collide (the port's `HashSet<double> m_used`, `:176`, does).
- **Roll check (engine quirk).** Own completed profiles never assign `crossesRoll` (only `Composite()` and `NakedPocs()` stamp it, `_VolumeProfileBase.Strategy.CS:1302`, `:1658`), so the rebuild calls the protected `profileCrossesRoll(e)` (`_VolumeProfileFuturesBase.Strategy.CS:619–626`) directly, which is true when a roll or late-splice bar falls after the profile's first bar and at or before the calc bar. Skip such profiles (`e.crossesRoll || profileCrossesRoll(e)`).
- **ATR5 (closed bars).** The same closed-bar loop as PS-19's `atr5()` over `HtfClosedBar(2, k)` / `(2, k + 1)` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:558–572`): simple mean of 14 closed 5-minute true ranges, `NaN` in warm-up. **Halt / missing-bar guard (new PS-21 rule, Rev 1.1 G9):** a true range whose bar `k` and bar `k + 1` are not exactly 5 minutes apart uses high − low of bar `k`. PS-19's `atr5()` does not contain this guard; it is added here.
- **M-MTF.** `HtfClosedBar(2, 0, …)` (`_CustomSignal.Strategy.CS:4037`); new 5-minute bar detected by a change of `t`.
- **M-EVENT**: calendar enabled in `Create()` as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()`, `ensureFloor()`, `barMinutes(int ds)` copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:783,767,798`.
- **M-DAILY.** Not used; Data3 serves `ThreeCap`. **M-INSTR** for the cost floor. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. `TrackNakedPoc` is not required by the rebuild.

## 4. Entry rules (long shown, level approached from above; the short side is in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order.** (0) Day reset (step 1). (1) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (2) Unfilled market-entry check (`exitDisarm()` when `GxArmed` while flat, as `sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`). (3) `if (!IsExist(2)) { logMissingData("Data2"); return; }`. (4) Append this closed Data1 bar `(barNo, High, Low)` to the post-RTH buffer; register newly completed Own RTH profiles and replay the buffered bars with `barNo > e.endBar` against their levels (Rev 1.2, B2); prune old profiles and the buffer; then run the naked update and the passive touch-use check of step 3a on this closed Data1 bar (every bar, in a position or not). (5) Detect a new closed 5-minute Data2 bar. (6) Pending-touch rejection check, then touch detection.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), clear any pending touch. Used levels persist across days (first touch ever) but are dropped when their profile is excluded by the roll check or pruned by age.
2. **Window.** Touches are detected only on Data1 bars with ET close time **at or after 09:45** (`TouchStartHHMM`) and before the entry cut-off (`entryOpen()` true) (§14 item 5).
3. **Nearest naked level.** While no touch is pending and flat: collect candidate levels from the tracked list (§3) whose profile is among the newest `MaxAgeSessions` completed non-partial Own RTH profiles and is not excluded by the roll check (`e.crossesRoll || profileCrossesRoll(e)`), that are still naked after this bar's naked update, and that are not used: `LevelSet = Poc` → the `Poc` level; `LevelSet = ValueEdges` → the `Vah` and `Val` levels. Side: `Bars.Close[1] > lv` → long (support); `Bars.Close[1] < lv` → short (resistance); equal → skip that level. Choose the candidate nearest to `Bars.Close[1]`; ties go to the newer profile, then Poc before Vah before Val.
3a. **Passive touch use (Rev 1.1, G10a).** On every closed Data1 bar inside the touch window (step 2) on which no new touch can be opened, that is, while a position is open, while a market entry is pending, or while another touch is pending, test every candidate level of step 3 (still naked, not used, in age, not roll-excluded, in the `LevelSet`) with the step 4 touch rule, using the approach side from `Bars.Close[1]` and δ from ATR5. Each level whose touch rule holds is marked used for good (`touch-while-busy`, Verbose), so a later approach is never treated as its first touch. If ATR5 is `NaN`, no passive use is marked. Bars outside the touch window (overnight, 09:30–09:45, after the cut-off) do not use levels up by proximity; a level actually traded there stops being naked through the naked update.
4. **Touch.** Long: `Bars.Low[0] <= lv + δ`, δ = max(`DeltaMinTicksLong` × tick, `DeltaAtrLong` × ATR5) = max(2 ticks, 0.10 × ATR5) (Cat. §2.1). If ATR5 is `NaN`, skip `warmup` (the level is not used up). Mark the level used at the touch (by `(sessionKey, levelKind)`), record `touchTime = Bars.Time[0]`.
5. **Rejection.** On the first closed 5-minute Data2 bar whose time is ≥ `touchTime` (including the 5-minute bar that the touch bar closes), long: rejection when `c5 > lv` (strict). Otherwise the touch is discarded (`no-rejection`, Info) and the level stays used. A rejection after the entry cut-off is discarded (`entry-cutoff`).
6. **Entry.** Planned entry = `Bars.Close[0]` on the rejection bar. Compute stop and target (§5), check gates (step 7), the sizer (q ≥ 1) and `stop-beyond-entry`, then `exitPlan` and send market `PS21LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(m_q)`.
7. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), when `entryOpen()` is false, or when `Side` blocks the side (`side-off`).
8. **Attempts.** No daily cap: each level trades at most once (its first touch); several levels may trade on one day, one position at a time (**Locked (Ettienne, 2026-12-27)**, §14 item 6).
9. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `lv − StopBufferTicksLong × tick` (1), widened to `m_floorTicks` ticks from the planned entry when shorter. `PS21LS`. If not at least 1 tick below the planned entry, skip `stop-beyond-entry`. **Locked (Ettienne, 2026-12-27)** (§14 item 4). | Cat. PS-21 "level + floor" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `PS21LT` at planned entry + `TargetRLong` × R, R = planned entry − widened stop. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = TargetRLong × R`. | Cat. PS-21 "1 R" |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Cat. PS-21 |
| **Time stop** | None beyond the session flatten. `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`. | Cat. PS-21 |
| **Session flatten** | 15:55 ET (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`, early-close aware). | Prog §7.6 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS21"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. `exitPlan` on the signal bar with planned entry = `Bars.Close[0]`. | Prog §7.1 |
| **Orders** | Entry: market `PS21LE` (`m_le`) / `PS21SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7572`): `PS21LS` / `PS21SS`, `PS21LT1` / `PS21ST1` (unused), `PS21LT` / `PS21ST`, `PS21LX` / `PS21SX`, `PS21LF` / `PS21SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (level approached from below)
| Item | Short rule |
|---|---|
| Side | `Bars.Close[1] < lv` → short (resistance). |
| Touch | `Bars.High[0] >= lv − δ`, δ from `DeltaMinTicksShort` / `DeltaAtrShort`. |
| Rejection | First closed 5m bar at or after the touch with `c5 < lv`. |
| Entry | Market `PS21SE` (`m_se`). |
| Stop | `lv + StopBufferTicksShort × tick`, cost-floored. `PS21SS`. |
| Target | Planned entry − `TargetRShort` × R. `PS21ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; research chart `AdvDataStream = 3`). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50.
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-21 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Touches from 09:45 ET (Prog §7.6a block kept) until the entry cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), entries through `(entryOpen() ? m_x : null)?.Send(`.
- **Flatten.** 15:55 ET; early closes from `_CmeHolidays`.
- **News.** Tier-1 `EventBlackout` −2/+10 min; `NewsExitMinutes` (default 0 = off) through `newsWindow()`.
- **Holidays.** A no-RTH day completes no Own RTH profile; existing naked levels remain.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day; profiles excluded by `profileCrossesRoll(e)` give no level (multi-day levels reset at rolls).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `LevelSet` | enum `EPs21LevelSet { Poc, ValueEdges }` | Poc | — | Poc, ValueEdges | Sweep axis (Cat. PS-21) | Naked POC, or naked VAH / VAL |
| `MaxAgeSessions` | int | 20 | sessions | 1–60; sweep {5, 20} | Sweep axis (Cat. PS-21) | Oldest profile whose levels count |
| `TouchStartHHMM` | int | 0945 | ET HHMM | 0930–1530; invalid HHMM throws `ArgumentException` | Fixed | First ET close time for touch detection |
| `DeltaAtrLong` / `DeltaAtrShort` | double | 0.10 | × ATR5 | ≥ 0 | Fixed (Cat. §2.1) | Touch δ, ATR part |
| `DeltaMinTicksLong` / `DeltaMinTicksShort` | int | 2 | ticks | ≥ 0 | Fixed (Cat. §2.1) | Touch δ, minimum |
| `StopBufferTicksLong` / `StopBufferTicksShort` | int | 1 | ticks | ≥ 0 | Fixed | Stop beyond the level |
| `TargetRLong` / `TargetRShort` | double | 1.0 | × R | > 0 | Fixed (Cat. PS-21) | Target distance |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }              // default Both
public enum EPs21LevelSet { Poc, ValueEdges }                // default Poc
```

Registered sweep = `MaxAgeSessions` ∈ {5, 20} × `LevelSet` ∈ {Poc, ValueEdges} → 4 cells (Cat. PS-21), per side.

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults. `Side`, `LevelSet`, `MaxAgeSessions`, `TouchStartHHMM` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `PS-21`. Per-line `File.AppendAllText` through the base trace.
- `PS-21 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `LevelSet`, `MaxAgeSessions`, `Side`.
- `PS-21 TOUCH time() level() side() age() delta() atr5()` at each touch; `PS-21 SIGNAL side() time() entry() stop() target()` and `journalArm` / `logSignal("PS-21", …)` for every entry, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-level`, `no-rejection`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `unfilled`, `entry-cutoff`.
- `PS-21 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** ET `HH:mm`, invariant.
- Journal-level lines guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-21).** **K-FL with distance matching is mandatory.** Kill: expected; kept as a control for EX-02.
- **K-FL distance-matched fake levels (Rev 1.1, G10c).** Catalogue §2.3 defines K-FL as fake levels shifted ±0.5, 1, 2 ATR5. For PS-21 the fake levels are matched to the real ones by distance from price:
  1. **Real arm.** Run the spec as written and record, for each touch that opens a pending touch, the touched level `lv`, its key, the approach side and the signed distance `d = lv − Bars.Close[1]` from the previous Data1 close.
  2. **Mirror arm (primary distance match).** For each such real level, build a synthetic level `fake = Bars.Close[1] − d`: the same distance `|d|` from the previous close, on the opposite side. It is approached from the opposite side, so the side rule mirrors (a real support becomes a fake resistance and vice versa). Run the identical touch (± δ), first-closed-5-minute-bar rejection, market entry, stop (1 tick beyond the fake level, cost-floored), 1 R target, window, gates and flat-by rules on the fake level.
  3. **Shifted arms (catalogue K-FL offsets).** Also run `fake = lv + k × ATR5` for `k` ∈ {+0.5, −0.5, +1, −1, +2, −2}, ATR5 as of the touch bar, keeping the real level's approach side.
  4. **Not on a real level.** A fake level within δ of any registered real POC, VAH or VAL of the tracked profiles (naked or not) is discarded for that event (`fake-on-level`), so the control does not trade a real profile level.
  5. **Fake-level bookkeeping.** Fake levels have their own naked and used state, keyed by the real level's `(sessionKey, levelKind)` plus the arm, and follow the same first-touch and passive-use rules.
  6. **Comparison.** Compare expectancy (mean R net of costs) and hit rate (target before stop) of the real arm with each fake arm, per side and per sweep cell. The naked-level reaction adds nothing if the real arm is not better than the distance-matched mirror arm.
- **Off-MC tests** (new `tests/Ps21Tests`): pure `internal static class _Ps21Rules` outside `#if !PS21_OFFMC`. Cases: age limit 5 / 20; `isPartial` skipped; `profileCrossesRoll` exclusion; a level traded more than `MaxBarsBack` bars ago is not naked (incremental tracking); a level traded while in a position is not naked; a touch while in a position or while a touch is pending marks the level used; two profiles with the same price kept apart by `(sessionKey, levelKind)`; a level traded between 16:00 and 18:00 ET, before the profile is registered at the Globex rollover, is not naked (buffer replay); an exact touch with floating-point rounding still counts (eps); `StartCalc` clears the tracked list, used keys and buffer; pruning past `MaxAgeSessions`; nearest level and tie; approach side; δ = max(2 ticks, 0.10 × ATR5) boundary; touch at exactly lv + δ; level used up by a failed rejection; rejection close equal to the level not a rejection; touch bar closing the 5m bar; 09:45 boundary; stop buffer and floor; 1R target; unfilled entry disarm; short mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-21 kill (expected null; control for EX-02). `catalogue-default`. Per-side reporting.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_21_NakedLevelReaction.Strategy.CS` in place; keep `[IOGMode(IOGMode.Disabled)]`; replace `Ps21Config` with `[Input]`s; move to GX; drop host exit orders and `HtfStreams = { 2 }`. Never add the file to `PLStudies.csproj`.
- [ ] `DevelopingSource = Own`, `OwnProfileWindow = Rth` in `Create()` and re-applied before `base.StartCalc()`; `OwnCompletedProfiles`; host-side incremental naked tracking keyed by `(sessionKey, levelKind)` (no `IsLevelNaked`, `IsNakedVah`, `IsNakedVal` or `IsNakedPoc` call), post-RTH bar buffer replayed at registration, traded-through test with `eps = tick × 1e-6`, state cleared in `StartCalc`; passive touch use while busy; `profileCrossesRoll(e)`; ATR5 closed-bar loop; `IsExist(2)` guard after `exitBar()`; once-per-run `ensureFloor()`; event calendar; `newsWindow()`.
- [ ] Window, nearest level, touch, rejection, market entry, stop, 1R target, short mirror (§4, §5, §5a).
- [ ] Explicit GX fields; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()`; `GxConfig.FlatByHHMM = -1`.
- [ ] `Side`; Long/Short pairs; `PortfolioFamily` = `"PS"`; roll gate.
- [ ] Sizer-batch requirements kept; keep `entryOpen()` exactly as `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`.
- [ ] `SandboxCompile` counts on `main` @ `734dac8`: `:203` 79 (`>= 79`), `:233` 86 (`>= 86`), `:256` 33 (`>= 33`), `:384` `cutHosts` / `cutOwn` 73 / 42 (`>= 70` / `>= 35`), `:448` 81 (`>= 81`), `:985–986` `flatBy` / `gx` == 138, `:1320` `gateHosts` 86 (`>= 86`), `cutHosts` 73 (`>= 73`), `d2Hosts` 103 (`>= 100`). PS-21 is already an own-entry study (`cutOwn`) with no `Gate`, `hostGate`, `entryCutoff()` or `sandboxBook()`, so `:203`, `:233`, `:256`, `:384`, `:448` and `:1320` `gateHosts` / `cutHosts` are unchanged. It does not select `ESessionExit.FlatBy` today, so moving to GX `FlatBy` with `exitBar()` raises `flatBy` / `gx` by 1 (138 → 139, `:985–986`) and the equality thresholds must be raised, naming PS-21. `d2Hosts` unchanged (guard stays). **Exactly at their floors on `734dac8`:** `:203` (79), `:233` (86), `:256` (33), `:448` (81), `:1320` `gateHosts` (86) and `cutHosts` (73); PS-21 changes none of them, but the SW-05 and VW-06 rebuilds do. The Batch 6 rebuilds (PS-06, PS-09, PS-20) land before Batch 10 and will shift these counts. Recompute at PR time.
- [ ] Add a dedicated PS-21 block to `tests/SandboxCompile/Program.cs`.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Level: nearest naked POC (sweep VAH / VAL) ≤ 20 sessions old (sweep 5), Own RTH profiles, reset at rolls. Entry: first touch ± δ = max(2 ticks, 0.10 × ATR5), then a 5m rejection close; market next bar. Stop: level ∓ 1 tick, ≥ floor. Target: 1 R. Flat by 15:55 ET. Both sides.

## 14. Locked decisions (Ettienne, 2026-12-27)

**0 open questions remain.** All nine items are **Locked (Ettienne, 2026-12-27)** with the recommended default, by Ettienne's approval of 2026-12-27, "271 looks good, can I merge it?", which covers the Batch 10 scope (SW-05, VW-06, PS-21, build-order rows 30–32) and all 26 Batch 10 §14 recommended defaults (9 / 8 / 9).
1. **Level source — Locked (Ettienne, 2026-12-27): completed Own RTH profiles (`OwnCompletedProfiles`), naked status kept by host-side incremental naked tracking (Rev 1.1, B1; `IsLevelNaked` is not used)**, so MC's Volume Profile is not needed. Alternative: the port's MC session profiles (`RecentCompletedProfiles`). (§3.)
2. **Nearest level — Locked (Ettienne, 2026-12-27): the naked level nearest to the previous Data1 close, side from the approach** (as the port). (§4 step 3.)
3. **Touch δ — Locked (Ettienne, 2026-12-27): δ = max(2 ticks, 0.10 × ATR5)** (catalogue §2.1 δ). Alternative: the port's 1 tick. (§4 step 4.)
4. **Stop — Locked (Ettienne, 2026-12-27): 1 tick beyond the level, widened to the cost floor.** Alternatives: the port's 4 ticks; the cost-floor distance beyond the level. (§5.)
5. **Window — Locked (Ettienne, 2026-12-27): touches from 09:45 ET until the entry cut-off (15:30 ET)**, keeping the 09:30–09:45 block. Alternative: the port's 09:30 start. (§4 step 2.)
6. **Level use and attempts — Locked (Ettienne, 2026-12-27): a touched level is used up for good, confirmed or not (as the port); no daily attempt cap. Rev 1.1 (G10a): a touch while in a position or while another touch is pending also uses the level up; levels are keyed by `(sessionKey, levelKind)` (G10b).** (§4 steps 4, 8.)
7. **Rolls — Locked (Ettienne, 2026-12-27): skip profiles with `e.crossesRoll || profileCrossesRoll(e)`; no entry on a roll-window day.** (§3, §7.)
8. **Rejection — Locked (Ettienne, 2026-12-27): the first closed 5-minute bar at or after the touch must close strictly back on the approach side; market next bar.** (§4 steps 5–6.)
9. **File — Locked (Ettienne, 2026-12-27): rebuild in place**, keeping `sandbox/_PS_21_NakedLevelReaction.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. PS-21, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.53 §3–§8, §7.6a, §7.9; `specs/strategies/28-ps-16-lvn-slow-approach-bounce.md`; `specs/strategies/29-ps-03-confirmed-failed-break-rotation.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-21); the *Strategy-planning phase* Page queue row 32; code on `origin/main` @ `734dac8`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Nearest naked POC/VAH/VAL ≤ 20 sessions old | §4 step 3; §14 items 1–2 |
| First touch ± δ, then a 5m rejection close | §4 steps 4–5; §14 items 3, 8 |
| Stop level + floor | §5; §14 item 4 |
| Target 1 R | §5 |
| Sweep age {≤5, ≤20}; level type {POC, VAH/VAL} | §8.1 |
| K-FL distance matching; control for EX-02 | §10; §11 |
| Host-side incremental naked tracking; used keys `(sessionKey, levelKind)` | §3; §4 steps 3–3a; §14 items 1, 6 |
