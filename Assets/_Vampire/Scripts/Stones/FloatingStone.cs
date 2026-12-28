using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Hovering behaviour and collision reporting of a magical stone.</summary>
    [RequireComponent(typeof(TelekinesisTarget))]
    public class FloatingStone : MonoBehaviour
    {
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float bobPeriod = 4f;
        [SerializeField] private float springStrength = 6f;
        [Tooltip("Height kept above the ground when a stone is let go.")]
        [SerializeField] private Vector2 hoverHeight = new Vector2(1.0f, 1.9f);
        [SerializeField] private float leashRadius = 9f;
        [SerializeField] private LayerMask groundMask = 1;

        private Vector3 home, anchor;
        private float phase;
        private bool wasHeld;

        public TelekinesisTarget Target { get; private set; }
        public bool ContainsKey { get; set; }
        public bool IsBroken { get; private set; }

        private void Awake()
        {
            Target = GetComponent<TelekinesisTarget>();
            home = anchor = transform.position;
            phase = Random.value * Mathf.PI * 2f;
        }

        private void OnEnable() { if (StoneCollisionManager.Instance != null) StoneCollisionManager.Instance.Register(this); }
        private void Start() { if (StoneCollisionManager.Instance != null) StoneCollisionManager.Instance.Register(this); }
        private void OnDisable() { if (StoneCollisionManager.Instance != null) StoneCollisionManager.Instance.Unregister(this); }

        public void MarkBroken()
        {
            IsBroken = true;
            Target.Grabbable = false;
        }

        private void FixedUpdate()
        {
            if (IsBroken) return;
            Rigidbody body = Target.Body;
            if (Target.IsHeld) { wasHeld = true; return; }
            if (wasHeld) { wasHeld = false; anchor = RestingPoint(body.position + body.linearVelocity * 0.35f); }

            Vector3 goal = anchor + Vector3.up * (Mathf.Sin(Time.time * 2f * Mathf.PI / bobPeriod + phase) * bobHeight);
            body.useGravity = false;
            body.AddForce((goal - body.position) * springStrength - body.linearVelocity * 2.8f, ForceMode.Acceleration);
            body.AddTorque(new Vector3(0.05f, 0.35f, 0.02f) - body.angularVelocity, ForceMode.Acceleration);
        }

        /// <summary>A released stone hovers where it was dropped, but never out of reach.</summary>
        private Vector3 RestingPoint(Vector3 p)
        {
            Vector3 flat = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(p - home, Vector3.up), leashRadius);
            p = new Vector3(home.x + flat.x, p.y, home.z + flat.z);
            float ground = Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f, groundMask, QueryTriggerInteraction.Ignore) ? hit.point.y : home.y - 1.4f;
            p.y = Mathf.Clamp(p.y, ground + hoverHeight.x, ground + hoverHeight.y);
            return p;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsBroken || StoneCollisionManager.Instance == null) return;
            StoneCollisionManager.Instance.ReportCollision(this, collision);
        }
    }
}
