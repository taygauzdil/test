// SLICE ARMY — level scaling, deck power, upgrade cost, profile and bot deck (port of js/units.js).
// Pure C# (no UnityEngine) so it can be unit-tested outside Unity.
using System;
using System.Collections.Generic;

namespace SliceArmy
{
    public static class Rng
    {
        static Random _r = new Random();
        public static void Seed(int s) { _r = new Random(s); }
        /// <summary>Uniform [0,1) like Math.random().</summary>
        public static float Value => (float)_r.NextDouble();
        public static float Range(float a, float b) => a + (b - a) * Value;
        public static int Int(int maxExclusive) => (int)Math.Floor(Value * maxExclusive) % Math.Max(1, maxExclusive);
    }

    public static class M
    {
        /// <summary>JavaScript Math.round (half up).</summary>
        public static int JsRound(double v) => (int)Math.Floor(v + 0.5);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static float Hypot(float x, float y) => (float)Math.Sqrt(x * x + y * y);
    }

    /// <summary>Combat stats for a unit at a level.</summary>
    public sealed class UnitStats
    {
        public UnitDef Def; public string Id; public int Level;
        public float Hp, Dmg, AtkInterval, MoveSpeed, Range;
        public int SpawnCost;
        public string Name => Def.Name; public string Rarity => Def.Rarity; public Behavior Behavior => Def.Behavior;
        public float Knockback => Def.Knockback; public float AoeRadius => Def.AoeRadius; public float Radius => Def.Radius; public float Mass => Def.Mass;
    }

    [Serializable]
    public sealed class Profile
    {
        public int coins;
        public string difficulty;
        public int wins, losses;
        // JsonUtility friendly parallel arrays
        public string[] deckColors; public string[] deckUnits;
        public string[] levelIds; public int[] levelValues;

        public string Deck(string color) { int i = Array.IndexOf(deckColors, color); return i >= 0 ? deckUnits[i] : Config.DeckSlots[color][0]; }
        public void SetDeck(string color, string id) { int i = Array.IndexOf(deckColors, color); if (i >= 0) deckUnits[i] = id; }
        public int Level(string id) { int i = Array.IndexOf(levelIds, id); return i >= 0 ? Math.Max(1, levelValues[i]) : 1; }
        public void SetLevel(string id, int lv) { int i = Array.IndexOf(levelIds, id); if (i >= 0) levelValues[i] = lv; }
        public Dictionary<string, string> DeckMap() { var d = new Dictionary<string, string>(); foreach (var c in Config.ColorOrder) d[c] = Deck(c); return d; }
        public Dictionary<string, int> LevelMap() { var d = new Dictionary<string, int>(); foreach (var id in Config.Units.Keys) d[id] = Level(id); return d; }
    }

    public static class Units
    {
        public static UnitStats Stats(string id, int level)
        {
            var d = Config.Units[id];
            var s = Config.Progression.StatScaling;
            int L = Math.Max(0, (level <= 0 ? 1 : level) - 1);
            Func<string, double> scale = k => Math.Pow(1 + (s.TryGetValue(k, out var v) ? v : 0), L);
            int cost = Config.Progression.ChangeCostOnUpgrade ? M.JsRound(d.SpawnCost * (1 + Config.Progression.SpawnCostPerLevel * L)) : d.SpawnCost;
            return new UnitStats
            {
                Def = d, Id = id, Level = level <= 0 ? 1 : level,
                Hp = M.JsRound(d.Hp * scale("hp")),
                Dmg = M.JsRound(d.Dmg * scale("dmg")),
                AtkInterval = (float)Math.Round(d.AtkInterval * scale("atkInterval"), 3),
                MoveSpeed = (float)Math.Round(d.MoveSpeed * scale("moveSpeed"), 2),
                Range = (float)Math.Round(d.Range * scale("range"), 2),
                SpawnCost = cost,
            };
        }

        /// <summary>Single-number power score for progression feedback. Not used by combat.</summary>
        public static int Power(UnitStats st)
        {
            double dps = st.Dmg / st.AtkInterval * (st.AoeRadius > 0 ? 1.8 : 1) * (st.Range > 3 ? 1.25 : 1);
            return M.JsRound(Math.Sqrt(st.Hp * dps) * 2.2 / st.SpawnCost * 40);
        }

