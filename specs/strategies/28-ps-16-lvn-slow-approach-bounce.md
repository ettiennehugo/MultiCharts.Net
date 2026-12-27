# PS-16 · LVN slow-approach bounce — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): \`RiskPct\` 0.01, \`AllocationPct\` 0 = class default (0.5 futures), \`MaxAdvPct\` 0.2 and M-PORT \`TotalRiskCapPct\` 0.1. No 0–100 values and no /100 formulas. \`SlowRangeAtrLong\` / \`SlowRangeAtrShort\` (0.7) and \`LvnWidthAtrLong\` / \`LvnWidthAtrShort\` (0 = off) are ATR5 multiples, and \`VolZMaxLong\` / \`VolZMaxShort\` (0) is a z-score, not percentages.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 9 spec for PS-16 (build-order row 28 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against \`origin/main\` @ \`68b4a94\` (after PR #265 merged the PS-22 rebuild and PR #266 merged the locked Batch 8 Rev 1.2 specs): \`specs/trading-idea-catalogue.md\` (PS-16; §2.1 units), \`specs/strategies/00-programme-overview.md\` rev 1.46, \`specs/strategies/15-ps-22-composite-lvn-edge-rejection.md\` (composite LVN-edge rejection close, composite count, roll rules), \`specs/strategies/26-ps-15-lvn-traverse-after-acceptance.md\` (the paired fast-approach host: 09:31 level sampling, ATR5 guards), \`/workspace/educator-notes/sandbox-studies/batch-02.md\` (PS-16 port review), and the live code (\`_VolumeProfileBase.Strategy.CS\`, \`_VolumeProfileFuturesBase.Strategy.CS\`, \`_CustomSignal.Strategy.CS\`, \`_GenericExit.Strategy.CS\`, \`_TodNormaliser.Function.CS\`, \`_CmeSessionClock.Function.CS\`, \`sandbox/_PS_16_LVNSlowApproach.Strategy.CS\`, \`sandbox/_PS_22_LvnEdgeRejection.Strategy.CS\`, \`sandbox/_A2_51_ShockBarFade.Strategy.CS\`, \`sandbox/_PS_19_PoorHighRun.Strategy.CS\`, \`sandbox/_PS_24_OvernightBreak.Strategy.CS\`, \`sandbox/_PS_25_AcceptBeyondRail.Strategy.CS\`, \`tests/SandboxCompile/Program.cs\`, \`tests/RepoLintTests/Program.cs\`). Every class, method, property and enum named below was read on that commit. The Batch 3–8 review lessons are built in (RTH bars tested by explicit ET close time, never \`IsRth()\`; closed-bar HTF ATR loops returning \`NaN\` in warm-up, with the halt / missing-bar guard; the intra-bar order \`exitBar()\` → \`!IsExist(2)\` guard → new-bar detection → setup; composite used only with enough completed sessions and not across a roll splice; levels sampled at 09:31 ET; multi-bar state reset at the day change; exact boundary equality; explicit \`FinalTargetUnit\`; \`BreakEven = Off\`; \`GxMinutesToNews = minutesToNews()\`; \`barMinutes(1)\`; \`XLong\` / \`XShort\` pairs; explicit GX fields; the own-entry \`entryOpen()\` pattern; \`IsRollWindow(day) || rollOn(1)\`; the event calendar enabled in \`Create()\` with \`newsWindow()\`; once-per-run \`ensureFloor()\`; \`exitDisarm()\` when an order is not sent after \`exitPlan\`; the \`SandboxCompile\` invariants and live counts; invariant \`HH:mm\` log formatting). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or \`PLStudies.csproj\` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A slow, low-momentum approach to an LVN signals no initiative behind the move, so the LVN edge acts as a rejection zone (Levy, Cat. PS-16 "Why it might work").
- **Source.** Levy (LVN "bounce if approached slowly") (Cat. PS-16).
- **Evidence.** **E** · untested · Lit: Book (Cat. PS-16).
- **Question this host answers:** at the same composite LVN set, does a slow approach that wicks into the LVN and closes back out bounce to the HVN behind price more often than a fast approach traverses it (PS-15)? The two are the same level split by speed, the cleanest test of Levy's claim. **Kill:** no difference by speed (Cat. PS-16 "Test").
- **Frequency (est.):** 3–8 per month (Cat. PS-16). **Fails when:** the slowness is lunchtime liquidity, not exhaustion (Cat. PS-16).
- **Related.** PS-22 (spec 15) uses the same 5-minute rejection close at composite LVN edges **without** the slowness filter, on a 20-session composite with a 1 R target (Cat. PS-22 "as PS-16 but without the slowness filter").

