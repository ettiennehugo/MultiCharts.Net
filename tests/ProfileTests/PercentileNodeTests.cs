using System;
using System.Collections.Generic;
using PM = Extracted.ProfileMath;

// VPB-10 percentile HVN / LVN spans (ProfileMath.PercentileNodes, used by _VolumeProfileBase.buildNodesFromLevels).
// An LVN is an interior valley: an HVN below it and an HVN above it at any distance; the profile tails are never LVNs.
static partial class Program
{
	const double Tick = 0.25;

	// Same as _VpHistogram.smooth(src, 3) and _VpHistogram.percentile (the inputs _VolumeProfileBase hands PercentileNodes).
	static double[] Smooth3(double[] src)
	{
		var dst = new double[src.Length];
		for (int i = 0; i < src.Length; i++)
		{
			int a = Math.Max(0, i - 1), b = Math.Min(src.Length - 1, i + 1);
			double sum = 0; for (int k = a; k <= b; k++) sum += src[k];
			dst[i] = sum / (b - a + 1);
		}
		return dst;
	}

	static double Pct(double[] src, double pct)
	{
		var s = (double[])src.Clone(); Array.Sort(s);
		double pos = pct * (s.Length - 1); int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
		return lo == hi ? s[lo] : s[lo] * (1 - (pos - lo)) + s[hi] * (pos - lo);
	}

	static double[] Grid(int n, double lo) { var p = new double[n]; for (int i = 0; i < n; i++) p[i] = lo + i * Tick; return p; }

	// _VolumeProfileBase defaults: smooth 3, HVN 80th / LVN 20th percentile, MinNodeTicks 3, MaxLvnFractionOfRange 0.12.
	static void Nodes(double[] prices, double[] raw, List<int[]> hvn, List<int[]> lvn, out double[] vols)
	{
		vols = Smooth3(raw);
		double range = prices[prices.Length - 1] - prices[0];
		PM.PercentileNodes(prices, vols, Pct(vols, 0.8), Pct(vols, 0.2), 3 * Tick, range * 0.12, hvn, lvn);
	}

	// The removed rule: both LVN edges within 4 ticks of an HVN edge. Kept here only to show what it missed.
	static int OldRuleLvnCount(double[] prices, List<int[]> hvn, List<int[]> lvn)
	{
		int c = 0; double gapMax = 4 * Tick + 1e-12;
		foreach (int[] l in lvn)
		{
			bool below = false, above = false;
			foreach (int[] h in hvn)
			{
				double g1 = prices[l[0]] - prices[h[1]], g2 = prices[h[0]] - prices[l[1]];
				if (g1 >= 0 && g1 <= gapMax) below = true;
				if (g2 >= 0 && g2 <= gapMax) above = true;
			}
			if (below && above) c++;
		}
		return c;
	}

	static bool Interior(List<int[]> hvn, int[] l) { return hvn.Count >= 2 && hvn[0][1] <= l[0] && hvn[hvn.Count - 1][0] >= l[1]; }

	static double Gauss(int i, double c, double s, double a) { double z = (i - c) / s; return a * Math.Exp(-0.5 * z * z); }

