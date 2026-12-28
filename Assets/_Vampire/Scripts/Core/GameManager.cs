using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VampireTelekinesis
{
    /// <summary>
    /// Owns the game state. Gameplay systems report what happened; this class decides whether the story advances.
    /// States can be skipped forward (a fast player may break stones before the tutorial ends) but the key
    /// states are gated, so the castle can never be opened before the key was discovered.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private bool verboseLogging = true;

        public GameState State { get; private set; } = GameState.Introduction;
        public bool KeyDiscovered { get; private set; }

        /// <summary>(previous, current)</summary>
        public event Action<GameState, GameState> StateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[GameManager] Duplicate instance removed.", this);
                Destroy(gameObject);
                return;
            }
            Instance = this;
            ApplyLayerRules();
        }

        /// <summary>The player and small debris never push the magical objects around.</summary>
        private static void ApplyLayerRules()
        {
            int magic = LayerMask.NameToLayer("Telekinetic"), debris = LayerMask.NameToLayer("Debris"), player = LayerMask.NameToLayer("Player");
            if (magic < 0 || debris < 0 || player < 0)
            {
                Debug.LogError("[GameManager] Layers are missing. Run Vampire > Advanced > Configure Project Only.");
                return;
            }
            Physics.IgnoreLayerCollision(player, magic, true);
            Physics.IgnoreLayerCollision(player, debris, true);
            Physics.IgnoreLayerCollision(debris, debris, true);
            Physics.IgnoreLayerCollision(debris, magic, true);
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Start() => StateChanged?.Invoke(State, State);

        /// <summary>Moves forward to <paramref name="next"/>. Returns false if the move is backwards or not allowed yet.</summary>
        public bool TryAdvance(GameState next)
        {
            if (next <= State) return false;
            if (next >= GameState.KeyTransportation && !KeyDiscovered)
            {
                Debug.LogWarning($"[GameManager] Refused {State} -> {next}: the key has not been discovered.");
                return false;
            }
            if (next == GameState.Victory && State != GameState.CastleUnlocking)
            {
                Debug.LogWarning($"[GameManager] Refused {State} -> Victory: the castle is not being unlocked.");
                return false;
            }
            GameState previous = State;
            State = next;
            if (verboseLogging) Debug.Log($"[GameManager] {previous} -> {next}");
            StateChanged?.Invoke(previous, next);
            return true;
        }

        public void ReportKeyDiscovered()
        {
            if (KeyDiscovered) return;
            KeyDiscovered = true;
            TryAdvance(GameState.KeyDiscovery);
        }

        public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
