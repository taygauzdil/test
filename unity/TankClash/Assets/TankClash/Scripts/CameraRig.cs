using UnityEngine;

namespace TankClash
{
    /// <summary>One perspective camera with smoothly blended modes: overview, follow (drive), aim (behind the turret) and shell chase.</summary>
    public class CameraRig : MonoBehaviour
    {
        public enum Mode { Overview, Follow, Aim, Chase, Watch }
        public Mode mode = Mode.Overview;
        public Camera cam;
        public Vector3 focus;          // overview look-at point
        public float zoom = 1;         // 1 = whole field, smaller = closer
        public Tank target;
        public Projectile chase;
        public float aimYaw, aimPitch;
        float shake;
        Vector3 pos;
        Quaternion rot;
        float fov;

        public const float TILT = 56;

        public void Init(Camera c)
        {
            cam = c;
            pos = c.transform.position;
            rot = c.transform.rotation;
            fov = c.fieldOfView;
        }

        public void Shake(float a) { shake = Mathf.Max(shake, a); }

        /// <summary>Distance that fits the whole playfield width in the portrait view.</summary>
        float FitDistance(float fovV)
        {
            float aspect = Mathf.Max(.3f, cam.aspect);
            float hHalf = Mathf.Atan(Mathf.Tan(fovV * .5f * Mathf.Deg2Rad) * aspect);
            float w = World.HX * World.shapeK * 1.08f;
            float byW = w / Mathf.Tan(hHalf);
            float byH = World.HZ * World.shapeK * 1.12f * Mathf.Sin(TILT * Mathf.Deg2Rad) / Mathf.Tan(fovV * .5f * Mathf.Deg2Rad);
            return Mathf.Max(byW, byH);
        }

        public float FullDistance => FitDistance(30);

        void LateUpdate()
        {
            if (cam == null) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 wantPos;
            Quaternion wantRot;
            float wantFov;
            float k = 1 - Mathf.Exp(-dt * 5);
            switch (mode)
            {
                case Mode.Follow:
                case Mode.Aim:
                {
                    if (target == null) goto default;
                    float y = mode == Mode.Aim ? aimYaw : target.heading;
                    var d = new Vector3(Mathf.Sin(y), 0, Mathf.Cos(y));
                    var tp = target.Pos;
                    float back = mode == Mode.Aim ? 7.2f : 7.4f, up = mode == Mode.Aim ? 4.8f : 5.6f;
                    wantPos = tp - d * back + Vector3.up * up;
                    // keep the camera above the terrain
                    float gh = World.H(wantPos.x, wantPos.z) + 1.2f;
                    if (wantPos.y < gh) wantPos.y = gh;
                    var look = tp + d * (mode == Mode.Aim ? 9.5f : 7f) + Vector3.up * (mode == Mode.Aim ? .4f + aimPitch * 2.2f : 0);
                    wantRot = Quaternion.LookRotation(look - wantPos);
                    wantFov = mode == Mode.Aim ? 52 : 50;
                    k = 1 - Mathf.Exp(-dt * (mode == Mode.Aim ? 7 : 4));
                    break;
                }
                case Mode.Chase:
                {
                    if (chase == null || !chase.enabled) goto case Mode.Watch;
                    var v = chase.Vel;
                    var hv = new Vector3(v.x, 0, v.z).normalized;
                    var p = chase.transform.position;
                    wantPos = p - hv * 6 + Vector3.up * 3.2f;
                    float gh = World.H(wantPos.x, wantPos.z) + 1.2f;
                    if (wantPos.y < gh) wantPos.y = gh;
                    wantRot = Quaternion.LookRotation(p + hv * 2 - wantPos);
                    wantFov = 55;
                    k = 1 - Mathf.Exp(-dt * 6);
                    break;
                }
                case Mode.Watch:
                {
                    // look at the last impact from a bit higher up
                    wantPos = focus + new Vector3(0, 9, 7);
                    wantRot = Quaternion.LookRotation(focus - wantPos);
                    wantFov = 45;
                    k = 1 - Mathf.Exp(-dt * 3);
                    break;
                }
                default:
                {
                    float dist = FitDistance(30) * Mathf.Clamp(zoom, .35f, 1);
                    float t = TILT * Mathf.Deg2Rad;
                    var f = focus + new Vector3(0, 0, 2.2f * Mathf.Clamp(zoom, .35f, 1)); // nudge so your tanks sit above the cards
                    wantPos = f + new Vector3(0, Mathf.Sin(t), Mathf.Cos(t)) * dist;
                    wantRot = Quaternion.Euler(TILT, 180, 0);
                    wantFov = 30;
                    break;
                }
            }
            pos = Vector3.Lerp(pos, wantPos, k);
            rot = Quaternion.Slerp(rot, wantRot, k);
            fov = Mathf.Lerp(fov, wantFov, k);
            var off = Vector3.zero;
            if (shake > 0)
            {
                off = Random.insideUnitSphere * shake * .6f;
                shake = Mathf.Max(0, shake - dt * 1.4f);
            }
            cam.transform.SetPositionAndRotation(pos + off, rot);
            cam.fieldOfView = fov;
        }

        /// <summary>Clamp the overview focus to the field.</summary>
        public void ClampFocus()
        {
            focus.x = Mathf.Clamp(focus.x, -World.HX, World.HX);
            focus.z = Mathf.Clamp(focus.z, -World.HZ, World.HZ);
            focus.y = 0;
        }

        public void Snap()
        {
            LateUpdate();
            pos = cam.transform.position;
        }
    }
}
