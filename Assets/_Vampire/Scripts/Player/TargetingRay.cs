using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Curved energy ray from the hand. Faint while searching, bright on a target, hidden while the object floats at the hand.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public class TargetingRay : MonoBehaviour
    {
        [SerializeField] private TelekinesisController controller;
        [SerializeField] private float idleLength = 2.2f;

        private const int Points = 16;
        private readonly Vector3[] path = new Vector3[Points];
        private LineRenderer line;

        public void Configure(TelekinesisController c) => controller = c;

        private void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.positionCount = Points;
            line.useWorldSpace = true;
        }

        private void LateUpdate()
        {
            Transform aim = controller.Aim;
            TelekinesisTarget focus = controller.Held != null ? controller.Held : controller.Aimed;
            line.enabled = !(controller.Held != null && controller.HeldAtHand);
            if (!line.enabled) return;

            Vector3 a = aim.position;
            Vector3 c = focus != null ? focus.Body.worldCenterOfMass : a + aim.forward * idleLength;
            Vector3 b = a + aim.forward * (Vector3.Distance(a, c) * 0.55f);
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                path[i] = Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
            }
            line.SetPositions(path);
            float alpha = focus == null ? 0.18f : controller.Held != null ? 1f : 0.75f;
            line.startColor = new Color(1f, 0.12f, 0.12f, alpha);
            line.endColor = new Color(1f, 0.25f, 0.2f, focus == null ? 0f : alpha);
            line.widthMultiplier = focus == null ? 0.004f : 0.009f;
        }
    }
}
