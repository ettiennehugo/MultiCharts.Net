# Stage a semantic C# 7.3 compile of every root study file touched by PR #168 or #171
# (plus the bases and functions they need) against the documented MC-shaped stubs.
# Copies sources into Generated/root so no csproj Compile Include points at the repo root.
# Real MultiCharts reference assemblies are not in this environment.
import pathlib

here = pathlib.Path(__file__).resolve().parent
root = here.parent.parent
gen = here / "Generated" / "root"
src = gen / "src"
if gen.exists():
    for p in sorted(gen.rglob("*"), reverse=True):
        if p.is_file() and p.suffix.lower() != ".dll":
            # keep bin/obj out; we only wipe src + the staged csproj
            if "bin" in p.parts or "obj" in p.parts:
                continue
            p.unlink()
src.mkdir(parents=True, exist_ok=True)

# Root .CS files changed in #168. Both EP LE files must stay on this list (they derive
# from _CustomSignal, not _EpisodicPivotBase; that is the class of bug this compile catches).
# #171 appends the batch-3 / legacy studies (SineWave, ExitStatic, EhlersFilter, ...) so a
# double-to-int assignment like RB-52 is caught here rather than only on the MiniPC.
TOUCHED = [
    "_AbsorptionRevFuturesLELX.Strategy.CS",
    "_AbsorptionRevFuturesSESX.Strategy.CS",
    "_BreakoutAutoBase.Strategy.CS",
    "_BreakoutAutoLELX.Strategy.CS",
    "_BreakoutBase.Strategy.CS",
    "_BreakoutLELX.Strategy.CS",
    "_BreakoutSESX.Strategy.CS",
    "_DeltaDivRevFuturesLELX.Strategy.CS",
    "_DeltaDivRevFuturesLELX2.Strategy.CS",
    "_DeltaDivRevFuturesSESX.Strategy.CS",
    "_EpisodicPivotBase.Strategy.CS",
    "_EpisodicPivotHighVolumeLE.Strategy.CS",
    "_EpisodicPivotHighVolumeLELX.Strategy.CS",
    "_EpisodicPivotLE.Strategy.CS",
    "_EpisodicPivotLELX.Strategy.CS",
    "_POCPullbackLELX.Strategy.CS",
    "_POCPullbackSESX.Strategy.CS",
    "_ParabolicShortSESX.Strategy.CS",
    "_QullamaggieBase.Strategy.CS",
    "_StackedImblContLELX.Strategy.CS",
    "_StackedImblContSESX.Strategy.CS",
    "_TimeRangeSignal.Strategy.CS",
    # #171 batch 3 + log-fix studies (legacy SignalObject hosts included so their types are checked)
    "_AdaptiveSuperSmootherCross.Strategy.CS",
    "_AdaptiveSuperSmootherLE.Strategy.CS",
    "_AdaptiveSuperSmootherSE.Strategy.CS",   # RB-48 SE extension (Ettienne 2026-12-08)
    "_SuperSmoother.Strategy.CS",
    "_SuperSmootherCross.Strategy.CS",   # SS-OVF: RB-48 min stop + zero-size skip
    "_BuyAndHold.Strategy.CS",
    "_EhlersFilter.Strategy.CS",
    "_ExitStatic.Strategy.CS",
    "_KAMA.Strategy.CS",
    "_PriceActionPivots.Strategy.CS",
    "_PriceActionPullback.Strategy.CS",
    "_SineWave.Strategy.CS",
    "_StopsAndTargets.Strategy.CS",
    "_TradeManagerTest.Strategy.CS",
    "_FibLevelsTest.Strategy.CS",   # G0-F PR-F4 (T-F23)
    "_TrendLine.Strategy.CS",
]

