using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VampireTelekinesis.EditorTools
{
    /// <summary>Renders the scene from key viewpoints to Logs/Previews, to review the look without a headset.</summary>
    public static class ScenePreview
    {
        [MenuItem("Vampire/Advanced/Capture Previews")]
        public static void Capture()
        {
            if (EditorSceneManager.GetActiveScene().path != GameSceneBuilder.ScenePath) GameSceneBuilder.Open();
            Directory.CreateDirectory("Logs/Previews");
            var cam = new GameObject("PreviewCamera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 220f;
            foreach (ParticleSystem p in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) p.Simulate(4f, true, true);
            Vector3 c = ForestBuilder.Clearing;
            float z = ForestBuilder.CastleZ;
            Shot(cam, "1_start", new Vector3(0, 1.65f, 0), new Vector3(.6f, 1.7f, 4.2f));
            Shot(cam, "2_clearing", c + new Vector3(0, 1.7f, -7), c + Vector3.up * 1.5f);
            Shot(cam, "3_path", new Vector3(ForestBuilder.PathX(50), 1.7f, 50), new Vector3(ForestBuilder.PathX(62), 3f, 62));
            Shot(cam, "4_castle", new Vector3(0, 1.7f, z - 24), new Vector3(0, 8f, z));
            Shot(cam, "5_door", new Vector3(0, 1.65f, z - 2.6f), new Vector3(-.1f, 1.5f, z));
            Shot(cam, "6_hands", new Vector3(0, 1.65f, 0), new Vector3(0, 1.1f, .6f));
            Shot(cam, "7_sky", new Vector3(0, 1.7f, z - 40), new Vector3(8, 22, z));
            Shot(cam, "8_vampire", new Vector3(.3f, 1.65f, z + 6.7f), new Vector3(0, 1.35f, z + 8.4f));
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && r.bounds.size.magnitude < 6f && Vector3.Distance(r.bounds.center, new Vector3(0, .8f, .8f)) < 1.8f)
                    Debug.Log($"[Near] {r.transform.parent?.name}/{r.name} {r.GetType().Name} mat={r.sharedMaterial?.name} center={r.bounds.center} size={r.bounds.size}");
            foreach (UnityEngine.UI.Graphic g in Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None))
                if (Vector3.Distance(g.transform.position, new Vector3(0, .8f, .8f)) < 1.8f) Debug.Log($"[Near] UI {g.canvas?.name}/{g.name} at {g.transform.position}");
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[Preview] Saved to Logs/Previews");
        }

        private static void Shot(Camera cam, string name, Vector3 from, Vector3 at)
        {
            var rt = new RenderTexture(800, 500, 24) { antiAliasing = 4 };
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            File.WriteAllBytes($"Logs/Previews/{name}.png", tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }

        /// <summary>Command line: rebuild the scene, then capture it.</summary>
        public static void RebuildAndCapture() { GameSceneBuilder.RebuildScene(); Capture(); }
    }
}
