using System.Collections;
using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Breaking animation: a short flash, then the solid stone is swapped for its pre-cut shards.</summary>
    public class StoneDestruction : MonoBehaviour
    {
        [SerializeField] private Renderer[] intactRenderers;
        [SerializeField] private Collider intactCollider;
        [Tooltip("Inactive child holding the pre-fractured rigidbodies.")]
        [SerializeField] private GameObject shardRoot;
        [SerializeField] private ParticleSystem burst;
        [SerializeField] private float flashSeconds = 0.09f;

        public void Configure(Renderer[] intact, Collider body, GameObject shards, ParticleSystem particles)
        {
            intactRenderers = intact; intactCollider = body; shardRoot = shards; burst = particles;
        }

        public void Shatter(Vector3 impact, TelekinesisSettings settings) => StartCoroutine(ShatterRoutine(impact, settings));

        private IEnumerator ShatterRoutine(Vector3 impact, TelekinesisSettings settings)
        {
            var body = GetComponent<Rigidbody>();
            Vector3 inherited = body.linearVelocity * 0.35f;
            intactCollider.enabled = false;
            body.isKinematic = true;
            AudioManager.Play(SoundId.StoneBreak, transform.position);

            Vector3 scale = transform.localScale;
            for (float t = 0; t < flashSeconds; t += Time.deltaTime)
            {
                transform.localScale = scale * (1f + 0.14f * Mathf.Sin(t / flashSeconds * Mathf.PI));
                yield return null;
            }
            transform.localScale = scale;

            foreach (Renderer r in intactRenderers) r.enabled = false;
            shardRoot.SetActive(true);
            Rigidbody[] shards = shardRoot.GetComponentsInChildren<Rigidbody>();
            foreach (Rigidbody shard in shards)
            {
                Vector3 outward = shard.worldCenterOfMass - transform.position;
                Vector3 away = (outward.normalized + (shard.worldCenterOfMass - impact).normalized * 0.6f + Random.insideUnitSphere * 0.5f).normalized;
                shard.linearVelocity = inherited + away * (settings.debrisSpeed * Random.Range(0.6f, 1.3f)) + Vector3.up * 0.8f;
                shard.angularVelocity = Random.insideUnitSphere * 12f;
            }
            if (burst != null) burst.Emit(settings.breakParticleCount);

            yield return new WaitForSeconds(settings.debrisLifetime);
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.8f)
            {
                foreach (Rigidbody shard in shards) shard.transform.localScale = Vector3.one * (1f - t);
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
