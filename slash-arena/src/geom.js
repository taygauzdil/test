// 2D convex polygon helpers. Points are {x, y}.

export function polyArea(pts) {
  let a = 0;
  for (let i = 0, n = pts.length; i < n; i++) {
    const p = pts[i], q = pts[(i + 1) % n];
    a += p.x * q.y - q.x * p.y;
  }
  return a / 2; // positive when CCW
}

export function polyCentroid(pts) {
  let cx = 0, cy = 0, a = 0;
  for (let i = 0, n = pts.length; i < n; i++) {
    const p = pts[i], q = pts[(i + 1) % n];
    const c = p.x * q.y - q.x * p.y;
    a += c; cx += (p.x + q.x) * c; cy += (p.y + q.y) * c;
  }
  a *= 0.5;
  if (Math.abs(a) < 1e-9) {
    let sx = 0, sy = 0; for (const p of pts) { sx += p.x; sy += p.y; }
    return { x: sx / pts.length, y: sy / pts.length };
  }
  return { x: cx / (6 * a), y: cy / (6 * a) };
}

// Points may carry `c: true`, meaning the edge from this vertex to the next is
// a CUT edge (exposed flesh) rather than an original outer (peel) edge.
export function ensureCCW(pts) {
  if (polyArea(pts) >= 0) return pts;
  const n = pts.length;
  return pts.map((_, k) => ({ x: pts[n - 1 - k].x, y: pts[n - 1 - k].y, c: pts[(2 * n - 2 - k) % n].c }));
}

// Split a convex polygon by the infinite line through a→b.
// Returns [left, right] (either may have < 3 points). Edge flags are kept and
// the new edge along the line is flagged as a cut.
export function splitPolygon(pts, a, b) {
  const dx = b.x - a.x, dy = b.y - a.y;
  const side = (p) => dx * (p.y - a.y) - dy * (p.x - a.x);
  const L = [], R = [];
  const n = pts.length;
  for (let i = 0; i < n; i++) {
    const p = pts[i], q = pts[(i + 1) % n];
    const sp = side(p), sq = side(q);
    if (sp > 0) L.push({ x: p.x, y: p.y, c: p.c });
    else if (sp < 0) R.push({ x: p.x, y: p.y, c: p.c });
    else {
      L.push({ x: p.x, y: p.y, c: sq < 0 ? true : p.c });
      R.push({ x: p.x, y: p.y, c: sq > 0 ? true : p.c });
    }
    if ((sp > 0 && sq < 0) || (sp < 0 && sq > 0)) {
      const t = sp / (sp - sq);
      const mx = p.x + (q.x - p.x) * t, my = p.y + (q.y - p.y) * t;
      if (sp > 0) { L.push({ x: mx, y: my, c: true }); R.push({ x: mx, y: my, c: p.c }); }
      else { L.push({ x: mx, y: my, c: p.c }); R.push({ x: mx, y: my, c: true }); }
    }
  }
  return [L, R];
}

// Number of times segment a→b crosses the polygon boundary.
export function segmentCrossings(pts, a, b) {
  let c = 0;
  for (let i = 0, n = pts.length; i < n; i++) {
    if (segIntersect(a, b, pts[i], pts[(i + 1) % n])) c++;
  }
  return c;
}

export function segIntersect(p1, p2, p3, p4) {
  const d = (p2.x - p1.x) * (p4.y - p3.y) - (p2.y - p1.y) * (p4.x - p3.x);
  if (Math.abs(d) < 1e-12) return false;
  const t = ((p3.x - p1.x) * (p4.y - p3.y) - (p3.y - p1.y) * (p4.x - p3.x)) / d;
  const u = ((p3.x - p1.x) * (p2.y - p1.y) - (p3.y - p1.y) * (p2.x - p1.x)) / d;
  return t >= 0 && t <= 1 && u >= 0 && u <= 1;
}

export function pointInPoly(pts, p) {
  let inside = false;
  for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) {
    const a = pts[i], b = pts[j];
    if ((a.y > p.y) !== (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
  }
  return inside;
}

// Remove near-duplicate / collinear vertices and cap the vertex count.
export function simplify(pts, maxVerts = 12) {
  let out = [];
  for (const p0 of pts) {
    const p = { x: p0.x, y: p0.y, c: p0.c };
    const last = out[out.length - 1];
    if (!last || Math.hypot(p.x - last.x, p.y - last.y) > 0.02) out.push(p);
    else last.c = last.c || p.c;
  }
  if (out.length > 1) {
    const f = out[0], l = out[out.length - 1];
    if (Math.hypot(f.x - l.x, f.y - l.y) <= 0.02) { out.pop(); out[out.length - 1].c = out[out.length - 1].c || l.c; }
  }
  // drop vertices that contribute almost no area until within budget
  const tri = (a, b, c) => Math.abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) / 2;
  let changed = true;
  while (out.length > 3 && changed) {
    changed = false;
    let best = -1, bestA = Infinity;
    for (let i = 0; i < out.length; i++) {
      const a = out[(i - 1 + out.length) % out.length], b = out[i], c = out[(i + 1) % out.length];
      const ar = tri(a, b, c);
      if (ar < bestA) { bestA = ar; best = i; }
    }
    if (bestA < 0.0015 || out.length > maxVerts) {
      const prev = out[(best - 1 + out.length) % out.length];
      prev.c = prev.c || out[best].c;
      out.splice(best, 1); changed = true;
    }
  }
  return out;
}

// Offset a convex CCW polygon by d (negative = inward).
export function offsetConvex(pts, d) {
  const n = pts.length, out = [];
  for (let i = 0; i < n; i++) {
    const a = pts[(i - 1 + n) % n], b = pts[i], c = pts[(i + 1) % n];
    const n1 = norm({ x: b.y - a.y, y: a.x - b.x }), n2 = norm({ x: c.y - b.y, y: b.x - c.x });
    let mx = n1.x + n2.x, my = n1.y + n2.y;
    const ml = Math.hypot(mx, my) || 1; mx /= ml; my /= ml;
    const cos = mx * n1.x + my * n1.y;
    const k = d / Math.max(0.35, cos);
    out.push({ x: b.x + mx * k, y: b.y + my * k });
  }
  return out;
}
function norm(v) { const l = Math.hypot(v.x, v.y) || 1; return { x: v.x / l, y: v.y / l }; }

export function regularPoly(n, r, rot = 0) {
  const out = [];
  for (let i = 0; i < n; i++) {
    const a = rot + (i / n) * Math.PI * 2;
    out.push({ x: Math.cos(a) * r, y: Math.sin(a) * r });
  }
  return out;
}

export function rectPoly(w, h) {
  return [{ x: -w / 2, y: -h / 2 }, { x: w / 2, y: -h / 2 }, { x: w / 2, y: h / 2 }, { x: -w / 2, y: h / 2 }];
}
