#!/usr/bin/env python3
"""PS-02 check D (D2) and the per-rule journal assertions (batch-1 plan, PS-02 checks D and E).

  compare  --old <MCJournal of the 621df46 port> --new <MCJournal of the rebuild> [--new-trace <MCSignal CSV>]
           Trade-by-trade comparison. A trade is one entry (side + entry time); its rows are summed. Every difference is tagged
           with the expected-difference id (specs/ps02-d2-check.md) the new trace explains, or UNEXPLAINED. Exit code 1 when any
           difference is unexplained (the D1 fallback trigger in the plan).
  assert   --journal <MCJournal of the rebuild> --trace <MCSignal CSV>
           Per-rule journal assertions, long and short reported separately. Exit code 1 on any failed rule.

Times: MCJournal times are chart times; trace times carry a Local / GMT / Exchange label. --chart-tz (default America/Chicago,
the CME exchange zone of the validation chart) says what chart / Exchange time is; ET rules are checked in America/New_York.
Standard library only (Python 3.9+).
"""
import argparse
import csv
import re
import sys
from collections import defaultdict
from datetime import datetime, timedelta, time
from zoneinfo import ZoneInfo

ET = ZoneInfo("America/New_York")
UTC = ZoneInfo("UTC")
KV = re.compile(r"([\w$]+)\(([^()]*)\)")
SKIP = re.compile(r"PS-02 SKIP ([^:]+): (.*)")
REASONS = {"accept-flow", "no-composite", "no-balance", "entropy", "v-against", "outside-window", "event-blackout", "roll-window",
           "roll-warmup", "size 0 (risk too small for stop)", "size 0 (sizer)", "noise", "too-wide", "mm-denied", "side-off", "news-window", "no-cost-floor",
           "plan-rejected"}
HOLDOUT = datetime(2025, 1, 1)
ENTRY_START, ENTRY_END, FLAT = time(9, 45), time(14, 30), time(15, 55)


def parse_time(s):
    s = s.strip()
    for fmt in ("%Y-%m-%d %H:%M:%S", "%Y-%m-%d %H:%M", "%m/%d/%Y %H:%M:%S", "%m/%d/%Y %I:%M:%S %p", "%Y-%m-%dT%H:%M:%S"):
        try:
            return datetime.strptime(s, fmt)
        except ValueError:
            pass
    raise ValueError("unreadable time: " + s)


def to_et(t, zone_label, chart_tz):
    z = {"gmt": UTC, "utc": UTC}.get((zone_label or "").lower(), chart_tz)
    return t.replace(tzinfo=z).astimezone(ET).replace(tzinfo=None)


def fnum(s, default=float("nan")):
    try:
        return float(s)
    except (TypeError, ValueError):
        return default


def side_of(s):
    s = (s or "").strip().lower()
    return +1 if s in ("1", "+1", "long", "buy", "l") else -1 if s in ("-1", "short", "sell", "sellshort", "s") else 0


