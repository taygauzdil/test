# Tank Duel PvP

A 1v1 turn-based tank shooter prototype in one HTML file, built with Three.js r160. It runs in portrait on mobile and on desktop.

**Play:** open `../tank-duel.html` in a browser. Three.js is inlined, so it works offline and needs no server.

- `src.html` is the readable source. It loads `three.min.js` with a script tag.
- `build.js` inlines Three.js into `../tank-duel.html`:
  `npm i three@0.160.0 --prefix tank-duel && node tank-duel/build.js`

Controls: drag to aim. Hold the scope button to zoom (a quick tap toggles a zoom lock). FIRE shoots.
Desktop: mouse drag or WASD/arrow keys to aim, right mouse or Shift to zoom, Space to fire.

Tuning values are in the `CFG` object at the top of the script: aim time, shell speed, gravity, damage per zone, AI accuracy and FOV.
Progress (coins, trophies, upgrades) is saved in `localStorage`.
