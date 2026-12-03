using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.Meta;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Baggage.Editor
{
    public static class QuestEnvironment
    {
        [MenuItem("BAGGAGE/Validate Quest Environment")]
        public static void Validate()
        {
            Require(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android),
                "Install Android Build Support, SDK & NDK Tools, and OpenJDK for this Unity Editor.");
            Require(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset,
                "Assign a URP asset as the default render pipeline.");
            var playerSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(
                "ProjectSettings/ProjectSettings.asset")[0]);
            Require(playerSettings.FindProperty("activeInputHandler").intValue == 1,
                "Enable the Input System package as the active input handler.");
            Require(PlayerSettings.Android.targetArchitectures == AndroidArchitecture.ARM64, "Select Android ARM64.");
            Require(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP,
                "Select Android IL2CPP.");

            var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            Require(xr != null && xr.InitManagerOnStart && xr.Manager != null &&
                xr.Manager.activeLoaders.Count == 1 && xr.Manager.activeLoaders[0] is OpenXRLoader,
                "Enable OpenXR as the Android XR loader with initialization on startup.");
            var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            Require(openxr != null && openxr.GetFeature<MetaQuestFeature>()?.enabled == true &&
                openxr.GetFeature<MetaQuestTouchPlusControllerProfile>()?.enabled == true &&
                openxr.GetFeature<DisplayUtilitiesFeature>()?.enabled == true,
                "Enable Meta Quest Support, Touch Plus and Meta Quest Display Utilities on Android.");
            Require(openxr.renderMode == OpenXRSettings.RenderMode.SinglePassInstanced,
                "Select Single Pass Instanced rendering for Android OpenXR.");

            string[] requiredPackages =
            {
                "com.unity.render-pipelines.universal", "com.unity.inputsystem", "com.unity.xr.core-utils",
                "com.unity.xr.interaction.toolkit", "com.unity.xr.management", "com.unity.xr.openxr",
                "com.unity.xr.meta-openxr", "com.unity.test-framework"
            };
            var packages = PackageInfo.GetAllRegisteredPackages();
            foreach (string name in requiredPackages)
            {
                var package = packages.FirstOrDefault(candidate => candidate.name == name);
                Require(package != null, $"Unity could not resolve {name}.");
                Debug.Log($"[BAGGAGE] {package.name} {package.version}");
            }

            Debug.Log($"[BAGGAGE] Unity {Application.unityVersion} Quest environment validated.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
