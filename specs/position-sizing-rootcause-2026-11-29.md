> **Committed in PR (position-sizing spec, 2026-11-29 CT).** Read-only root-cause note on `origin/main` @ `77c0446`: why the sizing and arming work looks only partly implemented. The "parent report" it mentions is Analyst's chat report to Ettienne of 2026-11-29; the file list below is the 43 sandbox entry files that do not arm through `exitPlan()` (send = entry `Send` call sites, arm = direct `portfolioArm` / `sizeForRisk` calls). Kept as written.

# Why sizing looks "partially implemented" — root-cause note (2026-11-29, read-only)

> **Note 2026-12-13: Percent inputs are fractions (0–1), per PR #200.** This note describes the code and specs as they were on 2026-11-29, so its values are left as written. Mapping to today's fractions: strategy specs 01–06 `RiskFractionPct` 0.5 (0.5%) = 0.005 then; the `_PS_02` code default on main is now 0.01 (1%). `TotalRiskCapPct` default 10% = 0.1.

origin/main 77c0446. See parent report for table. Key evidence:
- a: m-port-spec §5.2/5.3 (rev1 PR#14 10-22; P1/P2 decided by Ettienne 10-29, m-port-risk-profiles-decisions.md) — RiskParity recomputes, CodeSize honours qtyCode, caps deny never trim. Built as specced.
- b: m-port-spec has no allocation/ADV keys; §0/§2 relies on PT Money Mgmt + sizeForRisk limits; base-class-spec D1 (5716b39, 10-31). TotalRiskCapPct rev 2.1 (PR#67) documents heat 1.5% binds first.
- c: programme overview §7.5 (4a96284, 11-10) + strategy specs 01–06 §6 (PR#117) REQUIRE sizeForRisk/portfolioArm, RiskFractionPct 0.5. sandbox-coding-plan.md (PR#127, 7a7cb89 11-15) never mentions arming; ports engines-manual examples. CORRECTION to audit: exitPlan() (_CustomSignal ~L4886) calls portfolioArm when m_portOn, so 157/224 sandbox GX hosts DO arm (qtyCode = coded 1/2). 43 entry files without exitPlan don't arm (only OF-07 direct) — PR124 ten, batch 1/2 sendExits files incl. PS-01, PS-02?, OF-01, AV-11, A2-04, A2-62 (batch 4). List: /tmp/noarm.txt (copied below).
- d: programme §7.8 FUTURE (5507f81, 11-10): batch1 fixed Contracts, no new sizing code, SizingMode needs separate owner go-ahead. equityBasedPositionSize is legacy stock helper; D1 chose capByNotional (price×BPV) for futures.
- e: 0.5% size / 1% cap = P1 decision; never-shrink exceptions maxQty/notional (Ettienne 10-31), roundLots (11-01). Drift: GX gxArmEntry L4814 (a2e7078, 11-12) sizes at TradeBudgetFraction 1%; test protocol 1 contract vs programme 2.
- Analyst gaps: #149 plan lists contracts=1 vs 2 but not missing sizeForRisk/arming; sandbox-test-protocol makes PT optional, never run; GX-3 A-E4 PT run showed MM qty 100 recompute but not escalated as a design gap.
sandbox/_AV_11_BreakAvwapPullback.Strategy.CS send=9 arm=0
sandbox/_A2_49_MiddayBreakout.Strategy.CS send=8 arm=0
sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS send=7 arm=0
sandbox/_PS_01_BalanceBreakPullback.Strategy.CS send=6 arm=0
sandbox/_DV_15_EmaVwapPullback.Strategy.CS send=6 arm=0
sandbox/_AV_08_PeriodAvwapLayer.Strategy.CS send=6 arm=0
sandbox/_A2_62_Taylor3Day.Strategy.CS send=6 arm=0
sandbox/_A2_27_BimodalVoidTraverse.Strategy.CS send=6 arm=0
sandbox/_PS_13_RotationVolumeLevel.Strategy.CS send=5 arm=0
sandbox/_PS_07_OpenDrive.Strategy.CS send=5 arm=0
sandbox/_PS_05_RejectedRepricingOpen.Strategy.CS send=5 arm=0
sandbox/_DV_02_FailedLevelFlip.Strategy.CS send=5 arm=0
sandbox/_A2_65_Raschke1stCross.Strategy.CS send=5 arm=0
sandbox/_A2_60_MeyersNormalisedRange.Strategy.CS send=5 arm=0
sandbox/_A2_56_FirstHourBreak.Strategy.CS send=5 arm=0
sandbox/_A2_54_UpGapPullback.Strategy.CS send=5 arm=0
sandbox/_A2_13_GapAvwapOpen.Strategy.CS send=5 arm=0
sandbox/_TS_03_CloseDrift.Strategy.CS send=4 arm=0
sandbox/_TS_01_EuropeanOpenDrift.Strategy.CS send=4 arm=0
sandbox/_MT_01_MultiTfStack.Strategy.CS send=4 arm=0
sandbox/_A2_70_OpenFadeHvGate.Strategy.CS send=4 arm=0
sandbox/_A2_57_TwoTimeframeTurn.Strategy.CS send=4 arm=0
sandbox/_A2_52_TimeConfirmedOpening.Strategy.CS send=4 arm=0
sandbox/_A2_51_ShockBarFade.Strategy.CS send=4 arm=0
sandbox/_OF_07_BurstExtremeBreak.Strategy.CS send=3 arm=2
sandbox/_VW_05_LateDayVwap.Strategy.CS send=3 arm=0
sandbox/_SW_02_SwingPullback.Strategy.CS send=3 arm=0
sandbox/_PS_24_OvernightBreak.Strategy.CS send=3 arm=0
sandbox/_PS_21_NakedLevelReaction.Strategy.CS send=3 arm=0
sandbox/_PS_12_TrendClusterPullback.Strategy.CS send=3 arm=0
sandbox/_PS_08_NarrowIbBreak.Strategy.CS send=3 arm=0
sandbox/_MT_02_WeeklyValueAcceptance.Strategy.CS send=3 arm=0
sandbox/_DV_08_FvgHvnAlignment.Strategy.CS send=3 arm=0
sandbox/_A2_69_KaufmanThreeDay.Strategy.CS send=3 arm=0
sandbox/_A2_67_IntradayRSIOf.Strategy.CS send=3 arm=0
sandbox/_A2_66_RaschkeKaufman2nd.Strategy.CS send=3 arm=0
sandbox/_A2_58_FastInSlowFade.Strategy.CS send=3 arm=0
sandbox/_A2_30_RisingEntropy.Strategy.CS send=3 arm=0
sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS send=3 arm=0
sandbox/_A2_12_VwapTwapDivergence.Strategy.CS send=3 arm=0
sandbox/_A2_09_NoiseBandLong.Strategy.CS send=3 arm=0
sandbox/_A2_04_OvernightInventory.Strategy.CS send=3 arm=0
sandbox/_RG_07_ExclusionGate.Strategy.CS send=1 arm=0
