using System;
using System.Collections.Generic;
using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Decides whether two stones hit each other hard enough, then breaks both.</summary>
    [DefaultExecutionOrder(-90)]
    public class StoneCollisionManager : MonoBehaviour
    {
        public static StoneCollisionManager Instance { get; private set; }

        [SerializeField] private TelekinesisSettings settings;

        private readonly List<FloatingStone> stones = new List<FloatingStone>();
        private float lastClack;

        public IReadOnlyList<FloatingStone> Stones => stones;

        /// <summary>Raised for each broken stone with the impact point.</summary>
        public event Action<FloatingStone, Vector3> StoneBroken;

        public void Configure(TelekinesisSettings tuning) => settings = tuning;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void Register(FloatingStone stone) { if (!stone.IsBroken && !stones.Contains(stone)) stones.Add(stone); }
        public void Unregister(FloatingStone stone) => stones.Remove(stone);

        public void ReportCollision(FloatingStone a, Collision collision)
        {
            ContactPoint contact = collision.GetContact(0);
            // Closing speed along the contact normal, so glancing scrapes do not count as a hit.
            float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            float impulse = collision.impulse.magnitude;

            var b = collision.rigidbody != null ? collision.rigidbody.GetComponent<FloatingStone>() : null;
            bool pair = b != null && !b.IsBroken;
            bool heldOk = pair && (!settings.requireBothHeld || (a.Target.IsHeld && b.Target.IsHeld && a.Target.Holder != b.Target.Holder));

            if (heldOk && speed >= settings.breakingSpeed && impulse >= settings.minimumImpulse)
            {
                Debug.Log($"[Stones] {a.name} x {b.name}: {speed:F2} m/s, {impulse:F2} N.s -> break");
                TelekinesisController h1 = a.Target.Holder, h2 = b.Target.Holder;
                Break(a, contact.point);
                Break(b, contact.point);
                if (h1 != null) h1.Pulse(1f, 0.25f);
                if (h2 != null) h2.Pulse(1f, 0.25f);
                return;
            }

            if (heldOk && speed > 0.05f) Debug.Log($"[Stones] {a.name} x {b.name}: {speed:F2} m/s, {impulse:F2} N.s -> too gentle (needs {settings.breakingSpeed} m/s)");
            if (speed > 0.25f && Time.time - lastClack > 0.12f)
            {
                lastClack = Time.time;
                AudioManager.Play(SoundId.StoneCollision, contact.point, Mathf.Clamp01(speed / 3f));
            }
        }

        private void Break(FloatingStone stone, Vector3 point)
        {
            stone.MarkBroken();
            stones.Remove(stone);
            if (stone.TryGetComponent(out StoneDestruction destruction)) destruction.Shatter(point, settings);
            else
            {
                Debug.LogError($"[Stones] {stone.name} has no StoneDestruction component.", stone);
                stone.gameObject.SetActive(false);
            }
            StoneBroken?.Invoke(stone, point);
        }
    }
}
