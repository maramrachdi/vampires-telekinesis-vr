using System.Collections;
using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>The castle key. Its forward axis (+Z) points toward the bit, i.e. into the lock.</summary>
    [RequireComponent(typeof(TelekinesisTarget))]
    public class MagicalKey : MonoBehaviour
    {
        [SerializeField] private GameObject visuals;
        [SerializeField] private Collider body;
        [SerializeField] private Transform tip;
        [SerializeField] private ParticleSystem revealBurst;
        [SerializeField] private Light glow;
        [SerializeField] private LayerMask groundMask = 1;
        [SerializeField] private float hoverHeight = 1.2f;

        private Vector3 anchor;
        private bool wasHeld;

        public TelekinesisTarget Target { get; private set; }
        public Transform Tip => tip;
        public bool IsRevealed { get; private set; }
        public bool IsInserted { get; private set; }

        public void Configure(GameObject visualRoot, Collider keyCollider, Transform keyTip, ParticleSystem burst, Light keyLight)
        {
            visuals = visualRoot; body = keyCollider; tip = keyTip; revealBurst = burst; glow = keyLight;
        }

        private void Awake()
        {
            Target = GetComponent<TelekinesisTarget>();
            Target.Grabbed += OnGrabbed;
        }

        private void Start()
        {
            if (IsRevealed) return;
            Target.Grabbable = false;
            Target.Body.isKinematic = true;
            visuals.SetActive(false);
            body.enabled = false;
        }

        private void OnDestroy() { if (Target != null) Target.Grabbed -= OnGrabbed; }

        private void OnGrabbed(TelekinesisController hand) => GameManager.Instance.TryAdvance(GameState.KeyTransportation);

        public void Reveal(Vector3 position)
        {
            if (IsRevealed) return;
            IsRevealed = true;
            transform.position = position;
            Target.Body.position = position;
            anchor = RestingPoint(position);
            visuals.SetActive(true);
            if (revealBurst != null) revealBurst.Play(true);
            AudioManager.Play(SoundId.KeyDiscovered, position);
            StartCoroutine(RevealRoutine());
        }

        private IEnumerator RevealRoutine()
        {
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.9f)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                visuals.transform.localScale = Vector3.one * Mathf.Max(0.01f, s * (1f + 0.25f * Mathf.Sin(s * Mathf.PI)));
                if (glow != null) glow.intensity = Mathf.Lerp(6f, 1.6f, t);
                yield return null;
            }
            visuals.transform.localScale = Vector3.one;
            body.enabled = true;
            Target.Body.isKinematic = false;
            Target.Grabbable = true;                                 // only now can it be attracted
        }

        private void FixedUpdate()
        {
            Rigidbody rb = Target.Body;
            if (!IsRevealed || IsInserted || rb.isKinematic) return;
            if (Target.IsHeld) { wasHeld = true; return; }
            if (wasHeld) { wasHeld = false; anchor = RestingPoint(rb.position + rb.linearVelocity * 0.2f); }

            rb.useGravity = false;                                   // it hovers forever: the key can never be lost
            Vector3 goal = anchor + Vector3.up * (Mathf.Sin(Time.time * 1.6f) * 0.06f);
            rb.AddForce((goal - rb.position) * 8f - rb.linearVelocity * 3.5f, ForceMode.Acceleration);
            rb.AddTorque(Vector3.up * 0.9f - rb.angularVelocity, ForceMode.Acceleration);
        }

        private Vector3 RestingPoint(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 30f, groundMask, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y + hoverHeight;
            return p;
        }

        /// <summary>Called by the door: the key stops being a physics object and belongs to the lock.</summary>
        public void MarkInserted()
        {
            IsInserted = true;
            Target.Grabbable = false;
            Target.Body.linearVelocity = Vector3.zero;
            Target.Body.isKinematic = true;
            body.enabled = false;
        }
    }
}
