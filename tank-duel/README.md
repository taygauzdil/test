# Tank Duel PvP

A 1v1 turn-based tank shooter prototype in one HTML file, built with Three.js r160. It runs in portrait on mobile and on desktop.

**Play:** open `../tank-duel.html` in a browser. Three.js is inlined, so it works offline and needs no server.

- `src.html` is the readable source. It loads `three.min.js` with a script tag.
- `build.js` inlines Three.js into `../tank-duel.html`:
  `npm i three@0.160.0 --prefix tank-duel && node tank-duel/build.js`

Controls: drag to aim, hold the ◀ ▶ buttons to drive (limited fuel per turn), FIRE shoots.
Desktop: mouse drag or arrow keys to aim, A/D to drive, Space to fire.

Wind: a new random wind (0–10, left or right) every round pushes shells sideways, so aim into it.
Duel distance is ~75 units (`CFG.ENEMY_POS`); the arena props stretch to match.
Movement: driving 3+ units in a turn makes the bot's shot less accurate. The bot also repositions on some turns.

Tuning values are in the `CFG` object at the top of the script: aim time, shell speed, gravity, damage per zone, AI accuracy, FOV, move budget/speed, wind strength and drive bounds.
Progress (coins, trophies, upgrades) is saved in `localStorage`.
