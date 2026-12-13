#!/usr/bin/env python3
"""Self-test of ps02_d2.py on synthetic MCJournal / MCSignal files (run by tests/Ps02Tests/run.sh). Standard library only."""
import io
import os
import sys
import tempfile
from contextlib import redirect_stdout

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ps02_d2 as d2  # noqa: E402

HEADER = ("runId,strategy,symbol,tag,side,qty,entryTime,entryPrice,exitTime,exitPrice,exitOrder,barsHeld,profit,commission,armed,plannedEntry,"
          "entrySlipTicks,initialStop,target,riskPerUnit,riskTicks,riskDollars,rMultiple,mfeDollars,maeDollars,mfeTicks,maeTicks,mfeR,maeR,excursionScope,context")
fails = 0
passes = 0


def check(ok, what):
    global fails, passes
    if ok:
        passes += 1
    else:
        fails += 1
        print("FAIL " + what)


def row(side, qty, ein, epx, eout, xpx, order, stop, target):
    vals = ["r1", "PS02", "@ES", "PS02LE" if side == "long" else "PS02SE", side, str(qty), ein, str(epx), eout, str(xpx), order, "5", "100", "4", "1",
            str(epx), "0", str(stop), str(target), "3.5", "14", "175", "0.5", "0", "0", "0", "0", "1", "0.5", "trade", ""]
    return ",".join(vals)


def trace_line(t, msg, level="Journal"):
    return '%s,%s Exchange,_PS_02_BalanceBreakClose,@ES,r1,"%s"' % (level, t, msg.replace('"', '""'))


def write(path, lines):
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


def run(argv):
    buf = io.StringIO()
    with redirect_stdout(buf):
        rc = d2.main(argv)
    return rc, buf.getvalue()


