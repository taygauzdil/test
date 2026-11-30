# Slice Army — Unity port

This is a full C# port of the HTML prototype (`slash-army/`) for Unity. Everything is built from code at runtime:
no prefabs, sprites, materials, shaders or audio files are needed, and it works with the Built-in, URP and URP 2D
render pipelines.

## Install (2 minutes)

1. Copy the folder `Assets/SliceArmy` into your project's `Assets` folder (for example `~/Desktop/UnityProjects/SliceArmy/Assets/SliceArmy`).
2. Wait for Unity to compile.
3. Press **Play** in any scene, even an empty one. A bootstrap script creates the game automatically.
4. Optional: run **Slice Army ▸ Configure Project for iPhone (Portrait)** and set the Game view to a portrait
   resolution such as 1170×2532 (iPhone 14). With a landscape or *Free Aspect* Game view, the game shows inside a
   phone frame, the same way the HTML version does on desktop.

Requirements: Unity 2021.3 LTS or newer (Unity 6 supported) and the **uGUI** package (`com.unity.ugui`), which every
template includes. Both input handling modes work: the old Input Manager and the new Input System package.

## What is ported

| HTML / JS | Unity C# |
|---|---|
| `js/config.js` | `Scripts/Core/Config.cs`: every balancing value |
| `js/units.js` | `Scripts/Core/Units.cs`: level scaling, deck power, upgrades, bot deck; profile saved in PlayerPrefs |
| `js/battle.js` | `Scripts/Core/BattleSim.cs`: the same auto-battle simulation and formation |
| `js/board.js` (physics) | `Scripts/Board/BoardSim.cs` + `Core/BoardLayout.cs` + `Core/Geom.cs`: Unity Physics2D (Box2D) in its own physics scene, polygon slicing with exact material preservation, cut halves passing through each other, funnel and grinder, stability-tested 4-tier boards |
| `js/board.js` (drawing) | `Scripts/Render/BoardArt.cs` + `FruitArt.cs`: fruit look (flesh pattern continuous across cuts, peel/pith, juice edges, stains, drops, grind animation, gears) |
| `js/bot.js` | `Scripts/Board/BotSlicer.cs`: forward-simulates candidate cuts on a cloned physics scene (coroutine spread over frames); Hard also looks ahead at the opponent's reply |
| `js/arena.js` | `Scripts/Render/ArenaView.cs` + `UnitArt.cs`: battlefield, cartoon units (line-by-line port of the canvas drawing), arcing arrows, slams, KO puffs, dynamic camera |
| `js/fx.js` | `Scripts/Render/Fx.cs` (particles, floaters), `SoundFx.cs` (all sounds synthesized at startup), `UI/TextLayer.cs` |
| `js/game.js` + `index.html` | `Scripts/Game/SliceArmyGame*.cs` + `UI/UIKit.cs`: deck screen, coin flip, alternating slices with the knife that cuts along the dotted line, grinder ownership, spawn bars for both armies, persistent armies, battle, best of 5, result screen, iPhone layout |

How rendering works: `Scripts/Render/Painter.cs` is a small canvas-like vector painter (paths, arcs, curves, gradients,
strokes, transform stack). It writes into uGUI meshes, so the JS drawing code could be ported almost one to one.

## Verification done outside Unity

- `../_tools/UnityCompileCheck`: compiles all scripts against the Unity 2021.3 engine assemblies, plus a small uGUI stub.
- `../_tools/CoreTests`: runs the C# battle balance matrix, unit stats and deck power. The results match the JS version exactly.
- `../_tools/RenderCheck`: renders units, arena, fruit and a full game screen with the real C# drawing code to PNG.

These tools need the NuGet package `UnityEngine.Modules` 2021.3.33 extracted locally. Change the path in the
`.csproj` files.