        public static int DeckPower(Dictionary<string, string> deck, Dictionary<string, int> levels)
        {
            int p = 0;
            foreach (var c in Config.ColorOrder) p += Power(Stats(deck[c], levels.TryGetValue(deck[c], out var l) ? l : 1));
            return p;
        }

        /// <summary>Coins to go from level to level+1, or -1 when maxed.</summary>
        public static int UpgradeCost(string id, int level)
        {
            if (level >= Config.Progression.MaxLevel) return -1;
            return M.JsRound(Config.Progression.UpgradeCost[Config.Units[id].Rarity] * Math.Pow(Config.Progression.UpgradeCostGrowth, level - 1));
        }

        public static Profile DefaultProfile()
        {
            var p = new Profile
            {
                coins = Config.Progression.StartingCoins, difficulty = Config.DefaultDifficulty,
                deckColors = (string[])Config.ColorOrder.Clone(), deckUnits = new string[Config.ColorOrder.Length],
                levelIds = new string[Config.Units.Count], levelValues = new int[Config.Units.Count],
            };
            for (int i = 0; i < Config.ColorOrder.Length; i++) p.deckUnits[i] = Config.DeckSlots[Config.ColorOrder[i]][0];
            int k = 0; foreach (var id in Config.Units.Keys) { p.levelIds[k] = id; p.levelValues[k] = 1; k++; }
            return p;
        }

        /// <summary>Repairs a loaded profile (new units / colors added since it was saved).</summary>
        public static Profile Sanitize(Profile loaded)
        {
            var def = DefaultProfile();
            if (loaded == null) return def;
            def.coins = loaded.coins; def.wins = loaded.wins; def.losses = loaded.losses;
            if (!string.IsNullOrEmpty(loaded.difficulty) && Config.Bot.Difficulties.ContainsKey(loaded.difficulty)) def.difficulty = loaded.difficulty;
            if (loaded.levelIds != null && loaded.levelValues != null)
                for (int i = 0; i < loaded.levelIds.Length && i < loaded.levelValues.Length; i++) def.SetLevel(loaded.levelIds[i], Math.Max(1, Math.Min(Config.Progression.MaxLevel, loaded.levelValues[i])));
            if (loaded.deckColors != null && loaded.deckUnits != null)
                for (int i = 0; i < loaded.deckColors.Length && i < loaded.deckUnits.Length; i++)
                    if (Config.DeckSlots.TryGetValue(loaded.deckColors[i], out var opts) && Array.IndexOf(opts, loaded.deckUnits[i]) >= 0) def.SetDeck(loaded.deckColors[i], loaded.deckUnits[i]);
            return def;
        }

        /// <summary>Bot deck: same slots, levels comparable to the player's (random +/- variance, average preserved).</summary>
        public static void MakeBotDeck(Profile profile, out Dictionary<string, string> deck, out Dictionary<string, int> levels)
        {
            deck = new Dictionary<string, string>(); levels = new Dictionary<string, int>();
            int v = Config.Progression.BotLevelVariance;
            var ids = new List<string>();
            foreach (var c in Config.ColorOrder) { var opts = Config.DeckSlots[c]; var id = opts[Rng.Int(opts.Length)]; deck[c] = id; ids.Add(id); }
            var deltas = new List<int>(); foreach (var _ in ids) deltas.Add(M.JsRound((Rng.Value * 2 - 1) * v));
            double mean = 0; foreach (var d in deltas) mean += d; mean /= deltas.Count;
            for (int i = 0; i < ids.Count; i++)
            {
                int b = profile.Level(profile.Deck(Config.ColorOrder[i]));
                levels[ids[i]] = Math.Max(1, Math.Min(Config.Progression.MaxLevel, b + M.JsRound(deltas[i] - mean)));
            }
            foreach (var id in Config.Units.Keys) if (!levels.ContainsKey(id)) levels[id] = 1;
        }
    }
}