def read_journal(path, chart_tz):
    trades = {}
    with open(path, newline="", encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            side = side_of(r.get("side"))
            et_in = to_et(parse_time(r["entryTime"]), "", chart_tz)
            key = (side, et_in)
            t = trades.setdefault(key, {"side": side, "entry": et_in, "entryPrice": fnum(r.get("entryPrice")), "qty": 0, "rows": [],
                                        "profit": 0.0, "initialStop": fnum(r.get("initialStop")), "target": fnum(r.get("target")),
                                        "tag": r.get("tag", ""), "context": r.get("context", "")})
            q = int(fnum(r.get("qty"), 0))
            t["qty"] += q
            t["profit"] += fnum(r.get("profit"), 0.0)
            t["rows"].append({"qty": q, "exit": to_et(parse_time(r["exitTime"]), "", chart_tz), "exitPrice": fnum(r.get("exitPrice")),
                              "exitOrder": r.get("exitOrder", ""), "rMultiple": fnum(r.get("rMultiple")), "mfeR": fnum(r.get("mfeR")), "maeR": fnum(r.get("maeR"))})
    for t in trades.values():
        t["rows"].sort(key=lambda x: x["exit"])
        t["exit"] = t["rows"][-1]["exit"]
    return trades


def read_trace(path, chart_tz):
    out = []
    with open(path, newline="", encoding="utf-8-sig") as f:
        for row in csv.reader(f):
            if len(row) < 6:
                continue
            stamp = row[1].rsplit(" ", 1)
            try:
                t = parse_time(stamp[0])
            except ValueError:
                continue
            msg = ",".join(row[5:])
            if "PS-02" not in msg and "T1-SKIPPED" not in msg and "PS02" not in msg:
                continue
            out.append({"level": row[0], "et": to_et(t, stamp[1] if len(stamp) > 1 else "", chart_tz), "msg": msg})
    return out


def kv(msg):
    return dict(KV.findall(msg))


def globex_day(et):
    """CME Globex day: an ET time at or after 18:00 belongs to the next trading date."""
    d = et.date()
    return d + timedelta(days=1) if et.time() >= time(18, 0) else d


def skips_by_day(trace):
    days = defaultdict(list)
    for e in trace:
        m = SKIP.search(e["msg"])
        if m:
            days[globex_day(e["et"])].append((m.group(1), m.group(2)))
    return days


def cfg_of(trace):
    for e in trace:
        if "PS-02 CFG" in e["msg"]:
            return kv(e["msg"])
    return {}


def hnorm_by_day(trace):
    """Hnorm from the day's DAY or SETUP line (logged whether or not the entropy veto is on)."""
    days = {}
    for e in trace:
        if "PS-02 DAY" in e["msg"] or "PS-02 SETUP" in e["msg"]:
            h = fnum(kv(e["msg"]).get("Hnorm"))
            if h == h:
                days[globex_day(e["et"])] = h
    return days


# ---------------------------------------------------------------- compare (D2)

def explain_missing_new(day, skips, cfg):
    """An old-port trade with no rebuild trade on that day: the rebuild's SKIP line names the expected difference."""
    reasons = [r for r, _ in skips.get(day, [])]
    order = [("event-blackout", "E03-event-blackout"), ("news-window", "E03-event-blackout"), ("roll-window", "E04-roll-window"),
             ("roll-warmup", "E04-roll-warmup"), ("size 0 (risk too small for stop)", "E10-risk-sizing"), ("size 0 (sizer)", "E10-risk-sizing"), ("noise", "E01-delta-atr5"),
             ("too-wide", "E01-delta-atr5"), ("outside-window", "E06-accept-over-rth"),
             ("v-against", "E06-accept-over-rth"), ("no-cost-floor", "E08-stop-geometry")]
    # no-composite / no-balance / entropy are the port's own filters too: such a day is not auto-explained (investigate it)
    for r, tag in order:
        if r in reasons:
            return tag + " (SKIP " + r + ")"
    return None


def compare(old, new, trace, cfg, tol_min=6):
    skips = skips_by_day(trace)
    hnorms = hnorm_by_day(trace)
    res = {"identical": [], "exit-diff": [], "old-only": [], "new-only": []}
    used = set()
    for k, t in sorted(old.items(), key=lambda kv_: kv_[1]["entry"]):
        match = None
        for k2, n in new.items():
            if k2 in used or n["side"] != t["side"]:
                continue
            if abs((n["entry"] - t["entry"]).total_seconds()) <= tol_min * 60 and globex_day(n["entry"]) == globex_day(t["entry"]):
                match = k2
                break
        if match is None:
            tag = explain_missing_new(globex_day(t["entry"]), skips, cfg)
            res["old-only"].append((t, tag or "UNEXPLAINED"))
            continue
        used.add(match)
        n = new[match]
        same_entry = n["entry"] == t["entry"]
        fo, fn = t["rows"][0], n["rows"][0]
        same_first = abs((fn["exit"] - fo["exit"]).total_seconds()) < 1 and abs(fn["exitPrice"] - fo["exitPrice"]) < 1e-9
        same_exit = abs((n["exit"] - t["exit"]).total_seconds()) < 1 and abs(n["rows"][-1]["exitPrice"] - t["rows"][-1]["exitPrice"]) < 1e-9
        if same_entry and same_exit and n["qty"] == t["qty"] and len(n["rows"]) == len(t["rows"]):
            res["identical"].append((t, n, None))
            continue
        tags = []
        if not same_entry:
            tags.append("E06-accept-over-rth (entry bar moved)")
        orders = {r["exitOrder"] for r in n["rows"]}
        old_orders = {r["exitOrder"] for r in t["rows"]}
        if any(o.endswith("LT1") or o.endswith("ST1") for o in orders) and any(o.endswith("LT") or o.endswith("ST") for o in old_orders):
            tags.append("E07-order-name-LT1")
        if n["qty"] != t["qty"]:
            tags.append("E10-risk-sizing (old port trades 1 contract)")
        if same_entry and same_first and len(n["rows"]) > len(t["rows"]) and any(o.endswith("LT1") or o.endswith("ST1") for o in orders):
            tags.append("E02-runner-after-T1 (the old single target is the first row)")
        if any(o.endswith("LX") or o.endswith("SX") for o in orders) and not any(o.endswith("LX") or o.endswith("SX") for o in old_orders):
            tags.append("E09-failed-break-or-bookspec-exit")
        if any(o.endswith("LS") or o.endswith("SS") or o.endswith("LF") or o.endswith("SF") for o in orders) and abs(n["initialStop"] - t["initialStop"]) > 1e-9:
            tags.append("E08-stop-geometry")
        if any(t["entry"] - timedelta(minutes=6) <= k["et"] <= n["exit"] for k in trace if "T1-SKIPPED" in k["msg"]):
            tags.append("E13-t1-skipped")
        if cfg.get("variant") == "Primary":
            tags.append("E11-primary-geometry")
        # A different first exit is explained only by an exit-rule difference, a moved entry or the Primary geometry: never by size alone.
        exit_rule = any(x.startswith(("E06", "E08", "E09", "E11", "E13")) for x in tags)
        if not same_first and not exit_rule:
            tags = []
        res["exit-diff"].append((t, n, ", ".join(tags) if tags else "UNEXPLAINED"))
    for k2, n in new.items():
        if k2 in used:
            continue
        h = hnorms.get(globex_day(n["entry"]))
        # Ettienne 2026-12-06: EntropyFilter defaults off. A new trade on a day whose Hnorm is above MaxEntropy (0.93)
        # is a day the port (and the earlier entropy-on rebuild) skipped.
        if cfg.get("entropy", "on").lower() != "on" and h == h and h is not None and h > 0.93:
            tag = "E14-entropy-off (Hnorm %.3f)" % h
        else:
            tag = "E06-accept-over-rth" if cfg.get("variant") != "Primary" else "E11-primary-geometry"
        res["new-only"].append((n, tag))
    return res


def print_compare(res):
    bad = 0
    for side, name in ((+1, "long"), (-1, "short")):
        c = {k: [x for x in v if x[0]["side"] == side] for k, v in res.items()}
        print("D2 %-5s identical %d, exit-diff %d, old-only %d, new-only %d" % (name, len(c["identical"]), len(c["exit-diff"]), len(c["old-only"]), len(c["new-only"])))
    for t, tag in res["old-only"]:
        print("  old-only %s %+d %s" % (t["entry"], t["side"], tag)); bad += tag == "UNEXPLAINED"
    for t, n, tag in res["exit-diff"]:
        print("  exit-diff %s %+d old exit %s @%s new exit %s @%s : %s" % (t["entry"], t["side"], t["exit"], t["rows"][-1]["exitPrice"], n["exit"], n["rows"][-1]["exitPrice"], tag)); bad += tag == "UNEXPLAINED"
    for n, tag in res["new-only"]:
        print("  new-only %s %+d %s" % (n["entry"], n["side"], tag))
    print("D2 unexplained: %d" % bad)
    return bad


# ---------------------------------------------------------------- per-rule journal assertions

class Rules:
    def __init__(self):
        self.res = defaultdict(lambda: {+1: [0, []], -1: [0, []]})

    def check(self, rule, side, ok, what):
        r = self.res[rule][side if side in (+1, -1) else +1]
        r[0] += 1
        if not ok:
            r[1].append(what)

    def report(self):
        bad = 0
        for rule in sorted(self.res):
            for side, name in ((+1, "long"), (-1, "short")):
                n, fails = self.res[rule][side]
                print("%-14s %-5s %4d checked, %d failed" % (rule, name, n, len(fails)))
                for w in fails[:10]:
                    print("    FAIL " + w)
                bad += len(fails)
        return bad

    def below_risk(self, rows):
        if rows:
            print("sizing: %d ARM(s) below the risk quantity (sizer cap, not a failure):" % len(rows))
            for w in rows[:10]:
                print("    " + w)


def print_floor_widening(arms, floor, tick):
    """Diagnostic (not an assertion): how many ARMs had the stop widened to the cost floor. Uses the ARM's floorWidened(yes|no)
    field when present; for older traces, compares |entry - widenedStop| with |entry - stop|."""
    n = {+1: 0, -1: 0}
    w = {+1: 0, -1: 0}
    rows = []
    for a in arms:
        side = int(fnum(a.get("side"), 1))
        side = -1 if side < 0 else +1
        n[side] += 1
        flag = a.get("floorWidened")
        if flag is None:
            e, st, wd = fnum(a.get("entry")), fnum(a.get("stop")), fnum(a.get("widenedStop"))
            widened = abs(e - wd) > abs(e - st) + 1e-9
        else:
            widened = flag == "yes"
        if widened:
            w[side] += 1
            rows.append(a)
    print("floor widening: floorTicks(%d) tick(%s); long %d of %d ARMs widened, short %d of %d" % (floor, tick, w[+1], n[+1], w[-1], n[-1]))
    for a in rows[:10]:
        print("    widened ARM %s side(%s) entry(%s) stop(%s) widenedStop(%s)" % (a["et"], a.get("side"), a.get("entry"), a.get("stop"), a.get("widenedStop")))


def assertions(journal, trace, cfg, early_close=None, tick=0.25):
    """early_close: {date: time ET} for CME early closes (flat-by = close - 5 minutes); defaults to the 15:55 ET flat-by."""
    R = Rules()
    early_close = early_close or {}
    variant = cfg.get("variant", "Primary")
    arms = [dict(kv(e["msg"]), et=e["et"]) for e in trace if "PS-02 ARM" in e["msg"]]
    exits = [dict(kv(e["msg"]), et=e["et"]) for e in trace if "PS-02 EXIT" in e["msg"]]
    t1s = [dict(kv(e["msg"]), et=e["et"]) for e in trace if "PS-02 T1 " in e["msg"]]
    bes = [dict(kv(e["msg"]), et=e["et"]) for e in trace if "PS-02 BE " in e["msg"]]
    trails = [dict(kv(e["msg"]), et=e["et"]) for e in trace if "PS-02 TRAIL " in e["msg"]]
    skipped = [e for e in trace if "T1-SKIPPED" in e["msg"]]
    R.below_risk_rows = []
    floor = int(fnum(cfg.get("floorTicks"), 0))
    print_floor_widening(arms, floor, tick)
    # entry window and one attempt per day
    per_day = defaultdict(int)
    for a in arms:
        s = int(fnum(a.get("side"), 0))
        R.check("entry-window", s, ENTRY_START <= a["et"].time() <= ENTRY_END, "ARM at %s ET outside 09:45-14:30" % a["et"])
        per_day[globex_day(a["et"])] += 1
        R.check("holdout", s, a["et"] < HOLDOUT, "ARM at %s is in the holdout" % a["et"])
        e, st, w, tg = fnum(a.get("entry")), fnum(a.get("stop")), fnum(a.get("widenedStop")), fnum(a.get("target"))
        R.check("stops", s, (st < e and w <= st + 1e-9) if s > 0 else (st > e and w >= st - 1e-9), "ARM %s widened stop %s looser-or-equal than structural %s" % (a["et"], w, st))
        if floor > 0:
            R.check("stops", s, abs(e - w) >= floor * tick - 1e-9, "ARM %s stop %s inside the %d-tick floor from %s" % (a["et"], w, floor, e))
        R.check("targets", s, tg > e if s > 0 else tg < e, "ARM %s target %s not beyond entry %s" % (a["et"], tg, e))
        q = int(fnum(a.get("qty"), 0))
        # sizing: the largest whole quantity whose risk to the widened stop fits riskPct of equity (no other cap)
        eq, pct, rd = fnum(a.get("equity")), fnum(a.get("riskPct")), fnum(a.get("R$"))
        if q >= 1 and eq == eq and pct == pct and rd == rd:
            unit, budget = rd / q, eq * pct   # riskPct is a fraction since the 2026-12-09 0-to-1 rule (0.01 = 1%)
            # T-SR2 / #159: the shared sizer q = min(qA, qR, qV) may size below the risk quantity (allocation / ADV cap); above it is always wrong
            R.check("sizing", s, q * unit <= budget * (1 + 1e-6),
                    "ARM %s qty %d risk $%.2f vs %.2f%% of equity $%.2f (unit $%.2f): above floor(budget / unit)" % (a["et"], q, rd, pct * 100, eq, unit))
            if (q + 1) * unit <= budget * (1 - 1e-6):
                R.below_risk_rows.append("ARM %s qty %d below the risk quantity floor(budget / unit) (unit $%.2f, budget $%.2f): a sizer cap, see the SIZE Info line" % (a["et"], q, unit, budget))
        R.check("scale-outs", s, int(fnum(a.get("t1Qty"), -1)) == (q // 2 if q > 1 else (1 if cfg.get("singleLot", "ExitAtT1") == "ExitAtT1" else 0)), "ARM %s qty %d t1Qty %s" % (a["et"], q, a.get("t1Qty")))
    for d, n in per_day.items():
        R.check("entry-window", +1, n <= 1, "%s has %d entries (one attempt per day)" % (d, n))
    # skip vocabulary
    for e in trace:
        m = SKIP.search(e["msg"])
        if m:
            R.check("skips", +1, m.group(1) in REASONS, "unknown SKIP reason " + m.group(1))
    # journal rows: targets, scale-outs, flat-by, same-bar, time stops, holdout
    for t in journal.values():
        s = t["side"]
        R.check("holdout", s, t["entry"] < HOLDOUT, "trade %s in the holdout" % t["entry"])
        t1rows = [r for r in t["rows"] if r["exitOrder"].endswith("LT1") or r["exitOrder"].endswith("ST1")]
        for r in t1rows:
            R.check("targets", s, (r["exitPrice"] >= t["target"] - 1e-9) if s > 0 else (r["exitPrice"] <= t["target"] + 1e-9) if t["target"] == t["target"] else True,
                    "T1 fill %s at %s worse than target %s" % (t["entry"], r["exitPrice"], t["target"]))
            R.check("scale-outs", s, r["qty"] == max(1, t["qty"] // 2), "T1 row qty %d of %d at %s (PS02LT1 = half)" % (r["qty"], t["qty"], t["entry"]))
        cut = early_close.get(t["entry"].date())
        flat = (datetime.combine(t["entry"].date(), cut) - timedelta(minutes=5)).time() if cut else FLAT
        for r in t["rows"]:
            R.check("flat-by", s, r["exit"].date() == t["entry"].date() and r["exit"].time() <= (datetime.combine(r["exit"].date(), flat) + timedelta(minutes=1)).time(),
                    "exit %s after the %s ET flat-by (entry %s)" % (r["exit"], flat, t["entry"]))
            R.check("same-bar", s, r["exit"] >= t["entry"], "exit %s before entry %s" % (r["exit"], t["entry"]))
    for x in exits:
        s = int(fnum(x.get("side"), 0))
        R.check("time-stops", s, x.get("reason") not in ("TIME", "T1+TIME"), "TIME exit at %s (PS-02 has no time stop)" % x["et"])
        if x.get("reason", "").endswith("INVALIDATION"):
            R.check("failed-break", s, cfg.get("failedBreak", "off") != "off" or variant == "BookSpec", "INVALIDATION exit at %s with FailedBreakExit off" % x["et"])
    # break-even: BookSpec only, after T1
    t1_times = sorted(x["et"] for x in t1s)
    for b in bes:
        s = int(fnum(b.get("side"), 0))
        R.check("break-even", s, variant == "BookSpec", "BE at %s in variant %s (Primary has no break-even)" % (b["et"], variant))
        R.check("break-even", s, any(t <= b["et"] for t in t1_times) or bool(skipped), "BE at %s before any T1" % b["et"])
    # trailing: monotone within a trade (between ARM lines), after T1 / T1-SKIPPED
    bounds = sorted(a["et"] for a in arms) + [datetime.max]
    for i in range(len(bounds) - 1):
        seg = [t for t in trails if bounds[i] <= t["et"] < bounds[i + 1]]
        if not seg:
            continue
        s = int(fnum(seg[0].get("side"), 0))
        stops = [fnum(t.get("stop")) for t in seg]
        mono = all(b >= a for a, b in zip(stops, stops[1:])) if s > 0 else all(b <= a for a, b in zip(stops, stops[1:]))
        R.check("trailing", s, mono, "trail not one-way after %s: %s" % (bounds[i], stops))
        started = [t for t in t1s if bounds[i] <= t["et"] <= seg[0]["et"]] or [k for k in skipped if bounds[i] <= k["et"] <= seg[0]["et"]] or cfg.get("singleLot") == "RunnerOnly"
        R.check("trailing", s, bool(started), "TRAIL at %s before T1 / T1-SKIPPED" % seg[0]["et"])
    # T1-SKIPPED lines are written and match the EXIT flags
    n_flag = sum(1 for x in exits if x.get("t1Skipped") == "1")
    R.check("t1-skipped", +1, n_flag <= len(skipped), "%d EXIT lines flag t1Skipped but only %d T1-SKIPPED lines" % (n_flag, len(skipped)))
    return R


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    c = sub.add_parser("compare")
    c.add_argument("--old", required=True); c.add_argument("--new", required=True); c.add_argument("--new-trace", default=None)
    c.add_argument("--chart-tz", default="America/Chicago")
    a = sub.add_parser("assert")
    a.add_argument("--journal", required=True); a.add_argument("--trace", required=True)
    a.add_argument("--chart-tz", default="America/Chicago")
    a.add_argument("--tick", type=float, default=0.25, help="instrument tick (ES / MES 0.25)")
    a.add_argument("--early-close", default="", help="comma list of YYYY-MM-DD=HHMM ET early closes (e.g. 2024-11-29=1315)")
    args = ap.parse_args(argv)
    tz = ZoneInfo(args.chart_tz)
    if args.cmd == "compare":
        trace = read_trace(args.new_trace, tz) if args.new_trace else []
        res = compare(read_journal(args.old, tz), read_journal(args.new, tz), trace, cfg_of(trace))
        return 1 if print_compare(res) else 0
    early = {}
    for part in filter(None, args.early_close.split(",")):
        d, hhmm = part.split("=")
        early[datetime.strptime(d, "%Y-%m-%d").date()] = time(int(hhmm) // 100, int(hhmm) % 100)
    trace = read_trace(args.trace, tz)
    rep = assertions(read_journal(args.journal, tz), trace, cfg_of(trace), early, args.tick)
    bad = rep.report()
    rep.below_risk(rep.below_risk_rows)
    print("journal assertions failed: %d" % bad)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
