using System;
using UnityEngine;
using UnityEngine.InputSystem;
using XRInput = UnityEngine.XR.InputDevices;
using XRNode = UnityEngine.XR.XRNode;

namespace VampireTelekinesis
{
    public enum Hand { Left, Right }

    /// <summary>
    /// One instance per controller. Aims with a cone-assisted ray, claims a TelekinesisTarget when the trigger is
    /// held, then steers its rigidbody with velocity changes. Objects are never teleported or re-parented,
    /// so they keep colliding with the world and with each other.
    /// </summary>
    public class TelekinesisController : MonoBehaviour
    {
        [SerializeField] private Hand hand;
        [SerializeField] private TelekinesisSettings settings;
        [Tooltip("Origin and direction of the targeting ray (+Z).")]
        [SerializeField] private Transform aim;
        [SerializeField] private InputActionReference triggerAction;

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private float? triggerOverride;
        private bool triggerDown;

        public Hand Hand => hand;
        public Transform Aim => aim;
        public TelekinesisSettings Settings => settings;
        public TelekinesisTarget Aimed { get; private set; }
        public TelekinesisTarget Held { get; private set; }
        public float TriggerValue { get; private set; }
        /// <summary>True once the held object has reached the floating position in front of the hand.</summary>
        public bool HeldAtHand { get; private set; }
        public Vector3 HoldPoint => aim.position + aim.forward * settings.holdingDistance;

        public event Action<TelekinesisController, TelekinesisTarget> AimedChanged;
        public event Action<TelekinesisController, TelekinesisTarget> GrabStarted;
        public event Action<TelekinesisController, TelekinesisTarget> GrabEnded;
        public event Action<TelekinesisController> TriggerPressed;

        public void Configure(Hand side, TelekinesisSettings tuning, Transform aimTransform, InputActionReference trigger)
        {
            hand = side; settings = tuning; aim = aimTransform; triggerAction = trigger;
        }

        /// <summary>Lets tests and the desktop simulator drive the trigger. Pass null to use the real controller.</summary>
        public void OverrideTrigger(float? value) => triggerOverride = value;

        private void Awake()
        {
            if (settings == null || aim == null)
            {
                Debug.LogError($"[Telekinesis] {hand} hand is missing its settings or aim transform; disabling.", this);
                enabled = false;
            }
        }

        private void OnEnable() { if (triggerAction != null) triggerAction.action.Enable(); }

        private void OnDisable()
        {
            ForceRelease();
            SetAimed(null);
        }

        private void Update()
        {
            TriggerValue = triggerOverride ?? (triggerAction != null ? triggerAction.action.ReadValue<float>() : 0f);
            bool wasDown = triggerDown;
            triggerDown = TriggerValue >= (triggerDown ? settings.releasePoint : settings.pressPoint);

            if (Held == null) SetAimed(FindTarget());
            if (triggerDown && !wasDown)
            {
                TriggerPressed?.Invoke(this);
                if (Held == null && Aimed != null) Grab(Aimed);
            }
            else if (!triggerDown && Held != null) ForceRelease();
        }

        private TelekinesisTarget FindTarget()
        {
            TelekinesisTarget best = null;
            float bestAngle = settings.aimAssistAngle;
            var targets = TelekinesisTarget.Active;
            for (int i = 0; i < targets.Count; i++)
            {
                TelekinesisTarget t = targets[i];
                if (!t.CanBeTargetedBy(this)) continue;
                Vector3 to = t.Body.worldCenterOfMass - aim.position;
                float distance = to.magnitude;
                if (distance > settings.maxAttractionRange || distance < 0.01f) continue;
                float angle = Vector3.Angle(aim.forward, to);
                if (t == Aimed) angle *= 0.7f;                       // sticky aim: no flicker between neighbours
                if (angle >= bestAngle || !HasLineOfSight(t, to, distance)) continue;
                best = t;
                bestAngle = angle;
            }
            return best;
        }

        private bool HasLineOfSight(TelekinesisTarget target, Vector3 to, float distance)
        {
            int n = Physics.RaycastNonAlloc(aim.position, to / distance, hits, distance, settings.obstructionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].rigidbody != target.Body) return false;
            return true;
        }

        private void SetAimed(TelekinesisTarget next)
        {
            if (Aimed == next) return;
            if (Aimed != null) Aimed.SetAimed(this, false);
            Aimed = next;
            if (Aimed != null)
            {
                Aimed.SetAimed(this, true);
                Pulse(0.15f, 0.03f);
            }
            AimedChanged?.Invoke(this, Aimed);
        }

        private void Grab(TelekinesisTarget target)
        {
            if (!target.TryClaim(this)) return;
            Held = target;
            HeldAtHand = false;
            target.Body.useGravity = false;
            Pulse(0.4f, 0.08f);
            GrabStarted?.Invoke(this, target);
        }

        /// <summary>Lets go of whatever is held. Safe to call at any time.</summary>
        public void ForceRelease()
        {
            if (Held == null) return;
            TelekinesisTarget released = Held;
            Held = null;
            HeldAtHand = false;
            if (released.Body != null && !released.Body.isKinematic)
                released.Body.linearVelocity = Vector3.ClampMagnitude(released.Body.linearVelocity, settings.maxReleaseSpeed);
            released.Unclaim(this);
            GrabEnded?.Invoke(this, released);
        }

        private void FixedUpdate()
        {
            if (Held == null) return;
            Rigidbody body = Held.Body;
            float dt = Time.fixedDeltaTime;

            Vector3 error = HoldPoint - body.worldCenterOfMass;
            // Fastest approach that can still brake in time (v = sqrt(2 a d)), so the object settles without overshooting.
            float distance = error.magnitude;
            float speed = Mathf.Min(settings.attractionSpeed, settings.followGain * distance, Mathf.Sqrt(1.2f * settings.attractionAcceleration * distance));
            Vector3 desired = distance > 1e-4f ? error * (speed / distance) : Vector3.zero;
            Vector3 change = Vector3.ClampMagnitude(desired - body.linearVelocity, settings.attractionAcceleration * dt);
            body.AddForce(change, ForceMode.VelocityChange);
            if (!HeldAtHand && error.sqrMagnitude < 0.04f) { HeldAtHand = true; Pulse(0.3f, 0.05f); }

            if (Held.AlignToHand)
            {
                Quaternion delta = Quaternion.LookRotation(aim.forward, aim.up) * Quaternion.Inverse(body.rotation);
                delta.ToAngleAxis(out float degrees, out Vector3 axis);
                if (degrees > 180f) degrees -= 360f;
                Vector3 spin = Mathf.Abs(degrees) < 0.05f || float.IsInfinity(axis.x) ? Vector3.zero : axis * (degrees * Mathf.Deg2Rad * 10f);
                body.AddTorque(Vector3.ClampMagnitude(spin, 12f) - body.angularVelocity, ForceMode.VelocityChange);
            }
            else body.AddTorque(-body.angularVelocity * Mathf.Min(1f, 3f * dt), ForceMode.VelocityChange);
        }

        public void Pulse(float amplitude, float seconds)
        {
            UnityEngine.XR.InputDevice device = XRInput.GetDeviceAtXRNode(hand == Hand.Left ? XRNode.LeftHand : XRNode.RightHand);
            if (device.isValid) device.SendHapticImpulse(0, Mathf.Clamp01(amplitude * settings.hapticStrength / 0.6f), seconds);
        }
    }
}