FUNCTIONS = [
    "_PortMM.Function.CS", "_SignalJournal.Function.CS", "_MtfMath.Function.CS", "_BarRing.Function.CS",
    "_LevelRef.Function.CS", "_LevelStudy.Function.CS", "_Holidays.Function.CS", "_CmeHolidays.Function.CS",
    "_CmeSessionClock.Function.CS", "_Gmm.Function.CS", "_ProfileMath.Function.CS", "_OrderFlow.Function.CS",
    "_Rng.Function.CS", "_ProfileStats.Function.CS", "_Gate0.Function.CS", "_NyseHolidays.Function.CS",
    "_InstrumentProfile.Function.CS", "_RollDetector.Function.CS", "_PriceActionEngine.Function.CS",
    "_DvpEngine.Function.CS", "_DailyContext.Function.CS", "_RegimeEngine.Function.CS", "_EventCalendar.Function.CS",
    "_AvwapManager.Function.CS", "_TodNormaliser.Function.CS", "_FvgDetector.Function.CS", "_TickStream.Function.CS",
    "_XmktLeg.Function.CS", "_BarLadder.Function.CS", "_VpHistogram.Function.CS", "_VpVwapEngine.Function.CS",
    "_RangeProfile.Function.CS", "_WeeklyProfiles.Function.CS", "_VpConfluenceEngine.Function.CS",
    "_EntryGates.Function.CS", "_FibLevels.Function.CS",
    "_VolumePercentile.Function.CS", "_SuperSmoother.Function.CS", "_ADR.Function.CS", "_VolumeWithSD.Function.CS",
    "_ATR.Function.CS", "_AverageSimple.Function.CS", "_AverageExponential.Function.CS",
    "_AdaptiveSuperSmoother.Function.CS", "_EfficiencyRatio.Function.CS",
]

BASES = [
    "_VolumeProfileBase.Strategy.CS",
    "_VolumeProfileFuturesBase.Strategy.CS",
    "_GenericExit.Strategy.CS",
]

def stage_text(text):
    # Same TradeManager alias as tests/GxMcCompile and tests/SandboxCompile.
    text = text.replace("using PowerLanguage.TradeManager;", "using TradeManager = McTradeManager;")
    # Standard C# does not import a parent namespace. MC studies live in PowerLanguage.Strategy /
    # PowerLanguage.Function and refer to PowerLanguage types; inject `using PowerLanguage;` on the copy only.
    # #199 native compile fix: `using PowerLanguage.Function;` is NOT injected any more, so this compile sees each file's
    # real Function using (native MultiCharts failed on _BreakoutBase / _EpisodicPivotLE / _EpisodicPivotHighVolumeLE
    # while the injected copy compiled). RepoLintTests checks every root and sandbox .CS file for it.
    has = set()
    for line in text.splitlines():
        s = line.strip()
        if s.startswith("using ") and s.endswith(";"):
            has.add(s)
    extra = []
    if "using PowerLanguage;" not in has:
        extra.append("using PowerLanguage;")
    if extra:
        text = "\n".join(extra) + "\n" + text
    return text

names = []

custom = (root / "_CustomSignal.Strategy.CS").read_text()
(src / "CustomSignal.cs").write_text(stage_text(custom))
names.append("src/CustomSignal.cs")

for name in FUNCTIONS + BASES + TOUCHED:
    (src / name).write_text(stage_text((root / name).read_text()))
    names.append("src/" + name)

(gen / "touched.txt").write_text("\n".join(TOUCHED) + "\n")

includes = "\n".join('    <Compile Include="%s" />' % n for n in names)
stubs = here.parent / "SandboxCompile" / "McStubs.cs"
root_stubs = here / "RootMcStubs.cs"
legacy_stubs = here / "LegacyMcStubs.cs"
proj = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>7.3</LangVersion>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <CheckForOverflowUnderflow>true</CheckForOverflowUnderflow>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <NoWarn>CS0649;CS0169;CS0414</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Newtonsoft.Json" Version="13.0.1" />
    <Compile Include="%s" Link="McStubs.cs" />
    <Compile Include="%s" Link="RootMcStubs.cs" />
    <Compile Include="%s" Link="LegacyMcStubs.cs" />
%s
  </ItemGroup>
</Project>
""" % (stubs.as_posix(), root_stubs.as_posix(), legacy_stubs.as_posix(), includes)
(gen / "RootTouched.csproj").write_text(proj)
print("staged", len(TOUCHED), "touched root studies +", len(names), "sources")
