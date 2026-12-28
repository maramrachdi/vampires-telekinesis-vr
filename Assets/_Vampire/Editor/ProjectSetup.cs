using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace VampireTelekinesis.EditorTools
{
    /// <summary>Configures URP, layers, OpenXR and the Quest / PC player settings.</summary>
    public static class ProjectSetup
    {
        public const string Root = "Assets/_Vampire/";
        public const int TelekineticLayer = 8, DebrisLayer = 9, PlayerLayer = 10;

        [MenuItem("Vampire/Advanced/Configure Project Only")]
        public static void Run()
        {
            Layers();
            RenderPipeline();
            Player();
            OpenXR(BuildTargetGroup.Standalone);
            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) OpenXR(BuildTargetGroup.Android);
            else Debug.LogWarning("[Setup] Android Build Support is not installed: Quest builds are unavailable until you add it in Unity Hub.");
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Project configured.");
        }

        private static void Layers()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(TelekineticLayer).stringValue = "Telekinetic";
            layers.GetArrayElementAtIndex(DebrisLayer).stringValue = "Debris";
            layers.GetArrayElementAtIndex(PlayerLayer).stringValue = "Player";
            tags.ApplyModifiedPropertiesWithoutUndo();
            Physics.IgnoreLayerCollision(PlayerLayer, TelekineticLayer, true);
            Physics.IgnoreLayerCollision(PlayerLayer, DebrisLayer, true);
            Physics.IgnoreLayerCollision(DebrisLayer, DebrisLayer, true);
            Physics.IgnoreLayerCollision(DebrisLayer, TelekineticLayer, true);
            Time.fixedDeltaTime = 1f / 72f;                 // one physics step per Quest frame keeps held stones smooth
        }

        private static void RenderPipeline()
        {
            const string rendererPath = Root + "Settings/VampireRenderer.asset", assetPath = Root + "Settings/VampireURP.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null)
            {
                Directory.CreateDirectory(Root + "Settings");
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, assetPath);
            }
            urp.supportsHDR = false;                        // tile-GPU friendly
            urp.msaaSampleCount = 4;
            urp.renderScale = 1f;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            urp.shadowDistance = 22f;
            urp.shadowCascadeCount = 1;
            urp.mainLightShadowmapResolution = 1024;
            urp.maxAdditionalLightsCount = 2;
            urp.useSRPBatcher = true;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
                QualitySettings.vSyncCount = 0;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        private static void Player()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.vampirevr.telekinesis");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        }

        private static void OpenXR(BuildTargetGroup group)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            if (!XRPackageMetadataStore.AssignLoader(perTarget.ManagerSettingsForBuildTarget(group), "UnityEngine.XR.OpenXR.OpenXRLoader", group))
                Debug.LogError($"[Setup] Could not enable OpenXR for {group}. Enable it in Project Settings > XR Plug-in Management.");
            EditorUtility.SetDirty(perTarget);

            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(group);
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (settings == null)
            {
                Debug.LogError($"[Setup] OpenXR settings for {group} were not created. Open Project Settings > XR Plug-in Management > OpenXR once, then run this again.");
                return;
            }
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            Enable<OculusTouchControllerProfile>(settings, group);
            Enable<MetaQuestTouchPlusControllerProfile>(settings, group);
            if (group == BuildTargetGroup.Android) Enable<MetaQuestFeature>(settings, group);
            else
            {
                Enable<ValveIndexControllerProfile>(settings, group);
                Enable<HTCViveControllerProfile>(settings, group);
                Enable<MicrosoftMotionControllerProfile>(settings, group);
            }
            EditorUtility.SetDirty(settings);
        }

        private static void Enable<T>(OpenXRSettings settings, BuildTargetGroup group) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            if (feature == null) { Debug.LogWarning($"[Setup] OpenXR feature {typeof(T).Name} not found for {group}."); return; }
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
        }
    }
}
