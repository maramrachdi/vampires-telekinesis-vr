using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace VampireTelekinesis
{
    /// <summary>Optional teleport: push the right stick forward to aim the arc, let go to jump.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public class TeleportArc : MonoBehaviour
    {
        [SerializeField] private TeleportationProvider provider;
        [SerializeField] private Transform aim;
        [SerializeField] private InputActionReference stick;
        [SerializeField] private GameObject reticle;
        [SerializeField] private LayerMask mask = 1;
        [SerializeField] private float launchSpeed = 8f;
        [SerializeField, Range(0, 60)] private float maxSlope = 35f;

        private const int Points = 28;
        private readonly Vector3[] path = new Vector3[Points];
        private LineRenderer line;
        private bool aiming, valid;
        private Vector3 destination;

        public void Configure(TeleportationProvider p, Transform aimTransform, InputActionReference stickAction, GameObject marker)
        {
            provider = p; aim = aimTransform; stick = stickAction; reticle = marker;
        }

        private void Awake() { line = GetComponent<LineRenderer>(); Hide(); }
        private void OnDisable() { if (line != null) Hide(); }

        private void Hide()
        {
            aiming = valid = false;
            line.enabled = false;
            if (reticle != null) reticle.SetActive(false);
        }

        private void Update()
        {
            Vector2 v = stick != null ? stick.action.ReadValue<Vector2>() : Vector2.zero;
            bool forward = v.y > (aiming ? 0.35f : 0.75f) && Mathf.Abs(v.x) < 0.6f;
            if (aiming && !forward)
            {
                if (valid) provider.QueueTeleportRequest(new TeleportRequest { destinationPosition = destination, destinationRotation = Quaternion.identity, matchOrientation = MatchOrientation.None });
                Hide();
                return;
            }
            aiming = forward;
            if (aiming) Trace();
        }

        private void Trace()
        {
            Vector3 p = aim.position, vel = aim.forward * launchSpeed;
            const float dt = 0.06f;
            int n = 0;
            valid = false;
            path[n++] = p;
            while (n < Points)
            {
                Vector3 next = p + vel * dt;
                vel += Physics.gravity * dt;
                if (Physics.Linecast(p, next, out RaycastHit hit, mask, QueryTriggerInteraction.Ignore))
                {
                    path[n++] = hit.point;
                    destination = hit.point;
                    valid = Vector3.Angle(hit.normal, Vector3.up) <= maxSlope && !Physics.CheckCapsule(hit.point + Vector3.up * 0.55f, hit.point + Vector3.up * 1.6f, 0.25f, mask, QueryTriggerInteraction.Ignore);
                    if (reticle != null) reticle.transform.SetPositionAndRotation(hit.point + hit.normal * 0.02f, Quaternion.FromToRotation(Vector3.up, hit.normal));
                    break;
                }
                p = next;
                path[n++] = p;
            }
            line.enabled = true;
            line.positionCount = n;
            line.SetPositions(path);
            Color c = valid ? new Color(0.8f, 0.1f, 0.12f, 0.8f) : new Color(0.4f, 0.4f, 0.4f, 0.35f);
            line.startColor = c;
            line.endColor = c;
            if (reticle != null) reticle.SetActive(valid);
        }
    }
}
