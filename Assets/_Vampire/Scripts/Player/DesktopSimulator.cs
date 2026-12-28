using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace VampireTelekinesis
{
    /// <summary>
    /// Keyboard and mouse fallback for testing in the Editor without a headset. Switches itself off when an XR
    /// display is running. WASD move, mouse look, left/right mouse button = left/right trigger,
    /// Space (hold) brings the hands together, Q/E lowers/raises them, Esc frees the cursor.
    /// </summary>
    public class DesktopSimulator : MonoBehaviour
    {
        [SerializeField] private Transform head, leftHand, rightHand;
        [SerializeField] private TelekinesisController left, right;
        [SerializeField] private CharacterController body;

        private float yaw, pitch, together, height, clapTime = 10f;
        private readonly Trigger leftTrigger = new Trigger(), rightTrigger = new Trigger();
        private CastleDoor door;
        private GUIStyle style;

        /// <summary>A long press works like the real trigger. A short click keeps the object until the next click.</summary>
        private class Trigger
        {
            private bool latched, releasing;
            private float pressedAt;

            public float Read(UnityEngine.InputSystem.Controls.ButtonControl button, TelekinesisController hand)
            {
                if (hand.Held == null) latched = false;
                if (button.wasPressedThisFrame)
                {
                    pressedAt = Time.unscaledTime;
                    releasing = latched;
                    latched = false;
                }
                if (button.wasReleasedThisFrame)
                {
                    if (!releasing && hand.Held != null && Time.unscaledTime - pressedAt < 0.35f) latched = true;
                    releasing = false;
                }
                return latched || (button.isPressed && !releasing) ? 1f : 0f;
            }
        }

        public void Configure(Transform headT, Transform l, Transform r, TelekinesisController lc, TelekinesisController rc, CharacterController cc)
        {
            head = headT; leftHand = l; rightHand = r; left = lc; right = rc; body = cc;
        }

        private void Start()
        {
            bool allowed = Application.isEditor || Debug.isDebugBuild;
            if (!allowed || XRSettings.isDeviceActive || Keyboard.current == null || Mouse.current == null)
            {
                enabled = false;
                return;
            }
            Debug.Log("[Simulator] No headset detected: keyboard and mouse mode.");
            foreach (var driver in GetComponentsInChildren<TrackedPoseDriver>()) driver.enabled = false;
            Cursor.lockState = CursorLockMode.Locked;
            yaw = transform.eulerAngles.y;
            door = FindAnyObjectByType<CastleDoor>();
        }

        private void OnDisable()
        {
            if (left != null) left.OverrideTrigger(null);
            if (right != null) right.OverrideTrigger(null);
        }

        private void Update()
        {
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            if (k == null || m == null) return;
            if (k.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (m.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;

            Vector2 look = m.delta.ReadValue() * 0.08f;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            head.parent.localPosition = Vector3.zero;                 // XROrigin may add its own eye height without a headset
            head.localPosition = new Vector3(0, 1.65f, 0);
            head.localRotation = Quaternion.Euler(pitch, 0, 0);

            Vector3 dir = new Vector3((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), 0, (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            body.SimpleMove(transform.rotation * Vector3.ClampMagnitude(dir, 1f) * (k.leftShiftKey.isPressed ? 5f : 2.2f));

            // One press always plays the whole clap: open the arms, then slam. The hands stay together while Space is down.
            if (k.spaceKey.wasPressedThisFrame && clapTime > 0.55f) clapTime = 0f;
            clapTime += Time.deltaTime;
            bool opening = clapTime < 0.2f, closed = clapTime < 0.55f || k.spaceKey.isPressed;
            together = Mathf.MoveTowards(together, opening ? -0.6f : closed ? 1f : 0f, Time.deltaTime * (opening || !closed ? 4f : 9f));
            height = Mathf.Clamp(height + ((k.eKey.isPressed ? 1 : 0) - (k.qKey.isPressed ? 1 : 0)) * Time.deltaTime * 0.6f, -0.4f, 0.5f);
            Vector3? looked = LookedAt();
            Place(leftHand, -1f, left.Held == null ? looked : null);
            Place(rightHand, 1f, right.Held == null ? looked : null);
            left.OverrideTrigger(leftTrigger.Read(m.leftButton, left));
            right.OverrideTrigger(rightTrigger.Read(m.rightButton, right));
        }

        /// <summary>The free object closest to the centre of the view: near objects need the hands to turn much further inwards.</summary>
        private Vector3? LookedAt()
        {
            Vector3? best = null;
            float bestAngle = 9f;
            foreach (TelekinesisTarget t in TelekinesisTarget.Active)
            {
                if (!t.Grabbable || t.IsHeld) continue;
                float angle = Vector3.Angle(head.forward, t.Body.worldCenterOfMass - head.position);
                if (angle >= bestAngle) continue;
                bestAngle = angle;
                best = t.Body.worldCenterOfMass;
            }
            return best;
        }

        private void Place(Transform hand, float side, Vector3? target)
        {
            float x = Mathf.LerpUnclamped(0.24f, 0.05f, together) * side;
            hand.position = head.TransformPoint(new Vector3(x, -0.22f + height, 0.42f));
            // Both rays converge on the point being looked at.
            Vector3 focus = target ?? head.TransformPoint(new Vector3(x * 0.6f, 0, 6f));
            hand.rotation = Quaternion.LookRotation(focus - hand.position, head.up);
        }

        private string Help()
        {
            GameState state = GameManager.Instance.State;
            bool l = left.Held != null, r = right.Held != null;
            if (state == GameState.Victory) return "Victoire ! Le ch\u00e2teau est ouvert.";
            if (state == GameState.Introduction) return "\u00c9coutez le guide (clic = plus vite)";
            if (GameManager.Instance.KeyDiscovered)
            {
                if (!l && !r) return left.Aimed != null || right.Aimed != null ? "Cliquez pour attirer la cl\u00e9" : "Visez la cl\u00e9 dor\u00e9e, puis cliquez";
                if (door != null && door.Hint == CastleDoor.LockHint.Release) return "La cl\u00e9 est en place : cliquez encore avec le m\u00eame bouton pour la l\u00e2cher";
                return "Portez la cl\u00e9 jusqu'\u00e0 la serrure du ch\u00e2teau, au bout du chemin";
            }
            if (l && r) return "2 pierres tenues : appuyez sur ESPACE pour les frapper";
            if (l) return right.Aimed != null ? "Clic DROIT pour attirer cette deuxi\u00e8me pierre" : "Main gauche : pierre tenue. Visez une AUTRE pierre";
            if (r) return left.Aimed != null ? "Clic GAUCHE pour attirer cette deuxi\u00e8me pierre" : "Main droite : pierre tenue. Visez une AUTRE pierre";
            if (left.Aimed != null) return "Clic GAUCHE pour attirer cette pierre";
            return state == GameState.Exploration ? "Avancez sur le chemin jusqu'aux pierres flottantes" : "Visez une pierre flottante";
        }

        /// <summary>Editor help, never drawn with a headset (this component is disabled then).</summary>
        private void OnGUI()
        {
            if (GameManager.Instance == null) return;
            style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            style.fontSize = Mathf.Max(13, Screen.height / 30);
            string text = Help();
            Vector2 size = style.CalcSize(new GUIContent(text)) + new Vector2(30, 14);
            GUI.Box(new Rect((Screen.width - size.x) / 2f, Screen.height - size.y - 16, size.x, size.y), text, style);
        }
    }
}
