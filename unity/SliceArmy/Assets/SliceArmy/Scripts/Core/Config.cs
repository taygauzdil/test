// SLICE ARMY — all balancing / tuning values live here (port of js/config.js).
// Edit freely; every system reads from this class (nothing is hard-coded elsewhere).
using System.Collections.Generic;

namespace SliceArmy
{
    public enum Behavior { Tank, Ranged, Assassin, Giant }

    public sealed class ColorDef
    {
        public string Id, Name, Hex, Dark, Light;
        public ColorDef(string id, string name, string hex, string dark, string light) { Id = id; Name = name; Hex = hex; Dark = dark; Light = light; }
    }

    public sealed class UnitDef
    {
        public string Id, Name, Color, Rarity, Role, Special;
        public float Hp, Dmg, AtkInterval, MoveSpeed, Range, Knockback, AoeRadius, Radius, Mass;
        public int SpawnCost;
        public Behavior Behavior;
        public float TauntRadius, KiteDistance, ArrowSpeed, ArrowArc, DashRange, DashSpeed, DashCooldown, DashDamageMult;
        public Dictionary<string, float> BonusVs = new Dictionary<string, float>();
        public Dictionary<string, float> TargetBias = new Dictionary<string, float>();
    }

    public sealed class BotDifficulty
    {
        public int Candidates; public float SmartChance; public int Lookahead; public float LookaheadWeight = 0.5f;
        public bool UseComposition; public float CompositionStrength = 1f;
    }

    public static class Config
    {
        // ---------------------------------------------------------------- MATCH
        public const int RoundsToWin = 3;          // best of 5
        public const int MaxRounds = 5;
        public const int SlicesPerPlayer = 3;      // per round
        public const string DefaultDifficulty = "normal"; // easy | normal | hard

        // ---------------------------------------------------------------- COLORS
        public static readonly string[] ColorOrder = { "red", "blue", "purple", "yellow" };
        public static readonly Dictionary<string, ColorDef> Colors = new Dictionary<string, ColorDef>
        {
            { "red",    new ColorDef("red", "RED", "#ff4b4b", "#b3202a", "#ff9b8f") },
            { "blue",   new ColorDef("blue", "BLUE", "#3d8bff", "#1d4fb3", "#96c2ff") },
            { "purple", new ColorDef("purple", "PURPLE", "#a858ff", "#6a24b8", "#d4a8ff") },
            { "yellow", new ColorDef("yellow", "YELLOW", "#ffcc2e", "#c48a00", "#ffe68c") },
        };

        // ---------------------------------------------------------------- UNITS
        // Base stats at level 1. AtkInterval in seconds, speeds / ranges in arena meters.
        // Knockback = impulse applied to the target (m/s), AoeRadius > 0 => area damage.
        public static readonly Dictionary<string, UnitDef> Units = new Dictionary<string, UnitDef>
        {
            { "knight", new UnitDef {
                Id = "knight", Name = "Knight", Color = "red", Rarity = "common", Role = "Frontline Tank",
                Hp = 280, Dmg = 26, AtkInterval = 1.0f, MoveSpeed = 2.1f, Range = 0.75f,
                Knockback = 1.6f, AoeRadius = 0, Radius = 0.42f, Mass = 1.6f, SpawnCost = 20,
                Special = "Guards the line: taunts nearby enemies and shrugs off knockback.",
                Behavior = Behavior.Tank, TauntRadius = 2.2f,
                BonusVs = { { "assassin", 1.9f } } } },
            { "archer", new UnitDef {
                Id = "archer", Name = "Archer", Color = "blue", Rarity = "common", Role = "Ranged Damage",
                Hp = 105, Dmg = 26, AtkInterval = 1.1f, MoveSpeed = 1.8f, Range = 6.5f,
                Knockback = 0.7f, AoeRadius = 0, Radius = 0.36f, Mass = 0.9f, SpawnCost = 15,
                Special = "Fires arcing arrows from long range and backs away from melee.",
                BonusVs = { { "knight", 1.35f }, { "giant", 1.3f } },
                Behavior = Behavior.Ranged, KiteDistance = 2.4f, ArrowSpeed = 9.5f, ArrowArc = 0.32f } },
            { "assassin", new UnitDef {
                Id = "assassin", Name = "Assassin", Color = "purple", Rarity = "rare", Role = "Fast Melee Burst",
                Hp = 140, Dmg = 18, AtkInterval = 0.6f, MoveSpeed = 3.8f, Range = 0.7f,
                Knockback = 1.0f, AoeRadius = 0, Radius = 0.36f, Mass = 0.9f, SpawnCost = 18,
                Special = "Dashes to backline targets (Archers first). Dash strike deals x2.5 damage.",
                BonusVs = { { "archer", 1.5f } },
                Behavior = Behavior.Assassin, DashRange = 4.5f, DashSpeed = 11, DashCooldown = 3.5f, DashDamageMult = 2.5f,
                TargetBias = { { "archer", -6 }, { "assassin", -1 }, { "knight", 1.5f }, { "giant", 3 } } } },
            { "giant", new UnitDef {
                Id = "giant", Name = "Giant", Color = "yellow", Rarity = "epic", Role = "Heavy Area Tank",
                Hp = 650, Dmg = 50, AtkInterval = 2.4f, MoveSpeed = 1.15f, Range = 1.25f,
                Knockback = 6.5f, AoeRadius = 1.75f, Radius = 0.78f, Mass = 6, SpawnCost = 40,
                Special = "Ground-pound slams damage every enemy in a wide radius and send them flying.",
                Behavior = Behavior.Giant } },
        };
        public static readonly string[] UnitOrder = { "knight", "archer", "assassin", "giant" };

