> **Committed in PR (position-sizing spec, 2026-11-29 CT) as the evidence base for programme overview rev 1.12 §7.8.** Written read-only against `origin/main` @ `3d5a2e4`. **Correction (root-cause review, `specs/position-sizing-rootcause-2026-11-29.md`, on `77c0446`):** §4.3, §6.1 and §7 below say that almost no sandbox file arms. That is wrong. `exitPlan()` (`_CustomSignal` about L4886) calls `portfolioArm` when `m_portOn`, so 157 of the 223 sandbox strategy files already arm, with the coded 1 or 2 contracts as `qtyCode`. 43 entry files do not use `exitPlan()`; only `_OF_07_BurstExtremeBreak` arms directly (with `Cfg.contracts`). The list is in programme overview §7.8.4. Section 10 questions are answered by Ettienne 2026-11-29 20:31 CT (t769u) as written in §7.8. Otherwise unchanged.

# Position-sizing audit — origin/main @ 3d5a2e4

> **Note 2026-12-13: Percent inputs are fractions (0–1), per PR #200.** This audit describes `origin/main` @ `3d5a2e4` as it was on 2026-11-29, so its values are left as written. Mapping to today's fractions: `TotalRiskCapPct` default 10 = 0.1. The later shared-sizer inputs (not yet in the code audited here) are `AllocationPct` 50 / 30 = 0.5 / 0.3, `RiskPct` 1 = 0.01, `MaxAdvPct` 20 = 0.2. `Cfg.riskBudgetFraction` 0.01 and `equityAvailable(0.01)` were already fractions.


