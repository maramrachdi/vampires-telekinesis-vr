using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace VampireTelekinesis.EditorTools
{
    /// <summary>Import settings, materials and helper meshes. Everything it writes can be regenerated.</summary>
    public static class AssetSetup
    {
        private const string Root = ProjectSetup.Root, Mats = Root + "Materials/", Tex = Root + "Textures/", Gen = Root + "Generated/";

        public static void Run()
        {
            Directory.CreateDirectory(Mats);
            Directory.CreateDirectory(Gen);
            Textures();
            Audio();
            Materials();
            Models();
            AssetDatabase.SaveAssets();
        }

        private static void Textures()
        {
            foreach (string path in Directory.GetFiles(Tex, "*.png").Select(p => p.Replace('\\', '/')))
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) continue;
                string n = Path.GetFileNameWithoutExtension(path);
                bool normal = n.EndsWith("_Normal"), ui = n.StartsWith("Icon_") || n == "Panel", card = n == "Foliage" || n == "VampireHair";
                t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                t.sRGBTexture = !normal && n != "Vampire_MetallicSmoothness";
                t.alphaIsTransparency = ui || card || n == "Glow" || n == "Moon";
                t.wrapMode = ui || card || n == "Glow" || n == "Moon" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                t.mipMapsPreserveCoverage = card;
                t.alphaTestReferenceValue = 0.5f;
                t.anisoLevel = 4;
                t.maxTextureSize = 2048;
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });
                t.SaveAndReimport();
            }
        }

        private static void Audio()
        {
            foreach (string path in Directory.GetFiles(Root + "Audio", "*.wav").Select(p => p.Replace('\\', '/')))
            {
                if (!(AssetImporter.GetAtPath(path) is AudioImporter a)) continue;
                string n = Path.GetFileNameWithoutExtension(path);
                bool bed = n == "ForestAmbience" || n == "Wind" || n == "Victory";
                AudioImporterSampleSettings s = a.defaultSampleSettings;
                s.loadType = bed ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                // Vorbis padding would click on the short hum loop, so that one stays ADPCM.
                s.compressionFormat = n == "TelekinesisLoop" ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                a.defaultSampleSettings = s;
                a.SaveAndReimport();
            }
        }

        public static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat") ?? throw new FileNotFoundException("Missing material " + name);
        public static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + name + ".png") ?? throw new FileNotFoundException("Missing texture " + name);

        private static Material Make(string name, string shader)
        {
            Shader s = Shader.Find(shader) ?? throw new System.InvalidOperationException($"Shader '{shader}' not found. Is URP installed and compiled?");
            var m = AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat");
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, Mats + name + ".mat"); }
            m.shader = s;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Lit(string name, Color color, float smooth, float metal = 0, string map = null, string bump = null, bool cutout = false, bool twoSided = false, Color? glow = null, string glowMap = null, string smoothMap = null)
        {
            Material m = Make(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (map != null) m.SetTexture("_BaseMap", Texture(map));
            if (bump != null) { m.SetTexture("_BumpMap", Texture(bump)); m.EnableKeyword("_NORMALMAP"); }
            if (smoothMap != null) { m.SetTexture("_MetallicGlossMap", Texture(smoothMap)); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); }
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450;
            }
            if (twoSided) { m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
            if (glow.HasValue)
            {
                m.SetColor("_EmissionColor", glow.Value);
                if (glowMap != null) m.SetTexture("_EmissionMap", Texture(glowMap));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            m.enableInstancing = true;
            return m;
        }

        private static void Materials()
        {
            Color w = Color.white;
            Lit("M_Vampire", w, 1f, 0, "Vampire_BaseColor", twoSided: true, glow: w * 2.5f, glowMap: "Vampire_Emission", smoothMap: "Vampire_MetallicSmoothness");
            Lit("M_VampireHair", w, 0.35f, 0, "VampireHair", cutout: true, twoSided: true);
            Lit("M_GuideSkin", w, 0.25f, 0, "Guide_Skin");
            Lit("M_GuideRobe", w, 0.05f, 0, "Guide_Robe", twoSided: true);
            Lit("M_GuideBeard", new Color(.5f, .49f, .47f), 0.15f);
            Lit("M_GuideEyes", w, 0.8f, glow: new Color(1.0f, 1.9f, 2.4f));
            Lit("M_GuideStaff", new Color(.13f, .085f, .055f), 0.2f);
            Lit("M_GuideCrystal", new Color(.1f, .3f, .5f), 0.9f, glow: new Color(.6f, 1.6f, 2.6f));
            Lit("M_Bark", w, 0.08f, 0, "Bark_BaseColor", "Bark_Normal");
            Lit("M_Rock", w, 0.12f, 0, "Rock_BaseColor", "Rock_Normal");
            Lit("M_Foliage", w, 0.05f, 0, "Foliage", cutout: true, twoSided: true);
            Lit("M_CastleStone", w, 0.1f, 0, "CastleStone_BaseColor", "CastleStone_Normal");
            Lit("M_Wood", w, 0.2f, 0, "Wood_BaseColor", "Wood_Normal");
            Lit("M_Iron", new Color(.055f, .055f, .065f), 0.5f, 0.85f);
            Lit("M_KeyGold", new Color(.95f, .58f, .16f), 0.75f, 0.8f, glow: new Color(.55f, .28f, .05f));
            Lit("M_KeyGem", new Color(.8f, .02f, .04f), 0.95f, glow: new Color(3f, .1f, .15f));
            Lit("M_MagicStone", w, 0.25f, 0, "Rock_BaseColor", "Rock_Normal");
            Lit("M_Rune", new Color(.05f, .2f, .3f), 0.8f, glow: new Color(.4f, 1.7f, 2.5f));
            Lit("M_WindowGlow", new Color(.3f, .08f, .02f), 0.5f, glow: new Color(2f, .75f, .2f));
            Lit("M_Fur", new Color(.045f, .045f, .055f), 0.05f, twoSided: true);
            Lit("M_AnimalEyes", w, 0.8f, glow: new Color(2.4f, 1.8f, .4f));
            Lit("M_Ground", w, 0.05f, 0, "Ground_BaseColor", "Ground_Normal");
            Lit("M_Path", w, 0.08f, 0, "Path_BaseColor", "Ground_Normal");

            Make("M_Sky", "Vampire/Sky").SetTexture("_MoonTex", Texture("Moon"));
            Make("M_Outline", "Vampire/Outline").SetColor("_Color", new Color(2f, .22f, .18f));
            Make("M_KeyOutline", "Vampire/Outline").SetColor("_Color", new Color(2f, 1.3f, .35f));
            AssetDatabase.LoadAssetAtPath<Material>(Mats + "M_KeyOutline.mat").SetFloat("_Width", 0.006f);
            Make("M_Vignette", "Vampire/Vignette");
            Make("M_Ray", "Vampire/Additive");
            Make("M_Glow", "Vampire/Additive").SetTexture("_MainTex", Texture("Glow"));
            Material mist = Make("M_Mist", "Vampire/Mist");
            mist.SetTexture("_MainTex", Texture("Glow"));
            mist.SetColor("_Color", new Color(.42f, .44f, .49f, .30f));
        }

        private static void Models()
        {
            foreach (string path in Directory.GetFiles(Root + "Models", "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
            {
                var m = (ModelImporter)AssetImporter.GetAtPath(path);
                string n = Path.GetFileNameWithoutExtension(path);
                m.importCameras = m.importLights = false;
                m.isReadable = n == "MagicStones" || n == "Forest" || n == "CastleKey";     // combined / re-processed by the scene builder
                m.importNormals = ModelImporterNormals.Import;
                m.importBlendShapes = n == "VampireHands";
                m.importBlendShapeNormals = ModelImporterNormals.Calculate;
                m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                m.animationType = n == "Vampire" ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
                m.importAnimation = n == "Vampire";
                foreach (Material mat in AssetDatabase.FindAssets("t:Material", new[] { Mats.TrimEnd('/') }).Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))))
                    m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), mat.name), mat);
                m.SaveAndReimport();
                if (n != "Vampire") continue;
                ModelImporterClipAnimation[] clips = m.defaultClipAnimations;
                foreach (ModelImporterClipAnimation c in clips)
                {
                    c.name = c.name.Contains("Cast") ? "Cast" : "Idle";
                    c.loopTime = c.name == "Idle";
                }
                m.clipAnimations = clips;
                m.SaveAndReimport();
            }
        }

        public static AnimatorController VampireAnimator()
        {
            const string path = Gen + "Vampire.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Cast", AnimatorControllerParameterType.Trigger);
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(Root + "Models/Characters/Vampire.fbx").OfType<AnimationClip>().Where(x => !x.name.StartsWith("__")).ToArray();
            AnimatorState idle = c.layers[0].stateMachine.AddState("Idle"), cast = c.layers[0].stateMachine.AddState("Cast");
            idle.motion = clips.FirstOrDefault(x => x.name == "Idle");
            cast.motion = clips.FirstOrDefault(x => x.name == "Cast");
            if (idle.motion == null || cast.motion == null) Debug.LogError("[Assets] Vampire.fbx is missing its Idle or Cast clip.");
            c.layers[0].stateMachine.defaultState = idle;
            AnimatorStateTransition go = idle.AddTransition(cast);
            go.AddCondition(AnimatorConditionMode.If, 0, "Cast");
            go.hasExitTime = false;
            go.duration = 0.3f;
            AnimatorStateTransition back = cast.AddTransition(idle);
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.duration = 0.4f;
            return c;
        }

        /// <summary>Saves (or replaces) a generated mesh.</summary>
        public static Mesh SaveMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            string path = Gen + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Same shape with shared, averaged normals: an inverted hull without cracks at hard edges.</summary>
        public static Mesh OutlineMesh(Mesh source, string name)
        {
            Vector3[] v = source.vertices;
            var index = new Dictionary<Vector3Int, int>();
            var verts = new List<Vector3>();
            var map = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(v[i] * 20000f);
                if (!index.TryGetValue(key, out int id)) { id = verts.Count; index[key] = id; verts.Add(v[i]); }
                map[i] = id;
            }
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(source.triangles.Select(t => map[t]).ToArray(), 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMesh(mesh, name);
        }
    }
}
