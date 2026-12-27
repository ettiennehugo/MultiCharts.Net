# KD-09 (= RG-09 rev 3.1 module form) · Family-count confluence filter (Fibonacci family confluence) — gate module spec

> **Percent inputs are fractions (0–1), per PR #200.** KD-09 has no percentage inputs of its own. The host's sizing inputs are fractions (`RiskPct` 0.01, `AllocationPct` 0 = class default, `MaxAdvPct` 0.2, `TotalRiskCapPct` 0.1). Tolerances (`Kd09TolAtr` 0.3, `Kd09DisagreeMaxAtr` 1.0) are multiples of ATR, not percentages.

**Rev 1.2 (locked), Saturday 26 Dec 2026 (CT).** Rev 1.2 locks Ettienne's §14 rulings of 2026-12-26 for KD-09: `Kd09Arm = Off` is the default on PS-25, so PS-25's primary run stays unfiltered; KD-09 is the host-integrated `_Kd09Gate` inside PS-25 only, and the standalone `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS` diagnostic is left untouched; the 0.3–1.0 ATR disagreement veto band is measured from the **event rail only**; the outer edge at 1.0 ATR is **inclusive** (`0.3 × ATR < d ≤ 1.0 × ATR`). §14 now lists the locked decisions; 0 open questions remain.

**Rev 1.1 (draft), Saturday 26 Dec 2026 (CT).** Rev 1.1 answers Coder's read-only technical review of Draft PR #249 (`f96cf29`): `_Kd09Gate` is `internal` and tested off-MC through a `PS25_OFFMC` guard and `tests/Ps25Tests` (B4); the host stream is `ds = signalDs()` (B1); range identity is parsed from the `LevelRef.tag` suffix `R{j}` (gap 6); `famEngine == 0` is not evaluable (gap 7); the merged IND-03 KD-09 badge is marked display-only (gap 5); the fixed KD-09 values become constants; the standalone KD-09 diagnostic and KD-01 stay no-order layers (gap 14). §16 maps every finding to where it is resolved. **Rev 1.0 (draft), Saturday 26 Dec 2026 (CT).** First Batch 2 spec for KD-09, written for Coder's spec review. Checked against `origin/main` @ `679d4a1`: `specs/m-dvp-spec.md` rev 6.4 (§5 lattice, §6 confluence, §10.4 RG-09 / KD-09 row), `specs/trading-idea-catalogue.md` (RG-09 §3.9, KD-09 §3.16, §5.3), `specs/strategies/00-programme-overview.md` rev 1.21, spec 07 (PS-25), and the live code (`_DvpEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_EntryGates.Function.CS`, `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS`). Every class, method, property and enum named below was read on that commit. Docs only.

