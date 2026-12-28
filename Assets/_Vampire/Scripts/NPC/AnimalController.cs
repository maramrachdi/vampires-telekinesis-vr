using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Lightweight procedural wildlife: a wolf patrolling a loop, or a raven / bat circling. No Animator needed.</summary>
    public class AnimalController : MonoBehaviour
    {
        public enum Kind { Wolf, Flyer }

        [SerializeField] private Kind kind;
        [SerializeField] private Transform[] limbs;            // wolf: FL, FR, BL, BR, head, tail - flyer: left wing, right wing
        [SerializeField] private float radius = 7f, speed = 1.2f, flapsPerSecond = 3f;
        [SerializeField] private LayerMask groundMask = 1;

        private Vector3 centre;
        private float angle, stride;
        private Quaternion[] rest;

        public void Configure(Kind k, Transform[] parts, float r, float s, float flaps) { kind = k; limbs = parts; radius = r; speed = s; flapsPerSecond = flaps; }

        private void Start()
        {
            centre = transform.position;
            angle = Random.value * Mathf.PI * 2f;
            rest = new Quaternion[limbs.Length];
            for (int i = 0; i < limbs.Length; i++) rest[i] = limbs[i].localRotation;
        }

        private void Update()
        {
            // Wolves pause and look around; flyers never stop.
            float pace = kind == Kind.Wolf ? Mathf.Clamp01(Mathf.Sin(Time.time * 0.23f + centre.x) * 3f + 1.2f) : 1f;
            angle += speed * pace / radius * Time.deltaTime;
            float r = radius * (1f + 0.25f * Mathf.Sin(angle * 3f));
            Vector3 p = centre + new Vector3(Mathf.Cos(angle) * r, 0, Mathf.Sin(angle) * r);
            if (kind == Kind.Wolf)
            {
                p.y = Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 30f, groundMask, QueryTriggerInteraction.Ignore) ? hit.point.y : transform.position.y;
            }
            else p.y = centre.y + Mathf.Sin(angle * 2f) * 0.9f;

            Vector3 step = p - transform.position;
            step.y *= 0.5f;
            if (step.sqrMagnitude > 1e-7f)
            {
                Quaternion look = Quaternion.LookRotation(step) * (kind == Kind.Flyer ? Quaternion.Euler(0, 0, -18f) : Quaternion.identity);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 6f * Time.deltaTime);
            }
            transform.position = p;

            if (kind == Kind.Wolf) AnimateWolf(pace); else AnimateWings();
        }

        private void AnimateWolf(float pace)
        {
            stride += speed * pace * 4.2f * Time.deltaTime;
            float swing = 26f * pace;
            for (int i = 0; i < 4 && i < limbs.Length; i++)
            {
                bool diagonal = i == 0 || i == 3;                       // trot: diagonal legs together
                limbs[i].localRotation = Quaternion.Euler(Mathf.Sin(stride + (diagonal ? 0 : Mathf.PI)) * swing, 0, 0) * rest[i];
            }
            if (limbs.Length > 4) limbs[4].localRotation = Quaternion.Euler(4f * Mathf.Sin(stride), (1f - pace) * 35f * Mathf.Sin(Time.time * 0.9f), 0) * rest[4];
            if (limbs.Length > 5) limbs[5].localRotation = Quaternion.Euler(0, 14f * Mathf.Sin(Time.time * 2.4f), 0) * rest[5];
        }

        private void AnimateWings()
        {
            float glide = Mathf.Clamp01(Mathf.Sin(Time.time * 0.7f + centre.z) * 2f + 1.1f);
            float a = Mathf.Lerp(8f, Mathf.Sin(Time.time * flapsPerSecond * 2f * Mathf.PI) * 48f, glide);
            limbs[0].localRotation = Quaternion.Euler(0, 0, -a) * rest[0];
            limbs[1].localRotation = Quaternion.Euler(0, 0, a) * rest[1];
        }
    }
}
