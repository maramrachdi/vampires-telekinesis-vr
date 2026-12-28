using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>First-person vampire hand: finger pose, red glow and attraction stream.</summary>
    public class VampireHandVisual : MonoBehaviour
    {
        [SerializeField] private TelekinesisController controller;
        [SerializeField] private SkinnedMeshRenderer mesh;
        [SerializeField] private ParticleSystem glow;
        [SerializeField] private ParticleSystem stream;
        [SerializeField] private AudioSource hum;

        private int grip = -1, cast = -1;
        private float pose, power;
        private ParticleSystem.EmissionModule glowEmission, streamEmission;

        public void Configure(TelekinesisController c, SkinnedMeshRenderer m, ParticleSystem g, ParticleSystem s, AudioSource h)
        {
            controller = c; mesh = m; glow = g; stream = s; hum = h;
        }

        private void Start()
        {
            grip = mesh.sharedMesh.GetBlendShapeIndex("Grip");
            cast = mesh.sharedMesh.GetBlendShapeIndex("Cast");
            if (grip < 0 || cast < 0) Debug.LogWarning("[Hands] Blend shapes 'Grip'/'Cast' not found; the fingers will not move.", this);
            glowEmission = glow.emission;
            streamEmission = stream.emission;
            hum.clip = AudioManager.Clip(SoundId.TelekinesisLoop);
            hum.volume = 0f;
            if (hum.clip != null) hum.Play();
        }

        private void Update()
        {
            bool holding = controller.Held != null;
            pose = Mathf.MoveTowards(pose, controller.TriggerValue, Time.deltaTime * 6f);
            power = Mathf.MoveTowards(power, holding ? 1f : controller.Aimed != null ? 0.35f : 0.08f, Time.deltaTime * 3f);

            // Open, tense claw when casting on something; closed fist when squeezing on nothing.
            if (cast >= 0) mesh.SetBlendShapeWeight(cast, holding ? 100f * pose : 0f);
            if (grip >= 0) mesh.SetBlendShapeWeight(grip, holding ? 0f : 100f * pose);

            glowEmission.rateOverTime = 28f * power;
            streamEmission.rateOverTime = holding && !controller.HeldAtHand ? 45f : holding ? 10f : 0f;
            if (holding)
            {
                // The stream is born around the object and flies to the palm.
                Vector3 source = controller.Held.Body.worldCenterOfMass, palm = controller.Aim.position;
                stream.transform.position = source;
                if ((palm - source).sqrMagnitude > 0.0001f) stream.transform.rotation = Quaternion.LookRotation(palm - source);
                var main = stream.main;
                main.startLifetime = Mathf.Clamp(Vector3.Distance(source, palm) / main.startSpeed.constant, 0.08f, 2.5f);
            }
            hum.volume = Mathf.MoveTowards(hum.volume, holding ? 0.55f : 0f, Time.deltaTime * 2f);
            hum.pitch = 0.9f + 0.25f * (holding ? Mathf.Clamp01(controller.Held.Body.linearVelocity.magnitude / 6f) : 0f);
        }
    }
}
