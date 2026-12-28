using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Turns toward the player, optionally keeping a constant apparent size so text stays readable.</summary>
    public class Billboard : MonoBehaviour
    {
        [SerializeField] private bool uprightOnly = true;
        [SerializeField] private bool constantSize;
        [SerializeField] private float referenceDistance = 2f;
        private Vector3 baseScale;

        public void Configure(bool upright, bool constant, float distance) { uprightOnly = upright; constantSize = constant; referenceDistance = distance; }

        private void Awake() => baseScale = transform.localScale;

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 away = transform.position - cam.transform.position;
            if (constantSize) transform.localScale = baseScale * Mathf.Clamp(away.magnitude / referenceDistance, 0.35f, 5f);
            if (uprightOnly) away.y = 0f;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
        }
    }
}
