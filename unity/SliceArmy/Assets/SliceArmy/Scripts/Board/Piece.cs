// SLICE ARMY — a fruit piece on the board (data shared by physics, rendering and the bot).
using System.Collections.Generic;
using UnityEngine;

namespace SliceArmy
{
    public sealed class Piece
    {
        public int Id; public string Color; public List<P2> Local; public float Area, Material;
        public GameObject Go; public Rigidbody2D Rb; public PolygonCollider2D Col; // physics (null in offline tests)
        public int CutGroup; public float CutUntil; public bool HasUv; public float UvAngle; public Vector2 UvOff; public float Fresh;
        public object View; // render data owned by BoardView
    }

}
