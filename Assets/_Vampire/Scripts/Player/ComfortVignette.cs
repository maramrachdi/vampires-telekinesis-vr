using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Narrows the field of view while the rig moves artificially (not when the player really walks).</summary>
    public class ComfortVignette : MonoBehaviour
    {
        [SerializeField] private Renderer tunnel;
        [SerializeField] private Transform rig;
        [SerializeField, Range(0, 1)] private float strength = 0.65f;

        private static readonly int Amount = Shader.PropertyToID("_Amount");
        private MaterialPropertyBlock block;
        private Vector3 last;
        private float value;

        public void Configure(Renderer tunnelRenderer, Transform rigTransform) { tunnel = tunnelRenderer; rig = rigTransform; }

        private void OnEnable() { if (rig != null) last = rig.position; }
        private void OnDisable() { if (tunnel != null) tunnel.enabled = false; }

        private void LateUpdate()
        {
            if (tunnel == null || rig == null || Time.deltaTime <= 0f) return;
            float speed = (rig.position - last).magnitude / Time.deltaTime;
            last = rig.position;
            value = Mathf.MoveTowards(value, speed > 0.4f ? strength : 0f, Time.deltaTime * 3.5f);
            tunnel.enabled = value > 0.01f;
            if (!tunnel.enabled) return;
            block ??= new MaterialPropertyBlock();
            block.SetFloat(Amount, value);
            tunnel.SetPropertyBlock(block);
        }
    }
}
