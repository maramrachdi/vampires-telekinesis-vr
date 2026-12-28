using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace VampireTelekinesis.Tests
{
    /// <summary>
    /// Plays the real scene from start to finish with scripted hands (no headset): dialogue, both hands attracting,
    /// ownership, weak hit, strong hit, key reveal, wrong release at the door, correct release, victory.
    /// Run: Window > General > Test Runner > PlayMode.
    /// </summary>
    public class FullPlaythroughTest
    {
        private TelekinesisController left, right;

        private static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime) { if (done()) yield break; yield return null; }
            Assert.Fail("Timed out: " + what);
        }

        private static void Aim(TelekinesisController hand, Vector3 from, Vector3 at) => hand.Aim.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));

        private IEnumerator Grab(TelekinesisController hand, TelekinesisTarget target, Vector3 from)
        {
            hand.OverrideTrigger(0f);
            for (int i = 0; i < 3; i++) { Aim(hand, from, target.Body.worldCenterOfMass); yield return null; }
            Assert.AreSame(target, hand.Aimed, $"{hand.Hand} hand should be aiming at {target.name}");
            hand.OverrideTrigger(1f);
            yield return null;
            yield return null;
            Assert.AreSame(target, hand.Held);
            yield return Until(() => hand.HeldAtHand, 6f, target.name + " reaching the hand");
        }

        /// <summary>Saves what a player standing there would see (Logs/Playthrough), so the run can be reviewed by eye.</summary>
        private static void Shot(string name, Vector3 eye, Vector3 at)
        {
            System.IO.Directory.CreateDirectory("Logs/Playthrough");
            var cam = new GameObject("Shot").AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 220f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
            var rt = new RenderTexture(800, 500, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(800, 500, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 800, 500), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/Playthrough/{name}.png", tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.Destroy(tex); Object.Destroy(rt); Object.Destroy(cam.gameObject);
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator Game_can_be_completed()
        {
            yield return SceneManager.LoadSceneAsync("VampireForest");
            yield return null;
            var hands = Object.FindObjectsByType<TelekinesisController>(FindObjectsSortMode.None);
            left = hands.Single(h => h.Hand == Hand.Left);
            right = hands.Single(h => h.Hand == Hand.Right);
            foreach (var s in Object.FindObjectsByType<DesktopSimulator>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var d in Object.FindObjectsByType<TrackedPoseDriver>(FindObjectsSortMode.None)) d.enabled = false;
            left.OverrideTrigger(0f);
            right.OverrideTrigger(0f);
            GameManager game = GameManager.Instance;
            Application.runInBackground = true;             // keep playing when the Editor window is not focused

            Assert.AreEqual(GameState.Introduction, game.State);
            Assert.IsFalse(game.TryAdvance(GameState.CastleUnlocking), "the castle must be locked before the key is found");
            yield return new WaitForSeconds(3f);
            Shot("1_dialogue", new Vector3(0, 1.65f, 0), new Vector3(.7f, 1.8f, 4.2f));
            yield return Until(() => game.State == GameState.Exploration, 60f, "dialogue to finish");
            Shot("2_hands", new Vector3(0, 1.65f, 0), new Vector3(0, 1.1f, .6f));

            var spectator = Camera.main.gameObject.AddComponent<Spectator>();
            spectator.Follow(left, right);

            var keyManager = Object.FindAnyObjectByType<HiddenKeyManager>();
            StoneCollisionManager stones = StoneCollisionManager.Instance;
            Assert.AreEqual(0, stones.Stones.Count % 2, "stones break in pairs");
            FloatingStone a = keyManager.KeyStone, b = stones.Stones.First(s => s != a);
            Vector3 centre = (a.transform.position + b.transform.position) * 0.5f;
            Vector3 l0 = centre + new Vector3(-0.5f, 0.1f, 0), r0 = centre + new Vector3(0.5f, 0.1f, 0);

            // Exclusive ownership: the second hand can never take a stone that is already held.
            yield return Grab(left, a.Target, l0);
            for (int i = 0; i < 3; i++) { Aim(right, r0, a.Target.Body.worldCenterOfMass); yield return null; }
            Assert.AreNotSame(a.Target, right.Aimed);
            yield return Grab(right, b.Target, r0);
            Assert.AreSame(a.Target, left.Held);
            Shot("3_two_stones", centre + new Vector3(0, .35f, -2f), centre);

            // Slow contact must not break, a fast one must.
            Quaternion ahead = Quaternion.identity;
            IEnumerator Clap(float speed)
            {
                left.Aim.SetPositionAndRotation(centre + Vector3.left * 0.6f, ahead);
                right.Aim.SetPositionAndRotation(centre + Vector3.right * 0.6f, ahead);
                yield return new WaitForSeconds(1.2f);
                for (float x = 0.6f; x > 0.02f && !a.IsBroken; x -= speed * Time.deltaTime)
                {
                    left.Aim.position = centre + Vector3.left * x;
                    right.Aim.position = centre + Vector3.right * x;
                    yield return null;
                }
                yield return new WaitForSeconds(0.3f);
            }
            yield return Clap(0.12f);
            Assert.IsFalse(a.IsBroken, "a gentle touch must not break the stones");
            yield return Clap(1.6f);
            Assert.IsTrue(a.IsBroken && b.IsBroken, "a strong hit must break both stones");
            Assert.IsTrue(game.KeyDiscovered);
            Shot("4_smash", centre + new Vector3(0, .35f, -2f), centre);
            left.OverrideTrigger(0f);
            right.OverrideTrigger(0f);

            MagicalKey key = keyManager.Key;
            yield return Until(() => key.Target.Grabbable, 5f, "key reveal");
            yield return new WaitForSeconds(1f);
            Shot("5_key", key.transform.position + new Vector3(0, .25f, -1.1f), key.transform.position);
            yield return Grab(right, key.Target, key.transform.position + new Vector3(0, 0, -1.5f));
            Assert.AreEqual(GameState.KeyTransportation, game.State);

            // Letting go on the way must keep the key alive and reachable.
            right.OverrideTrigger(0f);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(key.isActiveAndEnabled && key.Target.Grabbable);
            yield return Grab(right, key.Target, key.transform.position + new Vector3(0, 0, -1.5f));

            // Carry it to the castle high above the trees.
            var door = Object.FindAnyObjectByType<CastleDoor>();
            Vector3 intoDoor = door.LockSocket.forward;
            float reach = right.Settings.holdingDistance + 0.182f;
            Vector3 far = door.LockSocket.position - intoDoor * (reach + 1.2f), near = door.LockSocket.position - intoDoor * (reach + 0.08f);
            Vector3 high = right.Aim.position + Vector3.up * 14f, highEnd = far + Vector3.up * 14f;
            foreach (Vector3 goal in new[] { high, highEnd, far })
                while ((right.Aim.position - goal).sqrMagnitude > 0.0004f)
                {
                    right.Aim.SetPositionAndRotation(Vector3.MoveTowards(right.Aim.position, goal, 6f * Time.deltaTime), Quaternion.LookRotation(intoDoor));
                    yield return null;
                }
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(GameState.CastleUnlocking, game.State);
            Assert.AreEqual(CastleDoor.LockHint.BringCloser, door.Hint);

            right.OverrideTrigger(0f);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(key.IsInserted, "releasing away from the lock must not open the door");

            yield return Grab(right, key.Target, key.transform.position - intoDoor * 1f);
            right.Aim.SetPositionAndRotation(near, Quaternion.LookRotation(intoDoor));
            yield return Until(() => door.Hint == CastleDoor.LockHint.Release, 5f, "key aligned with the lock");
            Shot("6_lock", near + new Vector3(.45f, .35f, 0) - intoDoor * .5f, door.LockSocket.position);
            right.OverrideTrigger(0f);
            yield return Until(() => game.State == GameState.Victory, 15f, "door to open");
            Assert.IsTrue(key.IsInserted && door.IsOpen);
            Vector3 front = door.LockSocket.position - intoDoor * 5f; front.y = 1.7f;
            spectator.GoTo(front, door.LockSocket.position + Vector3.up * 1.2f);
            yield return new WaitForSeconds(4f);
            Shot("7_victory", front, door.LockSocket.position + Vector3.up * 1.2f);
            Shot("8_vampire", door.LockSocket.position + intoDoor * 5.6f + Vector3.up * .3f, door.LockSocket.position + intoDoor * 8.4f + Vector3.up * .1f);
            spectator.GoTo(door.LockSocket.position + intoDoor * 5.2f + Vector3.up * .4f, door.LockSocket.position + intoDoor * 8.4f + Vector3.up * .1f);
            yield return new WaitForSeconds(6f);
        }
    }
}
