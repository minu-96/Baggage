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
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private const string Generated = "Assets/Baggage/BeamLab";
        private const string ScenePath = Generated + "/BeamLab.unity";
        private const string PerformanceScene = Generated + "/Performance.unity";
        private const string TerminalScene = Generated + "/Terminal.unity";
        private const string TerminalPerformanceScene = Generated + "/TerminalPerformance.unity";
        private const string CoreScene = Generated + "/Core.unity";
        private const string ShiftScene = Generated + "/Shift.unity";
        private const string WorkshopScene = Generated + "/Workshop.unity";
        private const string AndroidId = "com.baggage.prototype";

        [MenuItem("BAGGAGE/Generate Beam Lab")]
        public static void Generate() => GenerateScene(ScenePath, false);

        [MenuItem("BAGGAGE/Generate Workshop")]
        public static void GenerateWorkshop()
        {
            Generate();
            GenerateScene(WorkshopScene, true);
        }

        [MenuItem("BAGGAGE/Generate Shift")]
        public static void GenerateShift()
        {
            GenerateWorkshop();
            GenerateScene(ShiftScene, true);
        }

        [MenuItem("BAGGAGE/Open Shift")]
        public static void OpenShift()
        {
            GenerateShift();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ShiftScene);
        }

        [MenuItem("BAGGAGE/Build Quest Shift APK")]
        public static void BuildShiftQuest()
        {
            GenerateShift();
            BuildApk(ShiftScene, "Builds/Quest/BAGGAGE-Shift.apk");
        }

        [MenuItem("BAGGAGE/Generate Core")]
        public static void GenerateCore()
        {
            GenerateShift();
            GenerateScene(CoreScene, true);
            OptimizeCoreBags();
            OptimizeLighterMarker();
            GenerateScene(PerformanceScene, false);
        }

        [MenuItem("BAGGAGE/Open Core")]
        public static void OpenCore()
        {
            GenerateCore();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(CoreScene);
        }

        [MenuItem("BAGGAGE/Build Quest Core APK")]
        public static void BuildCoreQuest()
        {
            GenerateCore();
            bool oldTiming = PlayerSettings.enableFrameTimingStats;
            try
            {
                PlayerSettings.enableFrameTimingStats = true;
                BuildApk(CoreScene, "Builds/Quest/BAGGAGE-Quest.apk", PerformanceScene);
            }
            finally
            {
                PlayerSettings.enableFrameTimingStats = oldTiming;
            }
        }

        [MenuItem("BAGGAGE/Open Performance Lab")]
        public static void OpenPerformance()
        {
            GenerateCore();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(PerformanceScene);
        }

        private static void GenerateScene(string path, bool workshop)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            {
                RegisterScene(path, workshop);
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
                if (path == PerformanceScene || path == TerminalPerformanceScene)
                    CreatePerformance(scene, path);
                else
                    CreateLab(scene, path, workshop);
                RegisterScene(path, workshop);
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

        [MenuItem("BAGGAGE/Open Workshop")]
        public static void OpenWorkshop()
        {
            GenerateWorkshop();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(WorkshopScene);
        }

        [MenuItem("BAGGAGE/Build Quest Workshop APK")]
        public static void BuildWorkshopQuest()
        {
            GenerateWorkshop();
            BuildApk(WorkshopScene, "Builds/Quest/BAGGAGE-Workshop.apk");
        }

        [MenuItem("BAGGAGE/Build Quest Beam Lab APK")]
        public static void BuildQuest()
        {
            Generate();
            BuildApk(ScenePath, "Builds/Quest/BAGGAGE-BeamLab.apk");
        }

        private static void BuildApk(string scenePath, string defaultOutput, params string[] additionalScenes)
        {
            QuestEnvironment.Validate();
            var output = Environment.GetEnvironmentVariable("BAGGAGE_APK_PATH");
            if (string.IsNullOrWhiteSpace(output))
                output = defaultOutput;

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Run the build with Android active (-buildTarget Android in batch mode).");

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidId);
            EditorUserBuildSettings.buildAppBundle = false;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scenePath }.Concat(additionalScenes).ToArray(),
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Quest APK build {report.summary.result}, {report.summary.totalErrors} errors.");
            Debug.Log($"[BAGGAGE] Quest APK {Path.GetFullPath(output)} ({new FileInfo(output).Length:N0} bytes).");
        }

        private static void RegisterScene(string path, bool first)
        {
            var existing = EditorBuildSettings.scenes;
            var included = existing.FirstOrDefault(scene => scene.path == path);
            if (included != null && included.enabled && (!first || existing[0].path == path))
                return;

            var added = new EditorBuildSettingsScene(path, true);
            var others = existing.Where(scene => scene.path != path);
            EditorBuildSettings.scenes = (first || existing.Length == 0 ? others.Prepend(added) : others.Append(added)).ToArray();
        }

        private static void CreateLab(Scene scene, string path, bool workshop)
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
            bool terminal = path == TerminalScene;
            bool core = path == CoreScene || terminal;
            bool shift = core || path == ShiftScene;
            var dropMark = shift ? Material("Drop Shadow", new Color(0.06f, 0.065f, 0.07f)) : amber;
            var room = new GameObject(shift ? "BAGGAGE Shift" : workshop ? "BAGGAGE Workshop" : "Beam Lab");
            if (workshop)
                CreateWorkshopRoom(room.transform, concrete, steel, shift);
            else
                CreateRoom(room.transform, concrete, steel, tray);
            var workLight = CreateLighting();
            var beams = CreateRig(settings, beamMat, workshop, out var right, terminal);

            var lightPrefab = BagPrefab(BaggageWeight.Light, new Vector3(0.21f, 0.19f, 0.23f), lightMat, steel, settings);
            var heavyPrefab = BagPrefab(BaggageWeight.Heavy, new Vector3(0.36f, 0.26f, 0.30f), heavyMat, steel, settings);
            var bags = new BaggageItem[3];
            var outlets = new Transform[bags.Length];
            var cues = new GameObject[bags.Length];
            var chute = Child(room.transform, "Chute", Vector3.zero);
            Box(chute, "Overhead chute", new Vector3(-0.20f, shift ? 2.43f : 2.28f, 0.84f), new Vector3(1.23f, 0.16f, 0.43f), steel);
            var dropX = new[] { -0.62f, -0.30f, 0.12f };
            float outletHeight = terminal ? 2.03f : shift ? 2.20f : 2.04f;
            for (int index = 0; index < bags.Length; index++)
            {
                outlets[index] = Child(chute, $"Outlet {index + 1}", new Vector3(dropX[index], outletHeight, 0.84f));
                cues[index] = Box(outlets[index], "Drop indicator", shift ? new Vector3(0f, 0.015f - outletHeight, 0f) : new Vector3(0f, 0.12f, -0.21f),
                    shift ? new Vector3(0.24f, 0.006f, 0.22f) : new Vector3(0.16f, 0.025f, 0.025f), dropMark, false);
                cues[index].SetActive(false);
                if (shift)
                    continue;
                var prefab = index == bags.Length - 1 ? heavyPrefab : lightPrefab;
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, chute);
                instance.name = $"{prefab.name} {index + 1}";
                instance.transform.position = outlets[index].position;
                bags[index] = instance.GetComponent<BaggageItem>();
            }

            var source = Child(room.transform, "Chute audio", Vector3.zero).gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            if (shift)
            {
                ConfigureShift(room.transform, beams, right, lightPrefab, heavyPrefab, outlets, cues, source,
                    workLight, steel, tray, amber, settings, core, terminal);
            }
            else
            {
                var lab = room.AddComponent<BeamLab>();
                lab.Configure(beams, right, bags, outlets, cues, source);
                if (workshop)
                {
                    var equipment = ConfigureWorkshop(room.transform, beams, steel, tray);
                    lab.ConfigureWorkshop(equipment.Route, equipment.Loader);
                }
            }

            if (!EditorSceneManager.SaveScene(scene, path))
                throw new IOException($"Could not save {path}.");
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

        private static Light CreateLighting()
        {
            var light = new GameObject("Work light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.transform.rotation = Quaternion.Euler(55f, -24f, 0f);
            RenderSettings.ambientLight = new Color(0.53f, 0.56f, 0.60f);
            return light;
        }

        private static BeamSystem CreateRig(BeamTuning settings, Material beamMat, bool workshop, out BeamHandInput right, bool terminal = false)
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
            if (workshop)
            {
                ControllerVisual(left, "LeftHand", new Color(0.16f, 0.59f, 0.95f), terminal);
                ControllerVisual(right, "RightHand", new Color(0.28f, 0.83f, 0.52f), terminal);
            }
            var system = rig.AddComponent<BeamSystem>();
            system.Configure(settings, head, left, right);
            if (terminal)
                system.ConfigureTerminalHandling();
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

        private static void ControllerVisual(BeamHandInput hand, string usage, Color accent, bool terminal)
        {
            var tracked = Child(hand.transform.parent, usage + " Grip Pose", Vector3.zero);
            string prefix = $"<XRController>{{{usage}}}/";
            var pose = tracked.gameObject.AddComponent<TrackedPoseDriver>();
            pose.positionInput = new InputActionProperty(new InputAction("Grip Position", InputActionType.PassThrough, prefix + "devicePosition"));
            pose.rotationInput = new InputActionProperty(new InputAction("Grip Rotation", InputActionType.PassThrough, prefix + "deviceRotation"));
            pose.trackingStateInput = new InputActionProperty(new InputAction("Grip Tracking", InputActionType.PassThrough, prefix + "trackingState"));

            var model = Child(tracked, "Controller Model", Vector3.zero);
            var shell = Material("Controller Shell", new Color(0.11f, 0.14f, 0.18f));
            var color = Material(usage + " Accent", accent);
            if (terminal)
            {
                BuildTerminalController(model, hand, usage, color);
                model.gameObject.SetActive(false);
                hand.SetTrackedVisual(model.gameObject);
                return;
            }
            var handle = Visual(model, "Handle", PrimitiveType.Capsule, new Vector3(0f, -0.036f, -0.021f),
                new Vector3(0.041f, 0.058f, 0.046f), shell);
            handle.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
            Visual(model, "Button face", PrimitiveType.Sphere, new Vector3(0f, 0.015f, 0.018f),
                new Vector3(0.077f, 0.037f, 0.093f), color);
            Visual(model, "Thumbstick", PrimitiveType.Cylinder, new Vector3(0f, 0.037f, 0.013f),
                new Vector3(0.023f, 0.006f, 0.023f), shell);
            model.gameObject.SetActive(false);
            hand.SetTrackedVisual(model.gameObject);
        }

        private static GameObject Visual(Transform parent, string name, PrimitiveType primitive, Vector3 position,
            Vector3 size, Material material)
        {
            var shape = GameObject.CreatePrimitive(primitive);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = size;
            shape.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            return shape;
        }

        private static void CreateWorkshopRoom(Transform room, Material concrete, Material steel, bool shift)
        {
            Box(room, "Floor", new Vector3(1.40f, -0.075f, 0.85f), new Vector3(6.6f, 0.15f, 5.9f), concrete);
            Box(room, "Cargo wall", new Vector3(1.40f, 1.5f, 3.43f), new Vector3(6.6f, 3f, 0.14f), steel);
            if (!shift)
            {
                Box(room, "Catch bench", new Vector3(-0.25f, 0.75f, 0.91f), new Vector3(1.29f, 0.13f, 0.62f), concrete);
                Box(room, "Bench support", new Vector3(-0.25f, 0.34f, 0.91f), new Vector3(1.13f, 0.67f, 0.43f), steel);
            }
            var marker = Material("Path Marking", new Color(0.94f, 0.67f, 0.22f));
            for (int i = 1; i <= 6; i++)
                foreach (float side in new[] { -0.49f, 0.49f })
                    Box(room, "Route stripe", new Vector3(i * 0.51f, 0.004f, side),
                        new Vector3(0.24f, 0.008f, 0.055f), marker, false);

            if (shift)
                return;

            var board = WorldText(room, "Workshop instructions", new Vector3(-1.07f, 1.77f, 1.65f), 1.65f, 0.30f);
            board.text = "<size=140%>BAGGAGE  /  LOADING BAY</size>\n" +
                "Hold a trigger to latch. Large bags take both beams.\n" +
                "Left stick: follow the floor markings. Click: comfort level.\n" +
                "Load on green. Red means wait. Right B restarts.";
        }

        private static TMP_Text WorldText(Transform parent, string name, Vector3 position, float width, float size)
        {
            var text = Child(parent, name, position).gameObject.AddComponent<TextMeshPro>();
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset");
            text.rectTransform.sizeDelta = new Vector2(width, 0.45f);
            text.rectTransform.pivot = new Vector2(0, 1);
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = new Color(0.9f, 0.94f, 0.96f);
            return text;
        }

        private static (WorkshopPath Route, BeltLoader Loader, Transform Rig, Transform Belt) ConfigureWorkshop(
            Transform room, BeamSystem beams, Material steel, Material deck)
        {
            var start = Child(room, "Unloading station", Vector3.zero);
            var end = Child(room, "Loading station", new Vector3(3f, 0f, 0f));
            var head = beams.GetComponent<XROrigin>().Camera.transform;
            const string vignettePath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/TunnelingVignette/TunnelingVignette.prefab";
            var vignetteAsset = AssetDatabase.LoadAssetAtPath<GameObject>(vignettePath);
            if (vignetteAsset == null)
                throw new FileNotFoundException("The XR Interaction Toolkit tunneling vignette prefab is required.", vignettePath);
            var vignette = (GameObject)PrefabUtility.InstantiatePrefab(vignetteAsset, head);
            vignette.transform.localPosition = Vector3.zero;
            vignette.transform.localRotation = Quaternion.identity;
            var path = beams.gameObject.AddComponent<WorkshopPath>();
            path.Configure(head, start, end, vignette.GetComponent<TunnelingVignetteController>());

            var rig = Child(room, "Belt Loader", new Vector3(3f, 0f, 0.74f));
            var incline = Child(rig, "Conveyor incline", new Vector3(0f, 0.78f, 0f));
            incline.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            Box(incline, "Belt", new Vector3(0f, 0f, 0.88f), new Vector3(0.90f, 0.10f, 1.95f), deck);
            foreach (float side in new[] { -0.455f, 0.455f })
                Box(incline, "Belt edge", new Vector3(side, 0.026f, 0.88f), new Vector3(0.07f, 0.165f, 1.95f), steel);
            Box(rig, "Belt base", new Vector3(0f, 0.35f, 0.75f), new Vector3(0.66f, 0.70f, 0.87f), steel);
            Box(rig, "Cargo frame", new Vector3(0f, 1.72f, 1.83f), new Vector3(2.35f, 0.16f, 0.11f), steel);
            foreach (float side in new[] { -0.58f, 0.58f })
                Box(rig, "Cargo wall panel", new Vector3(side + Mathf.Sign(side) * 0.35f, 1.11f, 1.83f),
                    new Vector3(0.69f, 1.2f, 0.12f), steel);

            var exit = Child(incline, "Cargo exit", new Vector3(0f, 0.20f, 1.86f));
            var intake = Child(rig, "Intake volume", new Vector3(0f, 1.11f, 0.13f)).gameObject.AddComponent<BoxCollider>();
            intake.size = new Vector3(0.86f, 0.54f, 0.48f);
            intake.isTrigger = true;
            var signal = Child(rig, "Loader signal", new Vector3(0.66f, 1.17f, -0.04f));
            Box(signal, "Signal housing", Vector3.zero, new Vector3(0.17f, 0.32f, 0.13f), steel);
            var green = Material("Loader Green", new Color(0.15f, 0.91f, 0.31f), "Universal Render Pipeline/Unlit");
            var red = Material("Loader Red", new Color(0.95f, 0.13f, 0.08f), "Universal Render Pipeline/Unlit");
            var ready = Visual(signal, "Ready lamp", PrimitiveType.Sphere, new Vector3(0f, -0.075f, -0.08f),
                Vector3.one * 0.115f, green);
            var busy = Visual(signal, "Busy lamp", PrimitiveType.Sphere, new Vector3(0f, 0.075f, -0.08f),
                Vector3.one * 0.115f, red);
            busy.SetActive(false);

            var tally = WorldText(rig, "Loading tally", new Vector3(0.49f, 1.64f, -0.02f), 0.68f, 0.32f);
            tally.text = "LOADED  0";
            var loader = rig.gameObject.AddComponent<BeltLoader>();
            loader.Configure(beams, intake, exit, ready, busy, tally);
            return (path, loader, rig, incline);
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