**Date:** 29 Nov 2026 (America/New_York).  
**Repo:** ettiennehugo/MultiCharts.Net, read-only worktree `/workspace/sizing-main` at `origin/main` `3d5a2e4` (merge of PR #148). No commits or pushes.  
**Scope:** specs named in the brief; shared sizing APIs in `_CustomSignal` / `_PortMM`; classification of every strategy under `sandbox/` (223) and root Studies (106 `*Strategy*.CS`); Ettienne’s notes on `Cfg.riskBudgetFraction` and the two-layer (signal then portfolio) target.  
**Not in scope:** 2025–2026 data, prices, or dollar P&L from runs. Contract tick values already printed in the specs are used only where the specs use them.

---

## 1. Concise answer

Ettienne’s assumption that **all signals share one position-sizing and risk-type rule set is not true in code**, and the specs themselves describe **several overlapping rule sets**.

**What almost every current research signal actually does (the de-facto shared rule):**

- Trade a **fixed** size: **1 contract** (default), or **2 contracts** on eight named sandbox files and when a GX scale-out exit is on.
- **Skip** (do not shrink) if that fixed size’s stop-loss dollars exceed **1% of equity**:  
  `qty × |entry − stop| × BigPointValue > equityAvailable(0.01)`  
  (or `equityAvailable(Cfg.riskBudgetFraction)` where that field exists).
- This is a **risk budget check**, not a sizer. Size is not computed from the 1%. There is **no equity-allocation cap** and **no ADV / volume cap** on these signals.
- Chart tests: starting capital **$50,000** (sandbox-test-protocol §5.0). At 1% that is a **$500** per-trade stop-risk ceiling. On ES, a 1-contract stop wider than **40 ticks** is skipped.

**The architecture Ettienne wants already exists in pieces, but they are not wired together:**

1. **Layer 1 (per-signal, min of three)** is implemented on `_CustomSignal` as `equityBasedPositionSize`, `riskBasedPositionSize` / `stopLossBasedPositionSize`, and `volumeBasedPositionSize`. Older stock studies (Episodic Pivot family, `_ParabolicShortSESX`) already take `min` of the three, with defaults around **30% or 15% allocation / 1% or 0.75% risk / 20% of 20-day average volume**. **No sandbox signal uses this path.**
2. **Layer 2 (M-PORT, Portfolio Trader only)** is implemented and merged (rev 2.7). Under the **default `RiskParity` profile it does not consume the signal’s proposed size**. It **recomputes** contracts as `floor(mult × 0.5% × book / structural R$)`, then **skips** (never shrinks) if widened risk exceeds the 1% per-trade cap, the heat/cluster caps, or the **10% combined open-risk cap** (`TotalRiskCapPct`, default 10). Proposed size is honoured only in **`CodeSize` mode** (`EntryContracts = −1`). The MM has **no knowledge** of per-signal allocation % or ADV caps. There is no separate “F-PORT” in this repo; M-PORT is the portfolio layer.

`Cfg.riskBudgetFraction` (default `0.01`) is **only the 1% skip threshold**. Calling `equityAvailable(Cfg.riskBudgetFraction)` returns **1% of equity**, and the signal compares **stop-loss dollars** to that number. It is **not** “cash available to open the trade.” The naming of `equityAvailable(maxCustomRiskEquityPerPosPercent)` and MC’s `MaxRiskEquityPerPosPercent` **does** mix “risk” with “equity allocated to a position,” which is the wording problem worth fixing.

---

## 2. Ettienne’s required model vs what the code does

**Required (Ettienne, this turn):**

| # | Number | Meaning | How it should affect size |
|---|---|---|---|
| 1 | Equity allocation fraction | Max portfolio money that may go into the position | Caps contracts/shares |
| 2 | Risk fraction | Money lost if the stop is hit | Caps contracts/shares from \|entry−stop\| × BPV |
| 3 | Max % of average daily volume (default 20%) | Liquidity cap (stocks primarily; also large futures) | Clips size, e.g. 20% of 100,000 ADV → 20,000 |
| — | Combined | — | **Size = min of the three** |

**Two layers:**

1. Each individual signal sizes itself with those three numbers.
2. The same signals then run in a Portfolio Trader book, where a portfolio MM takes each signal’s **proposed size** and adjusts it in the book context. Ettienne assumes layer 2 is already done (M-PORT / “F-PORT”, 10% combined open-risk cap, skip not reduce).

**Today:**

- Sandbox / batch research signals implement **neither (1) as a sizer nor (2) as a consumer of a proposed size**. They use fixed qty + a 1% risk **skip**. Only `_OF_07_BurstExtremeBreak` calls `portfolioArm`. Under default RiskParity, even a well-armed signal would have its qty **recomputed**.
- The three helpers already exist on the base class; only a handful of pre-sandbox stock studies combine them.

---

## 3. What the specs say (with section numbers)

### 3.1 Catalogue — `specs/trading-idea-catalogue.md`

**§2.1 (costs / cost floor / per-trade budget).** Stop distance = `max(structural stop, cost floor)` so costs stay ≤ 0.10 R. Floors include MES 20, ES 14, NQ 19, CL 15, etc. **A trade is skipped and logged only if the widened stop breaches the per-trade risk budget of ≤ 1% of equity** (decided 2026-10-23). **Position size is never shrunk** to fit a wider stop. PF-04’s 0.5% is **explicitly not** the default for this skip rule.

**§6.1 item 7 / A2-71 merged into PF-06.** Book-level construction: size sleeves by ATR, then target **12%** volatility on the combined book. That is a **portfolio vol-target** rule (`Contracts = floor(B × equity / (ATR20d × $/pt))`), not the per-signal 1% stop-risk rule, and not the three-number model.

**PF-04 (§3.11).** Risk budgeting: deflated quarter-Kelly, **0.5% per trade**, heat **1.5%**, “≤ 2 cards.” These numbers became the M-PORT **Starter** profile’s `riskPerTrade` / `heatCap` / `maxPositions`.

### 3.2 Programme overview — `specs/strategies/00-programme-overview.md`

**§4.** Same cost-floor and “never shrink; skip only if widened stop breaches the 1% budget” rule. M7: `InstrumentConfig.applyCostFloor = true`, pass the widened stop into `sizeForRisk` / `portfolioArm`.

**§7.2.** Chart **test size is 2 contracts** (owner, 2026-11-10) so the T1 half-exit is exercised. q ≥ 2: T1 = ⌊q/2⌋, runner gets the odd contract. q = 1: `SingleLotMode` default `ExitAtT1`.

**§7.5 (M-PORT).** The strategy **must** arm every pending entry through `sizeForRisk(..., widenedStop)` (which calls `portfolioArm` on Data1 in PT). The MM may deny, set `EntryContracts`, force-close, or pause when flat. It **never** resizes an open position or moves stops. On a chart, `sizeForRisk` skips when widened risk exceeds 1% of equity. PT *Max % Capital at Risk per Position* must be ≥ 1%, or PT silently drops approved orders.

**§7.7.** Adds are strategy Inputs (`AddMode`, `MaxAdds`, `AddContracts`, …). Chart-side total open risk of a position after an add ≤ 1% of equity (referenced from the add-legs spec).

**§7.8 FUTURE: dynamic % account risk (not a batch-1 test setting).** Owner wants dynamic % risk eventually. **Batch 1 chart tests use fixed `Contracts` = 2. PT runs use M-PORT RiskParity through existing `sizeForRisk` / `portfolioArm`. No new sizing code in batch 1.** A later `SizingMode { FixedContracts, PercentRisk }` input is proposed, default FixedContracts, and needs a separate owner go-ahead.

This section is the clearest statement that **batch-1 / sandbox testing is fixed-size**, and %-risk is future — which already conflicts with “all signals use the same risk-type sizing,” and with Ettienne’s new three-number sizer unless that becomes the new go-ahead.

### 3.3 M-INSTR — `specs/m-instr-spec.md` §9 / §9.1

Describes **CS-4 `sizeForRisk` as of an older pin**: q is computed as **1% risk on the structural stop**, then `maxQty` and the **notional cap reduce** q (Info when they bind); q never grows. Then, if not arming (chart / Data2), skip if `q × widened stop × BPV > 1% × equity`. In PT Data1 the order is armed and `_PortMM` applies deny-not-reduce. Cost floor is opt-in (`applyCostFloor`, default false). Stocks/ETFs have no cost row until approved; a floor-using study must fail loudly (`unknown-field:cost`).

**Tension with catalogue / programme:** §9 item 1 allows **reducing** q for maxQty and notional caps. Catalogue §2.1 and M-PORT P1 say size is **never shrunk** (except those two hard caps, which M-PORT rev 2.7 later carved out as the only “never-cut exceptions”).

### 3.4 M-PORT — `specs/m-port-spec.md` rev 2.7

**§0.** On single charts M-PORT is **inert** and `sizeForRisk` applies. PT only.

**§5.1 profiles (Starter default / ScaledBook):**

| Field | Starter | Scaled-book | Role |
|---|---|---|---|
| `sizing` | `RiskParity` | `RiskParity` | Alternatives: `CodeSize`, `VolTarget` |
| `riskPerTrade` | **0.005** (P1) | 0.005 | Size on **structural** `pm.R$` (PF-04 0.5%) |
| `maxTradeRisk` | **0.01** | 0.01 | Hard per-trade cap on **widened** risk; not configurable above 1% |
| `heatCap` | **0.015** | 0.04 | Combined open + new widened risk; deny, never trim |
| `clusterCap` | **0.0075** | 0.02 | Only when the cluster already holds a position (P2(c)) |
| `bookVolTarget` | 0.12 | 0.10 | VolTarget mode only |
| `maxPositions` | 2 | 6 | |
| `minContracts` | 1 | 1 | Below this after scaling ⇒ deny |
| `ddSteps` | 3/6/10% | 5/10/15% | Size multiplier; 10% starter step goes to 0 (flatten new entries) |

**§5.2 / §5.3.** Default RiskParity: `n = floor(m × riskPerTrade × book / pm.R$)` using **structural** R$. Widened risk `n × pm.R$w` is then tested against 1% / heat / cluster / total cap. **n is never recomputed downward.** `CodeSize`: `n = pm.qtyCode`, `EntryContracts = −1`; a throttle multiplier < 1 denies rather than scales. `VolTarget`: sizes from published vol and the book vol target; also **ignores qtyCode**.

**§5.4 item 0 — the 10% combined open-risk cap.** `[Input] TotalRiskCapPct`, default **10**, fraction of book, skip never cut, PT only. Caps combined **widened** open risk + newly allowed entries. **With Starter defaults, heat 1.5% always binds first**; the 10% cap only matters if heat is raised above it. Chart-only multi-strategy books **do not** get this cap (documented gap). Equity base is MM book (initial + P&L); the chart 1% skip uses `equityAvailable`, which may be broker equity — **the two bases can differ**.

**§6.** `EntryContracts > 0` applies to **every** entry of the strategy, including scale-ins. `RiskCapital` is MC margin/max-loss capital, not stop risk.

### 3.5 M-PORT add legs — `specs/m-port-add-legs-spec.md` (DRAFT r9, proposed rev 2.8, **not approved for implementation as a whole**)

Adds: post-add position risk at the new stop must stay within the **1% per-position budget**, plus heat / cluster / total caps; skip, never resize. **RiskParity 0.5% applies to the initial entry only.** Add size default `ScaleWithInitial`. `maxAddsPerPosition` default 2. R is re-based after an add (owner-approved).

### 3.6 Risk-profile decisions — `specs/m-port-risk-profiles-decisions.md`

P1 (2026-10-29): **size from the structural stop; skip if widened risk is over 1%; caps deny.** `riskPerTrade` 0.005. Size is never shrunk. On charts the 1% skip runs in `sizeForRisk`; in PT the strategy arms and the MM skips.

### 3.7 GX — `specs/generic-exit-manager-spec.md` §5

Initial 1R = \|entry fill − initial (widened) stop\| × BPV × contracts. Wrapper in PT must follow the entry signal; the entry must arm through `sizeForRisk` / `portfolioArm` with a planned stop. **§5.2** over-budget after fill: keep the position open and log a warning (owner 2026-11-11). **§5.3** planned vs actual risk % on every closed trade.

**Implementation note (code, not just spec):** the GX wrapper arms with  
`sizeForRisk(..., _PortArm.TradeBudgetFraction, ...)` i.e. it **sizes to 1%** of equity, not to M-PORT’s 0.5% `riskPerTrade`. That is a third numeric default.

### 3.8 Sandbox coding plan and test protocol

**Coding plan, owner decisions item 10:** A2-04, A2-13, A2-28, A2-32, A2-35, A2-45, A2-46 and PS-03 trade **2 contracts**. Warning when that size is used; **Error when two-contract risk exceeds 1 percent.** Same Warning/Error when a GX host’s scale exit is on.

**Test protocol §5.0 / §9 item 3:** Size as coded (**1 contract**). Initial capital **$50,000**. Skip when 1 contract × stop × BPV > 1% of equity ($500; on ES, stop > 40 ticks).

**Conflict:** programme overview §7.2 / §7.8 say batch-1 **chart tests use 2 contracts**; the test protocol and most sandbox files use **1**, except the eight files in decision 10.

No $100,000 or $10,000 chart-capital default was found in these specs. $50,000 is the only owner-set starting capital for slot runs. (A native GX-3 portfolio check earlier used a much larger PT capital and was asked to be rerun at $50k; that is run-config, not a spec default.)

---

## 4. Shared code paths

All live in `_CustomSignal.Strategy.CS` unless noted. Sandbox files inherit this via `_VolumeProfileFuturesBase` → `_VolumeProfileBase` → `_CustomSignal` (201 of 223 sandbox classes).

### 4.1 `equityAvailable` (L3594–3660) — the shared equity base

```text
protected double equityAvailable(double maxCustomRiskEquityPerPosPercent = 0.0d)
```

- Chart: `(InitialCapital + NetProfit)`, or live account equity in auto-trading, **multiplied by the fraction if it is > 0**; if the fraction is 0, the **full** equity is returned.
- **Portfolio:** if the fraction is 0, it substitutes `Portfolio.MaxRiskEquityPerPosPercent / 100` (MC’s “Max % Capital at Risk per Position,” often thought of as a 10%-class setting). If a fraction is passed (sandbox always passes `0.01` or `Cfg.riskBudgetFraction`), that fraction is used instead.
- Parameter name **`maxCustomRiskEquityPerPosPercent`** and the MC property name **mix “risk” with “equity per position.”** The same helper is then used as:
  - the **risk-dollar budget** (`equityAvailable(0.01)` vs stop-loss $), and
  - the **cash allocated to open a position** (`equityBasedPositionSize` does `positionCash / entryPrice`).

This is the root of the wording problem Ettienne is pointing at. The function is a generic “fraction of equity in dollars.” Callers decide whether that dollar amount is a **loss budget** or an **opening allocation**. `Cfg.riskBudgetFraction` is only used as the former, but the names do not make that safe.

### 4.2 The three sizers (already on the base class)

**`equityBasedPositionSize` (L4236–4276).**  
`floor(equityAvailable(allocation%) / entryPrice)` — **price only, no BigPointValue and no margin**. Correct for stocks (BPV = 1). **Wrong as a futures notional or margin cap** (notional is price × BPV; margin is a different number). `capByNotional` (L4213–4231) is the futures-aware cousin: `qty × unitNotional ≤ equityAvailable(fraction)`, with the comment “stocks: price; futures: margin per contract.” `_DeltaDivRevFuturesLELX` uses `capByNotional` with `price × BPV`.

**`riskBasedPositionSize` / `stopLossBasedPositionSize` (L4282–4330).**  
`floor(equityAvailable(risk%) / (|entry−stop| × BPV))`. This is the genuine risk-fraction sizer. `sizeForRisk` calls this first.

**`volumeBasedPositionSize` (L4337–4360).**  
`round(bars.Volume.Average(volumePeriod, volumePeriodOffset) × maxAvgVolumePercent)`. Returns **0** if `maxAvgVolumePercent ≤ 0` or there is not enough `MaxBarsBack`. Rounding is `Math.Round`, not floor. **This is the ADV cap**, but only if `bars` is a **daily** (or other ADV-equivalent) series. Passing Data1 on a 1-minute chart would average 1-minute volume, not daily volume. Legacy callers pass `m_dailyTimeFrame` with period **20** and offset **0 or 1**.

There is **no** single helper that returns `min(equity, risk, volume)`. Each legacy study does that inline.

### 4.3 `sizeForRisk` (CS-4, L4067–4119) — the “consolidated” API

1. Size on the **structural** stop at `riskFraction` via `stopLossBasedPositionSize`.
2. **Reduce** to `limits.maxQty` if set.
3. **Reduce** via `capByNotional` if `limits.maxNotionalFraction` is set.
4. `roundLots` floors to 100s, but **must not override** a binding cap (rev 2.7 Warning).
5. If **not** arming (chart or Data2) and a widened stop is given: **return 0** (skip, never a smaller qty) when `qty × widened R$ > equityAvailable(TradeBudgetFraction)` with `TradeBudgetFraction` fixed at **0.01** in `_PortArm` (`_PortMM.Function.CS` L444). This skip **ignores** the `riskFraction` used to size; the skip is always 1%.
6. If arming (PT Data1): `portfolioArm(...)` and return qty; the 1% skip is left to the MM.

**Almost nobody in sandbox calls `sizeForRisk`.** Root callers: `_CustomSignal` itself (including the GX wrapper at L4814), `_TestPortThrottle` (explicitly sizes at **0.005**), and a comment in `_DeltaDivRevFuturesLELX`.

### 4.4 M-PORT publish / decide path (layer 2)

**How a proposed size is passed (not “by reference,” but via PT portfolio dictionaries):**

1. The signal, in PT, must call `portfolioArm(side, entry, stop, qtyCode, widenedStop)` or go through `sizeForRisk` (which calls it on Data1).
2. `portfolioArm` (`_CustomSignal` L2064–2075) writes into **`MyPortfolioData`**: `pm.R$` (structural $ / contract), `pm.R$w` (widened), `pm.qtyCode` (the code size), `pm.riskNew`, `pm.side`, and `pm.state = Armed`.
3. `startPortfolio` / `portfolioBar` also publish `pm.ver`, `pm.eq`, `pm.pos`, `pm.riskOpen`, returns, optional vol, etc., whenever `PortfolioPublish` is true. Default: **`PortfolioPublish` is true whenever `ApplicationCode == Portfolio`** (L1947). So sandbox signals **do publish identity and equity in PT automatically**, but they **do not arm** a pending entry unless they call `portfolioArm`.
4. The MM (`_PortfolioRiskManager`) reads each strategy’s `PortfolioData` keys, plus MC `EntryContracts` / `AllowEntries*`. It writes **`EntryContracts`** back onto the strategy (L111): `-1` = use coded size, `0` = block every entry, `> 0` = MM size. That is the only official size channel back to the signal. Comment in `portfolioBar` L2139: *“sizing is applied by the MM through EntryContracts.”*

**What `_PortMath.Size` does with `qtyCode` (`_PortMM.Function.CS` L649–660):**

- `CodeSize`: return `-1` (honour code size). `qtyCode` is then used as `nq` for the cap checks.
- `VolTarget`: **ignores `qtyCode`**. Sizes from `bookVolTarget`, published vol, IDM.
- **`RiskParity` (default): ignores `qtyCode`.** `n = floor(mult × riskPerTrade × book / rDollar)` with **structural** `rDollar`.

Then caps (1%, heat, cluster, total 10%) **skip, never reduce** `n`.

**Layer 2 does not know, and does not apply, per-signal allocation % or ADV caps.** Those would have to be already baked into `pm.qtyCode` **and** the MM would have to run in `CodeSize` (or a new `min(proposed, book size)` mode). Under default RiskParity, a carefully computed three-number size would be **thrown away**.

---

## 5. `Cfg.riskBudgetFraction` — definition, meaning, every place that would change

### 5.1 What it is

A **plain field on a per-file `Cfg` object**, default **`0.01`**, documented as the catalogue §2.1 floor-rule budget: Ettienne 2026-10-23, **1% of equity**. It is **not** a MultiCharts `[Input]` in these files (it lives on the internal config class). Typical use:

```csharp
private bool overRiskBudget(double stopDist) {
    return Cfg.contracts * stopDist * Bars.Info.BigPointValue
           > equityAvailable(Cfg.riskBudgetFraction);
}
```

or, in later sandbox files, a local `budget(a, b)` that **hard-codes** `equityAvailable(0.01)` and never mentions the field.

**Interpretation today:** “skip this **already chosen** fixed qty if its stop-loss dollars exceed 1% of equity.” It is **not** “total money needed to open the trade,” and it does **not** compute quantity. If it were mistakenly passed into `equityBasedPositionSize`, 1% of a $50,000 account would be treated as only $500 of opening cash — that is the failure mode Ettienne is warning about, and it is what the **parameter naming** on `equityAvailable` invites.

### 5.2 Definition sites (`public double riskBudgetFraction = 0.01`)

**Root `_Test` slots (7):** `_Test3` L19, `_Test4` L31, `_Test5` L34, `_Test7` L50, `_Test8` L33, `_Test9` L34, `_Test10` L44.  
(`_Test7` comment even writes the dollar example: skip if `q × stop × $50 > 1%`.)

**Sandbox (31 files), including:**  
`_PS_01`, `_PS_02`, `_PS_05`, `_PS_07`, `_PS_08`, `_PS_12`, `_PS_13`, `_PS_19`, `_PS_21`, `_PS_22`, `_PS_24`,  
`_TS_01`, `_TS_03`, `_VW_05`, `_SW_02`, `_AV_08`, `_AV_11`,  
`_DV_02`, `_DV_08`, `_DV_15`, `_MT_01`, `_MT_02`,  
`_A2_49`, `_A2_51`, `_A2_56`, `_A2_57`, `_A2_58`, `_A2_70`,  
`_OF_01` L157, `_OF_07` L158,  
and `_A2_27_BimodalVoid Traverse` (field packed on a multi-parameter line).

Plus copies in `docs/engines-manual.md` and `specs/engines-manual-v3*.md` / `v4.md` (documentation examples, not compiled studies).

### 5.3 The much larger implicit set

Most newer sandbox entries **dropped the field** and inlined `equityAvailable(0.01)` inside `budget(...)` and/or the ScaleQty path:

```csharp
if (qty > 1 && risk > 0 && qty * risk * Bars.Info.BigPointValue > equityAvailable(0.01))
    trace(Error, "skipped: multi-contract risk exceeds 1 percent");
```

**About 122 sandbox files are 1-contract + 1% skip; 8 are 2-contract + 1% skip.** Only ~31 of those still have a named `riskBudgetFraction`. Changing the field alone would **not** change the majority.

### 5.4 Every place a three-number sizer would have to change

| Area | What changes |
|---|---|
| `_CustomSignal.equityAvailable` | Rename the parameter; split “allocation cash” from “risk budget”; do not silently substitute `MaxRiskEquityPerPosPercent` when the caller meant something else. |
| New (or restored) combined helper | `min(equityBased, riskBased, volumeBased)` with futures-correct allocation (margin vs notional — open question). Wire this into `sizeForRisk` / a new `sizeForLimits`. |
| `sizeForRisk` / `SizingLimits` | Today: risk fraction + optional maxQty + optional notional fraction. Missing: ADV cap and a required allocation fraction. `TradeBudgetFraction` is hard-coded 1% for the skip. |
| `volumeBasedPositionSize` | Callers must pass a **daily** (or defined ADV) series; period/offset defaults; `Round` vs `Floor`; 0 ⇒ skip vs clip. |
| All `Cfg.riskBudgetFraction` + `overRiskBudget` files (~38) | Replace skip-only field with three Inputs (or a shared typed config): allocation %, risk %, max ADV %. |
| All inlined `equityAvailable(0.01)` / `budget()` / `"skipped: multi-contract risk exceeds 1 percent"` sandbox files (~120 trading files + ScaleQty path in `_SandboxRules` L229–233) | Same rule, or they will diverge again. |
| Eight 2-contract files and coding-plan decision 10 | Fixed-2 is incompatible with “size = min of three” unless 2 remains a research override. |
| `_A2_69_KaufmanThreeDay` | 1 contract, **no stop, no 1% skip** (header: “Risk limit: Not applicable”). Needs an explicit decision. |
| `_GX_00_TestHost` + GX wrapper L4814 | Wrapper sizes at **1%** via `TradeBudgetFraction`, not 0.5%, and has no allocation/ADV. |
| `_OF_07` `portfolioArm(..., Cfg.contracts)` | Must arm the **computed** qty, not a fixed `Cfg.contracts`. **Every other sandbox file still needs an arm call** for PT (programme §7.5). |
| `_PortMath.Size` / M-PORT default RiskParity | Must be changed or switched to `CodeSize` / a new `min(proposed, book)` mode, or layer 1 sizes are discarded. New published keys would be needed if the MM is to see allocation/ADV caps. |
| Add-legs draft (§4) | `ScaleWithInitial` scales from initial approved n; re-specify if initial n comes from min-of-three. |
| Specs listed in §12 below | Reword so risk %, allocation %, and ADV % are three named numbers, and layer 1 vs layer 2 is explicit. |
| Tests | `tests/PortMMTests` (1% skip, deny-not-reduce, TotalRiskCap); any SandboxCompile assumptions about qty=1. |
| Engine-manual example listings | Keep in sync or they will keep teaching the old Cfg field. |

---

## 6. Signal classification (origin/main)

### 6.1 Sandbox — 223 strategy files

| Count | Class | What they do |
|---:|---|---|
| **122** | Fixed **1** contract + 1% skip | Dominant research path. Mix of `Cfg.riskBudgetFraction` and hardcoded `equityAvailable(0.01)`. |
| **8** | Fixed **2** contracts + 1% skip | `_A2_04`, `_A2_13`, `_A2_28`, `_A2_32`, `_A2_35`, `_A2_45`, `_A2_46`, `_PS_03` (matches coding-plan decision 10). |
| **2** | Trade, other | `_A2_69_KaufmanThreeDay`: `Cfg.contracts = 1`, **no risk skip**. `_GX_00_TestHost`: `Send()` at default 1 lot; GX may arm via `sizeForRisk` in the exit wrapper. |
| **72** | Journal-only / no trade (header still mentions the 1% budget) | VX (VIX unavailable), L2 (no DOM), most EX/RG/PF modules, some filters. |
| **19** | Module/filter, no entry orders | e.g. A2-15, A2-25, A2-40, A2-78, some RG/MT helpers. |

**Zero** sandbox files call `equityBasedPositionSize`, `riskBasedPositionSize`, `stopLossBasedPositionSize`, `volumeBasedPositionSize`, or (except the GX wrapper path / OF-07 arm) `sizeForRisk`.  
**One** sandbox file calls `portfolioArm`: `_OF_07_BurstExtremeBreak` L245, with **`Cfg.contracts`**, not a computed size.

### 6.2 Root Studies — 106 `*Strategy*.CS`

| Count | Class | Files / notes |
|---:|---|---|
| **5** | True **min-of-three** (Ettienne’s layer 1, already coded) | `_EpisodicPivotLE`, `_EpisodicPivotLELX`, `_EpisodicPivotHighVolumeLE`, `_EpisodicPivotHighVolumeLELX`, `_ParabolicShortSESX` |
| **5** | Equity **or** risk, toggle `RiskBasedPositionSizing` | `_SuperSmoother`, `_SuperSmootherCross`, `_AdaptiveSuperSmootherLE/SE/Cross`. Default **equity** sizing; one input `MaxRiskEquityPerPosPercent = 0.01` is reused for **both** meanings depending on the bool — another naming landmine. |
| **5** | Partial sizers | `_BreakoutBase`, `_BreakoutAutoBase`, `_TimeRangeSignal` (volume + other); `_DeltaDivRevFuturesLELX`, `...LELX2` (risk % + `capByNotional` at default allocation **1.0**, i.e. 100% of equity as a notional cap; no ADV). |
| **7** | Fixed qty + `riskBudgetFraction` skip | `_Test3`, `_Test4`, `_Test5`, `_Test7`, `_Test8`, `_Test9`, `_Test10` (slot copies of sandbox ideas). |
| **1** | `sizeForRisk` | `_TestPortThrottle` (sizes at **0.005**). |
| **~24** | Other traders | Own qty logic (`numLots`, `positionSize(`, `Contracts.Default`, etc.): `_PriceAction*`, `_KAMA`, `_SineWave`, `_TrendLine`, `_QullamaggieBase`, `_StructuralTargetPatterns`, … |
| **~57** | No entry / infrastructure | `_CustomSignal`, `_GenericExit` (exits only), `_PortfolioRiskManager*`, `_VolumeProfile*Base`, empty `_Test11`–`_Test30` slots, etc. |

### 6.3 Legacy three-sizer defaults (the closest existing “standard”)

| Study family | Allocation % | Risk % | ADV % | ADV lookback |
|---|---|---|---|---|
| Episodic Pivot (4 files) | **0.30** | **0.01** | **0.20** | 20 daily bars; offset 0 or 1 |
| `_ParabolicShortSESX` | **0.15** | **0.0075** | **0.20** | 20 daily bars; offset 0 |
| `_DeltaDivRevFuturesLELX*` | **1.00** (notional cap) | **0.01** | none | — |

Inputs are already named close to Ettienne’s model: `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent` (or `RiskPercent`), `MaximumVolumeBasedPercent`. If size == 0, they skip and journal the three component sizes. That is the pattern to reuse — after fixing the futures allocation formula and agreeing defaults.

---

## 7. Layer 2 verification (M-PORT vs the assumed “already done”)

| Question | Finding |
|---|---|
| Is there an F-PORT? | **No.** No `F-PORT` / `FPORT` string in the repo. The portfolio layer is **M-PORT** (`_PortfolioRiskManager`, `_PortMM`, spec `m-port-spec.md` rev 2.7, add-legs draft, PRs through #78 / #118-era work). |
| Does it consume per-signal proposed size? | **Only in `EPortSizing.CodeSize`.** Default **`RiskParity` recomputes** from 0.5% of book / structural `pm.R$` and **ignores `pm.qtyCode`.** `VolTarget` also ignores it. |
| How is size passed? | Signal writes `pm.qtyCode` (and R$) to **`MyPortfolioData`**. MM writes **`IStrategy.EntryContracts`**. Shared PT dictionaries, not a C# `ref`. |
| Does it use `riskBudgetFraction`? | **No.** Chart skip and MM per-trade cap use **`_PortArm.TradeBudgetFraction` (0.01)** / `maxTradeRisk` 0.01. `riskBudgetFraction` is a per-file Cfg field the MM never reads. |
| Does it know allocation % or ADV caps? | **No.** No keys, no Inputs, no checks. |
| 10% combined open-risk cap? | **Yes, implemented:** `TotalRiskCapPct` default 10, skip never reduce, widened risk, PT only. **With Starter heat 1.5%, the 10% cap almost never binds.** |
| Will current sandbox signals even reach the MM as candidates? | They publish `pm.ver` in PT automatically, but **almost none call `portfolioArm`**, so they never go `Armed`. The MM’s deny-all then leaves `AllowEntries = false`. Programme §7.5 already requires an arm call; the sandbox does not implement it (except OF-07). |
| Adds? | Production MM still refuses same-direction adds (“in position”). Add-legs is a **draft**, not approved as a whole. |

**Gaps the three-number signal sizer creates for the portfolio layer:**

1. **Double sizing if RiskParity stays the default.** Layer 1 sizes to (e.g.) 1% risk and 30% allocation; layer 2 throws that away and sizes to 0.5% of **book** on structural R$. The same trade is not “adjusted”; it is **replaced**.
2. **CodeSize would honour the proposal, but then book throttles cannot shrink it** — they can only skip (`throttle under CodeSize` when `mult < 1`). There is no “take min(proposed, book-appropriate n)” mode today.
3. **No way to apply a book-level ADV or allocation check**, or to see that two signals are both clipping to the same name’s ADV.
4. **Equity bases differ:** signal `equityAvailable` (chart capital, or account equity, times a fraction) vs MM `book = Σ pm.eq` (and total-cap comment: these can disagree with broker equity).
5. **Widened-stop 1% skip vs risk-% sizing:** if layer 1 already sizes on the structural stop at 1% risk, a cost-floor widening can still trip the “never shrink, skip if > 1%” rule and throw the trade away — same P1 behaviour, now more visible because size is no longer a fixed 1 lot.
6. **Starter heat 1.5% vs several signals each allowed 1% risk:** two concurrent 1%-risk positions already exceed Starter heat, so the second is denied. That may be intended, but it should be stated when introducing per-signal 1% sizing into a 1.5% heat book.
7. **`EntryContracts > 0` applies to every entry including adds** (m-port-spec §6). A new per-bar computed qty must be re-armed every bar; add size policy (`ScaleWithInitial` vs `CodeQty`) must be restated.
8. **PT “Max % Capital at Risk per Position”** can still silently drop an MM-approved order (documented; studies cannot read the setting). If allocation % and this MC setting both mean “capital for the position,” they will confuse operators unless they are documented as distinct.

---

## 8. Spec-vs-spec and spec-vs-code inconsistencies (top issues)

1. **Risk % used to size vs only used to skip.** Catalogue / protocol / most code: fixed qty, 1% is a skip. M-INSTR §9 and `sizeForRisk`: 1% **computes** qty. M-PORT: **0.5% computes**, 1% skips. GX wrapper: **1% computes**. Programme §7.8: fixed 2 lots on charts, RiskParity in PT, %-risk is future.
2. **0.5% vs 1%.** PF-04 / Starter `riskPerTrade` is 0.5%. The “user rule” skip is 1%. Easy to read as one number.
3. **1 vs 2 contract test size.** Programme §7.2 / §7.8: 2. Protocol §5.0: 1. Coding plan: 1, except eight files at 2.
4. **Never-shrink vs maxQty / notional reduce.** Carved out in M-PORT rev 2.7, still easy to misread in catalogue §2.1 and M-INSTR §9.
5. **`equityAvailable` / `MaxRiskEquityPerPosPercent` / `riskBudgetFraction` names** collapse allocation and risk into one “risk equity” idea.
6. **`equityBasedPositionSize` is stock-priced**, not futures margin/notional.
7. **Sandbox does not call `sizeForRisk` / `portfolioArm`**, contrary to programme §7.5.
8. **Cost-floor opt-in default false** (M-INSTR §9) vs batch-1 “turn it on in `Create()`” (programme §4). Many older sandbox files still fall back to 1 tick if no cost row (M-INSTR §9.1 rule 4–8, migration doc).
9. **No ADV rule in any of the “official” research specs** (catalogue, programme, M-PORT, GX, sandbox protocol). The 20% ADV rule lives only in legacy stock studies and now in Ettienne’s required model.
10. **Add-legs** is still a draft; production MM refuses adds.

---

## 9. Proposed spec rewording (do not edit the repo in this audit)

Suggest a short **shared “Position sizing” section** (new `specs/position-sizing-spec.md`, or a new § in the programme overview) that the other docs point to, so the three numbers and two layers are not restated incompatibly.

**Sections to change, once Ettienne answers the questions in §10:**

| Doc | Sections | Reword to |
|---|---|---|
| New or `00-programme-overview.md` | New § (or replace §7.8) | Layer 1: size = min(allocation, stop-risk, ADV). Name the Inputs, defaults, futures allocation basis, rounding, and 0-size policy. Layer 2: what the MM may do to that proposal. Retire “FUTURE / batch 1 stays at fixed 2 lots” or mark it as a temporary test override. |
| `00-programme-overview.md` | §4, §7.2, §7.5, §7.7 | §4: keep cost-floor / never-shrink-for-the-floor, but say the **sizer** uses structural R$ and the **skip** uses widened R$ against the risk %. §7.2: T1 split follows **actual** qty after both layers, not “test size is 2.” §7.5: arm with the **layer-1 qty** as `qtyCode`; state whether MM is CodeSize or min(proposed, book). §7.7: adds vs the three caps. |
| `trading-idea-catalogue.md` | §2.1, §6.1 item 7, PF-04 | §2.1: split “allocation %,” “risk %,” and “ADV %”; stop saying the only size rule is “never shrink, skip at 1%” without the sizer. Keep the cost floor. Clarify that PF-04 0.5% and PF-06 12% vol are **layer 2 / book** rules, not a substitute for layer 1. |
| `m-instr-spec.md` | §9 / §9.1 | Describe the combined sizer, not only “q = 1% then reduce.” Keep loud failure for missing cost rows. State the futures allocation unit. |
| `m-port-spec.md` | §0, §5.1–§5.4, §6 | Explicit two-layer contract: what is read (`pm.qtyCode`, maybe new keys), default mode so layer 1 is not discarded, how 10% / heat / 1% interact with a pre-sized qty, equity-base note. |
| `m-port-add-legs-spec.md` | §3, §4 (when that draft is revived) | Add size relative to a three-number initial qty; per-position 1% is the risk cap, not an allocation. |
| `m-port-risk-profiles-decisions.md` / draft | P1 note | P1 remains “size on structural, skip if widened > 1%, caps deny” — add that “size on structural” is layer 1’s risk leg, and layer 2 must not silently replace it unless that is decided. |
| `generic-exit-manager-spec.md` | §5, wrapper arm | Wrapper should arm with the entry’s layer-1 qty / risk %, not hard-coded `TradeBudgetFraction` 1% sizing. |
| `sandbox-coding-plan.md` | Decision 10, “PF and PS sizing” | 2-lot research override vs the new sizer; PF still must not quietly add Inputs to `_PortMM` unless layer 2 needs new keys. |
| `sandbox-test-protocol.md` | §5.0, §9 | Capital still $50,000 unless changed; record allocation %, risk %, ADV %, computed qty, and skip reasons — not “size as coded (1 contract)” as the only rule. |
| Engine manuals | Example `Cfg.riskBudgetFraction` blocks | Replace with the three named fields or point at the new section, or examples will keep cloning the old skip-only field. |

**Suggested wording (draft, for Ettienne to edit):**

> Each signal computes a **proposed size** as the minimum of: (1) **equity allocation** — the maximum account equity that may be committed to the position (unit: \[margin / notional / share notional — TBD\]); (2) **risk** — contracts or shares such that a hit of the **structural** stop would lose about **risk %** of equity; (3) **liquidity** — **max %** (default 20%) of **average daily volume** (lookback and series TBD). Minimum size is 1 contract or 1 share after rounding; if any cap produces 0, the trade is skipped and logged, not forced to 1, unless Ettienne chooses otherwise. A cost-floor **widening** of the stop does not increase size; if the already-chosen size would then lose more than the risk % (today’s 1% cap) of equity, the trade is skipped, not reduced.  
> In Portfolio Trader the signal publishes that proposed size as `pm.qtyCode` together with structural and widened R$. The portfolio money manager may only **reduce or deny** that proposal under book rules (heat, cluster, total open-risk cap default 10%, per-trade widened cap, throttles, max positions). It must not **raise** size above the proposal, and it must not **ignore** the proposal (today’s default RiskParity would). Chart runs have no book coordinator; only the per-signal three caps apply.

---

## 10. Open questions for Ettienne

**Layer 1 — the three numbers**

1. **Input names and defaults.** Reuse `MaximumEquityPerPosPercent`, `RiskBasedEntryPercent`, `MaximumVolumeBasedPercent` (legacy), or new names (`AllocationFraction`, `RiskFraction`, `MaxAdvFraction`)? Defaults today disagree: allocation **15% / 30% / 100%**, risk **0.75% / 1%**, ADV **20%**. What should the shared defaults be? Is risk % still 1% (catalogue) or 0.5% (PF-04 / M-PORT size)?
2. **Are these `[Input]`s on every signal**, or protected config like other engine settings, or a single base-class Input set?
3. **ADV lookback and source.** Legacy uses **20 daily bars**, offset 0 or 1, via a **daily DataN** series and `Volume.Average`. Confirm length, offset (include or exclude the current day), and series (daily bars vs session/RTH volume vs a 1-minute sum). What if there is no daily series on the chart? What if volume is 0 or MaxBarsBack is too short (today the volume leg returns 0 ⇒ skip)?
4. **Futures allocation basis.** `equityBasedPositionSize` divides cash by **raw price** (stock shares). For futures, is the cap **initial margin per contract**, **full notional (price × BigPointValue)**, or something else? Micros vs full-size (MES/MNQ vs ES/NQ): same percentages, or different?
5. **Stocks / ETFs (LE-01…LE-07, SPY).** Same three numbers? Round lots (100s) on or off? Cost rows still required before a floor-using run (M-INSTR §9.1 rule 5).
6. **Rounding and the zero-size case.** Floor (risk/allocation today) vs Round (volume today)? If min-of-three is 0, **skip** (legacy and current 1% rule) or **force 1**? If the liquidity cap wants 0.4 contracts, skip rather than clip to 1?
7. **Cost floor vs sizer.** Keep P1: size on structural, skip if widened risk exceeds the risk %? Or size on the widened stop (which shrinks size — previously rejected)?
8. **Fixed-size test override.** Keep a `SizingMode.FixedContracts` (1 or 2 lots) for mechanics tests, with the three-number sizer as default or as opt-in?

**Layer 2 — portfolio**

9. **How should the MM treat the proposed size?** (a) `CodeSize` — honour it, only skip on book caps; (b) new mode **`n = min(proposed, RiskParity/VolTarget)`**; (c) keep recomputing (status quo) and treat layer 1 as chart-only. (a) or (b) is required for “the portfolio signal takes each signal’s proposed size and adjusts it.” Status quo fails that.
10. **Interaction with the 10% combined open-risk cap** and Starter **1.5% heat**. Should heat stay 1.5% once signals can each propose 1% risk? Should the 10% cap stay an outer ceiling that rarely binds, or become the working book cap?
11. **One allocation % per signal vs a book budget.** If five signals each allow 30% allocation, nothing in M-PORT prevents 150% gross allocation; only stop-risk heat/cluster/10% bind. Is that intended?
12. **Adds / scale-ins.** Leave add-legs as draft? If enabled, is add size a fresh min-of-three, a fraction of the initial proposed size (`ScaleWithInitial`), and is the 1% cap on **post-add position risk** still the rule?
13. **Equity base.** Chart `$50,000` Initial Capital vs PT book Σ `pm.eq` vs live account equity vs `MaxRiskEquityPerPosPercent`. Which does each of the three numbers use, and should they be forced to the same base in PT?
14. **Sandbox PT arming.** Require every trading sandbox file to call `portfolioArm` / `sizeForRisk` (programme §7.5) as part of this work, or later?

**Wording of `riskBudgetFraction`**

15. Confirm the intended reading: it is **only** the stop-loss risk budget (current behaviour), **not** opening cash. If yes, rename it to `RiskFraction` (or similar) and keep allocation as a **separate** field, so `equityAvailable` is never asked to mean both.

---

## 11. Method notes

- Read-only worktree `/workspace/sizing-main` at `origin/main` `3d5a2e4`. `/workspace/gxc` was not used for edits; other worktrees were left alone.
- Classification used source patterns (`riskBudgetFraction`, `equityAvailable(0.01)`, `budget(`, `ScaleQty`, `Send(2)`, the three base sizers, `sizeForRisk`, `portfolioArm`, presence of entry orders). A few “journal-only” files still contain the standard 1% header boilerplate from the sandbox template; they do not send entries.
- Supporting inventories: `/workspace/sizing-audit/excerpts/`.

