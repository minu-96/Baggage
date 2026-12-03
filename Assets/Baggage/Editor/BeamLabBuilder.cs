using System;
using System.IO;
using System.Linq;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;

namespace Baggage.Editor
{
    public static class BeamLabBuilder
    {
        private const string Generated = "Assets/Baggage/BeamLab";
        private const string ScenePath = Generated + "/BeamLab.unity";
        private const string AndroidId = "com.baggage.prototype";

        [MenuItem("BAGGAGE/Generate Beam Lab")]
        public static void Generate()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                RegisterScene();
                return;
            }

            if (!AssetDatabase.IsValidFolder(Generated))
                AssetDatabase.CreateFolder("Assets/Baggage", "BeamLab");

            var previous = SceneManager.GetActiveScene();
            bool additive = !Application.isBatchMode && previous.IsValid() && !string.IsNullOrEmpty(previous.path);
            if (!additive && !Application.isBatchMode && previous.isDirty &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            try
            {
                CreateLab(scene);
                RegisterScene();
            }
            finally
            {
                if (additive)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        [MenuItem("BAGGAGE/Open Beam Lab")]
        public static void Open()
        {
            Generate();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("BAGGAGE/Build Quest Beam Lab APK")]
        public static void BuildQuest()
        {
            QuestEnvironment.Validate();
            Generate();
            var output = Environment.GetEnvironmentVariable("BAGGAGE_APK_PATH");
            if (string.IsNullOrWhiteSpace(output))
                output = "Builds/Quest/BAGGAGE-BeamLab.apk";

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Run the build with Android active (-buildTarget Android in batch mode).");

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidId);
            EditorUserBuildSettings.buildAppBundle = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Quest APK build {report.summary.result}, {report.summary.totalErrors} errors.");
            Debug.Log($"[BAGGAGE] Quest APK {Path.GetFullPath(output)} ({report.summary.totalSize:N0} bytes).");
        }

        private static void RegisterScene()
        {
            var existing = EditorBuildSettings.scenes;
            if (existing.Length != 0 && existing[0].path == ScenePath && existing[0].enabled)
                return;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(existing.Where(scene => scene.path != ScenePath)).ToArray();
        }

        private static void CreateLab(Scene scene)
        {
            var settings = AssetDatabase.LoadAssetAtPath<BeamTuning>(Generated + "/BeamTuning.asset");
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<BeamTuning>();
                AssetDatabase.CreateAsset(settings, Generated + "/BeamTuning.asset");
            }

            var concrete = Material("Concrete", new Color(0.34f, 0.37f, 0.39f));
            var steel = Material("Steel", new Color(0.21f, 0.25f, 0.29f));
            var tray = Material("Tray", new Color(0.28f, 0.42f, 0.40f));
            var amber = Material("Chute Warning", new Color(1f, 0.63f, 0.21f));
            var lightMat = Material("Light Bag", new Color(0.52f, 0.56f, 0.60f));
            var heavyMat = Material("Heavy Bag", new Color(0.27f, 0.30f, 0.35f));
            var beamMat = Material("Beam", Color.white, "Universal Render Pipeline/Particles/Unlit");
            var room = new GameObject("Beam Lab");
            CreateRoom(room.transform, concrete, steel, tray);
            CreateLighting();
            var beams = CreateRig(settings, beamMat, out var right);

            var lightPrefab = BagPrefab(BaggageWeight.Light, new Vector3(0.21f, 0.19f, 0.23f), lightMat, steel, settings);
            var heavyPrefab = BagPrefab(BaggageWeight.Heavy, new Vector3(0.36f, 0.26f, 0.30f), heavyMat, steel, settings);
            var bags = new BaggageItem[3];
            var outlets = new Transform[bags.Length];
            var cues = new GameObject[bags.Length];
            var chute = Child(room.transform, "Chute", Vector3.zero);
            Box(chute, "Overhead chute", new Vector3(-0.20f, 2.28f, 0.84f), new Vector3(1.23f, 0.16f, 0.43f), steel);
            var dropX = new[] { -0.62f, -0.30f, 0.12f };
            for (int index = 0; index < bags.Length; index++)
            {
                outlets[index] = Child(chute, $"Outlet {index + 1}", new Vector3(dropX[index], 2.04f, 0.84f));
                cues[index] = Box(outlets[index], "Drop indicator", new Vector3(0f, 0.12f, -0.21f),
                    new Vector3(0.16f, 0.025f, 0.025f), amber, false);
                cues[index].SetActive(false);
                var prefab = index == bags.Length - 1 ? heavyPrefab : lightPrefab;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, chute);
                instance.name = $"{prefab.name} {index + 1}";
                instance.transform.position = outlets[index].position;
                bags[index] = instance.GetComponent<BaggageItem>();
            }