## 2. Instruments and timeframes
- **Markets.** ES/NQ, GC; 5m (Cat. PS-16). ES first; NQ and GC as replication, each with its own RTH clock from the M-INSTR row (Prog §6 item 8). MiniPC dxFeed has no 2024 1-minute \`@GC\` history (0 bars, checked 2026-12-06), so a GC replication on EttienneMiniPC needs another data source or window.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for \`ThreeCap\` as **Data3**, so the research chart sets \`AdvDataStream = 3\` (the input default stays 0 = not set, Prog §7.8.1). The port's header declares "Data2 = 5-minute" but builds 5-minute bars from Data1 (\`((int)tod.TotalMinutes) % 5\`, \`lbBar(k * 5)\` single 1-minute bars five apart, \`Bars.Volume[0] >= Bars.Volume[5]\`; \`sandbox/_PS_16_LVNSlowApproach.Strategy.CS:195–198\`). The rebuild reads closed 5-minute Data2 bars with \`HtfClosedBar(2, …)\`, and places the \`if (!IsExist(2)) { logMissingData("Data2"); return; }\` guard **after** \`exitBar()\` and **before** any \`HtfClosedBar(2, …)\` call; the port tests it only after its position and RTH early returns (\`:193–194\`).
- **Signal stream.** 5-minute closes, approach ranges and ATR5 come from Data2; the volume z comes from M-TOD on Data1 (§3). GX \`ExitMarket.BarMinutes\` is the **Data1 minutes**, \`barMinutes(1)\`, not 5.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (\`sessionClock\`).
- **RTH bars (Batch 6 B1 lesson).** \`IsRth()\` (\`_VolumeProfileFuturesBase.Strategy.CS:256\`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (\`IsRthValueBarEt\`, \`_CmeSessionClock.Function.CS:373\`). A 5-minute Data2 bar counts as RTH only when its ET close time is in (09:30, 16:00]. The port uses \`IsRth()\` (\`:192–193\`).
- **Data.** 1m · W-M; 5-session composite multi-day levels reset at rolls (Cat. PS-16).

## Current code on \`main\` (checked on \`origin/main\` @ \`68b4a94\`)
\`sandbox/_PS_16_LVNSlowApproach.Strategy.CS\` (class \`_PS_16_LVNSlowApproach\`, base \`_VolumeProfileFuturesBase\`, 286 lines) is a 2026-11-15 sandbox port with later shared fixes (Coder 2026-11-22 flat-by entry cut-off; the #159 sizer; the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. Educator review status: **minor gaps** ("bounce geometry is right; range/volume filters are 1-minute approximations", \`batch-02.md\`). No file derives from it or names the class outside its own file and the \`tests/SandboxCompile/Program.cs\` batch lists. No slot result for it was found in \`results/sandbox/slot-results.csv\`.

| Item | Target (this spec) | Code on \`main\` |
|---|---|---|
| Level | Every LVN of the 5-session composite \`Composite(1, 5).lvns\`, used only when 5 completed non-partial profiles exist and \`crossesRoll\` is false; sampled at 09:31 ET (§14 item 1) | the widest LVN of \`Composite(1, 5)\` on every bar (\`:199–200\`); no count or roll check |
| ATR5 | PS-19's closed-bar \`atr5()\` loop over Data2, \`NaN\` in warm-up | \`averageTrueRange(Bars, 5)\` on Data1 (\`:196\`) |
| Slowness | Mean high − low of the 6 closed RTH 5-minute bars before the rejection bar < \`SlowRangeAtrLong\` × ATR5 (0.7; sweep {0.6, 0.8}) (§14 item 2) | mean of six single 1-minute ranges five bars apart < 0.7 × 1-minute ATR (\`:197–198\`) |
| Volume z | Mean M-TOD Volume z of the 30 Data1 bars covered by the 6 approach bars < 0 (§14 item 3) | \`Bars.Volume[0] < Bars.Volume[5]\` (\`:198\`) |
| Rejection | Previous 5m close outside the near edge; the 5m bar wicks into the LVN without reaching the far edge and closes back outside (strict) (§14 item 4) | high > \`lv.low\` and close < \`lv.low\` (short) / low < \`lv.high\` and close > \`lv.high\` (long) on the Data1 close (\`:201–202\`) |
| Entry | Market next bar \`PS16LE\` / \`PS16SE\` | same, through \`hostGate\` (\`:209\`) |
| Stop | Beyond the LVN's far edge ± 1 tick, widened to the cost floor | far edge, \`widen\` (\`:206\`) |
| Target | Developing RTH POC \`RthProfile().poc\` at the signal, skip if not beyond the entry (§14 item 5) | \`RangeProfileAfter(1, m_open, now).poc\` (\`:204\`, \`:208\`); no side check |
| Session flatten | 15:55 ET (GX \`FlatBy\`, \`FlatByHHMM = -1\`) | \`flatByExchangeHhmm(m_flatOverride)\` (\`:234\`) |
| Attempts | One attempt per trading day (§14 item 6) | \`m_done\` per day, but \`sandboxBook()\` runs before the day reset (\`:189–191\`) |
| Rolls | No entry on a roll-window day; composite across a splice gives no level | none |
| News | Tier-1 \`EventBlackout\` with the calendar enabled; \`NewsExitMinutes\` | calendar not enabled |
| PortfolioFamily | \`"PS"\` | no override |
| IOG | \`[IOGMode(IOGMode.Disabled)]\` | present |

### Rebuild in place (§14 item 8)
- Keep the file and class name \`sandbox/_PS_16_LVNSlowApproach.Strategy.CS\` / \`_PS_16_LVNSlowApproach\` and rebuild it in place. No derived class depends on it.
- Replace \`hostGate(bool buy)\` / \`entryCutoff()\` with the own-entry \`entryOpen()\` pattern, replace \`sandboxBook()\` / \`RestingEntry\` with a plain per-day attempt flag (market entries only), drop \`Gate\` (\`EEntryGate\`, \`entryGateNeeds\`) and \`ExitMode\` (\`EGxPreset\`, \`honorExit()\`), and drop \`RangeProfiles.enabled\`, \`requireRing(1, 2000, …)\` and \`lbBar\`.

## 3. Engines
- **F-COMP / F-HVN.** \`VpExtra Composite(int stream, int n)\` (\`_VolumeProfileBase.Strategy.CS:1288\`) merges the last \`n\` completed profiles from \`migrationProfiles\`; on \`_VolumeProfileFuturesBase\` with \`OwnProfileWindow = Rth\` and \`DevelopingSource = Own\` those are the completed Own RTH profiles with partial sessions removed (\`_VolumeProfileFuturesBase.Strategy.CS:539–547\`). \`Composite\` returns \`null\` only when there are none, so it is used only when \`migrationProfiles(1, CompositeSessions)\` returns \`CompositeSessions\` profiles (PS-22 spec 15 I2). It stamps each merged profile with \`profileCrossesRoll(x)\` and sets \`e.crossesRoll\` when any crosses a roll splice (\`_VolumeProfileBase.Strategy.CS:1302–1303\`; \`_VolumeProfileFuturesBase.Strategy.CS:619–626\`). \`e.lvns\` is \`List<Node>\` with \`low\`, \`high\`, \`peak\` (\`_VolumeProfileBase.Strategy.CS:83–90\`, \`:197\`).
- **LVN adjacency (engine dependency, §14 item 7).** The engine keeps an LVN only as a valley between two HVNs whose edges are within \`DEFAULT_LVN_HVN_MAX_GAP_TICKS = 4\` ticks of the LVN edges (\`_VolumeProfileBase.Strategy.CS:52\`, \`:2996–2999\`), and no wider than \`MaxLvnFractionOfRange\` (0.12 of the profile range, \`:32\`, \`:684\`). On a 5-session composite this adjacency gap can drop real LVNs. Coder's separate shared-engine PR (approved by Ettienne on 2026-12-27) fixes the adjacency gap; PS-16 reads \`comp.lvns\` exactly as the engine builds them, adds no strategy-side LVN detection or workaround, and is implemented after that PR merges so that PS-16, PS-15 and PS-22 see the same LVN set.
- **F-DEV (target).** \`VpExtra RthProfile()\` (\`_VolumeProfileFuturesBase.Strategy.CS:527–530\`), the developing Own RTH profile, \`poc\` at the signal bar (\`poc > 0\`, otherwise \`no-target\`). \`DevelopingSource\` and \`OwnProfileWindow\` are \`[Input]\`s, so \`Create()\` sets \`DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;\` and \`StartCalc\` re-applies both **before** \`base.StartCalc()\` (as the port, \`:174\`, \`:183\`; \`tests/SandboxCompile/Program.cs:855\`).
- **ATR5 (closed bars).** Simple mean of the last 14 closed 5-minute true ranges from PS-19's closed-bar loop over \`HtfClosedBar(2, k)\` / \`(2, k + 1)\` (\`sandbox/_PS_19_PoorHighRun.Strategy.CS:558–572\`), \`NaN\` in warm-up; 24-hour Data2 bars (as PS-15). **Missing bars and the halt:** a true range whose bar \`k\` and bar \`k + 1\` are not exactly 5 minutes apart uses high − low of bar \`k\` (spec 26 I14). The slowness test uses the ATR5 **as of the last approach bar** (the loop started at \`k = 1\` on the rejection bar), so the rejection bar's own range is outside both the approach mean and the ATR.
- **M-TOD (volume z).** \`TodMetrics = ETodMetric.Volume; TodBucketMinutes = 0; TodSessions = 20; TodMinSessions = 10;\` in \`Create()\` (protected properties, not \`[Input]\`s: \`_CustomSignal.Strategy.CS:1390–1396\`; as \`sandbox/_A2_51_ShockBarFade.Strategy.CS:193\`). \`TodBucketMinutes = 0\` gives one bucket per Data1 minute. On each closed Data1 bar, store \`TodNormaliser.Z(ETodMetric.Volume)\` (\`_CustomSignal.Strategy.CS:1402\`; \`_TodNormaliser.Function.CS:98\`; \`NaN\` until \`TodMinSessions\` completed sessions, half-days excluded) with the bar's ET close time in a 60-entry ring. **Why 1-minute buckets:** the normaliser buckets by the bar's **end** minute of the session (\`minuteOfSession / bucketMinutes\`, \`_TodNormaliser.Function.CS:142\`), so a 5-minute bucket holds Data1 bars ending at minutes 5k … 5k + 4, which straddles two Data2 bars (each ending at 5k); the 1-minute mean avoids that misalignment.
- **M-MTF (Data2 closes).** \`HtfClosedBar(2, k, …)\` (\`_CustomSignal.Strategy.CS:4037\`) with the M-MTF closed-bar rule (\`htfBarZeroClosed\`, \`:4024–4028\`; \`HtfClosedIndex\`, \`:4033\`). Typed \`EBarState\` compares only.
- **F-SESS.** \`sessionClock\`, \`tradingDayKey\`, \`GlobexDate\`, \`IsRollWindow\`. \`IsRth()\` is not used for the RTH test (§2).
- **M-DAILY.** Not used. \`NeedsDaily\` stays \`false\` and \`DailyConfig.dataStream\` is left at its default; Data3 serves only \`ThreeCap\` through \`AdvDataStream = 3\`.
- **M-EVENT** for the tier-1 blackout and \`NewsExitMinutes\`: \`Create()\` enables the calendar exactly as \`sandbox/_PS_24_OvernightBreak.Strategy.CS:650\`; the entry window is a private \`newsWindow()\` helper as \`sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069–1074\`. \`minutesToNews()\` (\`sandbox/_PS_19_PoorHighRun.Strategy.CS:783–787\`), \`ensureFloor()\` (\`:767–770\`) and \`barMinutes(int ds)\` (\`:798\`) are strategy-private helpers copied into the file.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded \`_GenericExit\`, not changed. **IOG:** keep \`[IOGMode(IOGMode.Disabled)]\`. \`PriceAction\` and \`_DvpEngine\` are not used.

## 4. Entry rules (long shown: a slow decline onto an LVN below price; the short side is written out in §5a)
All checks run on a closed Data1 bar (\`Bars.Status == EBarState.Close\`); the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar; Batch 7 review B2, matching \`sandbox/_PS_19_PoorHighRun.Strategy.CS:505–517\`).** (1) Set \`GxMinutesToNews = minutesToNews()\`; run \`exitBar()\`. (2) Then the Data2 guard: \`if (!IsExist(2)) { logMissingData("Data2"); return; }\`, before any \`HtfClosedBar(2, …)\` call. (3) Then push this Data1 bar's TOD Volume z into the ring and detect whether a new 5-minute Data2 bar has closed, keeping that result in one new-bar flag. (4) Then the setup and the entry, reusing the same new-bar flag.

1. **Day reset and levels.** On the first Data1 bar of a new trading day (\`tradingDayKey\`), clear the attempt flag and mark the levels as not sampled. The levels are sampled once per trading day on the first closed Data1 bar with ET close strictly after 09:30 ET (the 09:31 bar; spec 26 I2), after the Data2 guard: if \`migrationProfiles(1, CompositeSessions)\` has fewer than \`CompositeSessions\` profiles, no level today (\`warmup\`); else \`comp = Composite(1, CompositeSessions)\`; if \`comp\` is null or \`comp.crossesRoll\`, no level today (\`no-composite\` / \`composite-crosses-roll\`). The candidate LVNs are every \`z\` in \`comp.lvns\` with \`z.high − z.low >= LvnWidthAtrLong × ATR5\` for longs and \`>= LvnWidthAtrShort × ATR5\` for shorts (default 0 = every LVN; 0.5 = the PS-15 pairing arm, §10). With a width input > 0 the ATR5 at the sampling bar must be valid (otherwise \`warmup\`). The levels are frozen for the day.
2. **Approach bars.** On a new closed RTH 5-minute bar \`b0\` (the rejection candidate), the approach bars are the six closed 5-minute bars \`b1 … b6\` before it (\`HtfClosedBar(2, 1 … 6, …)\`). All six must be RTH bars of the same trading day (ET close in (09:30, 16:00]), so the first possible \`b0\` closes at 10:05 ET (§14 item 2); otherwise skip \`approach-short\` (Verbose).
3. **Rejection close (long; §14 item 4).** For a long candidate \`z\`: the previous close \`c1 > z.high\` (approach from above), \`b0\`'s low \`l0 < z.high\` and \`l0 > z.low\` (the wick enters the LVN but does not reach its far edge), and \`b0\`'s close \`c0 > z.high\` (back out). Strict comparisons throughout.
4. **Slowness (§14 item 2).** \`mean(h_k − l_k, k = 1 … 6) < SlowRangeAtrLong × atr5_at_b1\` (0.7; sweep {0.6, 0.8}). Otherwise \`fast-approach\` (Verbose; that rejection is a PS-22-type signal, not PS-16).
5. **Volume z (§14 item 3).** \`zApp\` = mean of the stored TOD Volume z values of the Data1 bars whose ET close time is in (close time of \`b6\` − 5 minutes, close time of \`b1\`], the 30 one-minute bars covered by \`b1 … b6\`. Require exactly 30 valid (non-\`NaN\`) values (otherwise \`tod-warmup\`), and \`zApp < VolZMaxLong\` (0) (otherwise \`high-volume\`, Verbose).
6. **Several LVNs on one bar.** If more than one candidate qualifies on the same bar (either side), take the one whose rejected edge is nearest to \`c0\` (PS-22 locked rule); if still tied, the wider LVN.
7. **Opening block.** No entry before 09:45 ET (Prog §7.6a); always met, since the first \`b0\` closes at 10:05.
8. **Gates.** No entry on a roll-window day (\`IsRollWindow(day) || rollOn(1)\`), during \`EventBlackout\`, inside the \`NewsExitMinutes\` window (\`newsWindow()\`), after the entry cut-off (\`entryOpen()\` false), while a position is open, when the day's attempt is used, or when \`Side\` blocks the side (\`side-off\`).
9. **Entry.** Market order \`PS16LE\` (\`m_le\`) at the close of the Data1 bar that closes \`b0\`, filled at the next bar's open; the planned entry is \`c0\`. Check every gate, the sizer (q ≥ 1), \`no-target\` and \`stop-beyond-entry\` **before** \`exitPlan\`; then call \`exitPlan\` and send through \`(entryOpen() ? m_le : null)?.Send(q)\` in the same \`CalcBar\`. If the order is not sent after \`exitPlan\`, call \`exitDisarm()\` (\`_CustomSignal.Strategy.CS:8119\`).
10. **Attempts (§14 item 6).** One attempt per trading day, both sides together (port). Consumed when the entry is sent, or by a \`size-0\` / \`no-target\` / \`stop-beyond-entry\` / gate skip at a qualifying signal (steps 3–6 all true). Bars that fail steps 2–5 do not consume it.
11. **Side.** \`Side\` (nested \`ESide { Both, LongOnly, ShortOnly }\`, default \`Both\`). Both sides are native to the source (the LVN edge rejects from either side), not a mirror.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = \`z.low − StopBufferTicksLong × tick\` (1), beyond the LVN's far edge, widened to \`m_floorTicks\` ticks from the planned entry when shorter. \`PS16LS\`. If the stop is not at least 1 tick below the planned entry, skip \`stop-beyond-entry\`. | Cat. PS-16 "beyond the LVN's far edge, floored" |
| **Cost floor / no-cost row** | \`optionalCostFloor(1)\` (\`_CustomSignal.Strategy.CS:7654\`), resolved **once per run** by \`ensureFloor()\`; the widening uses the stored \`m_floorTicks\`, never \`optionalCostFloor(1)\` on every \`widen()\` as the port does (\`:212–219\`). A symbol with no row in \`InstrumentConfig.costs\` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target (§14 item 5)** | Limit \`PS16LT\` at \`RthProfile().poc\` read on the signal bar and frozen ("the HVN behind price (developing POC)"). \`GxConfig.TargetMode = ETargetMode.SingleTarget\`, \`GxConfig.FinalTargetUnit = ETriggerUnit.Points\`, \`GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)\`. | Cat. PS-16 |
| **No target behind entry** | If the developing POC is not at least 1 tick above the planned entry (long), skip \`no-target\`. The port arms GX with a POC on either side (\`:208\`; \`arm()\` only tests \`> tickSize()\` distance, \`:227\`). | port; spec 26 |
| **Break-even** | None. \`GxConfig.BreakEven = EBreakEven.Off\`. | Cat. PS-16 |
| **Time stop** | None beyond the session flatten. \`GxConfig.TimeStopBars = 0\`, \`GxConfig.TimeStopMinutes = 0\`, \`GxConfig.MaxHoldDays = 0\`. | Cat. PS-16 |
| **Session flatten** | 15:55 ET (GX \`FlatBy\`, \`GxConfig.FlatByHHMM = -1\`, early-close aware). | Prog §7.6 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | \`mkt.BarKind = EGxBarKind.Minute\`, \`mkt.BarMinutes = barMinutes(1)\`. \`GxConfig.InitialStop = EInitialStop.EntryProvided\`, \`GxConfig.TrailMode = ETrailMode.None\`, \`GxConfig.SessionExit = ESessionExit.FlatBy\`, \`GxConfig.FlatByHHMM = -1\`, \`GxConfig.TimeStopBars = 0\`, \`GxConfig.TimeStopMinutes = 0\`, \`GxConfig.MaxHoldDays = 0\`, \`GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1\` (a no-op under \`SingleTarget\`, set for consistency), \`GxConfig.NewsExitMinutes = NewsExitMinutes\`, all set explicitly. \`GxOrderPrefix = "PS16"\`. Before every \`exitBar()\`, \`GxMinutesToNews = minutesToNews()\`. \`exitPlan\` on the signal bar with planned entry = \`c0\`. | Prog §7.1 |
| **Orders** | Entry: market \`PS16LE\` (\`m_le\`) / \`PS16SE\` (\`m_se\`), \`Contracts.UserSpecified\`, quantity in \`Send\`. Exits belong to GX (\`createGxOrders\`, \`_CustomSignal.Strategy.CS:7557–7572\`): \`PS16LS\` / \`PS16SS\`, \`PS16LT1\` / \`PS16ST1\` (unused), \`PS16LT\` / \`PS16ST\`, \`PS16LX\` / \`PS16SX\`, \`PS16LF\` / \`PS16SF\`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (a slow rise into an LVN above price)
| Item | Short rule |
|---|---|
| Rejection | \`c1 < z.low\` (approach from below), \`b0\` high \`h0 > z.low\` and \`h0 < z.high\`, close \`c0 < z.low\`. |
| Filters | Slowness with \`SlowRangeAtrShort\`; volume z with \`VolZMaxShort\`; candidates by \`LvnWidthAtrShort\`. |
| Entry | Market \`PS16SE\` next bar. |
| Stop | \`z.high + StopBufferTicksShort × tick\`, cost-floored. \`PS16SS\`. |
| Target | \`RthProfile().poc\`; skip \`no-target\` if not at least 1 tick below the planned entry. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): \`SizingMode\` (\`ThreeCap\`), \`AllocationPct\` (0 = class default, 0.5 futures), \`RiskPct\` (0.01), \`MaxAdvPct\` (0.2), \`FixedContracts\` (2, mechanics only), \`AdvDataStream\` (0 = not set; the research chart sets \`AdvDataStream = 3\`, §2). \`sizerNeeds(SizerInputs.Of(...))\` is the first statement in \`StartCalc\`. Futures research runs use $100,000 capital and \`AllocationPct\` 0.50 (Prog §7.8.5).
- **Size** q = \`proposeSize(side, entry, structuralStop, widenedStop)\` (\`_CustomSignal.Strategy.CS:6516\`), on the signal bar. The far-edge stop is usually wide (a whole LVN plus a tick), so the 1% risk cap binds more often than in PS-15; such skips are logged \`size-0\` with the binding cap.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** \`protected override string PortfolioFamily { get { return "PS"; } }\`. PS-16 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** RTH 5-minute closes; first possible signal bar 10:05 ET (six RTH approach bars); entries end at the flat-by cut-off.
- **Entry cut-off.** \`bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }\` (\`_CustomSignal.Strategy.CS:7939\`), every entry sent through \`(entryOpen() ? m_x : null)?.Send(\`. No Globex entry is possible.
- **Flatten.** 15:55 ET; early closes from \`_CmeHolidays\`.
- **News.** Tier-1 \`EventBlackout\` −2/+10 min blocks new entries; \`NewsExitMinutes\` (default 0 = off) through \`newsWindow()\`.
- **Holidays.** A no-RTH day produces no completed RTH profile; the composite counts completed RTH sessions. Half-days are excluded from the M-TOD norms, so their volume z is \`NaN\` only when too few sessions remain (\`tod-warmup\`).
- **Rolls.** \`RollDetection = ERollDetection.Table\`, \`RollTableFromProfile = true\` (\`Off\` on a non-futures symbol); no entry on a roll-window day; a composite across a splice gives no level. Because \`profileCrossesRoll\` stays \`true\` for every merged profile that starts before the splice, the 5-session composite gives no level until 5 completed sessions after a roll have replaced the pre-roll profiles (spec 26 N7). The M-TOD volume norm is not reset at rolls (volume is not a price level).

## 8. Native inputs (header §17)
Individual native \`[Input]\` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| \`Side\` | enum \`ESide { Both, LongOnly, ShortOnly }\` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| \`CompositeSessions\` | int | 5 | sessions | 2–60 | Fixed (Cat. PS-16) | Sessions in the composite |
| \`LvnWidthAtrLong\` / \`LvnWidthAtrShort\` | double | 0 | × ATR5 | ≥ 0 (0 = off; 0.5 = PS-15 pairing arm) | Fixed | Minimum LVN width |
| \`ApproachBars\` | int | 6 | 5-minute bars | 2–12 | Fixed (Cat. PS-16) | Approach window length |
| \`SlowRangeAtrLong\` / \`SlowRangeAtrShort\` | double | 0.7 | × ATR5 | > 0; sweep {0.6, 0.8} | Sweep axis (Cat. PS-16) | Slowness threshold on the mean approach range |
| \`VolZMaxLong\` / \`VolZMaxShort\` | double | 0 | z | any | Fixed (Cat. PS-16) | Approach volume z must be below this |
| \`StopBufferTicksLong\` / \`StopBufferTicksShort\` | int | 1 | ticks | ≥ 0 | Fixed | Stop beyond the far edge |
| \`NewsExitMinutes\` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| \`NoEntryMinutesBeforeFlat\` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| \`SizingMode\`, \`AllocationPct\`, \`RiskPct\`, \`MaxAdvPct\`, \`FixedContracts\`, \`AdvDataStream\` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

\`\`\`csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
\`\`\`

Registered sweep = \`SlowRangeAtr\` ∈ {0.6, 0.8} → 2 cells (Cat. PS-16), per side; the 0.7 default is the catalogue filter value. With \`ApproachBars\` other than 6, the volume-z window is \`ApproachBars\` × 5 Data1 bars and the first possible signal bar moves accordingly.

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named \`XLong\` / \`XShort\`, with equal defaults (Prog §7.9 item 12). \`Side\`, \`CompositeSessions\`, \`ApproachBars\` and the session / sizer inputs are shared. \`LvnWidthAtrLong\` selects the long candidates and \`LvnWidthAtrShort\` the short candidates (spec 26 I1).

## 9. Logging
Prog §8, prefix \`PS-16\`. Per-line \`File.AppendAllText\` through the base trace.
- \`PS-16 CFG …\` at the first \`CalcBar\`, including \`floorTicks\`, \`roll(Table)\`, \`CompositeSessions\`, \`SlowRangeAtr\`, \`VolZMax\`, \`LvnWidthAtr\`, \`Side\`, \`tod(Volume, sessions 20, min 10, bucket 1)\`.
- \`PS-16 LEVEL day() compositeSessions() lvns() candidatesLong() candidatesShort() crossesRoll()\` once per session.
- \`PS-16 TOUCH side() time() lvnLow() lvnHigh() c1() l0|h0() c0() rangeMean() atr5() zApp()\` at Verbose for every rejection-geometry bar (steps 3), whether or not the filters pass, so the paired fast/slow analysis can be rebuilt from the journal; \`PS-16 SIGNAL side() time() close() stop() target()\` and \`journalArm\` / \`logSignal("PS-16", …)\` for every signal, traded or skipped.
- Skips through \`logSkip(reason, detail)\` (Info, rate-limited per reason per trading day): \`warmup\`, \`no-composite\`, \`composite-crosses-roll\`, \`approach-short\`, \`fast-approach\`, \`high-volume\`, \`tod-warmup\`, \`no-target\`, \`stop-beyond-entry\`, \`roll-window\`, \`news\`, \`event-blackout\`, \`side-off\`, \`size-0\`, \`attempt-used\`, \`entry-cutoff\`.
- \`PS-16 EXIT reason() px() R() mfe() mae()\`.
- **Time formatting.** \`time()\` prints ET \`HH:mm\` with invariant formatting.
- Journal-level lines written from \`CalcBar\` are guarded once per day or on change (\`tests/SandboxCompile/Program.cs:405\`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-16).** **Pair with PS-15 in one slot** (fast vs slow approach at the same level): run PS-16 with \`LvnWidthAtr = 0.5\` (the PS-15 candidate set) as the pairing arm, and compare its bounce-to-target rate with PS-15's traverse-to-target rate on the same composite LVNs and days; also report the \`TOUCH\` lines split by slow / fast approach. Kill: no difference by speed. Report lunchtime (11:30–13:30 ET) signals separately (Cat. "Fails when").
- **Off-MC tests** (new \`tests/Ps16Tests\`, PS-25 / PS-07 layout): pure \`internal static class _Ps16Rules\` outside \`#if !PS16_OFFMC\`; \`gen.sh\` copies the sandbox file into \`Generated/\`. Cases: composite needs 5 sessions; \`crossesRoll\` skip; levels sampled at 09:31; width filter 0 vs 0.5; six RTH approach bars (10:00 bar rejected, 10:05 accepted); slowness at exactly 0.7 × ATR5 rejected (strict); ATR5 as of \`b1\`; volume-z window of 30 Data1 bars, one \`NaN\` → \`tod-warmup\`; z exactly 0 rejected (strict); wick reaching the far edge rejected; close exactly at the edge rejected; nearest-edge tie-break; stop far edge ± 1 tick; floor widening; \`no-target\` when the POC is behind; one attempt per day; day reset; ATR5 halt and missing-bar guards; short side. Source checks in \`tests/SandboxCompile/Program.cs\`: \`PortfolioFamily\`, no-cost-row Warning once, order names.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, \`AdvDataStream = 3\`), Offline, data through 2024 only, after the LVN adjacency-gap PR is merged.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-16 kill (no difference by speed against PS-15 at the same levels). \`catalogue-default\`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Implement after Coder's LVN adjacency-gap engine PR merges (§3, §14 item 7).
- [ ] Rebuild \`sandbox/_PS_16_LVNSlowApproach.Strategy.CS\` in place (§14 item 8); keep \`[IOGMode(IOGMode.Disabled)]\`; drop \`Gate\`, \`entryGateNeeds\`, \`ExitMode\` (\`EGxPreset\`), \`honorExit()\`, \`RestingEntry\` / \`sandboxBook()\`, \`RangeProfiles.enabled\`, \`requireRing\` / \`lbBar\`. Never add the file to \`PLStudies.csproj\`.
- [ ] Data2 = 5-minute read through \`HtfClosedBar(2, …)\`; \`IsExist(2)\` guard after \`exitBar()\` and before the first \`HtfClosedBar(2,\`; daily ADV on Data3; \`DevelopingSource = Own\`, \`OwnProfileWindow = Rth\` in \`Create()\` and re-applied in \`StartCalc\` before \`base.StartCalc()\`; M-TOD Volume with 1-minute buckets in \`Create()\`; ATR5 closed-bar loop, \`NaN\` in warm-up; RTH test by ET close time, not \`IsRth()\`; once-per-run \`ensureFloor()\`; event calendar in \`Create()\`; \`newsWindow()\`.
- [ ] Composite count, levels sampled at 09:31, per-side candidates, six RTH approach bars, rejection geometry, slowness with ATR5 at \`b1\`, 30-bar volume z, nearest-edge tie-break, one attempt per day, short side (§4, §5a).
- [ ] Market entries \`PS16LE\` / \`PS16SE\`; gates and sizer before \`exitPlan\`; \`exitDisarm()\` if not sent; stop; target dev POC with \`FinalTargetUnit = ETriggerUnit.Points\` and the \`no-target\` check; \`BreakEven = EBreakEven.Off\`; \`GxMinutesToNews = minutesToNews()\` before \`exitBar()\`; \`GxConfig.FlatByHHMM = -1\`; time stops 0.
- [ ] \`Side\` (nested \`ESide\`); Long/Short pairs; \`PortfolioFamily\` = \`"PS"\`; roll gate \`IsRollWindow(day) || rollOn(1)\`.
- [ ] Keep the sizer-batch requirements: \`sizerNeeds(...)\` first in \`StartCalc\`; six sizer \`[Input]\`s; \`proposeSize\` on the entry path; \`Contracts.UserSpecified\`; \`RollDetection = ERollDetection.Table\`; \`optionalCostFloor(1)\`.
- [ ] Replace \`hostGate(bool buy)\` / \`entryCutoff()\` with exactly \`bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }\`; send every entry through \`(entryOpen() ? m_le : null)?.Send(\` / \`(entryOpen() ? m_se : null)?.Send(\`. PS-16 moves from \`cutHosts\` to \`cutOwn\` (\`:381\`).
- [ ] \`SandboxCompile\` counts in the PS-16 PR (live on \`main\` @ \`68b4a94\`, counting run, 5978 checks passed): \`:203\` 80 (\`>= 80\`), \`:233\` 87 (\`>= 87\`), \`:256\` 35 (\`>= 35\`), \`:381\` \`cutHosts\` / \`cutOwn\` 74 / 40, \`:445\` 83 (\`>= 83\`), \`:982\` / \`:983\` \`flatBy\` / \`gx\` == 137, \`:986\` \`mf\` 12 (\`>= 12\`), \`:1058\` \`holds == 35 && byHeader == 11\`, \`:1317\` \`gateHosts\` 87, \`cutHosts\` 74, \`d2Hosts\` 102 (\`>= 100\`), \`:1352\` \`sideWired\` / \`sideHosts\` 11 / 13. Recompute at PR time. Dropping \`Gate\` / \`hostGate\` / \`entryCutoff()\` removes PS-16 from \`:203\`, \`:233\`, \`:1317\` \`gateHosts\` and \`cutHosts\`. Dropping \`sandboxBook()\` removes it from \`:445\` but not \`:256\` (the port never sets \`m_resting.On = true\`; it is not in the \`:256\` count). Unchanged: \`flatBy\` / \`gx\` (the port already selects \`ESessionExit.FlatBy\` and calls \`exitBar()\`), \`d2Hosts\` (guard stays), \`:1352\`. The \`:158\` range-profile check stops applying when \`RangeProfileAfter\` is dropped; \`:156\` (composite on Data1 with the Own RTH source) and \`:855\` still apply. **Threshold arithmetic:** \`:203\`, \`:233\`, \`:256\`, \`:445\` and \`:1317\` \`gateHosts\` / \`cutHosts\` are exactly at threshold on \`68b4a94\`; the PR that takes a count below its threshold lowers it, naming the strategy.
- [ ] Add a dedicated PS-16 block to \`tests/SandboxCompile/Program.cs\` (PortfolioFamily, no-cost-row Warning once, order names, Data2 read through \`HtfClosedBar(2,\`, \`TodMetrics = ETodMetric.Volume\`, no host exit orders, event calendar enabled, RTH test not \`IsRth()\`, ATR5 through \`HtfClosedBar(2,\` and no \`averageTrueRange(\`, \`IsExist(2)\` guard after \`exitBar()\`, \`ensureFloor\` once, composite session count checked).
- [ ] Existing invariants: \`NoEntryMinutesBeforeFlat\` input, constructor default 25 and header §17 lines; \`:855\` Own source re-applied; \`:960\` \`exitBar()\` before any \`arm(\` / entry; \`:405\` Journal guard; sizer probe \`:690–707\` with \`AdvDataStream = 2\`.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Level: every LVN of the 5-session composite (sampled 09:31 ET). Filter: the six RTH 5m approach bars average a range < 0.7 × ATR5 and their TOD volume z averages < 0. Entry: the first 5m rejection close (wick into the LVN, not through it, close back out), market next bar. Stop: beyond the LVN's far edge ± 1 tick, ≥ floor. Target: the developing RTH POC (HVN behind price). Flat by 15:55 ET. Both sides.

## 14. Open questions / proposed defaults

**8 open questions.** All items are PROPOSED for Ettienne's confirmation; the Batch 9 scope is also open for confirmation.
1. **Level — PROPOSED: every LVN of the 5-session composite (no width filter by default)**, sampled at 09:31 ET, used only with 5 completed sessions and no roll splice; \`LvnWidthAtr\` = 0.5 is the PS-15 pairing arm. Alternative: the port's single widest LVN. (§4 step 1.)
2. **Slowness — PROPOSED: the six closed RTH 5-minute bars before the rejection bar, mean high − low < 0.7 × ATR5 (sweep {0.6, 0.8}), ATR5 as of the last approach bar**; so the first signal bar is 10:05 ET. Alternative: include the rejection bar and allow pre-09:30 Globex approach bars. (§4 steps 2, 4.)
3. **Volume z — PROPOSED: the mean of the 30 one-minute M-TOD Volume z values covering the approach (20 sessions, 10 minimum), below 0.** Alternative: the 5-minute TOD bucket of the last approach bar only (bucket alignment caveat, §3). (§4 step 5.)
4. **Rejection geometry — PROPOSED: previous 5m close outside the near edge, the wick inside the LVN but not to its far edge, and the close back outside (strict, no δ)**. Alternative: PS-22's example-29 form (close ≥ edge + 1 tick and in the upper half of the bar). (§4 step 3.)
5. **Target — PROPOSED: the developing RTH POC at the signal, skip \`no-target\` when it is not beyond the entry.** Alternative: the nearest composite HVN peak behind price. (§5.)
6. **Attempts — PROPOSED: one attempt per trading day, both sides together** (port), consumed only by a qualifying signal. (§4 step 10.)
7. **Engine dependency — PROPOSED: implement PS-16 after Coder's LVN adjacency-gap PR merges**, reading \`comp.lvns\` as the engine builds them, with no strategy-side LVN workaround. (§3.)
8. **File — PROPOSED: rebuild in place.** Rebuild \`sandbox/_PS_16_LVNSlowApproach.Strategy.CS\`, keeping the file and class name. (Current code.)

## 15. Sources
Cat. PS-16, PS-15, PS-22, §2.1–2.3; \`specs/strategies/00-programme-overview.md\` rev 1.46 §3–§8, §7.6a; \`specs/strategies/15-ps-22-composite-lvn-edge-rejection.md\`; \`specs/strategies/26-ps-15-lvn-traverse-after-acceptance.md\`; \`/workspace/educator-notes/sandbox-studies/batch-02.md\` (PS-16); the *Strategy-planning phase* Page queue row 28; code on \`origin/main\` @ \`68b4a94\`: \`_VolumeProfileBase.Strategy.CS\`, \`_VolumeProfileFuturesBase.Strategy.CS\`, \`_CustomSignal.Strategy.CS\`, \`_GenericExit.Strategy.CS\`, \`_TodNormaliser.Function.CS\`, \`_CmeSessionClock.Function.CS\`, \`sandbox/_PS_16_LVNSlowApproach.Strategy.CS\`, \`sandbox/_PS_22_LvnEdgeRejection.Strategy.CS\`, \`sandbox/_A2_51_ShockBarFade.Strategy.CS\`, \`sandbox/_PS_19_PoorHighRun.Strategy.CS\`, \`sandbox/_PS_24_OvernightBreak.Strategy.CS\`, \`sandbox/_PS_25_AcceptBeyondRail.Strategy.CS\`, \`tests/SandboxCompile/Program.cs\`, \`tests/RepoLintTests/Program.cs\`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Composite (5-session) LVN edges | §3; §4 step 1; §14 items 1, 7 |
| Last 6 bars' range < 0.7 × ATR5 | §4 steps 2, 4; §14 item 2 |
| Volume z < 0 | §3; §4 step 5; §14 item 3 |
| First 5m rejection close (wick in, close back out) | §4 step 3; §14 item 4 |
| Stop beyond the far edge, floored | §5 |
| Target HVN behind price (developing POC) | §5; §14 item 5 |
| Sweep slowness {0.6, 0.8} | §8.1 |
| Pair with PS-15, kill | §10; §11 |
| GX configuration, \`SandboxCompile\` counts | §5; §12 |
