using System;
using System.Collections;
using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Lock detection, key insertion and door opening.</summary>
    public class CastleDoor : MonoBehaviour
    {
        public enum LockHint { None, BringCloser, Align, Release }

        [SerializeField] private MagicalKey key;
        [Tooltip("At the keyhole; +Z points into the door.")]
        [SerializeField] private Transform lockSocket;
        [SerializeField] private Transform leftLeaf, rightLeaf;
        [SerializeField] private Collider closedBlocker;
        [Header("Lock tolerance")]
        [SerializeField] private float approachDistance = 3.5f;
        [SerializeField] private float insertDistance = 0.32f;
        [SerializeField] private float insertAngle = 40f;
        [Header("Animation")]
        [SerializeField] private float insertSeconds = 0.8f;
        [SerializeField] private float turnSeconds = 0.7f;
        [SerializeField] private float openSeconds = 5f;
        [SerializeField] private float openAngle = 88f;

        public LockHint Hint { get; private set; }
        public bool IsOpen { get; private set; }
        public Transform LockSocket => lockSocket;
        public event Action<LockHint> HintChanged;
        private bool unlocking;

        public void Configure(MagicalKey magicalKey, Transform socket, Transform left, Transform right, Collider blocker)
        {
            key = magicalKey; lockSocket = socket; leftLeaf = left; rightLeaf = right; closedBlocker = blocker;
        }

        private void Start()
        {
            if (key == null || lockSocket == null || leftLeaf == null || rightLeaf == null)
            {
                Debug.LogError("[Door] Missing references; the castle cannot be opened.", this);
                enabled = false;
                return;
            }
            key.Target.Released += OnKeyReleased;
        }

        private void OnDestroy() { if (key != null && key.Target != null) key.Target.Released -= OnKeyReleased; }

        private void Update()
        {
            if (unlocking) return;
            LockHint next = LockHint.None;
            if (key.IsRevealed && key.Target.IsHeld)
            {
                float distance = Vector3.Distance(key.Tip.position, lockSocket.position);
                if (distance < approachDistance)
                {
                    GameManager.Instance.TryAdvance(GameState.CastleUnlocking);
                    next = distance > InsertDistance ? LockHint.BringCloser : Aligned() ? LockHint.Release : LockHint.Align;
                }
            }
            SetHint(next);
        }

        private bool Aligned() => Vector3.Angle(key.transform.forward, lockSocket.forward) <= (Hint == LockHint.Release ? insertAngle + 10f : insertAngle);

        /// <summary>Slightly larger once the key is in place, so a trembling hand does not lose the "release" prompt.</summary>
        private float InsertDistance => Hint == LockHint.Release ? insertDistance * 1.35f : insertDistance;

        public bool IsKeyPositioned() => Vector3.Distance(key.Tip.position, lockSocket.position) <= InsertDistance && Aligned();

        private void SetHint(LockHint hint)
        {
            if (hint == Hint) return;
            Hint = hint;
            HintChanged?.Invoke(hint);
        }

        private void OnKeyReleased(TelekinesisController hand)
        {
            if (unlocking || GameManager.Instance.State != GameState.CastleUnlocking) return;
            if (!IsKeyPositioned())
            {
                Debug.Log("[Door] Key released away from the lock; the door stays closed.");
                return;
            }
            unlocking = true;
            SetHint(LockHint.None);
            hand.Pulse(0.8f, 0.2f);
            StartCoroutine(UnlockRoutine());
        }

        private IEnumerator UnlockRoutine()
        {
            key.MarkInserted();
            Transform k = key.transform;
            Vector3 tipOffset = Quaternion.Inverse(k.rotation) * (key.Tip.position - k.position);
            Quaternion startRot = k.rotation, inRot = lockSocket.rotation;
            Vector3 startPos = k.position, atLock = lockSocket.position - inRot * tipOffset;
            const float depth = 0.075f;

            AudioManager.Play(SoundId.KeyInserted, lockSocket.position);
            for (float t = 0; t < 1f; t += Time.deltaTime / insertSeconds)
            {
                float line = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 1.8f)), push = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t * 2.2f - 1.2f));
                k.SetPositionAndRotation(Vector3.Lerp(startPos, atLock, line) + lockSocket.forward * (depth * push), Quaternion.Slerp(startRot, inRot, line));
                yield return null;
            }
            Vector3 seated = atLock + lockSocket.forward * depth;
            for (float t = 0; t < 1f; t += Time.deltaTime / turnSeconds)
            {
                k.SetPositionAndRotation(seated, inRot * Quaternion.Euler(0, 0, -90f * Mathf.SmoothStep(0, 1, t)));
                yield return null;
            }
            k.SetParent(rightLeaf, true);

            AudioManager.Play(SoundId.DoorOpen, lockSocket.position);
            Quaternion l0 = leftLeaf.localRotation, r0 = rightLeaf.localRotation;
            for (float t = 0; t < 1f; t += Time.deltaTime / openSeconds)
            {
                float a = openAngle * Mathf.SmoothStep(0, 1, t);
                leftLeaf.localRotation = l0 * Quaternion.Euler(0, a, 0);    // both leaves swing inward, away from the player
                rightLeaf.localRotation = r0 * Quaternion.Euler(0, -a, 0);
                if (t > 0.5f && closedBlocker != null) closedBlocker.enabled = false;
                yield return null;
            }
            if (closedBlocker != null) closedBlocker.enabled = false;
            IsOpen = true;
            GameManager.Instance.TryAdvance(GameState.Victory);
        }
    }
}
