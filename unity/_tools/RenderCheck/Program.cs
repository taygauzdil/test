// Offline render check: runs the real Painter/UnitArt/ArenaView/fruit code and rasterizes the triangles to PNG.
using System; using System.Collections.Generic; using System.IO; using System.IO.Compression; using UnityEngine; using SliceArmy;
static class Program {
  static void Raster(Painter p, int W, int H, string path, Color bg, int ss = 2) {
    int w = W * ss, h = H * ss; var img = new float[w * h * 3];
    for (int i = 0; i < w * h; i++) { img[i*3] = bg.r; img[i*3+1] = bg.g; img[i*3+2] = bg.b; }
    var Vv = p.Verts; var I = p.Idx;
    for (int t = 0; t + 2 < I.Count; t += 3) {
      var a = Vv[I[t]]; var b = Vv[I[t+1]]; var c = Vv[I[t+2]];
      float ax = a.position.x*ss, ay = a.position.y*ss, bx = b.position.x*ss, by = b.position.y*ss, cx = c.position.x*ss, cy = c.position.y*ss;
      float area = (bx-ax)*(cy-ay)-(by-ay)*(cx-ax); if (Math.Abs(area) < 1e-6f) continue;
      int x0 = Math.Max(0,(int)Math.Floor(Math.Min(ax,Math.Min(bx,cx)))), x1 = Math.Min(w-1,(int)Math.Ceiling(Math.Max(ax,Math.Max(bx,cx))));
      int y0 = Math.Max(0,(int)Math.Floor(Math.Min(ay,Math.Min(by,cy)))), y1 = Math.Min(h-1,(int)Math.Ceiling(Math.Max(ay,Math.Max(by,cy))));
      Color ca = a.color, cb = b.color, cc = c.color;
      for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) {
        float px = x + 0.5f, py = y + 0.5f;
        float w0 = ((bx-px)*(cy-py)-(by-py)*(cx-px))/area, w1 = ((cx-px)*(ay-py)-(cy-py)*(ax-px))/area, w2 = 1-w0-w1;
        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
        float r = ca.r*w0+cb.r*w1+cc.r*w2, g = ca.g*w0+cb.g*w1+cc.g*w2, bl = ca.b*w0+cb.b*w1+cc.b*w2, al = ca.a*w0+cb.a*w1+cc.a*w2;
        int i = (y*w+x)*3; img[i] = img[i]*(1-al)+r*al; img[i+1] = img[i+1]*(1-al)+g*al; img[i+2] = img[i+2]*(1-al)+bl*al;
      }
    }
    // downsample + PNG
    var raw = new byte[H * (W * 3 + 1)];
    for (int y = 0; y < H; y++) { raw[y*(W*3+1)] = 0; for (int x = 0; x < W; x++) for (int k = 0; k < 3; k++) { float s = 0; for (int sy = 0; sy < ss; sy++) for (int sx = 0; sx < ss; sx++) s += img[((y*ss+sy)*w + x*ss+sx)*3+k]; raw[y*(W*3+1)+1+x*3+k] = (byte)Math.Clamp((int)(s/(ss*ss)*255+0.5f),0,255); } }
    using var fs = File.Create(path);
    void Chunk(string type, byte[] data) { var len = BitConverter.GetBytes(data.Length); Array.Reverse(len); fs.Write(len); var td = new byte[4+data.Length]; System.Text.Encoding.ASCII.GetBytes(type).CopyTo(td,0); data.CopyTo(td,4); fs.Write(td); var crc = BitConverter.GetBytes(Crc(td)); Array.Reverse(crc); fs.Write(crc); }
    fs.Write(new byte[]{137,80,78,71,13,10,26,10});
    var ihdr = new byte[13]; var bw = BitConverter.GetBytes(W); Array.Reverse(bw); bw.CopyTo(ihdr,0); var bh = BitConverter.GetBytes(H); Array.Reverse(bh); bh.CopyTo(ihdr,4); ihdr[8]=8; ihdr[9]=2; Chunk("IHDR", ihdr);
    using (var ms = new MemoryStream()) { using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true)) z.Write(raw); Chunk("IDAT", ms.ToArray()); }
    Chunk("IEND", new byte[0]);
    Console.WriteLine($"{path}: {I.Count/3} triangles, {Vv.Count} vertices");
  }
  static uint[] table; static uint Crc(byte[] d) { if (table == null) { table = new uint[256]; for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; table[n] = c; } } uint crc = 0xFFFFFFFF; foreach (var b in d) crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8); return crc ^ 0xFFFFFFFF; }

  static void Main(string[] args) {
    string outDir = args.Length > 0 ? args[0] : ".";
    Rng.Seed(3);
    var p = new Painter();
    // 1) unit art line-up (both teams)
    p.Clear();
    int i = 0; foreach (var t in Config.UnitOrder) foreach (var team in new[]{'p','e'}) { p.Save(); p.Translate(50 + i*95, 150); p.Scale(team=='p'?2:-2, 2); UnitArt.Draw(p, t, team, 0.6f, false, 0); p.Restore(); i++; }
    i = 0; foreach (var t in Config.UnitOrder) { p.Save(); p.Translate(50 + i*190, 290); p.Scale(2, 2); UnitArt.Draw(p, t, 'p', 1.2f, true, 0.5f); p.Restore(); i++; }
    Raster(p, 800, 320, Path.Combine(outDir, "units.png"), Col.Hex("#6fbf4f"));
    // 2) arena prep with formation + 3) battle
    var roster = new List<RosterUnit>(); int uid = 1;
    foreach (var ty in new[]{"knight","knight","knight","archer","archer","assassin","giant","knight","archer","assassin"}) roster.Add(new RosterUnit{Uid=uid++,Type=ty,Level=1});
    var eroster = new List<RosterUnit>(); foreach (var r in roster) eroster.Add(new RosterUnit{Uid=uid++,Type=r.Type,Level=1});
    var arena = new ArenaView { W = 390, H = 300, TopPad = 90 };
    arena.SyncRoster('p', roster, false); arena.SyncRoster('e', eroster, false);
    for (int k = 0; k < 60; k++) arena.Update(1/30f);
    p.Clear(); arena.Render(p, null); Raster(p, 390, 300, Path.Combine(outDir, "arena_prep.png"), Color.black);
    var st = BattleSim.Create(roster, eroster); arena.Battle = st; arena.Mode = "battle"; arena.TargetTilt = 0.95f; arena.H = 640;
    for (int k = 0; k < 150; k++) { BattleSim.Step(st, 1/30f); arena.Update(1/30f); }
    p.Clear(); arena.Render(p, null); Raster(p, 390, 640, Path.Combine(outDir, "arena_battle.png"), Color.black);
    // 4) fruit pieces incl. a cut piece (texture continuity + cut edges)
    p.Clear(); p.SetFill("#f6efe2"); p.FillRect(0,0,390,300);
    float S = 37; int col = 0;
    foreach (var c in Config.ColorOrder) {
      var shape = col % 2 == 0 ? Geom.Rect(2.2f, 0.62f) : Geom.Regular(8, 0.7f, (float)Math.PI/8);
      var pc = new Piece { Id = col, Color = c, Local = shape, Area = Geom.Area(shape), Material = 50, HasUv = true, UvAngle = 0.1f, UvOff = new Vector2(0.3f, 0.7f) };
      p.Save(); p.Translate(55 + col*95, 70); p.Scale(S, -S); FruitArt.Draw(p, pc); p.Restore();
      // cut the same fruit in two and draw the halves slightly apart (pattern must line up)
      Geom.Split(shape, new P2(0.15f, -2), new P2(-0.1f, 2), out var L, out var R);
      int side = 0;
      foreach (var half in new[]{ L, R }) {
        var h2 = Geom.EnsureCCW(half); var cen = Geom.Centroid(h2); var loc = new List<P2>(); foreach (var q in h2) loc.Add(new P2(q.X-cen.X, q.Y-cen.Y, q.C));
        var hp = new Piece { Id = 10+col, Color = c, Local = loc, Area = Geom.Area(loc), Material = 25, HasUv = true, UvAngle = 0.1f, UvOff = new Vector2(0.3f + cen.X*Mathf.Cos(0.1f) - cen.Y*Mathf.Sin(0.1f), 0.7f + cen.X*Mathf.Sin(0.1f) + cen.Y*Mathf.Cos(0.1f)) };
        p.Save(); p.Translate(55 + col*95 + cen.X*S + (side==0?-6:6), 200 - cen.Y*S); p.Scale(S, -S); FruitArt.Draw(p, hp); p.Restore(); side++;
      }
      col++;
    }
    Raster(p, 390, 300, Path.Combine(outDir, "fruit.png"), Color.black);
    // 6) full game-screen composite: arena (top) + board from a generated layout (bottom) + dotted aim + knife
    {
      float W = 390, H = 844, arenaH = 300, barsH = 62, boardTop = arenaH + barsH, bh = H - boardTop;
      p.Clear();
      p.Save(); arena.Mode = "prep"; arena.Battle = null; arena.W = W; arena.H = arenaH; arena.TargetTilt = 0.62f; arena.Tilt = 0.62f; arena.Render(p, null); p.Restore();
      p.SetFill(PaintShapes.VGrad(p, arenaH, arenaH + barsH, Col.Hex("#251b44"), Col.Hex("#1b1430"))); p.FillRect(0, arenaH, W, barsH);
      var plan = BoardLayout.MakePlan(Config.Board.Width);
      var vis = new BoardVisual(); vis.Statics.AddRange(plan.Statics);
      vis.Statics.Add(new StaticDef { Kind = StaticKind.Poly, Pts = new List<P2> { new P2(0, 0.6f), new P2(0.95f, 0.6f), new P2(0, 2.0f) }, Frame = true, Funnel = true });
      vis.Statics.Add(new StaticDef { Kind = StaticKind.Poly, Pts = new List<P2> { new P2(10, 0.6f), new P2(10, 2.0f), new P2(10 - 0.95f, 0.6f) }, Frame = true, Funnel = true });
      var areas = new List<float>(); foreach (var pc in plan.Pieces) areas.Add(Geom.Area(Geom.EnsureCCW(pc)));
      var colors = BoardLayout.AssignColors(areas);
      for (int k = 0; k < plan.Pieces.Count; k++) {
        var pts = Geom.EnsureCCW(plan.Pieces[k]); var cen = Geom.Centroid(pts); var loc = new List<P2>(); foreach (var q in pts) loc.Add(new P2(q.X - cen.X, q.Y - cen.Y));
        var pc = new Piece { Id = k, Color = colors[k], Local = loc, Area = Geom.Area(loc), Material = Geom.Area(loc) * Config.Board.MaterialPerArea };
        vis.Pieces.Add(new PieceDraw { Piece = pc, X = cen.X, Y = cen.Y, Angle = 0, Alpha = 1 });
      }
      float bwid = W; float top = Config.Board.Height + 0.3f, bot = -0.9f, scale = Math.Min(bwid / (Config.Board.Width + 0.24f), bh / (top - bot));
      var cam = new BoardCam { Scale = scale, Ox = (bwid - Config.Board.Width * scale) / 2, Oy = bh + bot * scale };
      p.Save(); p.Translate(0, boardTop);
      p.SetFill(p.LinGrad(0, 0, 0, bh).Add(0, "#2b2350").Add(1, "#171230")); p.FillRect(0, 0, bwid, bh);
      BoardArt.Render(p, null, cam, vis);
      // aim: dots + knife at the start
      var A = new Vector2(cam.X(6.2f), cam.Y(9.0f)); var B = new Vector2(cam.X(6.9f), cam.Y(5.0f));
      float dx = B.x - A.x, dy = B.y - A.y, len = (float)Math.Sqrt(dx*dx+dy*dy), gap = Math.Max(9, scale * 0.26f), r = Math.Max(2.6f, scale * 0.075f);
      for (float d = 0; d <= len; d += gap) { float kk = d / len; p.SetFill(new Color(0,0,0,.25f)); p.FillCircle(A.x + dx*kk, A.y + dy*kk + 1, r + 0.8f); p.SetFill(Color.white); p.FillCircle(A.x + dx*kk, A.y + dy*kk, r); }
      BoardArt.DrawKnife(p, A.x, A.y, (float)Math.Atan2(dy, dx), Math.Max(0.8f, scale / 34), false);
      p.Restore();
      Raster(p, 390, 844, Path.Combine(outDir, "screen.png"), Color.black);
    }
    // 5) UI bits: portraits, coin, swords, rounded panels
    p.Clear(); PaintShapes.RoundPanel(p, 10, 10, 180, 120, 16, PaintShapes.VGrad(p, 10, 130, Col.Hex("#3f3170"), Col.Hex("#33275a")), Col.Hex("#ff4b4b"), 3, new Color(0,0,0,.35f), 5);
    p.Save(); p.Translate(60, 20); PaintShapes.Portrait(p, "knight", 'p', 84, 1); p.Restore(); PaintShapes.Coin(p, 220, 40, 10); PaintShapes.Swords(p, 250, 40, 12, Color.white); PaintShapes.Diamond(p, 280, 40, 6, Col.Hex("#7ab8ff")); PaintShapes.Diamond(p, 300, 40, 6, Col.Hex("#7ab8ff"), false);
    Raster(p, 320, 150, Path.Combine(outDir, "ui.png"), Col.Hex("#1b1430"));
  }
}