        // Deck slots: each color slot lists the unit ids that can be equipped there.
        // Add more ids per color to unlock alternatives later.
        public static readonly Dictionary<string, string[]> DeckSlots = new Dictionary<string, string[]>
        {
            { "red", new[] { "knight" } }, { "blue", new[] { "archer" } },
            { "purple", new[] { "assassin" } }, { "yellow", new[] { "giant" } },
        };

        // ---------------------------------------------------------------- PROGRESSION
        public static class Progression
        {
            public const int StartingCoins = 600;
            public const int MaxLevel = 10;
            // multiplicative growth per level above 1
            public static readonly Dictionary<string, float> StatScaling = new Dictionary<string, float>
                { { "hp", 0.12f }, { "dmg", 0.10f }, { "atkInterval", -0.015f }, { "moveSpeed", 0f }, { "range", 0f } };
            public static readonly Dictionary<string, int> UpgradeCost = new Dictionary<string, int>
                { { "common", 60 }, { "rare", 80 }, { "epic", 110 } }; // cost to go from level 1 -> 2
            public const float UpgradeCostGrowth = 1.45f;               // multiplier per further level
            public static readonly Dictionary<string, string> RarityColors = new Dictionary<string, string>
                { { "common", "#9fb4c8" }, { "rare", "#4fa8ff" }, { "epic", "#c16bff" }, { "legendary", "#ffb02e" } };
            public const int CoinsWinBase = 160, CoinsLossBase = 60, CoinsPerRoundWon = 30;
            public const int BotLevelVariance = 1;   // bot unit levels = player levels +/- this (avg kept comparable)
            public const bool ChangeCostOnUpgrade = false; // spawn cost stays fixed with level unless set true
            public const float SpawnCostPerLevel = 0;
        }

        // ---------------------------------------------------------------- SLICING BOARD (meters, y-up)
        public static class Board
        {
            public const float Width = 10, Height = 11.4f;
            public const float Gravity = -14;
            public const float MaterialPerArea = 44;              // material units per m^2 (splitting never creates material)
            public static readonly float[] TotalMaterialTarget = { 660, 920 }; // generator keeps boards inside this range
            public static readonly Dictionary<string, float> ColorWeights = new Dictionary<string, float>
                { { "red", 1 }, { "blue", 1 }, { "purple", 1 }, { "yellow", 1.1f } };
            public const float SlicingImpulse = 0.9f;              // separation impulse (per kg) after a cut
            public const float CutPassThrough = 0.7f;              // seconds the two halves of a cut ignore each other
            public const float MinPieceArea = 0.035f;              // slivers smaller than this are not split off
            public const float MinSwipeLength = 0.8f;
            public const float SettleLinear = 0.12f, SettleAngular = 0.25f, SettleHoldTime = 0.45f;
            public const float SettleMinTime = 0.8f, SettleMaxTime = 6.0f;
            public const float GrindTime = 0.4f;
            public const float FixedStep = 1f / 60f;
        }

        // ---------------------------------------------------------------- ARENA / BATTLE (meters)
        public static class Arena
        {
            public const float Width = 14, Depth = 12;
            public const float MaxBattleDuration = 75;     // seconds; then the team with more remaining HP % wins
            public const int MaxSimultaneousUnits = 100;   // hard cap of simulated units per battle
            public const float Friction = 6.0f;            // knockback velocity damping
            public const float SeparationStrength = 9;
            public const float RetargetInterval = 0.45f;
            public const float FormationFrontX = 5.1f, FormationSpacingX = 1.2f, FormationSpacingY = 1.15f;
            public const float CameraMaxZoom = 1.8f, CameraMargin = 1.6f;
            public const float CorpseLifetime = 0.35f;     // dead units vanish with a poof almost immediately
            public const float TimeScale = 1.0f;
        }

        // ---------------------------------------------------------------- BOT
        public static class Bot
        {
            // candidates are scored by forward-simulating a cloned physics board
            public static readonly Dictionary<string, BotDifficulty> Difficulties = new Dictionary<string, BotDifficulty>
            {
                { "easy",   new BotDifficulty { Candidates = 4,  SmartChance = 0.3f, Lookahead = 0, UseComposition = false } },
                { "normal", new BotDifficulty { Candidates = 12, SmartChance = 1.0f, Lookahead = 0, UseComposition = true, CompositionStrength = 0.6f } },
                { "hard",   new BotDifficulty { Candidates = 18, SmartChance = 1.0f, Lookahead = 4, LookaheadWeight = 0.6f, UseComposition = true, CompositionStrength = 1.0f } },
            };
            public const float ThinkTime = 0.9f;
            public const float SwipeDuration = 0.6f;   // bot aims visibly (dotted line) before cutting
            public const float KnifeSpeed = 30;        // m/s the knife travels along the cut line (player and bot)
            public const float MaxCutLength = 7.5f;
            public const float SimSeconds = 3.0f;
        }
    }
}