## 1. Purpose and edge (with sources)
- **Kind.** KD-09 is a **gate module, not an entry** (Cat. RG-09 title: "module, not an entry"; §3.16: KD-09 = gate, alias of RG-09 for traceability). It places no orders and has no direction. It decides whether a host's accepted event rail passes.
- **Hypothesis.** Confluence does not choose direction; conditional on **acceptance** (PS-25) a three-family rail that is broken and accepted is a more significant re-rating (Cat. RG-09).
- **Source.** Keller B5 Ch 1.4 (loc 430–473), 2.4 (loc 665–710), 7.2 (loc 5180–5201), 8.3 rule 3 (census) and rule 7 (hypothesis); 7.1 #32/#33, 7.4 #38, Appendix F (weights withdrawn) (Cat. KD-09).
- **Evidence.** One-bar hold **C, inadmissible as evidence** (admissible test = A2-33 matched controls): 3 families 86.5% vs 1 family 79.1% FX; 85.4% vs 79.1% crypto; 2 families add nothing (78.8% / 78.7%) (loc 665–710). **E (0/−) for trade geometry:** 3-family exhibits MFE/MAE 0.58–0.80 (loc 5180); book: "do not buy confluence as an entry filter". [GAP: 7.3 #36/#37 and 7.4 #38 tables unread.] **FX/crypto only · no true delta · ES prior 0**.
- **Holm: no.** KD-09 is not a Holm member; the filter never modifies PS-25's primary unless pre-registered before the read (hidden-trial list item 4, Cat. §3.16).
- **Superseded rule.** KD-09 replaces KD-03 arms A and C, with confTol fixed at 0.3 ATR (the confTol sweep is not run); arm B (≤ 1 family) stays as KD-09's contrast arm. The KD batch runs only KD-09 (Cat. RG-09).

## 2. Instruments and timeframes
As the host (spec 07 §2): ES (MES for live sizing), 15m Data1 primary, RTH trading (spec 07 §7, locked Ettienne 2026-12-26), unadjusted @ES, chart start 2016-01-01 (m-dvp Q21). KD-09 reads the same DVP stream as the host's event rail: `ds = signalDs()` (Data1 for PS-25; Data2, the 15-minute stream, when MT-07 / KD-05 run the PS-25 rule, spec 07 §2, B1). Every KD-09 DVP call uses that `ds`.

## Current code on `main` (checked on `origin/main` @ `679d4a1`)
| Item | Target (this spec) | Code on `main` |
|---|---|---|
| File | Host-integrated gate inside the PS-25 host (§3) | `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS`, class `_KD_09_FamilyCountConfluence : _VolumeProfileFuturesBase`, header "Non-trading signal: Family-count filter. It does not enter." |
| Query | `dvpFamiliesAt(ds, eventRailPrice, 0.3, out fam, out nRanges)` on the host's event rail, only after acceptance | Once per Globex day: `dvpFamiliesAt(1, Bars.Close[0], out fam, out ranges)` at the **close**, journaled "KD-09 families … ranges …. Filter only, no order." |
| ≥ 2 ranges rule | In-module: lattice counts only if nRanges ≥ 2 | Not applied |
| Disagreement veto | §4 rule 4, locked (event rail only, 1.0 ATR inclusive; Ettienne 2026-12-26) | Not applied ("The disagreement veto is not a separate order.") |
| Arms | `EKd09Arm` | None; no `[Input]` besides `TraceLevel` |
| Shared gate | Not `EEntryGate.ThreeFamily` | `EEntryGate.ThreeFamily` (`_EntryGates.Function.CS`) allows when `families >= 3` from `dvpFamiliesAt(1, Bars.Close[0], 0.3, …)` at the close; it has no ≥ 2-range rule, no veto and no acceptance condition, so it is **not** KD-09 |

## 3. Engines and module form
- **Module form.** m-dvp §10.4 and catalogue §3.16 describe KD-09 as a consumer rule owned by the module ("≥ 2 ranges in-module"), run as `GateModule = "KD-09"` on the KD batch `_Test2` host, which is PS-25 (KD-01). The catalogue's sandbox interfaces `IEntryRule` / `IGateModule` are marked "(spec only)" and do not exist in code. **Decision for this spec:** KD-09 is a **host-integrated gate**: a small MC-free static rule class `internal static class _Kd09Gate` compiled into the PS-25 sandbox file, called by the host after acceptance. **It must be `internal` (rev 1.1, B4):** `RepoLint` `PublicClasses` / `ClassStemProblem` (`tests/RepoLintTests/Program.cs:245–264`) and `SandboxCompile` (`tests/SandboxCompile/Program.cs:49–51`) require exactly one public class per sandbox file, matching the file stem, as the existing `internal static class _Ps01Rules`, `_Ps02Rules` and `_Of01Rules` do. The rule class sits outside `#if !PS25_OFFMC`, and the strategy class inside it, as PS-02 does (`sandbox/_PS_02_BalanceBreakClose.Strategy.CS:371, :640`). `tests/Ps25Tests` defines `PS25_OFFMC` and copies the sandbox file into `tests/Ps25Tests/Generated/` with its own `gen.sh` (as `tests/Ps02Tests/gen.sh`), because `RepoLint` forbids a `<Compile Include>` that points into `sandbox/` (`tests/RepoLintTests/Program.cs:305`). A slot copy renames the public class to `_TestNN`; if slot copies are compiled together, the internal `_Kd09Gate` is renamed too. It is not a separate trading signal and adds no root file. The existing non-trading `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS` stays as a diagnostic and is **left untouched** (locked, Ettienne 2026-12-26, §14 item 2): KD-09 is built as the host-integrated `_Kd09Gate` inside PS-25 only. (Rev 1.1, gap 14, recorded that if it were ever upgraded it would have to stay a no-order layer, header "Size: none: this module sends no order (a journal / veto layer).", and must not declare a second `_Kd09Gate`; that upgrade is not part of this build.) `sandbox/_KD_01_AcceptBeyondRail.Strategy.CS` (KD-01, "Non-trading signal: Same entry as PS-25. This file does not send a second order.", "Size: none") is the no-order layer of the PS-25 entry and is not changed by this spec. Sandbox files are not in `PLStudies.csproj`; if Coder instead puts the rule in a root `.Function.CS`, that file needs a `Compile Include`.
- **M-DVP** with the lattice on (`DvpConfig.useFib = true`, default): without the lattice no cluster has 3 families (m-dvp §2).
- **Host API used (verified):**
  - `void dvpFamiliesAt(int ds, double price, double tolAtr, out int families, out int nRanges)` — DV-6.4 point query: distinct families and distinct lattice ranges among candidates within tolAtr × ATR(t−1) of price (inclusive), without clustering. `families` counts {manifold, sigma, lattice}; the lattice counts as a family when ≥ 1 range is within tolerance (engine rule), and `nRanges` is the distinct range count.
  - `void dvpFamiliesAt(int ds, double price, out int families, out int nRanges)` — same with `tolAtr = DvpConfig.confTol` (0.30).
  - `IReadOnlyList<LevelRef> dvpRails(int ds)` — includes the lattice levels as `ELevelKind.DvpFib`; the range id is in `LevelRef.tag`, which ends `R{j}` (j = range + 1, `DvpLattice.Tag`, `_DvpEngine.Function.CS:2336–2341`: `DVP{ds}:{t-1}:d{deg}:DvpFib{f:+0.000}R{j}`). `LevelRef.quality` is the family count, not the range. The list and its `LevelRef`s are pooled: the host calls `dvpRails(ds)` once per closed signal bar and copies the `DvpFib` prices and parsed range ids (spec 07 gap 12). Manifold rails are `DvpPoc`, `DvpVah`, `DvpVal`, `DvpHvn`, `DvpLvn`. The list is reused by the next call.
  - `DvpSnapshot dvpSnapshot(int ds)` — `atr` (the engine's ATR(t−1)); `Gate0Atr` is a class (`_Gate0.Function.CS:245`), not a host method. The host passes `dvpSnapshot(ds).atr` to the rule.
- **Engine unchanged.** The frozen engine family rule stays ≥ 1 range; KD-09's ≥ 2 ranges is applied inside the module only (m-dvp DV-6.3).

## 4. Gate rules (on the host's event rail; only after acceptance; no direction)
Let P = the host's event rail price (PS-25: the VAH/VAL or POC rail) on the acceptance bar, from the fit ending t−1.
1. **Family count at 0.3 ATR.** `dvpFamiliesAt(ds, P, Kd09TolAtr, out famEngine, out nRanges)`, `Kd09TolAtr` = 0.3 (constant; no confTol sweep). **Not evaluable (rev 1.1, gap 7):** `FamiliesAt` returns `0/0` when ATR ≤ 0, `tolAtr` < 0 or the price is NaN (`_DvpEngine.Function.CS:2481–2486`), and the host gets `0/0` when there is no fit. So if `dvpSnapshot(ds)` is null, `!(dvpSnapshot(ds).atr > 0)`, or `famEngine == 0`, the gate is **not evaluable**. `famEngine == 0` is safe as a missing-data marker here because P is the event rail's own price, so an evaluable query always finds at least the manifold family at distance 0: it never counts as a pass (under `FamLe1`, `fam ≤ 1` would otherwise pass on missing data). A not-evaluable setup is skipped by every arm except `Off` (which journals `evaluable(0)` and never blocks) and logged with `logSkip("kd09-not-evaluable", …)`.
2. **Lattice family in-module.** The lattice counts as a family only if **≥ 2 distinct anchored ranges** name a price within 0.3 ATR, i.e. `nRanges ≥ Kd09MinRanges` (`Kd09MinRanges` = 2, a constant). The engine counts the lattice as a family when ≥ 1 range is within tolerance, so `nRanges ≥ 1` exactly when the lattice family is present in `famEngine`. The module therefore uses `fam = famEngine − 1` when `0 < nRanges < Kd09MinRanges`, and `fam = famEngine` otherwise (0 or ≥ `Kd09MinRanges` ranges) (rev 1.1, gap 7: generalised from `nRanges == 1`). No other API is needed.
3. **Pass** if `fam ≥ 3`.
4. **Disagreement veto (#38), locked (Ettienne 2026-12-26):** the lattice (≥ 2 ranges) names a price in the **0.3–1.0 ATR** band from the **event rail only** (the VAH/VAL or POC rail that triggered PS-25), but not within 0.3 ATR. Catalogue origin: the catalogue marked this band [GAP, pending the 7.1–7.4 re-read]; Ettienne's ruling settles the operational rule for this build. Rule: let P = the event rail price (as defined above), d = |L − P|, and ATR = `dvpSnapshot(ds).atr`. The veto fires when the `DvpFib` levels L with **0.3 × ATR < d ≤ `Kd09DisagreeMaxAtr` × ATR** (`Kd09DisagreeMaxAtr` = 1.0) come from **≥ 2 distinct ranges**. The outer edge is inclusive (d = 1.0 × ATR is inside the veto band) and the inner edge is exclusive, so the band does not overlap the agreement band d ≤ 0.3 × ATR (d = 0.3 × ATR is "within 0.3"). Other manifold rails are not reference points for the veto. **Range identity (rev 1.1, gap 6):** the range exists only as the `LevelRef.tag` suffix `R{j}` (`DvpLattice.Tag`, `_DvpEngine.Function.CS:2336–2341`); `LevelRef.quality` is the family count. The MC-free rule receives the parsed range id: the host parses `j` from the trailing `R{j}` of each `DvpFib` tag (range = j − 1) and passes (price, range) pairs. An off-MC parity test checks the parser against tags produced by `DvpLattice.Tag` for several ranges, including two-digit `j`. The reference is the event rail only (locked, Ettienne 2026-12-26).
5. **Report-only.** The 1.00/0.77 VA/POC weighted score is report-only (1.00/0.80 never used) (m-dvp DV-1.3, DV-6.5).
6. **Arms** (pre-registered: {fam ≥ 3, fam ≤ 1, veto-only}):
   - `Off` (default on PS-25): journal the decision, never block (also when not evaluable).
   - `FamGe3`: pass only if fam ≥ 3 and not vetoed (veto as rule 4, locked).
   - `FamLe1`: arm B contrast, pass only if fam ≤ 1.
   - `VetoOnly`: pass unless the disagreement veto fires (veto as rule 4, locked).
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
| ~~`Kd09TolAtr`~~ | constant `Kd09TolAtr = 0.3` | 0.3 | × ATR | fixed | Fixed (rev 3.1) | Family-count tolerance. A constant in `_Kd09Gate`, not an `[Input]`, unless it is swept (rev 1.1 nit) |
| ~~`Kd09MinRanges`~~ | constant `Kd09MinRanges = 2` | 2 | ranges | fixed | Fixed (rev 3.1) | Lattice counts only with ≥ 2 distinct ranges. Constant, not an `[Input]`, unless swept |
| ~~`Kd09DisagreeMaxAtr`~~ | constant `Kd09DisagreeMaxAtr = 1.0` | 1.0 | × ATR | fixed | Fixed (locked inclusive, Ettienne 2026-12-26) | Outer edge of the disagreement band, inclusive: veto band 0.3 × ATR < d ≤ 1.0 × ATR from the event rail. Constant, not an `[Input]`, unless swept |

```csharp
public enum EKd09Arm { Off, FamGe3, FamLe1, VetoOnly }   // default Off; nested in the PS-25 class. Does not clash with IND-03's internal enum EKd09State { None, Pass, Disagree } (_IND_03_FibonacciLattice.Indicator.CS:1296)
internal static class _Kd09Gate { internal const double Kd09TolAtr = 0.3; internal const int Kd09MinRanges = 2; internal const double Kd09DisagreeMaxAtr = 1.0; /* pure rule: Decide(...) */ }
```

## 9. Logging
Per-line `File.AppendAllText` through the base trace. On every accepted host setup: `KD-09 GATE host(PS-25) side() arm() railKind() rail() famEngine() nRanges() fam() veto() pass() tolAtr() atr()`, journaled whether or not the arm blocks. A block adds the host's Info skip line (§6), written with `logSkip("kd09-<arm>", detail)` (rate-limited per reason per trading day). A not-evaluable gate logs `logSkip("kd09-not-evaluable", …)` (§4 rule 1).
- **IND-03 badge (rev 1.1, gap 5).** The merged indicator `_IND_03_FibonacciLattice` has a KD-09 badge, `Ind03Model.Kd09State` (`_IND_03_FibonacciLattice.Indicator.CS:1451–1458`): it shows PASS at `nRanges >= 2` (not `fam >= 3`), flags DISAGREE? when the nearest disagreeing lattice level is in `[0.30, 1.0]` ATR (inclusive of 0.30), and has no separate ≥ 2-range condition on the disagreeing levels. IND-03's own header calls it display only. **This spec marks the IND-03 badge display-only:** it is not the trading gate, it is not changed here, and the trading decision is only `_Kd09Gate` (§4) on the host's accepted event rail.

## 10. Test plan
- **Gates.** As PS-25: PR-D9 degree calibration (online `SelfCalibrate`, rev 6) and G0-d: `DvpConf` scored by A2-33; KD-09 inherits PS-25's gates (Cat. RG-09).
- **Tests (Cat. RG-09).** (1) Replicate the census on ES: one-bar hold by family count with a matched-control rail (A2-33 style). (2) The book's falsifier: median 40-bar MAE of held 3-family vs held 1-family interactions. (3) Accepted only if it beats unfiltered PS-25 on net expectancy **and** a random-subsample filter with the same pass rate.
- **Off-MC tests** (`tests/Ps25Tests`, `PS25_OFFMC`, §3). Lattice with 1 range not counted; 2 ranges counted; fam ≥ 3 pass; arm B ≤ 1; veto band edges, measured from the event rail only: d == 0.3 × ATR is "within 0.3" (agreement band, not veto); d == 1.0 × ATR is inside the veto band (inclusive outer edge); d > 1.0 × ATR is outside the band; a lattice level 0.3–1.0 ATR from another manifold rail but not from the event rail does not veto; `Off` never blocks; `famEngine == 0` / ATR ≤ 0 / null snapshot → not evaluable and not a pass for `FamLe1`; `0 < nRanges < Kd09MinRanges` drops the lattice family; tag-suffix range parser parity against `DvpLattice.Tag`.

## 11. Acceptance criteria
Cat. KD-09 kill: no lift over a random-subsample filter with the same pass rate; or population #38 40-bar MAE not larger than all three-family MAE (rule-7 falsifier); or A2-33 `DvpConf` |t| < 2. Plus Prog §6 for the host.

## 12. Implementation checklist
- [ ] MC-free rule class `internal static class _Kd09Gate` inside the PS-25 sandbox file (one public class per sandbox file: `RepoLint` `PublicClasses` / `ClassStemProblem`, `SandboxCompile:49–51`); outside `#if !PS25_OFFMC`; `tests/Ps25Tests` with `PS25_OFFMC` and a `gen.sh` copy into `Generated/` (`RepoLint:305`). No root file, no `PLStudies.csproj` change.
- [ ] All DVP reads on `ds = signalDs()`.
- [ ] Range id parsed from the `DvpFib` tag suffix `R{j}`, with a parity test against `DvpLattice.Tag`.
- [ ] `famEngine == 0` (or no fit / ATR ≤ 0) → not evaluable; lattice dropped when `0 < nRanges < Kd09MinRanges`.
- [ ] `Kd09TolAtr`, `Kd09MinRanges`, `Kd09DisagreeMaxAtr` as constants in `_Kd09Gate` unless swept.
- [ ] Leave the standalone `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS` diagnostic untouched (locked, §14 item 2).
- [ ] Host inputs §8; call after acceptance on the event rail; `Off` default.
- [ ] ≥ 2-range rule in-module; disagreement veto as §4 rule 4: from the event rail only, 0.3 × ATR < d ≤ 1.0 × ATR (inclusive outer edge).
- [ ] Journal line §9; Info skip on block.
- [ ] Off-MC tests §10.

## 13. Header mapping
KD-09 is a filter on the host's event rail after acceptance: count the manifold, sigma and lattice families within 0.3 ATR, counting the lattice only when ≥ 2 ranges agree; pass at 3 families; veto when ≥ 2 lattice ranges name a price with 0.3 × ATR < d ≤ 1.0 × ATR from the event rail. It places no orders.

## 14. Locked decisions (Ettienne, 2026-12-26)
0 open questions remain.
1. **Disagreement veto — locked (6c-1): event rail only.** The 0.3–1.0 ATR disagreement veto band is measured from the event rail only (the VAH/VAL or POC rail that triggered PS-25), not from any manifold rail. This settles `VetoOnly` and the veto inside `FamGe3`. The catalogue's [GAP, pending the 7.1–7.4 re-read] marker is the origin of the question; the operational rule for this build is Ettienne's ruling (§4 rule 4).
2. **Module home — locked (6b): inside PS-25.** KD-09 is the host-integrated `_Kd09Gate` inside PS-25 only; the standalone `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS` diagnostic is left untouched. (§3, §12.)
3. ~~Lattice-present test~~ Not needed: `nRanges ≥ 1` identifies the lattice family (§4 rule 2).
4. **Band edges — locked (6c-2): inclusive.** The outer edge at 1.0 ATR is inclusive: `0.3 × ATR < d ≤ 1.0 × ATR`, non-overlapping with the `d ≤ 0.3 × ATR` agreement band. (§4 rule 4, §8, §10.)
5. **Arm registration — locked (6a): Off.** `Kd09Arm = Off` is the default on PS-25, so PS-25's primary run stays unfiltered (hidden-trial item 4). (§4 rule 6, §8.)

## 15. Sources
Cat. RG-09 (§3.9), KD-09 (§3.16), §5.3, A2-33; `specs/m-dvp-spec.md` rev 6.4 §5, §6, §10, §10.4; `specs/strategies/00-programme-overview.md` rev 1.21; spec 07; code on `origin/main` @ `679d4a1`: `_DvpEngine.Function.CS` (`DvpConfluence.FamiliesAt`, `DvpLattice.Tag`), `_CustomSignal.Strategy.CS` (`dvpFamiliesAt`, `dvpRails`), `_EntryGates.Function.CS`, `sandbox/_KD_09_FamilyCountConfluence.Strategy.CS`, `sandbox/_KD_01_AcceptBeyondRail.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `_IND_03_FibonacciLattice.Indicator.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`, `tests/Ps02Tests/gen.sh`.

## 16. Coder review of PR #249 (rev 1.1) — where each finding is resolved
| Finding | Where resolved |
|---|---|
| B1 `ds = signalDs()` | §2; §12 |
| B4 `_Kd09Gate` internal + off-MC tests | §3 module form; §8 code block; §12 |
| 5 IND-03 badge | §9 |
| 6 range identity from tag `R{j}` | §3 API list; §4 rule 4; §10; §12 |
| 7 missing data / generalised rule 2 | §4 rules 1–2; §10; §12 |
| 12 pooled `LevelRef`s | §3 `dvpRails` bullet |
| 14 KD-01 / KD-09 diagnostic | §3; §12; §14 item 2 (locked: standalone diagnostic untouched) |
| Nit: fixed KD-09 inputs as constants | §8; §12 |
| Nit: slot-copy rename of the internal class | §3 |
| Nit: `EKd09Arm` vs `EKd09State` | §8 code block |
