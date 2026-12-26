# KD-09 (= RG-09 rev 3.1 module form) · Family-count confluence filter (Fibonacci family confluence) — gate module spec

> **Percent inputs are fractions (0–1), per PR #200.** KD-09 has no percentage inputs of its own. The host's sizing inputs are fractions (`RiskPct` 0.01, `AllocationPct` 0 = class default, `MaxAdvPct` 0.2, `TotalRiskCapPct` 0.1). Tolerances (`Kd09TolAtr` 0.3, `Kd09DisagreeMaxAtr` 1.0) are multiples of ATR, not percentages.

**Rev 1.0 (draft), Saturday 26 Dec 2026 (CT).** First Batch 2 spec for KD-09, written for Coder's spec review. Checked against `origin/main` @ `679d4a1`: `specs/m-dvp-spec.md` rev 6.4 (§5 lattice, §6 confluence, §10.4 RG-09 / KD-09 row), `specs/trading-idea-catalogue.md` (RG-09 §3.9, KD-09 §3.16, §5.3), `specs/strategies/00-programme-overview.md` rev 1.21, spec 07 (PS-25), and the live code (`_DvpEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_EntryGates.Function.CS`, `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS`). Every class, method, property and enum named below was read on that commit. Docs only.

## 1. Purpose and edge (with sources)
- **Kind.** KD-09 is a **gate module, not an entry** (Cat. RG-09 title: "module, not an entry"; §3.16: KD-09 = gate, alias of RG-09 for traceability). It places no orders and has no direction. It decides whether a host's accepted event rail passes.
- **Hypothesis.** Confluence does not choose direction; conditional on **acceptance** (PS-25) a three-family rail that is broken and accepted is a more significant re-rating (Cat. RG-09).
- **Source.** Keller B5 Ch 1.4 (loc 430–473), 2.4 (loc 665–710), 7.2 (loc 5180–5201), 8.3 rule 3 (census) and rule 7 (hypothesis); 7.1 #32/#33, 7.4 #38, Appendix F (weights withdrawn) (Cat. KD-09).
- **Evidence.** One-bar hold **C, inadmissible as evidence** (admissible test = A2-33 matched controls): 3 families 86.5% vs 1 family 79.1% FX; 85.4% vs 79.1% crypto; 2 families add nothing (78.8% / 78.7%) (loc 665–710). **E (0/−) for trade geometry:** 3-family exhibits MFE/MAE 0.58–0.80 (loc 5180); book: "do not buy confluence as an entry filter". [GAP: 7.3 #36/#37 and 7.4 #38 tables unread.] **FX/crypto only · no true delta · ES prior 0**.
- **Holm: no.** KD-09 is not a Holm member; the filter never modifies PS-25's primary unless pre-registered before the read (hidden-trial list item 4, Cat. §3.16).
- **Superseded rule.** KD-09 replaces KD-03 arms A and C, with confTol fixed at 0.3 ATR (the confTol sweep is not run); arm B (≤ 1 family) stays as KD-09's contrast arm. The KD batch runs only KD-09 (Cat. RG-09).

## 2. Instruments and timeframes
As the host (spec 07 §2): ES (MES for live sizing), 15m Data1 primary, ETH primary, unadjusted @ES, chart start 2016-01-01 (m-dvp Q21). KD-09 reads the same DVP stream as the host's event rail (Data1 for PS-25).

## Current code on `main` (checked on `origin/main` @ `679d4a1`)
| Item | Target (this spec) | Code on `main` |
|---|---|---|
| File | Host-integrated gate inside the PS-25 host (§3) | `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS`, class `_KD_09_FamilyCountConfluence : _VolumeProfileFuturesBase`, header "Non-trading signal: Family-count filter. It does not enter." |
| Query | `dvpFamiliesAt(ds, eventRailPrice, 0.3, out fam, out nRanges)` on the host's event rail, only after acceptance | Once per Globex day: `dvpFamiliesAt(1, Bars.Close[0], out fam, out ranges)` at the **close**, journaled "KD-09 families … ranges …. Filter only, no order." |
| ≥ 2 ranges rule | In-module: lattice counts only if nRanges ≥ 2 | Not applied |
| Disagreement veto | §4 rule 4, **[GAP]** | Not applied ("The disagreement veto is not a separate order.") |
| Arms | `EKd09Arm` | None; no `[Input]` besides `TraceLevel` |
| Shared gate | Not `EEntryGate.ThreeFamily` | `EEntryGate.ThreeFamily` (`_EntryGates.Function.CS`) allows when `families >= 3` from `dvpFamiliesAt(1, Bars.Close[0], 0.3, …)` at the close; it has no ≥ 2-range rule, no veto and no acceptance condition, so it is **not** KD-09 |

## 3. Engines and module form
- **Module form.** m-dvp §10.4 and catalogue §3.16 describe KD-09 as a consumer rule owned by the module ("≥ 2 ranges in-module"), run as `GateModule = "KD-09"` on the KD batch `_Test2` host, which is PS-25 (KD-01). The catalogue's sandbox interfaces `IEntryRule` / `IGateModule` are marked "(spec only)" and do not exist in code. **Decision for this spec:** KD-09 is a **host-integrated gate**: a small MC-free static rule class (proposed name `_Kd09Gate`) compiled into the PS-25 sandbox file, called by the host after acceptance. It is not a separate trading signal and adds no root file. The existing non-trading `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS` stays as a diagnostic; whether it is upgraded to journal the full KD-09 decision is §14 item 2. Sandbox files are not in `PLStudies.csproj`; if Coder instead puts the rule in a root `.Function.CS`, that file needs a `Compile Include`.
- **M-DVP** with the lattice on (`DvpConfig.useFib = true`, default): without the lattice no cluster has 3 families (m-dvp §2).
- **Host API used (verified):**
  - `void dvpFamiliesAt(int ds, double price, double tolAtr, out int families, out int nRanges)` — DV-6.4 point query: distinct families and distinct lattice ranges among candidates within tolAtr × ATR(t−1) of price (inclusive), without clustering. `families` counts {manifold, sigma, lattice}; the lattice counts as a family when ≥ 1 range is within tolerance (engine rule), and `nRanges` is the distinct range count.
  - `void dvpFamiliesAt(int ds, double price, out int families, out int nRanges)` — same with `tolAtr = DvpConfig.confTol` (0.30).
  - `IReadOnlyList<LevelRef> dvpRails(int ds)` — includes the lattice levels as `ELevelKind.DvpFib`; the range id is in `LevelRef.tag`, which ends `R{j}` (j = range + 1, `DvpLattice.Tag`). Manifold rails are `DvpPoc`, `DvpVah`, `DvpVal`, `DvpHvn`, `DvpLvn`. The list is reused by the next call.
  - `DvpSnapshot dvpSnapshot(int ds)` — `atr` (ATR(t−1), `Gate0Atr(20)`).
- **Engine unchanged.** The frozen engine family rule stays ≥ 1 range; KD-09's ≥ 2 ranges is applied inside the module only (m-dvp DV-6.3).

## 4. Gate rules (on the host's event rail; only after acceptance; no direction)
Let P = the host's event rail price (PS-25: the VAH/VAL or POC rail) on the acceptance bar, from the fit ending t−1.
1. **Family count at 0.3 ATR.** `dvpFamiliesAt(ds, P, Kd09TolAtr, out famEngine, out nRanges)`, `Kd09TolAtr` = 0.3 (fixed; no confTol sweep).
2. **Lattice family in-module.** The lattice counts as a family only if **≥ 2 distinct anchored ranges** name a price within 0.3 ATR, i.e. `nRanges ≥ Kd09MinRanges` (2). The engine counts the lattice as a family when ≥ 1 range is within tolerance, so `nRanges ≥ 1` exactly when the lattice family is present in `famEngine`. The module therefore uses `fam = famEngine − 1` when `nRanges == 1`, and `fam = famEngine` otherwise (0 or ≥ 2 ranges). No other API is needed.
3. **Pass** if `fam ≥ 3`.
4. **Disagreement veto (#38):** the lattice (≥ 2 ranges) names a price within **0.3–1.0 ATR [GAP, pending the 7.1–7.4 re-read]** of a manifold rail but not within 0.3 ATR. Operational reading (**PROPOSED**): there is a `DvpFib` level L with 0.3 × ATR < |L − M| ≤ `Kd09DisagreeMaxAtr` × ATR for a manifold rail M, and the `DvpFib` levels in that band come from ≥ 2 distinct ranges (range id from the tag suffix `R{j}`). Which manifold rail M (the event rail, or any manifold rail) is part of the [GAP].
5. **Report-only.** The 1.00/0.77 VA/POC weighted score is report-only (1.00/0.80 never used) (m-dvp DV-1.3, DV-6.5).
6. **Arms** (pre-registered: {fam ≥ 3, fam ≤ 1, veto-only}):
   - `Off` (default on PS-25): journal the decision, never block.
   - `FamGe3`: pass only if fam ≥ 3 and not vetoed.
   - `FamLe1`: arm B contrast, pass only if fam ≤ 1.
   - `VetoOnly`: pass unless the disagreement veto fires.
7. **Timing.** Evaluated once, on the acceptance bar, before the host arms its entry stop. A blocked setup is skipped and logged at Info.

## 5. Trade management and exits (dedicated)
KD-09 has none: it never opens, sizes or closes a position. The host's exits (spec 07 §5: EX-05 trail + 41-bar time stop, invalidation) are unchanged by the gate. Close-based `_GenericExit` break-even and `ETrailStart.AtTrigger` rules stay as the host specifies; `_GenericExit` is unchanged.

### 5a. Short side, rule by rule
Side-blind: the same family count and veto apply to a short host setup on its event rail (VAL or POC). No short-specific rule.

## 6. Sizing, risk and M-PORT
KD-09 does not size. The host uses the #159 shared three-cap sizer (`ThreeCap`, daily series via `AdvDataStream`), M-PORT `MinOfProposed` with `TieBreakSeed`, and logs skipped entries at Info with reason, risk$ and cap (spec 07 §6). A KD-09 block is a host skip: `PS-25 SKIP kd09-<arm>: fam() nRanges() veto() risk$()`.

## 7. Session, news, holiday and roll handling
As the host (spec 07 §7). KD-09 is not evaluated when the host skips for `warming`, no fit, or a roll window, because there is no accepted event then. The host's cost-floor rule applies: a symbol with no cost row logs one startup `Warning` and keeps running with stops unchanged (Ettienne 2026-12-20).

## 8. Native inputs (header §17)
Declared on the **host** (PS-25), individual native `[Input]`s; header §17 describes each.
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Kd09Arm` | enum `EKd09Arm { Off, FamGe3, FamLe1, VetoOnly }` | Off | — | enum | Fixed (ablation) | Which KD-09 arm gates the host; Off journals only |
| `Kd09TolAtr` | double | 0.3 | × ATR | fixed | Fixed (rev 3.1) | Family-count tolerance |
| `Kd09MinRanges` | int | 2 | ranges | fixed | Fixed (rev 3.1) | Lattice counts only with ≥ 2 distinct ranges |
| `Kd09DisagreeMaxAtr` | double | 1.0 | × ATR | fixed | Fixed (**[GAP]**) | Outer edge of the disagreement band |

```csharp
public enum EKd09Arm { Off, FamGe3, FamLe1, VetoOnly }   // default Off
```

## 9. Logging
Per-line `File.AppendAllText` through the base trace. On every accepted host setup: `KD-09 GATE host(PS-25) side() arm() railKind() rail() famEngine() nRanges() fam() veto() pass() tolAtr() atr()`, journaled whether or not the arm blocks. A block adds the host's Info skip line (§6).

## 10. Test plan
- **Gates.** As PS-25: PR-D9 degree calibration (online `SelfCalibrate`, rev 6) and G0-d: `DvpConf` scored by A2-33; KD-09 inherits PS-25's gates (Cat. RG-09).
- **Tests (Cat. RG-09).** (1) Replicate the census on ES: one-bar hold by family count with a matched-control rail (A2-33 style). (2) The book's falsifier: median 40-bar MAE of held 3-family vs held 1-family interactions. (3) Accepted only if it beats unfiltered PS-25 on net expectancy **and** a random-subsample filter with the same pass rate.
- **Off-MC tests.** Lattice with 1 range not counted; 2 ranges counted; fam ≥ 3 pass; arm B ≤ 1; veto band edges (exactly 0.3 ATR is "within 0.3", exactly 1.0 ATR is inside the band — inclusive reading **PROPOSED**); `Off` never blocks.

## 11. Acceptance criteria
Cat. KD-09 kill: no lift over a random-subsample filter with the same pass rate; or population #38 40-bar MAE not larger than all three-family MAE (rule-7 falsifier); or A2-33 `DvpConf` |t| < 2. Plus Prog §6 for the host.

## 12. Implementation checklist
- [ ] MC-free rule class (proposed `_Kd09Gate`) inside the PS-25 sandbox file; no root file, no `PLStudies.csproj` change.
- [ ] Host inputs §8; call after acceptance on the event rail; `Off` default.
- [ ] ≥ 2-range rule in-module; disagreement veto as §4 rule 4 with the [GAP] noted.
- [ ] Journal line §9; Info skip on block.
- [ ] Off-MC tests §10.

## 13. Header mapping
KD-09 is a filter on the host's event rail after acceptance: count the manifold, sigma and lattice families within 0.3 ATR, counting the lattice only when ≥ 2 ranges agree; pass at 3 families; veto when ≥ 2 lattice ranges name a price 0.3–1.0 ATR from a manifold rail. It places no orders.

## 14. Open questions for Ettienne
1. **Disagreement veto [GAP].** The 0.3–1.0 ATR band is still marked [GAP, pending the 7.1–7.4 re-read] in the catalogue. Also: is the band measured from the event rail only, or from any manifold rail? Until decided, `VetoOnly` and the veto inside `FamGe3` are provisional.
2. **Module home.** Host-integrated rule inside PS-25 (this spec), or upgrade the standalone `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS` diagnostic as well?
3. ~~Lattice-present test~~ Not needed: `nRanges ≥ 1` identifies the lattice family (§4 rule 2).
4. **Band edges.** Inclusive at 1.0 ATR? (Proposed inclusive.)
5. **Arm registration.** Confirm `Off` is the PS-25 default so the primary stays unfiltered (hidden-trial item 4).

## 15. Sources
Cat. RG-09 (§3.9), KD-09 (§3.16), §5.3, A2-33; `specs/m-dvp-spec.md` rev 6.4 §5, §6, §10, §10.4; `specs/strategies/00-programme-overview.md` rev 1.21; spec 07; code on `origin/main` @ `679d4a1`: `_DvpEngine.Function.CS` (`DvpConfluence.FamiliesAt`, `DvpLattice.Tag`), `_CustomSignal.Strategy.CS` (`dvpFamiliesAt`, `dvpRails`), `_EntryGates.Function.CS`, `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS`.
