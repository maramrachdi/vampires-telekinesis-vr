using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace VampireTelekinesis
{
    /// <summary>Introduction speech in a bubble above the guide's head. Squeezing a trigger skips ahead.</summary>
    public class NPCDialogue : MonoBehaviour
    {
        [SerializeField, TextArea(2, 4)] private string[] lines =
        {
            "Welcome, vampire.",
            "An ancient key is hidden inside one of these magical stones.",
            "Use your telekinetic powers to attract two stones and make them collide.",
            "Find the key and use it to open the castle."
        };
        [SerializeField] private CanvasGroup bubble;
        [SerializeField] private Text text;
        [SerializeField] private float startDelay = 1.5f;
        [SerializeField] private float lettersPerSecond = 32f;
        [SerializeField] private float holdSeconds = 3.2f;
        [SerializeField] private TelekinesisController[] hands = new TelekinesisController[0];

        private bool skip;
        public bool Finished { get; private set; }

        public void Configure(CanvasGroup bubbleGroup, Text label, TelekinesisController[] controllers) { bubble = bubbleGroup; text = label; hands = controllers; }

        private void OnEnable() { foreach (var h in hands) h.TriggerPressed += OnTrigger; }
        private void OnDisable() { foreach (var h in hands) h.TriggerPressed -= OnTrigger; }
        private void OnTrigger(TelekinesisController hand) => skip = true;

        private IEnumerator Start()
        {
            bubble.alpha = 0f;
            text.text = "";
            yield return new WaitForSeconds(startDelay);
            yield return Fade(1f);
            foreach (string line in lines)
            {
                skip = false;
                float shown = 0f;
                int blips = 0;
                while (shown < line.Length && !skip)
                {
                    shown += Time.deltaTime * lettersPerSecond;
                    int n = Mathf.Min((int)shown, line.Length);
                    text.text = line.Substring(0, n);
                    if (n / 4 > blips) { blips = n / 4; AudioManager.Play(SoundId.DialogueBlip, bubble.transform.position, 0.6f); }
                    yield return null;
                }
                text.text = line;
                skip = false;
                for (float t = 0; t < holdSeconds && !skip; t += Time.deltaTime) yield return null;
            }
            yield return Fade(0f);
            bubble.gameObject.SetActive(false);
            Finished = true;
            GameManager.Instance.TryAdvance(GameState.Exploration);
        }

        private IEnumerator Fade(float target)
        {
            while (!Mathf.Approximately(bubble.alpha, target))
            {
                bubble.alpha = Mathf.MoveTowards(bubble.alpha, target, Time.deltaTime * 2.5f);
                yield return null;
            }
        }
    }
}
