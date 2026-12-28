using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Turns player actions into tutorial progress and plays the matching telekinesis sounds.</summary>
    public class ProgressTracker : MonoBehaviour
    {
        [SerializeField] private TelekinesisController left, right;
        [SerializeField] private Transform head;
        [Tooltip("Centre of the stone clearing.")] [SerializeField] private Transform clearing;
        [SerializeField] private float clearingRadius = 11f;

        public void Configure(TelekinesisController l, TelekinesisController r, Transform h, Transform c) { left = l; right = r; head = h; clearing = c; }

        private void OnEnable() { left.GrabStarted += OnGrab; right.GrabStarted += OnGrab; }
        private void OnDisable() { left.GrabStarted -= OnGrab; right.GrabStarted -= OnGrab; }

        private void OnGrab(TelekinesisController hand, TelekinesisTarget target)
        {
            AudioManager.Play(SoundId.StoneAttract, target.transform.position);
            // Having held a first stone, the player is ready to learn the two-handed move.
            if (GameManager.Instance.State == GameState.TelekinesisTutorial) GameManager.Instance.TryAdvance(GameState.StoneDestruction);
        }

        private void Update()
        {
            if (GameManager.Instance.State != GameState.Exploration) return;
            Vector3 d = head.position - clearing.position;
            d.y = 0f;
            if (d.sqrMagnitude < clearingRadius * clearingRadius) GameManager.Instance.TryAdvance(GameState.TelekinesisTutorial);
        }
    }
}
