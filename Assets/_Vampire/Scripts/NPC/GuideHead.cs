using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>The guide keeps his glowing eyes on the player, within natural neck limits, and breathes slowly.</summary>
    public class GuideHead : MonoBehaviour
    {
        [SerializeField] private float maxYaw = 55f, maxPitch = 20f, speed = 2.5f;
        private Quaternion rest;
        private Vector3 basePosition;

        private void Awake() { rest = transform.localRotation; basePosition = transform.localPosition; }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null || transform.parent == null) return;
            Vector3 local = transform.parent.InverseTransformDirection(cam.transform.position - transform.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxYaw, maxYaw);
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, -maxPitch, maxPitch);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(pitch, yaw, 0) * rest, speed * Time.deltaTime);
            transform.localPosition = basePosition + Vector3.up * (0.004f * Mathf.Sin(Time.time * 1.4f));
        }
    }
}
