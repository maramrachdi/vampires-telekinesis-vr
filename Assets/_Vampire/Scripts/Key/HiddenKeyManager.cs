using System.Collections.Generic;
using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>Hides the key inside one stone and reveals it when that stone breaks.</summary>
    public class HiddenKeyManager : MonoBehaviour
    {
        [SerializeField] private MagicalKey key;
        [Tooltip("Pick a random stone each game. Otherwise use the stone below.")]
        [SerializeField] private bool randomStone = true;
        [SerializeField] private FloatingStone fixedStone;

        public FloatingStone KeyStone { get; private set; }
        public MagicalKey Key => key;

        public void Configure(MagicalKey magicalKey, FloatingStone stone, bool random)
        {
            key = magicalKey; fixedStone = stone; randomStone = random;
        }

        private void Start()
        {
            var manager = StoneCollisionManager.Instance;
            var stones = new List<FloatingStone>(FindObjectsByType<FloatingStone>(FindObjectsSortMode.InstanceID));
            if (manager == null || key == null || stones.Count < 2)
            {
                Debug.LogError("[Key] Needs a StoneCollisionManager, a key and at least two stones.", this);
                return;
            }
            if (stones.Count % 2 != 0) Debug.LogWarning("[Key] Odd number of stones: they break in pairs, so one will be left over.");

            KeyStone = randomStone || fixedStone == null ? stones[Random.Range(0, stones.Count)] : fixedStone;
            KeyStone.ContainsKey = true;
            manager.StoneBroken += OnStoneBroken;
            Debug.Log($"[Key] Hidden in {KeyStone.name}");
        }

        private void OnDestroy()
        {
            if (StoneCollisionManager.Instance != null) StoneCollisionManager.Instance.StoneBroken -= OnStoneBroken;
        }

        private void OnStoneBroken(FloatingStone stone, Vector3 point)
        {
            GameManager.Instance.TryAdvance(GameState.StoneDestruction);
            // Dead-end guard: a single remaining stone can never be broken, so never leave the key in it.
            bool stranded = !stone.ContainsKey && !key.IsRevealed && !KeyStone.IsBroken && StoneCollisionManager.Instance.Stones.Count < 2;
            if (!stone.ContainsKey && !stranded) return;
            key.Reveal(stone.transform.position);
            GameManager.Instance.ReportKeyDiscovered();
        }
    }
}
