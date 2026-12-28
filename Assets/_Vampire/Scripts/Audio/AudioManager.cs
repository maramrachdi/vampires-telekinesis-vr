using System;
using UnityEngine;

namespace VampireTelekinesis
{
    public enum SoundId
    {
        ForestAmbience, Wind, Owl, Wolf, Raven,
        TelekinesisLoop, StoneAttract, StoneCollision, StoneBreak,
        KeyDiscovered, KeyInserted, DoorOpen, DialogueBlip, Victory
    }

    /// <summary>One place for every sound: two looping beds, random animal calls, and pooled 3D one-shots.</summary>
    [DefaultExecutionOrder(-95)]
    public class AudioManager : MonoBehaviour
    {
        [Serializable] public struct Entry { public SoundId id; public AudioClip clip; [Range(0, 1)] public float volume; }

        [SerializeField] private Entry[] sounds = Array.Empty<Entry>();
        [SerializeField] private Vector2 animalInterval = new Vector2(14f, 32f);
        [SerializeField] private int poolSize = 10;

        private static AudioManager instance;
        private AudioSource[] pool;
        private int next;
        private float nextAnimal;

        public void Configure(Entry[] entries) => sounds = entries;

        private void Awake()
        {
            instance = this;
            pool = new AudioSource[poolSize];
            for (int i = 0; i < poolSize; i++) pool[i] = NewSource("OneShot" + i, 1f);
            Loop(SoundId.ForestAmbience);
            Loop(SoundId.Wind);
            nextAnimal = Time.time + 8f;
        }

        private void OnDestroy() { if (instance == this) instance = null; }

        private AudioSource NewSource(string label, float spatial)
        {
            var source = new GameObject(label).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.spatialBlend = spatial;
            source.minDistance = 1.5f;
            source.maxDistance = 70f;
            source.dopplerLevel = 0f;
            return source;
        }

        private void Loop(SoundId id)
        {
            if (!Find(id, out Entry e)) return;
            AudioSource s = NewSource(id + "Loop", 0f);
            s.clip = e.clip;
            s.volume = e.volume;
            s.loop = true;
            s.Play();
        }

        private bool Find(SoundId id, out Entry entry)
        {
            foreach (Entry e in sounds)
                if (e.id == id && e.clip != null) { entry = e; return true; }
            entry = default;
            Debug.LogWarning($"[Audio] No clip assigned for {id}.");
            return false;
        }

        public static AudioClip Clip(SoundId id) => instance != null && instance.Find(id, out Entry e) ? e.clip : null;

        public static void Play(SoundId id, Vector3 position, float volumeScale = 1f)
        {
            if (instance == null || !instance.Find(id, out Entry e)) return;
            AudioSource s = instance.pool[instance.next];
            instance.next = (instance.next + 1) % instance.pool.Length;
            s.Stop();
            s.transform.position = position;
            s.clip = e.clip;
            s.volume = e.volume * volumeScale;
            s.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            s.Play();
        }

        private void Update()
        {
            if (Time.time < nextAnimal || Camera.main == null) return;
            nextAnimal = Time.time + UnityEngine.Random.Range(animalInterval.x, animalInterval.y);
            var id = (SoundId)UnityEngine.Random.Range((int)SoundId.Owl, (int)SoundId.Raven + 1);
            Vector2 d = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(14f, 32f);
            Play(id, Camera.main.transform.position + new Vector3(d.x, 5f, d.y));
        }
    }
}
