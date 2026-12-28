using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VampireTelekinesis.EditorTools
{
    /// <summary>Procedural terrain, path and vegetation. Deterministic: the same seed always gives the same forest.</summary>
    public static class ForestBuilder
    {
        public const float ClearingZ = 27f, CastleZ = 96f;
        private const float MinX = -62, MaxX = 62, MinZ = -34, MaxZ = 136, Step = 2f;

        public static float PathX(float z)
        {
            float fade = Mathf.SmoothStep(0, 1, z / 14f) * (1f - Mathf.SmoothStep(0, 1, (z - 62f) / 20f));
            return fade * (5.5f * Mathf.Sin(z * 0.075f) + 2f * Mathf.Sin(z * 0.17f + 1f));
        }
        public static Vector3 Clearing => new Vector3(PathX(ClearingZ), 0, ClearingZ);

        private static float PathDistance(float x, float z)
        {
            float best = float.MaxValue;
            for (float dz = -6f; dz <= 6f; dz += 1.5f)
            {
                float pz = Mathf.Clamp(z + dz, -3f, CastleZ);
                best = Mathf.Min(best, Vector2.Distance(new Vector2(x, z), new Vector2(PathX(pz), pz)));
            }
            return best;
        }

        private static float OpenDistance(float x, float z)       // metres to the nearest area that must stay flat and clear
        {
            float clearing = Vector2.Distance(new Vector2(x, z), new Vector2(Clearing.x, Clearing.z)) - 7.5f;
            float castle = Mathf.Max(Mathf.Abs(x) - 24f, CastleZ - 7f - z);
            return Mathf.Min(PathDistance(x, z) - 1.6f, clearing, castle);
        }

        public static float Height(float x, float z)
        {
            float n = Mathf.PerlinNoise(x * 0.045f + 40, z * 0.045f + 40) * 3.4f + Mathf.PerlinNoise(x * 0.16f + 9, z * 0.16f + 9) * 0.7f - 0.9f;
            float rim = Mathf.SmoothStep(0, 1, (Mathf.Abs(x) - 34f) / 24f) * 7f;
            return (n + rim) * Mathf.SmoothStep(0, 1, (OpenDistance(x, z) - 2.5f) / 9f);
        }

        public static void Build(Transform parent)
        {
            Ground(parent);
            Path(parent);
            Random.State saved = Random.state;
            Random.InitState(2812);
            Trees(parent);
            Rocks(parent);
            Grass(parent);
            Random.state = saved;
        }

        private static GameObject MeshObject(string name, Mesh mesh, string material, Transform parent, bool collide)
        {
            var go = new GameObject(name) { isStatic = true };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = AssetSetup.Mat(material);
            if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        private static void Ground(Transform parent)
        {
            int nx = Mathf.RoundToInt((MaxX - MinX) / Step) + 1, nz = Mathf.RoundToInt((MaxZ - MinZ) / Step) + 1;
            var v = new Vector3[nx * nz];
            var uv = new Vector2[nx * nz];
            var tri = new List<int>();
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = MinX + i * Step, z = MinZ + j * Step;
                    int k = j * nx + i;
                    v[k] = new Vector3(x, Height(x, z), z);
                    uv[k] = new Vector2(x, z) / 3.2f;
                    if (i < nx - 1 && j < nz - 1) tri.AddRange(new[] { k, k + nx, k + 1, k + 1, k + nx, k + nx + 1 });
                }
            var mesh = new Mesh { vertices = v, uv = uv, triangles = tri.ToArray() };
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            MeshObject("Ground", AssetSetup.SaveMesh(mesh, "Ground"), "M_Ground", parent, true);
        }

        private static void Path(Transform parent)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            const int across = 5;
            int rows = 0;
            for (float z = -3f; z <= CastleZ - 1.5f; z += 1f, rows++)
            {
                var dir = new Vector3(PathX(z + 0.5f) - PathX(z - 0.5f), 0, 1f).normalized;
                var side = new Vector3(dir.z, 0, -dir.x);
                float half = 1.25f + 0.35f * Mathf.PerlinNoise(z * 0.4f, 3f);
                for (int i = 0; i < across; i++)
                {
                    float t = i / (across - 1f) * 2f - 1f;
                    // Edges dip under the ground so the border blends without a visible step.
                    v.Add(new Vector3(PathX(z), 0.035f - 0.06f * Mathf.Pow(Mathf.Abs(t), 4f), z) + side * (t * half));
                    uv.Add(new Vector2(t * half, z) / 2.2f);
                }
            }
            for (int r = 0; r < rows - 1; r++)
                for (int i = 0; i < across - 1; i++) { int k = r * across + i; tri.AddRange(new[] { k, k + across, k + 1, k + 1, k + across, k + across + 1 }); }
            var mesh = new Mesh { vertices = v.ToArray(), uv = uv.ToArray(), triangles = tri.ToArray() };
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            MeshObject("Path", AssetSetup.SaveMesh(mesh, "Path"), "M_Path", parent, false);
        }

        private static void Trees(Transform parent)
        {
            var root = new GameObject("Trees").transform;
            root.SetParent(parent, false);
            GameObject model = GameSceneBuilder.Model("Environment/Forest");
            string[] kinds = { "TreeDead1", "TreePine1", "TreeDead2", "TreePine2", "TreeDead3", "TreePine1", "TreePine2" };
            var placed = new List<Vector2>();
            for (int attempt = 0; attempt < 9000 && placed.Count < 430; attempt++)
            {
                var p = new Vector2(Random.Range(MinX + 3, MaxX - 3), Random.Range(MinZ + 3, MaxZ - 3));
                float open = OpenDistance(p.x, p.y);
                if (open < 2.0f || (p.y > CastleZ + 8 && Mathf.Abs(p.x) < 28)) continue;
                float spacing = open < 9f ? 2.7f : 4.2f;           // denser next to the path, where the player sees it
                if (placed.Any(q => (q - p).sqrMagnitude < spacing * spacing)) continue;
                placed.Add(p);

                string kind = kinds[Random.Range(0, kinds.Length)];
                var tree = new GameObject(kind) { isStatic = true };
                tree.transform.SetParent(root, false);
                tree.transform.position = new Vector3(p.x, Height(p.x, p.y) - 0.05f, p.y);
                tree.transform.rotation = Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(0f, 360f), Random.Range(-3f, 3f));
                tree.transform.localScale = Vector3.one * Random.Range(0.8f, 1.25f);
                var lods = new LOD[2];
                for (int l = 0; l < 2; l++)
                {
                    GameObject part = GameSceneBuilder.Part(model, $"{kind}_LOD{l}", tree.transform);
                    part.isStatic = true;
                    lods[l] = new LOD(l == 0 ? 0.42f : 0.05f, new[] { part.GetComponent<Renderer>() });
                }
                var group = tree.AddComponent<LODGroup>();
                group.SetLODs(lods);
                group.RecalculateBounds();
                if (open < 12f)
                {
                    var trunk = tree.AddComponent<CapsuleCollider>();
                    trunk.radius = 0.32f; trunk.height = 5f; trunk.center = new Vector3(0, 2.2f, 0);
                }
            }
            Debug.Log($"[Forest] {placed.Count} trees");
        }

        private static void Rocks(Transform parent)
        {
            var root = new GameObject("Rocks").transform;
            root.SetParent(parent, false);
            GameObject model = GameSceneBuilder.Model("Environment/Forest");
            for (int i = 0, n = 0; i < 1200 && n < 70; i++)
            {
                float z = Random.Range(-8f, CastleZ - 6f), x = PathX(z) + Random.Range(-15f, 15f);
                if (OpenDistance(x, z) < 0.9f) continue;
                n++;
                GameObject rock = GameSceneBuilder.Part(model, "Rock" + Random.Range(1, 4), root);
                rock.isStatic = true;
                rock.transform.position = new Vector3(x, Height(x, z) + 0.05f, z);
                rock.transform.rotation = Quaternion.Euler(Random.Range(-15, 15), Random.Range(0, 360), Random.Range(-15, 15));
                rock.transform.localScale = Vector3.one * Random.Range(0.25f, 1.1f);
                var c = rock.AddComponent<MeshCollider>();
                c.sharedMesh = rock.GetComponent<MeshFilter>().sharedMesh;
                c.convex = true;
            }
        }

        private static void Grass(Transform parent)
        {
            var root = new GameObject("Grass").transform;
            root.SetParent(parent, false);
            GameObject model = GameSceneBuilder.Model("Environment/Forest");
            Mesh[] tufts = { GameSceneBuilder.FindMesh(model, "Grass1"), GameSceneBuilder.FindMesh(model, "Grass2") };
            var chunks = new Dictionary<int, List<CombineInstance>>();
            for (int i = 0; i < 2600; i++)
            {
                float z = Random.Range(-10f, CastleZ - 4f), x = PathX(z) + Random.Range(-9f, 9f);
                if (OpenDistance(x, z) < 0.15f && Random.value > 0.12f || PathDistance(x, z) < 1.5f) continue;
                int chunk = Mathf.FloorToInt(z / 10f);
                if (!chunks.TryGetValue(chunk, out var list)) chunks[chunk] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = tufts[Random.Range(0, 2)], transform = Matrix4x4.TRS(new Vector3(x, Height(x, z) - 0.03f, z), Quaternion.Euler(0, Random.Range(0, 360), 0), Vector3.one * Random.Range(0.6f, 1.4f)) });
            }
            foreach (var pair in chunks)
            {
                var mesh = new Mesh();
                mesh.CombineMeshes(pair.Value.ToArray(), true, true);
                // Normals up: grass takes the light of the ground instead of flickering dark/bright cards.
                mesh.normals = Enumerable.Repeat(Vector3.up, mesh.vertexCount).ToArray();
                GameObject go = MeshObject("Grass" + pair.Key, AssetSetup.SaveMesh(mesh, "Grass_" + (pair.Key + 10)), "M_Foliage", root, false);
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
