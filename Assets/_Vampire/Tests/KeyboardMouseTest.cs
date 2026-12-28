using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace VampireTelekinesis.Tests
{
    /// <summary>Breaks stones through the keyboard and mouse mode, using virtual devices, in the ways a person would try it.</summary>
    public class KeyboardMouseTest
    {
        private Keyboard keyboard;
        private Mouse mouse;
        private bool leftDown, rightDown, space, forward;
        private InputSettings.BackgroundBehavior background;
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;

        [SetUp]
        public void AddDevices()
        {
            background = InputSystem.settings.backgroundBehavior;
            editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.runInBackground = true;
            leftDown = rightDown = space = forward = false;
            keyboard = InputSystem.AddDevice<Keyboard>("TestKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("TestMouse");
        }

        [TearDown]
        public void RemoveDevices()
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
            Cursor.lockState = CursorLockMode.None;
            Application.targetFrameRate = -1;
        }

        private IEnumerator Frame(Vector2 look = default)
        {
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, space ? new KeyboardState(Key.Space) : forward ? new KeyboardState(Key.W) : new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState { delta = look }.WithButton(MouseButton.Left, leftDown).WithButton(MouseButton.Right, rightDown));
            yield return null;
        }

        private IEnumerator Wait(float seconds) { for (float t = 0; t < seconds; t += Time.deltaTime) yield return Frame(); }

        private IEnumerator LookAt(TelekinesisController hand, TelekinesisTarget target)
        {
            Transform head = Camera.main.transform;
            for (float t = 0; t < 8f; t += Time.deltaTime)
            {
                Vector3 want = Quaternion.LookRotation(target.Body.worldCenterOfMass - head.position).eulerAngles, now = head.eulerAngles;
                var error = new Vector2(Mathf.DeltaAngle(now.y, want.y), -Mathf.DeltaAngle(now.x, want.x));
                if (error.magnitude < 1f && hand.Aimed == target) yield break;
                yield return Frame(Vector2.ClampMagnitude(error, 200f * Time.deltaTime) / 0.08f);
            }
            Assert.Fail($"{hand.Hand} hand could not aim at {target.name} (aims at {(hand.Aimed != null ? hand.Aimed.name : "nothing")})");
        }

        // Normal: grab both, press Space. Tap: a very short press. Early: Space already down while the second stone arrives.
        // Clicks: short clicks instead of holding both buttons. Slow: 15 frames per second.
        [UnityTest, Timeout(120000)]
        public IEnumerator Stones_break_with_space([Values("normal", "tap", "early", "clicks", "slow")] string way)
        {
            yield return SceneManager.LoadSceneAsync("VampireForest");
            yield return null;
            if (way == "slow") Application.targetFrameRate = 15;
            var hands = Object.FindObjectsByType<TelekinesisController>(FindObjectsSortMode.None);
            TelekinesisController left = hands.Single(h => h.Hand == Hand.Left), right = hands.Single(h => h.Hand == Hand.Right);
            var body = Object.FindAnyObjectByType<DesktopSimulator>().GetComponent<CharacterController>();
            var stones = StoneCollisionManager.Instance.Stones.OrderBy(s => s.transform.position.z).ToArray();
            Vector3 centre = stones.Aggregate(Vector3.zero, (sum, s) => sum + s.transform.position) / stones.Length;
            body.enabled = false;
            body.transform.position = new Vector3(centre.x, 0.05f, centre.z - 8f);
            body.enabled = true;
            yield return Wait(0.5f);

            FloatingStone a = stones.OrderBy(s => s.transform.position.x).First(), b = stones.OrderBy(s => s.transform.position.x).Last();
            yield return LookAt(left, a.Target);
            leftDown = true;
            if (way == "clicks") { yield return Wait(0.1f); leftDown = false; }
            yield return Wait(2f);
            Assert.AreSame(a.Target, left.Held);
            yield return LookAt(right, b.Target);
            if (way == "early") space = true;
            rightDown = true;
            if (way == "clicks") { yield return Wait(0.1f); rightDown = false; }
            yield return Wait(2.5f);
            if (way != "early" || !a.IsBroken) Assert.AreSame(b.Target, right.Held);

            for (int attempt = 1; attempt <= 2 && !a.IsBroken; attempt++)
            {
                space = false;
                if (attempt > 1 || way == "early") yield return Wait(0.6f);
                space = true;
                yield return Wait(way == "tap" ? 0.06f : 0.7f);
                space = false;
                yield return Wait(0.6f);
                Debug.Log($"[KeyboardTest] {way}, attempt {attempt}: {(a.IsBroken ? "broken" : "NOT broken")}, stones {Vector3.Distance(a.transform.position, b.transform.position):F2} m apart, fps {1f / Time.smoothDeltaTime:F0}");
                if (way != "early") Assert.IsTrue(a.IsBroken, "the first press of Space must break the stones");
            }
            Assert.IsTrue(a.IsBroken && b.IsBroken);
            if (way != "clicks") yield break;

            // A short click keeps a stone, the next one lets it go.
            FloatingStone c = StoneCollisionManager.Instance.Stones[0];
            if (GameManager.Instance.KeyDiscovered) yield break;
            yield return LookAt(left, c.Target);
            leftDown = true; yield return Wait(0.1f); leftDown = false; yield return Wait(1f);
            Assert.IsNotNull(left.Held);
            leftDown = true; yield return Wait(0.1f); leftDown = false; yield return Wait(0.2f);
            Assert.IsNull(left.Held, "the second click must let go");
        }

        private static void MovePlayer(CharacterController body, Vector3 to)
        {
            body.enabled = false; body.transform.position = to; body.enabled = true;
            Physics.SyncTransforms();
        }

        private IEnumerator Click(bool leftButton)
        {
            if (leftButton) leftDown = true; else rightDown = true;
            yield return Wait(0.1f);
            leftDown = rightDown = false;
            yield return Frame();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Castle_opens_with_clicks()
        {
            yield return SceneManager.LoadSceneAsync("VampireForest");
            yield return null;
            var hands = Object.FindObjectsByType<TelekinesisController>(FindObjectsSortMode.None);
            TelekinesisController left = hands.Single(h => h.Hand == Hand.Left), right = hands.Single(h => h.Hand == Hand.Right);
            var body = Object.FindAnyObjectByType<DesktopSimulator>().GetComponent<CharacterController>();
            var keys = Object.FindAnyObjectByType<HiddenKeyManager>();
            var stones = StoneCollisionManager.Instance.Stones;
            Vector3 centre = stones.Aggregate(Vector3.zero, (sum, s) => sum + s.transform.position) / stones.Count;
            MovePlayer(body, new Vector3(centre.x, 0.05f, centre.z));
            for (float t = 0; t < 40f && GameManager.Instance.State == GameState.Introduction; t += Time.deltaTime) yield return Frame();

            FloatingStone a = keys.KeyStone, b = stones.First(s => s != a);
            yield return LookAt(left, a.Target);
            yield return Click(true);
            yield return Wait(1.5f);
            yield return LookAt(right, b.Target);
            yield return Click(false);
            yield return Wait(1.5f);
            space = true; yield return Wait(0.06f); space = false;
            yield return Wait(4f);
            Assert.IsTrue(GameManager.Instance.KeyDiscovered, "key found");

            MagicalKey key = keys.Key;
            yield return LookAt(right, key.Target);
            yield return Click(false);
            yield return Wait(1.5f);
            Assert.AreSame(key.Target, right.Held);

            // Skip the walk through the forest, then approach the lock on foot.
            var door = Object.FindAnyObjectByType<CastleDoor>();
            Vector3 into = door.LockSocket.forward, start = door.LockSocket.position - into * 3f;
            MovePlayer(body, new Vector3(start.x, 0.3f, start.z));
            key.Target.Body.position = start + into * 0.8f;
            yield return Wait(0.5f);
            for (float t = 0; t < 15f && door.Hint != CastleDoor.LockHint.Release; t += Time.deltaTime)
            {
                Transform head = Camera.main.transform;
                Vector3 want = Quaternion.LookRotation(door.LockSocket.position - head.position).eulerAngles, now = head.eulerAngles;
                var error = new Vector2(Mathf.DeltaAngle(now.y, want.y), -Mathf.DeltaAngle(now.x, want.x));
                forward = error.magnitude < 3f;
                yield return Frame(Vector2.ClampMagnitude(error, 200f * Time.deltaTime) / 0.08f);
            }
            forward = false;
            Debug.Log($"[KeyboardTest] lock hint {door.Hint}, player {Vector3.Distance(body.transform.position, door.LockSocket.position):F2} m from the lock, key {Vector3.Distance(key.transform.position, door.LockSocket.position):F2} m");
            Assert.AreEqual(CastleDoor.LockHint.Release, door.Hint);
            yield return Wait(1f);
            Assert.AreEqual(CastleDoor.LockHint.Release, door.Hint, "still ready after standing there for a second");
            yield return Click(false);
            for (float t = 0; t < 12f && GameManager.Instance.State != GameState.Victory; t += Time.deltaTime) yield return Frame();
            Assert.AreEqual(GameState.Victory, GameManager.Instance.State);
        }
    }
}
