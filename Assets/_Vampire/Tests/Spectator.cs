using UnityEngine;

namespace VampireTelekinesis.Tests
{
    /// <summary>Moves the player's camera behind the scripted hands, so the automatic playthrough can be watched in the Game view.</summary>
    public class Spectator : MonoBehaviour
    {
        private TelekinesisController left, right;
        private Vector3? fixedEye;
        private Vector3 fixedLook, velocity, look, lookVelocity;

        public void Follow(TelekinesisController l, TelekinesisController r) { left = l; right = r; fixedEye = null; look = transform.position + transform.forward * 2f; }
        public void GoTo(Vector3 eye, Vector3 at) { fixedEye = eye; fixedLook = at; }

        private void LateUpdate()
        {
            Vector3 hands = GameManager.Instance.KeyDiscovered ? right.Aim.position : (left.Aim.position + right.Aim.position) * 0.5f;
            Vector3 eye = fixedEye ?? hands + new Vector3(0.25f, 0.45f, -1.5f);
            Vector3 at = fixedEye.HasValue ? fixedLook : hands + new Vector3(0, 0, 0.5f);
            transform.position = Vector3.SmoothDamp(transform.position, eye, ref velocity, 0.5f);
            look = Vector3.SmoothDamp(look, at, ref lookVelocity, 0.4f);
            if ((look - transform.position).sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look - transform.position);
        }
    }
}
