using UnityEngine;

namespace VampireTelekinesis
{
    /// <summary>The vampire waiting inside the castle; raises his arms when the gate opens.</summary>
    [RequireComponent(typeof(Animator))]
    public class VampireMascot : MonoBehaviour
    {
        private static readonly int Cast = Animator.StringToHash("Cast");
        private Animator animator;

        private void Start()
        {
            animator = GetComponent<Animator>();
            GameManager.Instance.StateChanged += OnState;
        }

        private void OnDestroy() { if (GameManager.Instance != null) GameManager.Instance.StateChanged -= OnState; }
        private void OnState(GameState from, GameState to) { if (to == GameState.Victory) animator.SetTrigger(Cast); }
    }
}