            var source = Child(room.transform, "Chute audio", Vector3.zero).gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            room.AddComponent<BeamLab>().Configure(beams, right, bags, outlets, cues, source);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Could not save {ScenePath}.");
            AssetDatabase.SaveAssets();
        }

        private static void CreateRoom(Transform room, Material concrete, Material steel, Material tray)
        {
            Box(room, "Floor", new Vector3(0, -0.075f, 0.70f), new Vector3(4f, 0.15f, 4f), concrete);
            Box(room, "Back wall", new Vector3(0, 1.4f, 1.88f), new Vector3(4f, 2.8f, 0.12f), steel);
            Box(room, "Catch bench", new Vector3(-0.25f, 0.75f, 0.91f), new Vector3(1.29f, 0.13f, 0.62f), concrete);
            Box(room, "Bench support", new Vector3(-0.25f, 0.34f, 0.91f), new Vector3(1.13f, 0.67f, 0.43f), steel);
            var receiver = Child(room, "Drop-off tray", new Vector3(0.73f, 0.86f, 0.84f));
            Box(receiver, "Tray bottom", Vector3.zero, new Vector3(0.58f, 0.08f, 0.55f), tray);
            Box(receiver, "Back lip", new Vector3(0, 0.13f, 0.25f), new Vector3(0.58f, 0.20f, 0.05f), tray);
            foreach (float side in new[] { -0.265f, 0.265f })
                Box(receiver, "Side lip", new Vector3(side, 0.10f, 0), new Vector3(0.05f, 0.17f, 0.55f), tray);
            Box(receiver, "Front lip", new Vector3(0, 0.056f, -0.25f), new Vector3(0.58f, 0.085f, 0.05f), tray);
            AddBoard(room);
        }

        private static void AddBoard(Transform room)
        {
            var board = Child(room, "Instructions", new Vector3(-0.63f, 1.73f, 1.81f));
            var text = board.gameObject.AddComponent<TextMeshPro>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");
            text.rectTransform.sizeDelta = new Vector2(1.5f, 0.5f);
            text.rectTransform.pivot = new Vector2(0, 1);
            text.fontSize = 0.31f;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = new Color(0.9f, 0.94f, 0.96f);
            text.text = "<size=142%>BAGGAGE  /  BEAM LAB</size>\n" +
                "Aim and hold the trigger. Light bags use one hand.\n" +
                "Aim both beams at the large bag and hold both triggers.\n" +
                "Spread your arms and press both grips to calibrate.\n" +
                "Drop a bag into the tray. Press B to restart.";
        }

        private static void CreateLighting()
        {
            var light = new GameObject("Work light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.transform.rotation = Quaternion.Euler(55f, -24f, 0f);
            RenderSettings.ambientLight = new Color(0.53f, 0.56f, 0.60f);
        }

        private static BeamSystem CreateRig(BeamTuning settings, Material beamMat, out BeamHandInput right)
        {
            var rig = new GameObject("XR Origin");
            var offset = Child(rig.transform, "Camera Offset", Vector3.zero);
            var head = Child(offset, "Main Camera", new Vector3(0, 1.65f, 0));
            head.gameObject.tag = "MainCamera";
            head.gameObject.AddComponent<AudioListener>();
            var camera = head.gameObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 25f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.17f, 0.19f, 0.21f);

            var pose = head.gameObject.AddComponent<TrackedPoseDriver>();
            pose.positionInput = HeadAction("Head Position", "centerEyePosition");
            pose.rotationInput = HeadAction("Head Rotation", "centerEyeRotation");
            pose.trackingStateInput = HeadAction("Head Tracking", "trackingState");

            var origin = rig.AddComponent<XROrigin>();
            origin.Camera = camera;
            origin.CameraFloorOffsetObject = offset.gameObject;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            right = Hand(offset, "RightHand", beamMat);
            var left = Hand(offset, "LeftHand", beamMat);
            var system = rig.AddComponent<BeamSystem>();
            system.Configure(settings, head, left, right);
            return system;
        }

        private static InputActionProperty HeadAction(string name, string path) =>
            new(new InputAction(name, InputActionType.PassThrough, "<XRHMD>/" + path));

        private static BeamHandInput Hand(Transform parent, string usage, Material beamMat)
        {
            var hand = Child(parent, usage, Vector3.zero);
            var input = hand.gameObject.AddComponent<BeamHandInput>();
            input.Configure(usage);
            var line = hand.GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = 0.008f;
            line.endWidth = 0.004f;
            line.sharedMaterial = beamMat;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return input;
        }

        private static GameObject BagPrefab(BaggageWeight weight, Vector3 size, Material shell, Material trim, BeamTuning tuning)
        {
            string name = weight + " Baggage";
            string path = $"{Generated}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
                return existing;
            var root = new GameObject(name);
            var body = root.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.isKinematic = true;
            var collider = root.AddComponent<BoxCollider>();
            collider.size = size;
            root.AddComponent<BaggageItem>().Configure(weight, tuning);
            var visuals = Child(root.transform, "Replaceable Visual", Vector3.zero);
            Box(visuals, "Shell", Vector3.zero, size, shell, false);
            Box(visuals, "Handle", new Vector3(0f, size.y * 0.5f + 0.013f, 0f),
                new Vector3(size.x * 0.38f, 0.027f, 0.042f), trim, false);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static Transform Child(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material,
            bool physical = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (!physical)
                UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            return box;
        }

        private static Material Material(string name, Color color, string shaderName = "Universal Render Pipeline/Lit")
        {
            string path = $"{Generated}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;
            var shader = Shader.Find(shaderName) ?? throw new InvalidOperationException($"Missing shader {shaderName}.");
            var material = new Material(shader) { color = color, enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
