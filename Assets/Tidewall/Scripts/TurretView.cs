using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>The mounted rotary gun on the last wall: it swings to the crosshair, spins up while firing and smokes when it is hot.</summary>
    public sealed class TurretView : MonoBehaviour
    {
        public Transform yoke, barrels, muzzle, gripR, gripL;

        private float speed, kick, smoke, aside = 1;
        private Quaternion turn = Quaternion.identity;

        public void Fired() { kick = 1; speed = 1700; }

        public void Tick(float dt, bool manned, Vector3 aim, float heat, bool locked, Effects fx)
        {
            // Parked out of the line of fire until it is needed, then hauled across.
            aside = Mathf.MoveTowards(aside, manned ? 0 : 1, dt / 0.45f);
            transform.position = World.Base[2] + World.Turret + Vector3.left * (0.95f * Mathf.SmoothStep(0, 1, aside));
            var goal = manned ? Quaternion.LookRotation(aim - yoke.position) : Quaternion.Euler(14, -12, 0);
            turn = Quaternion.Slerp(turn, goal, World.Damp(manned ? 45 : 4, dt));
            kick = Mathf.Max(0, kick - dt * 16);
            yoke.rotation = turn * Quaternion.Euler(-0.5f * kick, 0, 0);
            yoke.localPosition = turn * Vector3.back * (0.022f * kick);
            speed = Mathf.MoveTowards(speed, 0, dt * 2100);
            barrels.Rotate(0, 0, speed * dt, Space.Self);
            if (!manned || heat < 0.55f && !locked) return;
            if ((smoke -= dt) > 0) return;
            smoke = locked ? 0.05f : 0.14f;
            fx.Cloud(muzzle.position, new Color(0.8f, 0.78f, 0.75f), 1, 0.12f, locked ? 0.34f : 0.2f);
        }
    }
}
