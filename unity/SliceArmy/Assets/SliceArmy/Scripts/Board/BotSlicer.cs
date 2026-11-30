// SLICE ARMY — bot slicing AI (port of js/bot.js). It picks a real cut line on the shared board; the cut then
// runs through exactly the same physics/grinder path as the player's. Each candidate cut is scored by
// forward-simulating a cloned physics world. Runs as an IEnumerator so the work is spread over frames.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SliceArmy
{
    public sealed class PlayerState
    {
        public Dictionary<string, string> Deck; public Dictionary<string, int> Levels;
        public List<RosterUnit> Roster = new List<RosterUnit>();
        public Dictionary<string, float> Bars = new Dictionary<string, float>();
        public Dictionary<string, int> Costs = new Dictionary<string, int>();
        public Dictionary<string, int> Counts = new Dictionary<string, int>();
        public int TotalUnits; public float TotalMaterial, RoundMaterial;

        public PlayerState(Dictionary<string, string> deck, Dictionary<string, int> levels)
        {
            Deck = deck; Levels = levels;
            foreach (var c in Config.ColorOrder) { Bars[c] = 0; Costs[c] = Units.Stats(deck[c], levels[deck[c]]).SpawnCost; Counts[c] = 0; }
        }
    }

    public sealed class CutChoice { public P2 A, B; public float Expected; public float Value; }

    public static class BotSlicer
    {
        /// <summary>Colour priorities from army composition (the bot "wants" certain units).</summary>
        public static Dictionary<string, float> ColorWeights(PlayerState me, PlayerState foe, int round)
        {
            Behavior Beh(RosterUnit u) => Config.Units[u.Type].Behavior;
            int total = Mathf.Max(1, me.Roster.Count);
            var w = new Dictionary<string, float> { { "red", 1 }, { "blue", 1 }, { "purple", 1 }, { "yellow", 1 } };
            int front = 0; foreach (var u in me.Roster) if (Beh(u) == Behavior.Tank || Beh(u) == Behavior.Giant) front++;
            if ((float)front / total < 0.35f || me.Roster.Count < 2) w["red"] *= 1.6f; // lacks frontline
            else w["blue"] *= 1.35f;                                                  // has frontline: add damage
            int foeArchers = 0, myAssassins = 0, foeAssassins = 0;
            foreach (var u in foe.Roster) { if (Beh(u) == Behavior.Ranged) foeArchers++; if (Beh(u) == Behavior.Assassin) foeAssassins++; }
            foreach (var u in me.Roster) if (Beh(u) == Behavior.Assassin) myAssassins++;
            if (foeArchers >= 3 && foeArchers > myAssassins * 2) w["purple"] *= 1.6f; // counter archers
            if (foeAssassins >= 3) w["red"] *= 1.25f;
            if (round >= 2) w["yellow"] *= 1.2f + 0.12f * round;                      // giants for late rounds
            foreach (var c in Config.ColorOrder) if (me.Bars[c] / me.Costs[c] > 0.6f) w[c] *= 1.2f; // finish a nearly full bar
            return w;
        }

        static float Utility(Dictionary<string, float> mat, Dictionary<string, float> w)
        {
            float v = 0; foreach (var kv in mat) v += kv.Value * (w.TryGetValue(kv.Key, out var k) ? k : 1); return v;
        }

        static CutChoice RandomCandidate(BoardSim board)
        {
            var pieces = board.Pieces;
            if (pieces.Count == 0) return null;
            float total = 0; foreach (var p in pieces) total += p.Area;
            float r = Rng.Value * total; var piece = pieces[0];
            foreach (var p in pieces) { r -= p.Area; if (r <= 0) { piece = p; break; } }
            var pts = board.WorldPts(piece);
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var q in pts) { minX = Mathf.Min(minX, q.X); maxX = Mathf.Max(maxX, q.X); minY = Mathf.Min(minY, q.Y); maxY = Mathf.Max(maxY, q.Y); }
            Vector2 c = piece.Rb.position;
            float px = c.x + (Rng.Value - 0.5f) * (maxX - minX) * 0.7f;
            float py = c.y + (Rng.Value - 0.5f) * (maxY - minY) * 0.5f;
            float k = Rng.Value;
            float ang = k < 0.5f ? Mathf.PI / 2 + (Rng.Value - 0.5f) * 0.8f : k < 0.8f ? Mathf.PI / 4 * (Rng.Value < 0.5f ? 1 : 3) + (Rng.Value - 0.5f) * 0.5f : Rng.Value * Mathf.PI;
            float L = 2.2f + Rng.Value * (Config.Bot.MaxCutLength - 2.2f);
            float dx = Mathf.Cos(ang) * L / 2, dy = Mathf.Sin(ang) * L / 2;
            P2 Clamp(float x, float y) => new P2(Mathf.Min(board.W - 0.1f, Mathf.Max(0.1f, x)), Mathf.Min(board.H - 0.1f, Mathf.Max(1.2f, y)));
            var a = Clamp(px - dx, py - dy); var b = Clamp(px + dx, py + dy);
            if (a.Y < b.Y) { var t = a; a = b; b = t; } // swipe top → bottom reads naturally
            if (board.CountCuts(a, b) < 1) return null;
            return new CutChoice { A = a, B = b };
        }

        static Dictionary<string, float> Simulate(BoardSnapshot snap, CutChoice cut, float seconds, out BoardSnapshot after)
        {
            var mat = new Dictionary<string, float> { { "red", 0 }, { "blue", 0 }, { "purple", 0 }, { "yellow", 0 } };
            using (var sim = BoardSim.FromSnapshot(snap))
            {
                if (cut != null) sim.Slice(cut.A, cut.B);
                int steps = Mathf.RoundToInt(seconds * 30);
                for (int i = 0; i < steps; i++) foreach (var e in sim.Step(1f / 30)) mat[e.Color] += e.Material;
                after = sim.Snapshot();
            }
            return mat;
        }

        static CutChoice Fallback(BoardSim board)
        {
            foreach (var p in board.Pieces)
            {
                var pts = board.WorldPts(p); Vector2 c = p.Rb.position;
                float minY = float.MaxValue, maxY = float.MinValue; foreach (var q in pts) { minY = Mathf.Min(minY, q.Y); maxY = Mathf.Max(maxY, q.Y); }
                var a = new P2(c.x, maxY + 0.3f); var b = new P2(c.x + 0.01f, minY - 0.3f);
                if (board.CountCuts(a, b) > 0) return new CutChoice { A = a, B = b };
            }
            return null;
        }

        /// <summary>Coroutine: yields between simulations; sets result.Value (null when nothing can be cut).</summary>
        public static IEnumerator ChooseCut(BoardSim board, PlayerState me, PlayerState foe, int round, string difficulty, Ref<CutChoice> result)
        {
            if (!Config.Bot.Difficulties.TryGetValue(difficulty, out var D)) D = Config.Bot.Difficulties["normal"];
            var w = new Dictionary<string, float> { { "red", 1 }, { "blue", 1 }, { "purple", 1 }, { "yellow", 1 } };
            if (D.UseComposition)
            {
                var cw = ColorWeights(me, foe, round);
                foreach (var c in Config.ColorOrder) w[c] = 1 + (cw[c] - 1) * D.CompositionStrength;
            }
            var wFoe = new Dictionary<string, float> { { "red", 1 }, { "blue", 1 }, { "purple", 1 }, { "yellow", 1 } };
            var snap = board.Snapshot();
            var cands = new List<CutChoice>();
            for (int tries = 0; cands.Count < D.Candidates && tries < D.Candidates * 25; tries++) { var c = RandomCandidate(board); if (c != null) cands.Add(c); }
            if (cands.Count == 0) { result.Value = Fallback(board); yield break; }
            if (Rng.Value > D.SmartChance) { result.Value = cands[0]; yield break; } // easy: random valid cut
            CutChoice best = null;
            foreach (var c in cands)
            {
                var mat = Simulate(snap, c, Config.Bot.SimSeconds, out var after);
                float v = Utility(mat, w) + Rng.Value * 0.5f;
                yield return null;
                if (D.Lookahead > 0) // consider what this leaves for the opponent
                {
                    float oppBest = 0;
                    using (var afterSim = BoardSim.FromSnapshot(after))
                    {
                        var oppCands = new List<CutChoice>();
                        for (int i = 0; i < D.Lookahead; i++) { var oc = RandomCandidate(afterSim); if (oc != null) oppCands.Add(oc); }
                        afterSim.Dispose();
                        foreach (var oc in oppCands)
                        {
                            oppBest = Mathf.Max(oppBest, Utility(Simulate(after, oc, Config.Bot.SimSeconds * 0.8f, out _), wFoe));
                            yield return null;
                        }
                    }
                    v -= D.LookaheadWeight * oppBest;
                }
                c.Value = v; c.Expected = 0; foreach (var x in mat.Values) c.Expected += x;
                if (best == null || v > best.Value) best = c;
            }
            result.Value = best;
        }
    }

    public sealed class Ref<T> { public T Value; }
}
