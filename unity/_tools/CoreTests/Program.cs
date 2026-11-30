// Headless checks for the pure C# core (same matrix as slash-army/tests/battle-balance.js).
using System; using System.Collections.Generic; using System.Linq; using SliceArmy;
static class Program {
  static int uid = 0;
  static List<RosterUnit> Army(Dictionary<string,int> spec) { var l = new List<RosterUnit>(); foreach (var kv in spec) for (int i = 0; i < kv.Value; i++) l.Add(new RosterUnit { Uid = ++uid, Type = kv.Key, Level = 1 }); return l; }
  static (int win, float t, float surv) Fight(Dictionary<string,int> a, Dictionary<string,int> b, int n) {
    int w = 0; float T = 0, s = 0;
    for (int i = 0; i < n; i++) { var st = BattleSim.Create(Army(a), Army(b)); int k = 0; while (st.Winner == '\0' && k++ < 6000) BattleSim.Step(st, 1f/30); if (st.Winner == 'p') w++; T += st.T; s += st.Units.Count(u => u.Alive); }
    return ((int)Math.Round(100.0 * w / n), T / n, s / n);
  }
  static void Main() {
    var pure = new Dictionary<string, Dictionary<string,int>> { ["knight"] = new() { ["knight"] = 6 }, ["archer"] = new() { ["archer"] = 8 }, ["assassin"] = new() { ["assassin"] = 7 }, ["giant"] = new() { ["giant"] = 3 } };
    Console.WriteLine("Cost-equal pure armies (row win% vs column):");
    Console.WriteLine("          " + string.Join("", pure.Keys.Select(k => k.PadLeft(9))));
    foreach (var a in pure.Keys) Console.WriteLine(a.PadRight(10) + string.Join("", pure.Keys.Select(b => Fight(pure[a], pure[b], 80).win.ToString().PadLeft(9))));
    var big = new Dictionary<string,int> { ["knight"] = 8, ["archer"] = 8, ["assassin"] = 5, ["giant"] = 4 };
    var r = Fight(big, big, 20); Console.WriteLine($"Big battle 25v25: win {r.win}% avgT {r.t:F1}s survivors {r.surv:F1}");
    // units / profile checks
    var st1 = Units.Stats("knight", 1); var st5 = Units.Stats("knight", 5);
    Console.WriteLine($"knight L1 hp {st1.Hp} dmg {st1.Dmg} | L5 hp {st5.Hp} dmg {st5.Dmg} atk {st5.AtkInterval}");
    var prof = Units.DefaultProfile();
    Console.WriteLine($"deck power {Units.DeckPower(prof.DeckMap(), prof.LevelMap())} upgrade knight {Units.UpgradeCost("knight",1)} giant {Units.UpgradeCost("giant",3)}");
  }
}
