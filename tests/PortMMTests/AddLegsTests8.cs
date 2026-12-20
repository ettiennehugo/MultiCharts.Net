using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using PowerLanguage.Function;

static partial class Program
{
	static void JsonZeroFloatTests()
	{
		// "0.0" float literals (ddSteps mult 0.0 and other fields) parse and apply
		{
			var w = new List<string>();
			var c = PortMmConfigLoader.Parse("{ \"ddSteps\": [ { \"dd\": 0.000001, \"mult\": 0.5 }, { \"dd\": 0.06, \"mult\": 0.25 }, { \"dd\": 0.10, \"mult\": 0.0 } ], \"scratchR\": 0.0, \"heatCap\": 0.020 }", new PortMmConfig(), w);
			Check(w.Count == 0 && c.ddSteps.Length == 3 && c.ddSteps[2].mult == 0.0 && c.scratchR == 0.0 && Near(c.heatCap, 0.02), $"JSON 0.0 float literals parse and apply ({string.Join("|", w)}) mult {c.ddSteps[2].mult} scratchR {c.scratchR}");
			var w2 = new List<string>();
			var c2 = PortMmConfigLoader.Parse("{ \"riskPerTrade\": 0.0, \"minContracts\": 0 }", new PortMmConfig(), w2);
			Check(w2.Count == 2 && c2.riskPerTrade == new PortMmConfig().riskPerTrade && c2.minContracts == 1, $"JSON 0.0 / 0 out of range still rejected per field with a Warning ({string.Join("|", w2)})");
		}
		// existing error handling preserved: invalid JSON, non-object, trailing text
		{
			var w = new List<string>(); bool rej;
			PortMmConfigLoader.Parse("{ \"heatCap\": ", new PortMmConfig(), w, out rej);
			bool a = rej && w.Any(x => x.Contains("not valid JSON"));
			w.Clear(); PortMmConfigLoader.Parse("[1, 2]", new PortMmConfig(), w, out rej);
			bool b = rej && w.Any(x => x.Contains("not a JSON object"));
			w.Clear(); PortMmConfigLoader.Parse("{ \"heatCap\": 0.02 } trailing", new PortMmConfig(), w, out rej);
			bool cc = rej && w.Any(x => x.Contains("not valid JSON"));
			w.Clear(); PortMmConfigLoader.Parse("", new PortMmConfig(), w, out rej);
			bool d = rej;
			w.Clear(); var ok = PortMmConfigLoader.Parse("{ /* c */ \"heatCap\": 0.02 } // tail", new PortMmConfig(), w, out rej);
			bool e = !rej && Near(ok.heatCap, 0.02);
			Check(a && b && cc && d && e, $"JSON error handling preserved (invalid {a}, non-object {b}, trailing {cc}, empty {d}, comments {e})");
		}
		// floats are read as decimal, so Newtonsoft never boxes a double (BoxedPrimitives.Get(double) divides 1.0 / value for 0.0)
		{
			var jr = new Newtonsoft.Json.JsonTextReader(new StringReader("0.0"));
			jr.FloatParseHandling = Newtonsoft.Json.FloatParseHandling.Decimal;
			var tok = JToken.ReadFrom(jr) as JValue;
			Check(tok != null && tok.Type == JTokenType.Float && tok.Value is decimal && tok.Value<double>() == 0.0, "FloatParseHandling.Decimal: 0.0 literal stored as decimal, converts to double 0");
			string src = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../../_PortMM.Function.CS"));
			Check(src.Contains("jr.FloatParseHandling = FloatParseHandling.Decimal;") && src.Contains("JToken.ReadFrom(jr)") && !src.Contains("JToken.Parse("), "PortMmConfigLoader.Parse reads JSON with FloatParseHandling.Decimal (no JToken.Parse)");
		}
	}
}
