using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace VampireTelekinesis
{
    /// <summary>
    /// Contextual, world-space guidance only: a trigger icon on the targeted object, two arrows pointing toward each
    /// other when both stones are held, lock instructions at the door and the final message.
    /// </summary>
    public class VRInteractionUI : MonoBehaviour
    {
        [SerializeField] private TelekinesisController left, right;
        [SerializeField] private CastleDoor door;
        [SerializeField] private GameObject leftIcon, rightIcon;
        [SerializeField] private Transform leftArrow, rightArrow;
        [SerializeField] private CanvasGroup hintPanel;
        [SerializeField] private Text hintText;
        [SerializeField] private CanvasGroup victoryPanel;

        private float hintUntil, hintAlpha;
        private bool lockHint;

        public void Configure(TelekinesisController l, TelekinesisController r, CastleDoor d, GameObject li, GameObject ri, Transform la, Transform ra, CanvasGroup hint, Text text, CanvasGroup victory)
        {
            left = l; right = r; door = d; leftIcon = li; rightIcon = ri; leftArrow = la; rightArrow = ra; hintPanel = hint; hintText = text; victoryPanel = victory;
        }

        private void Start()
        {
            hintPanel.alpha = 0f;
            victoryPanel.gameObject.SetActive(false);
            GameManager.Instance.StateChanged += OnState;
            door.HintChanged += OnLockHint;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.StateChanged -= OnState;
            if (door != null) door.HintChanged -= OnLockHint;
        }

        private void OnState(GameState from, GameState to)
        {
            switch (to)
            {
                case GameState.Exploration: Show("Follow the path to the floating stones", 7f); break;
                case GameState.TelekinesisTutorial: Show("Point a hand at a stone, then HOLD the trigger", 9f); break;
                case GameState.StoneDestruction: Show("Hold one stone in each hand and smash them together", 9f); break;
                case GameState.KeyDiscovery: Show("The key! Point at it and HOLD the trigger", 9f); break;
                case GameState.KeyTransportation: Show("Carry the key along the path to the castle", 8f); break;
                case GameState.Victory: StartCoroutine(ShowVictory()); break;
            }
        }

        private void OnLockHint(CastleDoor.LockHint hint)
        {
            switch (hint)
            {
                case CastleDoor.LockHint.BringCloser: Show("Bring the key to the keyhole", 999f, true); break;
                case CastleDoor.LockHint.Align: Show("Point the key straight into the lock", 999f, true); break;
                case CastleDoor.LockHint.Release: Show("RELEASE the trigger", 999f, true); break;
                default: if (lockHint) { hintUntil = 0f; lockHint = false; } break;
            }
        }

        private void Show(string message, float seconds, bool atLock = false)
        {
            hintText.text = message;
            hintUntil = Time.time + seconds;
            lockHint = atLock;
            PlacePanel(true);
        }

        private void LateUpdate()
        {
            UpdateIcon(left, leftIcon);
            UpdateIcon(right, rightIcon);
            UpdateArrows();
            hintAlpha = Mathf.MoveTowards(hintAlpha, Time.time < hintUntil ? 1f : 0f, Time.deltaTime * 3f);
            hintPanel.alpha = hintAlpha;
            hintPanel.gameObject.SetActive(hintAlpha > 0f || Time.time < hintUntil);
            PlacePanel(false);
        }

        private static void UpdateIcon(TelekinesisController hand, GameObject icon)
        {
            bool show = hand.Held == null && hand.Aimed != null;
            if (icon.activeSelf != show) icon.SetActive(show);
            if (show) icon.transform.position = hand.Aimed.Body.worldCenterOfMass + Vector3.up * 0.34f;
        }

        private void UpdateArrows()
        {
            bool show = left.Held != null && right.Held != null && left.HeldAtHand && right.HeldAtHand
                        && left.Held.TryGetComponent(out FloatingStone _) && right.Held.TryGetComponent(out FloatingStone _);
            if (leftArrow.gameObject.activeSelf != show) { leftArrow.gameObject.SetActive(show); rightArrow.gameObject.SetActive(show); }
            if (!show) return;
            Vector3 a = left.Held.Body.worldCenterOfMass, b = right.Held.Body.worldCenterOfMass, d = b - a;
            if (d.sqrMagnitude < 0.0025f) return;
            Vector3 dir = d.normalized, view = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            float slide = 0.05f * Mathf.PingPong(Time.time * 2f, 1f);
            Vector3 up = Vector3.Cross(view, dir);
            leftArrow.SetPositionAndRotation(a + dir * (0.2f + slide), Quaternion.LookRotation(view, up));
            rightArrow.SetPositionAndRotation(b - dir * (0.2f + slide), Quaternion.LookRotation(view, -up));
        }

        /// <summary>The panel lazily follows the gaze (comfortable), or sits above the lock when it concerns the door.</summary>
        private void PlacePanel(bool snap)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Transform panel = hintPanel.transform, head = cam.transform;
            Vector3 goal;
            if (lockHint) goal = door.LockSocket.position + Vector3.up * 0.55f - door.LockSocket.forward * 0.25f;
            else
            {
                Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                goal = head.position + flat * 2.2f + Vector3.down * 0.45f;
            }
            float k = snap && hintAlpha <= 0f ? 1f : 1f - Mathf.Exp(-2.5f * Time.deltaTime);
            panel.position = Vector3.Lerp(panel.position, goal, k);
            Vector3 away = panel.position - head.position;
            if (away.sqrMagnitude > 0.001f) panel.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        private IEnumerator ShowVictory()
        {
            hintUntil = 0f;
            victoryPanel.gameObject.SetActive(true);
            AudioManager.Play(SoundId.Victory, door.LockSocket.position);
            for (float t = 0; t < 1f; t += Time.deltaTime / 1.5f) { victoryPanel.alpha = t; yield return null; }
            victoryPanel.alpha = 1f;
        }
    }
}
