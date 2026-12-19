using System.Collections.Generic;
using UnityEngine;

namespace TankClash
{
    /// <summary>One tank class. Values are ported 1:1 from the HTML prototype (tank-clash.html, CLASSES).</summary>
    public class UnitDef
    {
        public string key, name, weapon, role, rarity, proj;
        public float hp, dmg, speed, radius, defAngle, move, drive;
        public int shots = 1;
        public float craterR, craterD;
        public float hx, hz, hy, ty, py, pz, mLen, tubeX, recoil, tilt;
        public float spY, spP, gap;
    }

    public static class Units
    {
        public static readonly string[] Order =
            { "heavy", "sniper", "rocket", "mortar", "scout", "howitzer", "flamer", "gatling", "juggernaut", "brawler", "hailstorm", "railgun" };

        public static readonly Dictionary<string, UnitDef> All = new Dictionary<string, UnitDef>();

        static void Add(string key, string name, string weapon, string role, string rarity, float hp, float dmg, float speed, float radius,
            int shots, float defAngle, float move, float drive, float crR, float crD,
            float hx, float hz, float hy, float ty, float py, float pz, float mLen, float recoil, float tilt, string proj,
            float tubeX = 0, float spY = 0, float spP = 0, float gap = 0)
        {
            All[key] = new UnitDef
            {
                key = key, name = name, weapon = weapon, role = role, rarity = rarity, hp = hp, dmg = dmg, speed = speed, radius = radius,
                shots = shots, defAngle = defAngle, move = move, drive = drive, craterR = crR, craterD = crD,
                hx = hx, hz = hz, hy = hy, ty = ty, py = py, pz = pz, mLen = mLen, recoil = recoil, tilt = tilt, proj = proj,
                tubeX = tubeX, spY = spY, spP = spP, gap = gap
            };
        }

        static Units()
        {
            Add("heavy", "Heavy", "Heavy Cannon", "Flat 22° shot · medium range", "common", 150, 35, 26.5f, 1.8f, 1, 22, 4.5f, 2.4f, 1.15f, .6f, .8f, 1.0f, 1.2f, .76f, .22f, .42f, 1.32f, .32f, .09f, "heavy");
            Add("sniper", "Sniper", "Precision Cannon", "Flat 13° shot · longest range", "uncommon", 80, 50, 38, .55f, 1, 13, 7, 3.8f, .5f, .22f, .55f, .75f, .9f, .58f, .14f, .28f, 1.76f, .2f, .04f, "sniper");
            Add("rocket", "Rocket", "Dual Rocket Launcher", "Two rockets · 35° arc", "uncommon", 100, 20, 23.5f, 1.1f, 2, 35, 5.5f, 3.2f, .8f, .42f, .66f, .86f, 1.15f, .67f, .38f, .05f, .68f, .1f, .035f, "rocket", .2f, 1.4f, 2.2f, .32f);
            Add("mortar", "Mortar", "Mortar Launcher", "High 62° arc · lobs over cover", "rare", 110, 40, 29, 2.8f, 1, 62, 5, 2.7f, 1.7f, .85f, .72f, .84f, 1.1f, .76f, .2f, 0, .86f, .22f, .06f, "mortar");
            Add("scout", "Scout", "Twin Autocannon", "Fast and nimble · two quick shots", "common", 70, 18, 27, .9f, 2, 18, 8, 4.4f, .6f, .3f, .5f, .68f, .78f, .48f, .12f, .1f, .86f, .12f, .03f, "heavy", .07f, .8f, .6f, .18f);
            Add("howitzer", "Howitzer", "Long Howitzer", "Huge 50° arc · slow to move", "epic", 90, 55, 26.5f, 2.0f, 1, 50, 3.5f, 2.0f, 1.5f, .75f, .78f, 1.12f, 1.25f, .7f, .3f, .2f, 2.05f, .4f, .1f, "mortar");
            Add("flamer", "Flamer", "Napalm Sprayer", "Short range · three fire blobs", "rare", 140, 22, 20, 1.6f, 3, 15, 5, 2.9f, .7f, .25f, .72f, .86f, 1.1f, .72f, .26f, .2f, .62f, .08f, .03f, "fire", 0, 4, 1.5f, .08f);
            Add("gatling", "Gatling", "Rotary Gun", "Five rapid shots · flat 14°", "uncommon", 110, 10, 28, .7f, 5, 14, 5, 3.0f, .4f, .18f, .7f, .82f, 1.05f, .66f, .2f, .3f, 1.12f, .05f, .02f, "sniper", 0, 1.2f, .4f, .12f);
            Add("juggernaut", "Juggernaut", "Twin Cannons", "Very tough · twin barrels", "epic", 220, 28, 24, 1.3f, 2, 25, 3, 1.9f, 1, .5f, 1.0f, 1.15f, 1.45f, .9f, .28f, .5f, 1.3f, .3f, .08f, "heavy", .25f, .6f, .3f, .02f);
            Add("brawler", "Brawler", "Scatter Gun", "Six pellets · close range", "common", 130, 14, 22, .6f, 6, 12, 6, 3.4f, .35f, .15f, .7f, .86f, 1.05f, .68f, .2f, .2f, .72f, .25f, .06f, "pellet", 0, 9, .8f, .02f);
            Add("hailstorm", "Hailstorm", "Cluster Launcher", "Six bomblets in a high 55° arc", "rare", 90, 16, 26, 1.2f, 6, 55, 4.5f, 2.7f, .6f, .3f, .72f, .9f, 1.2f, .66f, .42f, .05f, .5f, .1f, .04f, "mortar", 0, 5, 1.6f, .06f);
            Add("railgun", "Railgun", "Rail Cannon", "Very fast, flat 7° shot · huge hit", "legendary", 75, 70, 47, .45f, 1, 7, 5.5f, 3.2f, .45f, .2f, .55f, .86f, .9f, .56f, .14f, .2f, 1.95f, .35f, .05f, "rail");
        }

        public static Color RarityColor(string r)
        {
            switch (r)
            {
                case "uncommon": return U.C(0x33a84a);
                case "rare": return U.C(0x2468e0);
                case "epic": return U.C(0x7a2fd8);
                case "legendary": return U.C(0xf07a16);
                default: return U.C(0x7a8ca3);
            }
        }
    }
}
