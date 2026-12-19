# Tank Clash: Unity port (phase 1)

This is the Unity (C#) version of the `tank-clash.html` prototype. It holds the full **battle** plus a simple start screen and result screen. Every object is built from code. You don't need prefabs, models, textures or sound files.

## Setup

1. In Unity Hub, create a new **3D** project. Built-in and **URP** both work. Recommended versions: Unity 2022.3 LTS or Unity 6.
2. Copy this repository's `unity/TankClash/Assets/TankClash` folder into your project's `Assets/` folder.
3. In Unity, choose **Tank Clash → Create and Open Scene** from the top menu. This creates the `Assets/TankClash/TankClash.unity` scene and adds it to Build Settings.
4. Set the Game view resolution to a portrait size such as **1080x1920**. Optionally, run **Tank Clash → Set Portrait Player Settings** so mobile builds open in portrait.
5. Press **Play**.

> Alternatively: add the `TankClash.Game` component to an empty GameObject in an empty scene. Or name a scene `TankClash` and the game starts on its own.

### Notes

- **Layers:** the code uses physics layers 8 (ground), 9 (tank) and 10 (cover). If your project already uses these layers for something else, change the numbers at the top of `U.cs`.
- **Input:** works with both the old Input Manager and the new **Input System** package. In the editor you play with the mouse, on a phone with touch. WASD and the arrow keys also drive.
- **Builds:** shaders are found at runtime. For a phone build, add **Sprites/Default** and the lit shader under *Project Settings → Graphics → Always Included Shaders*: **Standard** (Built-in) or **Universal Render Pipeline/Lit** (URP). They usually work in the editor without this step.
- **UI:** uses uGUI (`com.unity.ugui`), which ships with Unity by default.

## Gameplay (same as the prototype)

- **Turns:** a turn-based battle of 4 tanks against 4. Each turn **one unit** acts: drive it with the joystick, then fire.
- **Firing:** drag on the screen. The camera moves behind the tank. **Pull down** for power, **slide sideways** to turn the turret, and **release** to fire. Holding at the screen edge keeps turning (360°).
- **Angles:** each unit has its own fixed angle and range. The dotted arc and the **landing circle** ignore cover and rising slopes.
- **Fuel:** each unit gets a set amount of fuel per turn. Ramming cover with a tank damages it.
- **Destruction:** craters form in the ground, and every piece of cover (houses, trees, crates and so on) can be destroyed.
- **Airstrike:** hit for **3 turns in a row** and the airstrike unlocks; a miss resets the count. Draw a line on the map and the jets bomb it. The bot uses the same rule.
- **Units:** all 12 units (Heavy, Sniper, Rocket, Mortar, Scout, Howitzer, Flamer, Gatling, Juggernaut, Brawler, Hailstorm, Railgun) with values carried over unchanged.
- **Maps:** a random map with mirror symmetry is generated each match. There are three environments: Green, Snow and Desert.
- **Bot:** finds shots with the real ballistics, drives to a better spot when needed, and uses the airstrike.

## Files

| File | Contents |
|---|---|
| `Game.cs` | Entry point, turn flow, input, aiming, airstrike |
| `World.cs` | Height map, craters, ground mesh, random map generation, cover objects |
| `Tank.cs` | Tank models, driving, fuel, ramming, damage |
| `Ballistics.cs` | Ballistic calculation, collisions, damage (`Combat`), shells (`Projectile`) |
| `Bot.cs` | Enemy AI |
| `CameraRig.cs` | Overview, follow, behind-the-turret aiming and shell-chase cameras |
| `Hud.cs`, `UI.cs` | Interface (built from code), touch/mouse input, unit portraits |
| `FX.cs`, `Sfx.cs` | Voxel debris, explosions, dust; procedurally generated sounds |
| `Units.cs` | Data for the 12 units |

## Not ported yet (phase 2)

Lobby, Trophy Road, arenas, unit unlocking, deck screen, Rewards screen, profile/settings and music. The Victory screen is simplified for now.