with tempfile.TemporaryDirectory() as tmp:
    old, new, trc = (os.path.join(tmp, n) for n in ("old.csv", "new.csv", "trace.csv"))
    # Chart in CT (CME exchange time): 09:05 CT = 10:05 ET.
    write(old, [HEADER,
                row("long", 1, "2024-06-03 09:05:00", 5011, "2024-06-03 11:00:00", 5020, "PS02LT", 5007, 5020),
                row("short", 1, "2024-06-04 09:10:00", 4999, "2024-06-04 10:00:00", 5002, "PS02SS", 5002, 4990),
                row("long", 1, "2024-06-05 09:30:00", 5011, "2024-06-05 10:30:00", 5007, "PS02LS", 5007, 5020)])
    write(new, [HEADER,
                row("long", 1, "2024-06-03 09:05:00", 5011, "2024-06-03 11:00:00", 5020, "PS02LT", 5007, 5020)])
    write(trc, [trace_line("2024-06-03 08:00:00", "PS-02 CFG v(spec01-rev1.6) variant(BookSpec) floorTicks(14) singleLot(ExitAtT1) failedBreak(off)", "Info"),
                trace_line("2024-06-03 09:00:00", "PS-02 ARM side(1) entry(5011) stop(5007) widenedStop(5007) target(5020) dest(NaN) qty(1) equity(100000) riskPct(0.01) t1Qty(1) R$(200)"),
                trace_line("2024-06-03 11:00:00", "PS-02 EXIT side(1) reason(T1) px(5020) R(2.25) mfe(2.3) mae(0.2) t1Filled(1) t1Skipped(0)"),
                trace_line("2024-06-04 09:10:00", "PS-02 SKIP event-blackout: side(-1) tier-1 blackout -2/+10 at the signal bar")])
    rc, out = run(["compare", "--old", old, "--new", new, "--new-trace", trc])
    check("D2 long  identical 1" in out, "compare: the matching long trade is identical\n" + out)
    check("E03-event-blackout" in out, "compare: the blackout day is tagged E03\n" + out)
    check(rc == 1 and "D2 unexplained: 1" in out, "compare: the 2024-06-05 trade is UNEXPLAINED and fails the run\n" + out)

    # Risk sizing (q = 5) vs the old 1 contract: same first exit is explained by E10 / E02; a different first exit is not.
    write(old, [HEADER,
                row("long", 1, "2024-06-03 09:05:00", 5011, "2024-06-03 11:00:00", 5020, "PS02LT", 5007, 5020),
                row("long", 1, "2024-06-04 09:05:00", 5011, "2024-06-04 11:00:00", 5007, "PS02LS", 5007, 5020)])
    write(new, [HEADER,
                row("long", 2, "2024-06-03 09:05:00", 5011, "2024-06-03 11:00:00", 5020, "PS02LT1", 5007, 5020),
                row("long", 3, "2024-06-03 09:05:00", 5011, "2024-06-03 13:00:00", 5016, "PS02LS", 5007, 5020),
                row("long", 5, "2024-06-04 09:05:00", 5011, "2024-06-04 10:00:00", 5007, "PS02LS", 5007, 5020)])
    write(trc, [trace_line("2024-06-03 08:00:00", "PS-02 CFG v(spec01-rev1.6) variant(BookSpec) floorTicks(14)", "Info")])
    rc, out = run(["compare", "--old", old, "--new", new, "--new-trace", trc])
    check("E10-risk-sizing" in out and "E02-runner-after-T1" in out and "E07-order-name-LT1" in out, "compare: sized run is tagged E10 / E02 / E07\n" + out)
    check("D2 unexplained: 1" in out and rc == 1, "compare: the 2024-06-04 trade (first exit 1h earlier) is UNEXPLAINED despite the size difference\n" + out)

    # E14: a new trade on a day with Hnorm > 0.93, entropy off, is tagged; a new trade at Hnorm 0.91 is not.
    write(old, [HEADER])
    write(new, [HEADER,
                row("long", 2, "2024-06-03 09:05:00", 5011, "2024-06-03 11:00:00", 5020, "PS02LT1", 5007, 5020)])
    write(trc, [trace_line("2024-06-03 08:00:00", "PS-02 CFG v(spec01-rev1.6) variant(BookSpec) entropy(off) floorTicks(14)", "Info"),
                trace_line("2024-06-03 16:01:00", "PS-02 DAY 2024-06-03 W(19) vah(5020) val(5001) V(1) Hnorm(0.951) Q1(NaN)")])
    rc, out = run(["compare", "--old", old, "--new", new, "--new-trace", trc])
    check("E14-entropy-off" in out and rc == 0, "compare: a new trade with Hnorm 0.951 and entropy off is tagged E14\n" + out)
    write(trc, [trace_line("2024-06-03 08:00:00", "PS-02 CFG v(spec01-rev1.6) variant(BookSpec) entropy(off) floorTicks(14)", "Info"),
                trace_line("2024-06-03 16:01:00", "PS-02 DAY 2024-06-03 W(19) vah(5020) val(5001) V(1) Hnorm(0.91) Q1(NaN)")])
    rc, out = run(["compare", "--old", old, "--new", new, "--new-trace", trc])
    check("E14-entropy-off" not in out, "compare: a new trade with Hnorm 0.91 is not tagged E14\n" + out)

    # Assertions: a clean Primary run, then broken copies.
    jr = os.path.join(tmp, "j.csv")
    write(jr, [HEADER,
               row("long", 1, "2024-06-03 09:05:00", 5011, "2024-06-03 10:00:00", 5020.25, "PS02LT1", 5007.5, 5020),
               row("long", 1, "2024-06-03 09:05:00", 5011, "2024-06-03 14:20:00", 5016.75, "PS02LS", 5007.5, 5020),
               row("short", 2, "2024-06-04 10:00:00", 4999, "2024-06-04 14:54:00", 4997, "PS02SX", 5002.5, 4990)])
    base = [trace_line("2024-06-03 08:00:00", "PS-02 CFG v(spec01-rev1.6) variant(Primary) floorTicks(14) singleLot(ExitAtT1) failedBreak(2/2)", "Info"),
            trace_line("2024-06-03 09:00:00", "PS-02 ARM side(1) entry(5011) stop(5007.5) widenedStop(5007.5) target(5020) dest(NaN) qty(5) equity(100000) riskPct(0.01) t1Qty(2) R$(875)"),
            trace_line("2024-06-03 10:00:00", "PS-02 T1 side(1) qty(1) px(5020)"),
            trace_line("2024-06-03 11:00:00", "PS-02 TRAIL side(1) stop(5015.75) basis(ex05-HL 5016)"),
            trace_line("2024-06-03 12:00:00", "PS-02 TRAIL side(1) stop(5016.75) basis(ex05-HL 5017)"),
            trace_line("2024-06-03 14:20:00", "PS-02 EXIT side(1) reason(T1+STOP) px(5016.75) R(1.6) mfe(3.0) mae(0.1) t1Filled(1) t1Skipped(0)"),
            trace_line("2024-06-04 09:55:00", "PS-02 ARM side(-1) entry(4999) stop(5001.5) widenedStop(5002.5) target(4990) dest(NaN) qty(5) equity(100000) riskPct(0.01) t1Qty(2) R$(875)"),
            trace_line("2024-06-04 14:54:00", "PS-02 EXIT side(-1) reason(FLATBY) px(4997) R(0.5) mfe(1.0) mae(0.3) t1Filled(0) t1Skipped(0)")]
    write(trc, base)
    rc, out = run(["assert", "--journal", jr, "--trace", trc])
    check(rc == 0 and "journal assertions failed: 0" in out, "assert: a clean run passes\n" + out)
    check("trailing       long" in out and "trailing       short" in out, "assert: long and short reported separately\n" + out)
    check("floor widening: floorTicks(14) tick(0.25); long 0 of 1 ARMs widened, short 1 of 1" in out, "assert: floor-widening diagnostic counts the short ARM widened 5001.5 -> 5002.5 (older trace, no floorWidened field)\n" + out)
    flagged = list(base)
    flagged[1] = trace_line("2024-06-03 09:00:00", "PS-02 ARM side(1) entry(5011) stop(5007.5) widenedStop(5007.5) target(5020) dest(NaN) qty(5) equity(100000) riskPct(0.01) t1Qty(2) R$(875) floorTicks(14) floorWidened(yes)")
    flagged.append(trace_line("2024-06-05 10:06:00", "PS-02 SKIP size 0 (sizer): side(1) equity($1000)"))
    write(trc, flagged)
    rc, out = run(["assert", "--journal", jr, "--trace", trc])
    check(rc == 0 and "long 1 of 1 ARMs widened" in out, "assert: ARM floorWidened(yes) is counted and does not fail an assertion\n" + out)
    check("unknown SKIP reason" not in out, "assert: 'size 0 (sizer)' (the shared sizer's PS-02 SKIP) is a known reason\n" + out)
    bad = list(base)
    bad[4] = trace_line("2024-06-03 12:00:00", "PS-02 TRAIL side(1) stop(5014) basis(ex05-HL 5014.25)")
    bad.insert(3, trace_line("2024-06-03 10:01:00", "PS-02 BE side(1) stop(5011)"))
    bad.append(trace_line("2024-06-05 10:00:00", "PS-02 ARM side(1) entry(5011) stop(5007.5) widenedStop(5010) target(5020) dest(NaN) qty(2) equity(100000) riskPct(0.01) t1Qty(2) R$(100)"))
    bad.append(trace_line("2024-06-05 10:05:00", "PS-02 SKIP made-up: x"))
    bad.append(trace_line("2024-06-05 10:06:00", "PS-02 SKIP size 0 (risk too small for stop): side(1) equity($1000)"))
    write(trc, bad)
    rc, out = run(["assert", "--journal", jr, "--trace", trc])
    check(rc == 1, "assert: broken rules fail the run\n" + out)
    for what in ("trail not one-way", "Primary has no break-even", "inside the 14-tick floor", "t1Qty 2", "below the risk quantity", "unknown SKIP reason made-up"):
        check(what in out, "assert flags: " + what + "\n" + out)
    over = list(base)
    over.append(trace_line("2024-06-06 10:00:00", "PS-02 ARM side(1) entry(5011) stop(5007.5) widenedStop(5007.5) target(5020) dest(NaN) qty(9) equity(100000) riskPct(0.01) t1Qty(4) R$(1575)"))
    write(trc, over)
    rc, out = run(["assert", "--journal", jr, "--trace", trc])
    check(rc == 1 and "above floor(budget / unit)" in out, "assert: a quantity above the risk quantity still fails sizing\n" + out)
    jl = os.path.join(tmp, "late.csv")
    write(jl, [HEADER, row("long", 1, "2024-11-29 10:00:00", 5011, "2024-11-29 12:15:00", 5012, "PS02LX", 5007.5, 5020)])
    write(trc, base[:1])
    rc, out = run(["assert", "--journal", jl, "--trace", trc, "--early-close", "2024-11-29=1315"])
    check(rc == 1 and "after the 13:10:00 ET flat-by" in out, "assert: an exit after the early-close flat-by fails\n" + out)

print("Ps02 D2 tool self-test: %d passed, %d failed" % (passes, fails))
sys.exit(1 if fails else 0)
