using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace VampireTelekinesis.EditorTools
{
    /// <summary>Menu "Vampire": configures the project and assembles the complete, playable scene from the assets on disk.</summary>
    public static class GameSceneBuilder
    {
        private const string Root = ProjectSetup.Root;
        public const string ScenePath = Root + "Scenes/VampireForest.unity";

        [MenuItem("Vampire/1. Build Complete Game Scene", priority = 0)]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                Progress("Project settings", 0.05f); ProjectSetup.Run();
                Progress("Importing assets", 0.2f); AssetSetup.Run();
                Progress("Building scene", 0.6f); BuildScene();
                Debug.Log("[Builder] Done. Press Play, or use Vampire > 3 to build for Quest.");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Vampire/Advanced/Rebuild Scene Only (assets already imported)")]
        public static void RebuildScene() => BuildScene();

        private static void Progress(string what, float t) { if (!Application.isBatchMode) EditorUtility.DisplayProgressBar("The Vampire's Telekinesis", what, t); }

        [MenuItem("Vampire/2. Open Game Scene", priority = 1)]
        public static void Open() => EditorSceneManager.OpenScene(ScenePath);

        [MenuItem("Vampire/3. Build Quest APK", priority = 2)]
        public static void BuildQuest()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("[Builder] Install 'Android Build Support' (with SDK/NDK and OpenJDK) for this editor in Unity Hub first.");
                return;
            }
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/VampiresTelekinesis.apk", target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None });
            Debug.Log($"[Builder] Quest build: {report.summary.result}, {report.summary.totalErrors} errors.");
        }

        // ------------------------------------------------------------------ asset access
        public static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}Models/{name}.fbx") ?? throw new FileNotFoundException("Missing model " + name);

        private static Transform Find(GameObject model, string name)
        {
            Transform t = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name && x.GetComponent<MeshFilter>() != null);   // the FBX root can share the name
            if (t == null && model.GetComponentsInChildren<MeshFilter>(true).Length == 1) t = model.GetComponentInChildren<MeshFilter>(true).transform;   // single-object FBX collapses into its root
            return t != null ? t : throw new System.InvalidOperationException($"'{name}' not found in {model.name}.fbx");
        }

        public static Mesh FindMesh(GameObject model, string name) => Find(model, name).GetComponent<MeshFilter>().sharedMesh;

        /// <summary>Copies one named object of an FBX into the scene, keeping its authored offset.</summary>
        public static GameObject Part(GameObject model, string name, Transform parent)
        {
            Transform source = Find(model, name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = source == model.transform ? Vector3.zero : source.localPosition;
            go.transform.localRotation = source.localRotation;
            go.transform.localScale = source.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            return go;
        }

        private static GameObject Child(string name, Transform parent, Vector3 local = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            return go;
        }

        private static void SetLayer(GameObject go, int layer) { foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }

        // ------------------------------------------------------------------ scene
        private static TelekinesisSettings settings;

        private static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            settings = AssetDatabase.LoadAssetAtPath<TelekinesisSettings>(Root + "Settings/TelekinesisSettings.asset");
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<TelekinesisSettings>();
                AssetDatabase.CreateAsset(settings, Root + "Settings/TelekinesisSettings.asset");
            }

            Transform world = new GameObject("World").transform, systems = new GameObject("Systems").transform;
            Lighting(world);
            ForestBuilder.Build(world);
            Walls(world);
            Mist(world);
            Animals(world);

            systems.gameObject.AddComponent<GameManager>();
            Audio(systems);
            Child("StoneCollisionManager", systems).AddComponent<StoneCollisionManager>().Configure(settings);

            Rig rig = Player();
            MagicalKey key = Key();
            FloatingStone[] stones = Stones();
            Child("HiddenKeyManager", systems).AddComponent<HiddenKeyManager>().Configure(key, stones[0], true);
            CastleDoor door = Castle(world, key);
            Guide(rig);
            Interface(systems, rig, door);

            Transform clearing = Child("ClearingCentre", world, ForestBuilder.Clearing).transform;
            GameObject tracker = Child("ProgressTracker", systems);
            tracker.SetActive(false);                                       // OnEnable must see configured references
            tracker.AddComponent<ProgressTracker>().Configure(rig.Left, rig.Right, rig.Head, clearing);
            tracker.SetActive(true);

            Directory.CreateDirectory(Root + "Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[Builder] Scene saved to " + ScenePath);
        }

        private static void Lighting(Transform world)
        {
            Material sky = AssetSetup.Mat("M_Sky");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.25f, .27f, .33f);
            RenderSettings.ambientEquatorColor = new Color(.19f, .195f, .22f);
            RenderSettings.ambientGroundColor = new Color(.09f, .085f, .09f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = sky.GetColor("_Horizon");
            RenderSettings.fogDensity = 0.0135f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;    // no sky bake: cheap, and correct for this dark scene
            RenderSettings.reflectionIntensity = 0f;

            Vector4 moon = sky.GetVector("_MoonDir");
            var light = Child("Moonlight", world).AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.LookRotation(-new Vector3(moon.x, moon.y, moon.z));
            light.color = new Color(.70f, .77f, .95f);
            light.intensity = 0.95f;
            light.shadows = LightShadows.Hard;
            light.shadowStrength = 0.75f;
            RenderSettings.sun = light;
        }

        private static Light PointLight(string name, Transform parent, Vector3 local, Color color, float intensity, float range)
        {
            var l = Child(name, parent, local).AddComponent<Light>();
            l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            return l;
        }

        private static void Walls(Transform world)
        {
            Transform root = Child("Boundaries", world).transform;
            void Wall(Vector3 c, Vector3 s) { var b = Child("Wall", root, c).AddComponent<BoxCollider>(); b.size = s; }
            Wall(new Vector3(-46, 10, 50), new Vector3(1, 40, 180)); Wall(new Vector3(46, 10, 50), new Vector3(1, 40, 180));
            Wall(new Vector3(0, 10, -20), new Vector3(100, 40, 1)); Wall(new Vector3(0, 10, 128), new Vector3(100, 40, 1));
        }

        private static ParticleSystem Particles(string name, Transform parent, string material, float life, float speed, float size, float rate, int max, Color color, ParticleSystemShapeType shape, float radius, bool local = false, bool play = true)
        {
            var ps = Child(name, parent).AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = life; main.startSpeed = speed; main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size); main.maxParticles = max; main.startColor = color;
            main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World; main.playOnAwake = play; main.loop = true;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = shape; sh.radius = radius; if (shape == ParticleSystemShapeType.Cone) sh.angle = 12f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetSetup.Mat(material); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        private static void Mist(Transform world)
        {
            Transform root = Child("Mist", world).transform;
            for (int i = 0; i < 8; i++)
            {
                float z = 2 + i * 12.5f;
                ParticleSystem ps = Particles("MistBank" + i, root, "M_Mist", 16, 0.05f, 9f, 0.55f, 9, new Color(1, 1, 1, .75f), ParticleSystemShapeType.Box, 1f);
                ps.transform.position = new Vector3(ForestBuilder.PathX(z), 0.9f, z);
                var sh = ps.shape; sh.scale = new Vector3(20, 0.5f, 11);
                var main = ps.main; main.prewarm = true; main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0.12f, 0.3f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3f;
            }
        }

        private static void Animals(Transform world)
        {
            Transform root = Child("Wildlife", world).transform;
            GameObject model = Model("Characters/Animals");
            void Wolf(float x, float z, float radius)
            {
                GameObject go = Child("Wolf", root, new Vector3(x, ForestBuilder.Height(x, z), z));
                Part(model, "WolfBody", go.transform);
                var limbs = new[] { "WolfLegFL", "WolfLegFR", "WolfLegBL", "WolfLegBR", "WolfHead", "WolfTail" }.Select(n => Part(model, n, go.transform).transform).ToArray();
                go.AddComponent<AnimalController>().Configure(AnimalController.Kind.Wolf, limbs, radius, 1.5f, 0);
            }
            void Flyer(string kind, float x, float y, float z, float radius, float speed, float flaps)
            {
                GameObject go = Child(kind, root, new Vector3(x, y, z));
                Part(model, kind + "Body", go.transform);
                var wings = new[] { "WingL", "WingR" }.Select(n => Part(model, kind + n, go.transform).transform).ToArray();
                go.AddComponent<AnimalController>().Configure(AnimalController.Kind.Flyer, wings, radius, speed, flaps);
            }
            Wolf(-15, 14, 4.5f); Wolf(17, 42, 5f); Wolf(-16, 66, 5f);
            for (int i = 0; i < 3; i++) Flyer("Raven", -2 + i * 3, 8.5f + i, 24 + i * 5, 9 + i * 2, 4.5f, 2.6f);
            for (int i = 0; i < 5; i++) Flyer("Bat", -6 + i * 3, 9 + i * 1.3f, 88 + i * 2, 6 + i, 5.5f, 6f);
        }

        private static void Audio(Transform systems)
        {
            var volume = new Dictionary<SoundId, float> { { SoundId.ForestAmbience, .45f }, { SoundId.Wind, .35f }, { SoundId.Owl, .5f }, { SoundId.Wolf, .55f }, { SoundId.Raven, .4f }, { SoundId.StoneCollision, .7f }, { SoundId.DialogueBlip, .35f } };
            var entries = System.Enum.GetValues(typeof(SoundId)).Cast<SoundId>().Select(id =>
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}Audio/{id}.wav");
                if (clip == null) Debug.LogError($"[Builder] Missing sound {id}.wav");
                return new AudioManager.Entry { id = id, clip = clip, volume = volume.TryGetValue(id, out float v) ? v : .9f };
            }).ToArray();
            Child("AudioManager", systems).AddComponent<AudioManager>().Configure(entries);
        }

        // ------------------------------------------------------------------ player
        private class Rig { public Transform Head; public TelekinesisController Left, Right; }

        private static InputActionReference Action(string map, string action)
        {
            var reference = AssetDatabase.LoadAllAssetsAtPath(Root + "Input/VampireInput.inputactions").OfType<InputActionReference>().FirstOrDefault(r => r.action != null && r.action.actionMap.name == map && r.action.name == action);
            return reference != null ? reference : throw new System.InvalidOperationException($"Input action {map}/{action} not found.");
        }

        private static void Track(GameObject go, string map)
        {
            var d = go.AddComponent<TrackedPoseDriver>();
            d.positionInput = new InputActionProperty(Action(map, "Position"));
            d.rotationInput = new InputActionProperty(Action(map, "Rotation"));
            d.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            d.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            d.ignoreTrackingState = true;
        }

        private static XRInputValueReader<Vector2> Stick(string hand) => new XRInputValueReader<Vector2>(hand + " Stick", XRInputValueReader.InputSourceMode.InputActionReference) { inputActionReference = Action(hand, "Stick") };
        private static XRInputValueReader<Vector2> Unused(string name) => new XRInputValueReader<Vector2>(name, XRInputValueReader.InputSourceMode.Unused);

        private static Rig Player()
        {
            var rig = new GameObject("XR Origin (Vampire)");
            rig.SetActive(false);                                           // configure everything before any Awake
            rig.transform.position = new Vector3(0, 0.05f, 0);
            GameObject offset = Child("Camera Offset", rig.transform);

            GameObject camGo = Child("Main Camera", offset.transform, new Vector3(0, 1.65f, 0));
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 220f; cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            Track(camGo, "Head");

            var origin = rig.AddComponent<XROrigin>();
            origin.Camera = cam; origin.Origin = rig; origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = 1.65f;

            var cc = rig.AddComponent<CharacterController>();
            cc.height = 1.7f; cc.radius = 0.22f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.35f; cc.slopeLimit = 50f;

            rig.AddComponent<InputActionManager>().actionAssets = new List<InputActionAsset> { AssetDatabase.LoadAssetAtPath<InputActionAsset>(Root + "Input/VampireInput.inputactions") };
            var body = rig.AddComponent<XRBodyTransformer>(); body.xrOrigin = origin;
            var mediator = rig.AddComponent<LocomotionMediator>();
            var gravity = rig.AddComponent<GravityProvider>(); gravity.mediator = mediator; gravity.sphereCastLayerMask = 1;
            var move = rig.AddComponent<ContinuousMoveProvider>();
            move.mediator = mediator; move.forwardSource = camGo.transform; move.leftHandMoveInput = Stick("Left"); move.rightHandMoveInput = Unused("Right Hand Move");
            var turn = rig.AddComponent<SnapTurnProvider>();
            turn.mediator = mediator; turn.enableTurnAround = false; turn.leftHandTurnInput = Unused("Left Hand Turn"); turn.rightHandTurnInput = Stick("Right");
            var teleport = rig.AddComponent<TeleportationProvider>(); teleport.mediator = mediator;

            TelekinesisController left = HandRig(Hand.Left, offset.transform), right = HandRig(Hand.Right, offset.transform);

            GameObject arcGo = Child("Teleport Arc", rig.transform);
            var line = arcGo.AddComponent<LineRenderer>();
            line.sharedMaterial = AssetSetup.Mat("M_Ray"); line.widthMultiplier = 0.015f; line.shadowCastingMode = ShadowCastingMode.Off;
            GameObject reticle = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(reticle.GetComponent<Collider>());
            reticle.name = "Reticle"; reticle.transform.SetParent(arcGo.transform, false);
            // The quad faces -Z; the arc aligns the parent's Y axis with the ground normal.
            GameObject pivot = Child("Teleport Reticle", rig.transform);
            reticle.transform.SetParent(pivot.transform, false);
            reticle.transform.localRotation = Quaternion.Euler(90, 0, 0); reticle.transform.localScale = Vector3.one * 0.9f;
            reticle.GetComponent<Renderer>().sharedMaterial = AssetSetup.Mat("M_Glow");
            var arc = arcGo.AddComponent<TeleportArc>(); arc.Configure(teleport, right.Aim, Action("Right", "Stick"), pivot);

            GameObject tunnel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(tunnel.GetComponent<Collider>());
            tunnel.name = "Comfort Tunnel"; tunnel.transform.SetParent(camGo.transform, false);
            tunnel.transform.localPosition = new Vector3(0, 0, 0.3f); tunnel.transform.localScale = Vector3.one * 1.5f;
            tunnel.GetComponent<Renderer>().sharedMaterial = AssetSetup.Mat("M_Vignette"); tunnel.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var vignette = rig.AddComponent<ComfortVignette>(); vignette.Configure(tunnel.GetComponent<Renderer>(), rig.transform);

            rig.AddComponent<VRPlayerController>().Configure(move, turn, arc, vignette);
            rig.AddComponent<DesktopSimulator>().Configure(camGo.transform, left.transform, right.transform, left, right, cc);
            SetLayer(rig, ProjectSetup.PlayerLayer);
            rig.SetActive(true);
            return new Rig { Head = camGo.transform, Left = left, Right = right };
        }

        private static TelekinesisController HandRig(Hand hand, Transform offset)
        {
            GameObject go = Child(hand + " Controller", offset, new Vector3(hand == Hand.Left ? -.25f : .25f, 1.2f, .35f));
            Track(go, hand.ToString());
            var control = go.AddComponent<TelekinesisController>();
            control.Configure(hand, settings, go.transform, Action(hand.ToString(), "Trigger"));

            // The mesh is authored with the wrist at its origin, fingers along +Z and the thumb up.
            // Depending on the rig settings Unity imports it as a plain or a skinned mesh, so look at the mesh itself.
            string handName = hand + "VampireHand";
            Mesh handMesh = AssetDatabase.LoadAllAssetsAtPath(Root + "Models/Characters/VampireHands.fbx").OfType<Mesh>().FirstOrDefault(m => m.name.StartsWith(handName));
            if (handMesh == null) throw new System.InvalidOperationException($"{handName} not found in VampireHands.fbx");
            if (handMesh.blendShapeCount < 2) Debug.LogError($"[Builder] {handName} has {handMesh.blendShapeCount} blend shapes instead of 2: the fingers will not move.");
            GameObject mesh = Child("Vampire Hand", go.transform, new Vector3(0, -0.03f, -0.13f));
            var skin = mesh.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = handMesh; skin.sharedMaterial = AssetSetup.Mat("M_Vampire"); skin.localBounds = new Bounds(new Vector3(0, 0, .05f), Vector3.one * .6f); skin.shadowCastingMode = ShadowCastingMode.Off;

            var glow = Particles("Red Glow", mesh.transform, "M_Glow", 0.7f, 0.05f, 0.11f, 4, 40, new Color(1f, .07f, .06f, .38f), ParticleSystemShapeType.Sphere, 0.06f, true);
            glow.transform.localPosition = new Vector3(0, 0, .09f);
            var stream = Particles("Attraction Stream", mesh.transform, "M_Glow", 1f, 6f, 0.05f, 0, 120, new Color(1f, .16f, .12f, .8f), ParticleSystemShapeType.Cone, 0.13f);
            var hum = mesh.AddComponent<AudioSource>();
            hum.loop = true; hum.playOnAwake = false; hum.spatialBlend = 1f; hum.minDistance = .4f; hum.dopplerLevel = 0f;
            mesh.AddComponent<VampireHandVisual>().Configure(control, skin, glow, stream, hum);

            GameObject ray = Child("Targeting Ray", go.transform);
            var line = ray.AddComponent<LineRenderer>();
            line.sharedMaterial = AssetSetup.Mat("M_Ray"); line.shadowCastingMode = ShadowCastingMode.Off; line.numCapVertices = 2; line.alignment = LineAlignment.View; line.widthMultiplier = 0.004f; line.enabled = false;   // TargetingRay switches it on
            ray.AddComponent<TargetingRay>().Configure(control);
            return control;
        }

        // ------------------------------------------------------------------ stones and key
        private static Rigidbody Body(GameObject go, float mass)
        {
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass; rb.useGravity = false; rb.linearDamping = 0.1f; rb.angularDamping = 0.4f;
            rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return rb;
        }

        private static Renderer Outline(Mesh source, string name, string material, Transform parent)
        {
            GameObject go = Child("Outline", parent);
            go.AddComponent<MeshFilter>().sharedMesh = AssetSetup.OutlineMesh(source, name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = AssetSetup.Mat(material); r.shadowCastingMode = ShadowCastingMode.Off; r.enabled = false;
            return r;
        }

        private static FloatingStone[] Stones()
        {
            GameObject model = Model("Props/MagicStones");
            Transform root = new GameObject("Magical Stones").transform;
            const int count = 6;                                             // must stay even: stones break in pairs
            var result = new FloatingStone[count];
            for (int i = 0; i < count; i++)
            {
                int variant = i % 3 + 1;
                float a = (i + .5f) / count * Mathf.PI * 2f, r = 3.1f + (i % 2) * 1.0f;
                GameObject go = Child($"Magic Stone {i + 1}", root, ForestBuilder.Clearing + new Vector3(Mathf.Cos(a) * r, 1.35f + .2f * (i % 3), Mathf.Sin(a) * r));
                go.SetActive(false);
                Body(go, 2f);
                var hull = go.AddComponent<SphereCollider>(); hull.radius = 0.15f;
                hull.sharedMaterial = StonePhysics();

                GameObject visual = Part(model, "MagicStone" + variant, go.transform);
                visual.transform.localPosition = Vector3.zero;
                Mesh mesh = visual.GetComponent<MeshFilter>().sharedMesh;
                Renderer outline = Outline(mesh, "StoneOutline" + variant, "M_Outline", go.transform);
                var aura = Particles("Aura", go.transform, "M_Glow", 1.8f, .06f, .07f, 6, 16, new Color(.3f, .75f, 1f, .55f), ParticleSystemShapeType.Sphere, .19f);

                GameObject shards = Child("Shards", go.transform);
                foreach (Transform s in model.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith($"Stone{variant}Shard")))
                {
                    GameObject shard = Part(model, s.name, shards.transform);
                    var c = shard.AddComponent<MeshCollider>(); c.sharedMesh = shard.GetComponent<MeshFilter>().sharedMesh; c.convex = true;
                    var rb = shard.AddComponent<Rigidbody>(); rb.mass = .2f; rb.interpolation = RigidbodyInterpolation.Interpolate;
                    shard.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                var burst = Particles("Burst", go.transform, "M_Glow", .9f, 2.6f, .09f, 0, 200, new Color(.5f, .85f, 1f, .9f), ParticleSystemShapeType.Sphere, .08f);
                var bm = burst.main; bm.gravityModifier = .5f;

                go.AddComponent<TelekinesisTarget>().Configure(outline, false);
                result[i] = go.AddComponent<FloatingStone>();
                go.AddComponent<StoneDestruction>().Configure(new[] { visual.GetComponent<Renderer>(), outline, aura.GetComponent<Renderer>() }, hull, shards, burst);
                SetLayer(go, ProjectSetup.TelekineticLayer);
                SetLayer(shards, ProjectSetup.DebrisLayer);
                shards.SetActive(false);
                go.SetActive(true);
            }
            PointLight("Clearing Light", root, ForestBuilder.Clearing + Vector3.up * 2.2f, new Color(.35f, .7f, 1f), 3.5f, 9f);
            return result;
        }

        private static PhysicsMaterial StonePhysics()
        {
            const string path = Root + "Generated/Stone.physicMaterial";
            var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (m != null) return m;
            m = new PhysicsMaterial { bounciness = .15f, dynamicFriction = .5f, staticFriction = .5f };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static MagicalKey Key()
        {
            var go = new GameObject("Castle Key");
            go.SetActive(false);
            go.transform.position = ForestBuilder.Clearing + Vector3.up * 1.4f;
            Body(go, .5f);
            var box = go.AddComponent<BoxCollider>(); box.center = new Vector3(0, 0, .055f); box.size = new Vector3(.11f, .04f, .27f);

            GameObject visuals = Child("Visuals", go.transform);
            GameObject mesh = Part(Model("Props/CastleKey"), "CastleKey", visuals.transform);
            mesh.transform.localPosition = Vector3.zero;
            Renderer outline = Outline(mesh.GetComponent<MeshFilter>().sharedMesh, "KeyOutline", "M_KeyOutline", visuals.transform);
            Particles("Sparkles", visuals.transform, "M_Glow", 1.2f, .12f, .035f, 22, 50, new Color(1f, .75f, .3f, .9f), ParticleSystemShapeType.Sphere, .11f);
            var burst = Particles("Reveal Burst", go.transform, "M_Glow", 1.4f, 1.8f, .09f, 0, 120, new Color(1f, .7f, .25f, 1f), ParticleSystemShapeType.Sphere, .05f, false, false);
            var bm = burst.main; bm.loop = false; bm.duration = 1f;
            var em = burst.emission; em.SetBursts(new[] { new ParticleSystem.Burst(0, 80) });
            Light light = PointLight("Glow", visuals.transform, Vector3.zero, new Color(1f, .7f, .3f), 1.6f, 4f);
            Transform tip = Child("Tip", go.transform, new Vector3(0, 0, .182f)).transform;

            go.AddComponent<TelekinesisTarget>().Configure(outline, true);
            var key = go.AddComponent<MagicalKey>();
            key.Configure(visuals, box, tip, burst, light);
            SetLayer(go, ProjectSetup.TelekineticLayer);
            go.SetActive(true);
            return key;
        }

        // ------------------------------------------------------------------ castle
        private static CastleDoor Castle(Transform world, MagicalKey key)
        {
            GameObject model = Model("Environment/Castle");
            GameObject root = Child("Castle", world, new Vector3(0, 0, ForestBuilder.CastleZ));
            root.transform.rotation = Quaternion.Euler(0, 180, 0);                  // the model faces +Z, the player arrives from -Z

            GameObject walls = Part(model, "Castle", root.transform);
            walls.isStatic = true;
            walls.AddComponent<MeshCollider>().sharedMesh = walls.GetComponent<MeshFilter>().sharedMesh;
            GameObject left = Part(model, "DoorLeft", root.transform), right = Part(model, "DoorRight", root.transform), hole = Part(model, "Keyhole", root.transform);
            Vector3 lockPoint = hole.transform.localPosition;
            hole.transform.SetParent(right.transform, true);

            Transform socket = Child("LockSocket", root.transform, lockPoint).transform;
            socket.localRotation = Quaternion.Euler(0, 180, 0);                     // +Z points into the door
            var glow = Particles("Lock Glow", root.transform, "M_Glow", 1.4f, .05f, .05f, 9, 20, new Color(1f, .6f, .2f, .8f), ParticleSystemShapeType.Sphere, .06f);
            glow.transform.localPosition = lockPoint;

            var blocker = Child("Closed Door Blocker", root.transform, new Vector3(0, 2.7f, -.56f)).AddComponent<BoxCollider>();
            blocker.size = new Vector3(4f, 5.4f, .3f);
            PointLight("Gate Light", root.transform, new Vector3(0, 3.4f, 2.6f), new Color(1f, .55f, .25f), 9f, 11f);
            PointLight("Courtyard Light", root.transform, new Vector3(0, 3.5f, -7.5f), new Color(.9f, .15f, .12f), 8f, 12f);
            PointLight("Vampire Moonlight", root.transform, new Vector3(.8f, 2.3f, -6.3f), new Color(.65f, .78f, 1f), 3f, 5f);

            var door = root.AddComponent<CastleDoor>();
            door.Configure(key, socket, left.transform, right.transform, blocker);

            // The vampire mascot stands on the rune circle in the courtyard, revealed when the gate opens.
            var vampire = (GameObject)PrefabUtility.InstantiatePrefab(Model("Characters/Vampire"), root.transform);
            vampire.name = "Vampire Mascot";
            vampire.transform.localPosition = new Vector3(0, .03f, -8.4f);
            vampire.transform.localRotation = Quaternion.identity;
            vampire.transform.localScale = Vector3.one * 1.1f;
            var animator = vampire.GetComponent<Animator>();
            if (animator == null) animator = vampire.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetSetup.VampireAnimator();
            animator.applyRootMotion = false;
            vampire.AddComponent<VampireMascot>();
            return door;
        }

        // ------------------------------------------------------------------ NPC and UI
        private static (CanvasGroup, Text) Panel(string name, Transform parent, Vector2 size, int fontSize, Color color)
        {
            GameObject go = Child(name, parent);
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;              // crisp glyphs up close
            var rect = (RectTransform)go.transform; rect.sizeDelta = size; rect.localScale = Vector3.one * 0.002f;
            var group = go.AddComponent<CanvasGroup>(); group.interactable = group.blocksRaycasts = false;
            var bg = new GameObject("Background", typeof(RectTransform)).AddComponent<RawImage>();
            bg.texture = AssetSetup.Texture("Panel"); bg.raycastTarget = false; Stretch(bg.rectTransform, go.transform, 0);
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize = fontSize; text.color = color; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow; Stretch(text.rectTransform, go.transform, 40);
            return (group, text);
        }

        private static void Stretch(RectTransform r, Transform parent, float margin)
        {
            r.SetParent(parent, false); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.one * margin; r.offsetMax = Vector2.one * -margin;
        }

        private static void Guide(Rig rig)
        {
            var root = new GameObject("The Guide");
            root.transform.position = new Vector3(1.3f, 0.02f, 4.2f);
            root.transform.rotation = Quaternion.LookRotation(new Vector3(-1.3f, 0, -4.2f));
            GameObject model = Model("Characters/Guide");
            Part(model, "GuideBody", root.transform);
            Part(model, "GuideHead", root.transform).AddComponent<GuideHead>();
            var c = root.AddComponent<CapsuleCollider>(); c.radius = .35f; c.height = 1.9f; c.center = Vector3.up * .95f;
            PointLight("Staff Light", root.transform, new Vector3(.31f, 2.1f, .6f), new Color(.45f, .75f, 1f), 2.6f, 6f);

            (CanvasGroup bubble, Text text) = Panel("Dialogue Bubble", root.transform, new Vector2(860, 300), 54, new Color(.95f, .93f, .9f));
            bubble.transform.localPosition = new Vector3(0, 2.35f, 0);
            bubble.gameObject.AddComponent<Billboard>().Configure(true, false, 2f);
            GameObject talk = Child("Dialogue", root.transform);
            talk.SetActive(false);
            talk.AddComponent<NPCDialogue>().Configure(bubble, text, new[] { rig.Left, rig.Right });
            talk.SetActive(true);
        }

        private static GameObject Icon(string name, string texture, Transform parent, float size, bool billboard)
        {
            GameObject go = Child(name, parent);
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)go.transform; rect.sizeDelta = Vector2.one * 100f; rect.localScale = Vector3.one * (size / 100f);
            var img = new GameObject("Image", typeof(RectTransform)).AddComponent<RawImage>();
            img.texture = AssetSetup.Texture(texture); img.raycastTarget = false; Stretch(img.rectTransform, go.transform, 0);
            if (billboard) go.AddComponent<Billboard>().Configure(true, true, 2.5f);
            go.SetActive(false);
            return go;
        }

        private static void Interface(Transform systems, Rig rig, CastleDoor door)
        {
            Transform root = Child("World UI", systems).transform;
            (CanvasGroup hint, Text hintText) = Panel("Hint", root, new Vector2(900, 150), 46, new Color(.95f, .9f, .88f));
            (CanvasGroup victory, Text win) = Panel("Victory", root, new Vector2(1500, 560), 80, new Color(1f, .82f, .5f));
            win.text = "THE CASTLE IS YOURS\n<size=48>The ancient key has found its lock.\nWelcome home, vampire.</size>";
            victory.transform.position = door.LockSocket.position + new Vector3(0, 2.3f, -.9f);
            victory.gameObject.AddComponent<Billboard>().Configure(true, false, 2f);
            root.gameObject.AddComponent<VRInteractionUI>().Configure(rig.Left, rig.Right, door, Icon("Left Trigger Icon", "Icon_Trigger", root, .17f, true), Icon("Right Trigger Icon", "Icon_Trigger", root, .17f, true),
                Icon("Left Arrow", "Icon_Arrow", root, .13f, false).transform, Icon("Right Arrow", "Icon_Arrow", root, .13f, false).transform, hint, hintText, victory);
        }
    }
}