	static void TestPercentileNodes()
	{
		var hvn = new List<int[]>(); var lvn = new List<int[]>(); double[] vols;

		// 1. Smooth 20-session @ES-like composite: 1200 rows (300 points), five value areas, thin tails, deterministic ripple.
		//    Four humps clear the 80th percentile; the fifth (row 1060) does not, so the dip below it is part of the upper tail.
		//    The shoulders from each HVN edge down to the trough are tens of ticks wide; the 4-tick cap found no LVN here.
		{
			int n = 1200; var p = Grid(n, 5700.0); var v = new double[n];
			for (int i = 0; i < n; i++)
				v[i] = 1000 * (Gauss(i, 200, 35, 1.0) + Gauss(i, 420, 50, 0.8) + Gauss(i, 650, 40, 1.2) + Gauss(i, 900, 60, 0.7) + Gauss(i, 1060, 30, 0.5))
					+ 5 + 2 * Math.Sin(i * 1.7);
			Nodes(p, v, hvn, lvn, out vols);
			int minShoulder = int.MaxValue;
			foreach (int[] l in lvn)
				foreach (int[] h in hvn)
				{
					if (h[1] < l[0]) minShoulder = Math.Min(minShoulder, l[0] - h[1]);
					if (h[0] > l[1]) minShoulder = Math.Min(minShoulder, h[0] - l[1]);
				}
			Check(hvn.Count == 4, "PN composite: 4 HVNs (got " + hvn.Count + ")");
			Check(lvn.Count == 3, "PN composite: an LVN in each of the 3 gaps between HVNs (got " + lvn.Count + ")");
			bool between = lvn.Count == 3 && hvn.Count == 4;
			for (int k = 0; between && k < 3; k++) between = hvn[k][1] <= lvn[k][0] && hvn[k + 1][0] >= lvn[k][1];
			Check(between, "PN composite: LVN k lies between HVN k and HVN k+1");
			Check(lvn.Count == 3 && lvn[0][2] > 280 && lvn[0][2] < 340 && lvn[2][2] > 750 && lvn[2][2] < 800, "PN composite: troughs at the valley floors");
			Check(minShoulder > 4 && minShoulder < int.MaxValue, "PN composite: every shoulder is wider than the old 4-tick cap (min " + minShoulder + " ticks)");
			Check(OldRuleLvnCount(p, hvn, lvn) == 0, "PN composite: the removed 4-tick adjacency rule kept none of them (the lvns(0) symptom)");
			bool noTail = true; foreach (int[] l in lvn) noTail &= Interior(hvn, l) && l[0] > 0 && l[1] < n - 1;
			Check(noTail, "PN composite: neither thin tail is an LVN");
			bool upperDip = false; foreach (int[] l in lvn) upperDip |= l[2] > hvn[hvn.Count - 1][1];
			Check(!upperDip, "PN composite: the dip between the top HVN and the sub-threshold hump above it is a tail, not an LVN");
		}

		// 2. Bimodal session, triangular humps with 20-tick shoulders: one interior LVN, both tails excluded.
		{
			int n = 100; var p = Grid(n, 5000.0); var v = new double[n];
			for (int i = 0; i < n; i++) v[i] = 1 + Math.Max(0, 25 - Math.Abs(i - 25)) * 4 + Math.Max(0, 25 - Math.Abs(i - 75)) * 4;
			Nodes(p, v, hvn, lvn, out vols);
			Check(hvn.Count == 2 && lvn.Count == 1 && lvn[0][0] <= 50 && lvn[0][1] >= 50 && Interior(hvn, lvn[0]),
				"PN bimodal wide shoulders: 2 HVNs, 1 LVN around row 50 (" + hvn.Count + "/" + lvn.Count + ")");
			Check(lvn.Count == 1 && lvn[0][0] - hvn[0][1] > 4 && hvn[1][0] - lvn[0][1] > 4 && OldRuleLvnCount(p, hvn, lvn) == 0,
				"PN bimodal wide shoulders: kept although the HVN edges are more than 4 ticks away");
		}

		// 3. Regression: the narrow valley the old rule accepted (HVN edges 1 tick away) is still an LVN; tails are not.
		{
			double[] v = { 1, 1, 1, 10, 10, 10, 10, 1, 1, 1, 1, 10, 10, 10, 10, 1, 1, 1 };
			var p = Grid(v.Length, 100.0);
			PM.PercentileNodes(p, v, 5, 2, 3 * Tick, 100, hvn, lvn);
			Check(hvn.Count == 2 && hvn[0][0] == 3 && hvn[0][1] == 6 && hvn[1][0] == 11 && hvn[1][1] == 14, "PN narrow: HVN rows [3,6] and [11,14]");
			Check(lvn.Count == 1 && lvn[0][0] == 7 && lvn[0][1] == 10 && lvn[0][2] == 7, "PN narrow: LVN rows [7,10], trough = first minimum");
			Check(OldRuleLvnCount(p, hvn, lvn) == 1, "PN narrow: the old rule agreed on this one");
		}

		// 4. Tails: a dip and a bump above the highest HVN, and a flat lower wing, are not LVNs.
		{
			double[] v = { 1, 1, 1, 1, 10, 10, 10, 10, 1, 1, 1, 1, 10, 10, 10, 10, 2, 1, 1, 1, 4, 4, 4, 1, 1, 1 };
			var p = Grid(v.Length, 100.0);
			PM.PercentileNodes(p, v, 5, 2, 3 * Tick, 100, hvn, lvn);
			Check(hvn.Count == 2 && lvn.Count == 1 && lvn[0][0] == 8 && lvn[0][1] == 11, "PN tails: only the valley between the HVNs (" + lvn.Count + ")");
		}

		// 5. Three HVNs: two LVNs in ascending order.
		{
			double[] v = { 1, 9, 9, 9, 9, 1, 1, 1, 1, 9, 9, 9, 9, 1, 1, 1, 1, 1, 9, 9, 9, 9, 1 };
			var p = Grid(v.Length, 100.0);
			PM.PercentileNodes(p, v, 5, 2, 3 * Tick, 100, hvn, lvn);
			Check(hvn.Count == 3 && lvn.Count == 2 && lvn[0][0] == 5 && lvn[0][1] == 8 && lvn[1][0] == 13 && lvn[1][1] == 17, "PN tri-modal: LVNs [5,8] and [13,17]");
		}

		// 6. Width limits: wider than maxLvnWidth or narrower than minWidth drops the LVN; an HVN narrower than minWidth is no anchor.
		{
			double[] v = { 1, 9, 9, 9, 9, 1, 1, 1, 1, 1, 1, 9, 9, 9, 9, 1 };
			var p = Grid(v.Length, 100.0);
			PM.PercentileNodes(p, v, 5, 2, 3 * Tick, 5 * Tick, hvn, lvn);
			Check(hvn.Count == 2 && lvn.Count == 1, "PN width: 5-tick span kept at maxLvnWidth = 5 ticks");
			PM.PercentileNodes(p, v, 5, 2, 3 * Tick, 4 * Tick, hvn, lvn);
			Check(lvn.Count == 0, "PN width: dropped at maxLvnWidth = 4 ticks");
			PM.PercentileNodes(p, v, 5, 2, 6 * Tick, 100, hvn, lvn);
			Check(hvn.Count == 0 && lvn.Count == 0, "PN width: minWidth 6 ticks drops the 4-row HVNs, so no LVN either");
			double[] w = { 1, 9, 9, 9, 1, 1, 1, 1, 9, 1 };
			PM.PercentileNodes(Grid(w.Length, 100.0), w, 5, 2, 2 * Tick, 100, hvn, lvn);
			Check(hvn.Count == 1 && lvn.Count == 0, "PN width: a one-row spike above is not an HVN, so the valley is a tail");
		}

		// 7. Unimodal: no LVN. Degenerate inputs: empty lists, no throw.
		{
			int n = 60; var p = Grid(n, 100.0); var v = new double[n];
			for (int i = 0; i < n; i++) v[i] = 1 + Gauss(i, 30, 8, 100);
			Nodes(p, v, hvn, lvn, out vols);
			Check(hvn.Count == 1 && lvn.Count == 0, "PN unimodal: 1 HVN, no LVN");
			hvn.Add(new[] { 0, 0, 0 }); lvn.Add(new[] { 0, 0, 0 });
			PM.PercentileNodes(null, null, 1, 0, 0, 1, hvn, lvn);
			Check(hvn.Count == 0 && lvn.Count == 0, "PN null input clears both lists");
		}

		// 8. Sparse fallback rows (uneven spacing): spans use prices, not row counts.
		{
			double[] p = { 100, 100.25, 100.5, 101, 103, 105, 106, 106.25, 106.5 };
			double[] v = { 9, 9, 9, 1, 1, 1, 9, 9, 9 };
			PM.PercentileNodes(p, v, 5, 2, 0.5, 100, hvn, lvn);
			Check(hvn.Count == 2 && lvn.Count == 1 && lvn[0][0] == 3 && lvn[0][1] == 5, "PN sparse rows: LVN [101, 105]");
			PM.PercentileNodes(p, v, 5, 2, 0.5, 3.0, hvn, lvn);
			Check(lvn.Count == 0, "PN sparse rows: 4-point LVN dropped at maxLvnWidth 3");
		}
	}
}
