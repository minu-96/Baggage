using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private const string TerminalMeshes = Generated + "/TerminalMeshes";

        [MenuItem("BAGGAGE/Generate Terminal")]
        public static void GenerateTerminal()
        {
            GenerateCore();
            if (!AssetDatabase.IsValidFolder(TerminalMeshes))
                AssetDatabase.CreateFolder(Generated, "TerminalMeshes");
            GenerateScene(TerminalScene, true);
            GenerateScene(TerminalPerformanceScene, false);
        }

        [MenuItem("BAGGAGE/Open Terminal")]
        public static void OpenTerminal()
        {
            GenerateTerminal();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(TerminalScene);
        }

        [MenuItem("BAGGAGE/Build Quest Terminal APK")]
        public static void BuildTerminalQuest()
        {
            GenerateTerminal();
            bool oldTiming = PlayerSettings.enableFrameTimingStats;
            try
            {
                PlayerSettings.enableFrameTimingStats = true;
                BuildApk(TerminalScene, "Builds/Quest/BAGGAGE-Terminal.apk", TerminalPerformanceScene);
            }
            finally
            {
                PlayerSettings.enableFrameTimingStats = oldTiming;
            }
        }

        public static void PreviewTerminal()
        {
            GenerateTerminal();
            EditorSceneManager.OpenScene(TerminalScene);
            var camera = Camera.main;
            var image = new Texture2D(1440, 900, TextureFormat.RGB24, false);
            var target = new RenderTexture(image.width, image.height, 24);
            string root = "Logs/Baggage";
            Directory.CreateDirectory(root);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            var room = Object.FindAnyObjectByType<ShiftSession>().transform;
            SetSign(room.Find("Departures"), "<b>KE1207   02:35</b>\n화물 적재   3 / 4");
            SetSign(room.Find("Station instructions"), "<b>수하물 공급구</b>\n짐에 빔을 조준하고 트리거를 눌러 잡으세요.");
            SetSign(room.Find("Pay and performance"), "<b>이번 근무</b>\n누적 급여 30");
            var rig = room.Find("Belt Loader");
            SetSign(rig.Find("Loader status"), "<color=#92FFC0>지금 놓으면 적재</color>");
            var guide = rig.Find("Intake volume/Intake boundary guide").GetComponent<LineRenderer>();
            guide.enabled = true;
            guide.startColor = guide.endColor = new Color(0.48f, 1f, 0.76f, 0.62f);
            rig.Find("Aircraft/Cargo shutter").gameObject.SetActive(false);
            room.Find("Chute shutter").gameObject.SetActive(false);
            foreach (string name in new[] { "Chute arrow", "Departures arrow", "Tutorial footsteps", "Belt Loader/Loader alarm sign" })
                room.Find(name).gameObject.SetActive(false);

            var tuning = AssetDatabase.LoadAssetAtPath<BeamTuning>(Generated + "/BeamTuning.asset");
            var variants = CoreBags(tuning, TerminalInk, true);
            Place(variants[0], new Vector3(-0.35f, 0.202f, 0.76f), 23f);
            Place(variants[1], new Vector3(0.13f, 0.132f, 0.86f), -49f);
            Place(variants[8], new Vector3(0.63f, 0.222f, 1.0f), 12f);
            Place(variants[6], new Vector3(3.12f, 1.14f, 1.00f), -19f);
            bool allowAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                camera.fieldOfView = 65;
                Capture("terminal-unload", new Vector3(0.58f, 1.74f, -1.13f), new Vector3(-0.11f, 1.37f, 1.75f));
                Capture("terminal-load", new Vector3(2.69f, 1.66f, -0.82f), new Vector3(3.15f, 1.29f, 1.85f));
                Detail(room, "Preview workbench", new Vector3(20f, 0.48f, 0.62f),
                    new Vector3(4.35f, 0.08f, 2.33f), TerminalInk);
                for (int i = 0; i < variants.Length; i++)
                {
                    var bag = variants[i];
                    float height = bag.GetComponent<BoxCollider>().size.y * 0.5f;
                    Place(bag, new Vector3(18.51f + i % 6 * 0.60f, 0.52f + height, 0.20f + i / 6 * 0.65f),
                        200f + (i % 3) * 12f);
                }
                camera.backgroundColor = new Color(0.12f, 0.18f, 0.24f);
                camera.fieldOfView = 50;
                Capture("terminal-luggage", new Vector3(20.0f, 2.65f, -1.31f), new Vector3(20f, 0.59f, 0.45f));
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = allowAsync;
                RenderTexture.active = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }

            void Place(BaggageItem bag, Vector3 position, float yaw)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(bag.gameObject, room);
                instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            }

            static void SetSign(Transform sign, string value)
            {
                var text = sign.GetComponent<TMP_Text>();
                text.text = value;
                text.ForceMeshUpdate();
            }

            void Capture(string name, Vector3 position, Vector3 lookAt)
            {
                camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
                File.WriteAllBytes(Path.Combine(root, name + ".png"), image.EncodeToPNG());
            }
        }

        private static void BakeTerminalModel(Transform root, string meshPath)
        {
            var transientMeshes = System.Array.FindAll(root.GetComponentsInChildren<MeshFilter>(),
                filter => !EditorUtility.IsPersistent(filter.sharedMesh));
            var sources = System.Array.ConvertAll(transientMeshes, filter => filter.sharedMesh);
            BakeShell(root, meshPath);
            foreach (var source in sources)
                Object.DestroyImmediate(source);
            var renderer = root.GetComponent<MeshRenderer>();
            var mesh = root.GetComponent<MeshFilter>().sharedMesh;
            if (mesh.subMeshCount > 1 || mesh.colors32.Length != mesh.vertexCount)
                BakeVertexColors(mesh, renderer.sharedMaterials);
            renderer.sharedMaterials = new[] { SharedBagMaterial() };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void BakeTerminalModel(Transform root) =>
            BakeTerminalModel(root, $"{TerminalMeshes}/{root.name}.asset");

        private static Material TerminalPaint(string name, Color color) => Material("Terminal " + name, color);
        private static Material TerminalInk => TerminalPaint("Graphite", new Color(0.14f, 0.18f, 0.22f));
        private static Material TerminalAlloy => TerminalPaint("Aluminium", new Color(0.68f, 0.74f, 0.77f));
        private static Material TerminalRubber => TerminalPaint("Rubber", new Color(0.085f, 0.11f, 0.135f));
        private static Material TerminalIvory => TerminalPaint("Ivory", new Color(0.87f, 0.88f, 0.83f));
        private static Material TerminalAmber => TerminalPaint("Safety Gold", new Color(1f, 0.68f, 0.20f));
        private static Material TerminalTeal => TerminalPaint("Petrol", new Color(0.17f, 0.39f, 0.44f));

        private static void Detail(Transform parent, string name, Vector3 position, Vector3 size, Material material,
            float angle = 0f)
        {
            var part = Box(parent, name, position, size, material, false);
            if (angle != 0f)
                part.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static GameObject Chamfer(Transform parent, string name, Vector3 position, Vector3 size,
            float bevel, Material paint)
        {
            var part = Child(parent, name, position).gameObject;
            var mesh = new Mesh { name = name };
            var vertices = new Vector3[34];
            var indices = new int[192];
            Vector3 extent = size * 0.5f;
            bevel = Mathf.Min(bevel, Mathf.Min(extent.x, Mathf.Min(extent.y, extent.z)) * 0.75f);
            var corners = new[]
            {
                new Vector2(-1, -1), new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(-1, 1),
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, -1), new Vector2(1, -1)
            };
            int next = 0;
            for (int ring = 0; ring < 4; ring++)
            {
                bool cap = ring == 0 || ring == 3;
                float y = (extent.y - (cap ? 0f : bevel)) * (ring < 2 ? -1 : 1);
                for (int side = 0; side < 8; side++)
                {
                    var sign = corners[side];
                    bool insetX = side is 0 or 3 or 4 or 7;
                    float x = extent.x - (cap ? bevel * 0.55f : 0f) - (insetX ? bevel : 0f);
                    float z = extent.z - (cap ? bevel * 0.55f : 0f) - (insetX ? 0f : bevel);
                    int a = ring * 8 + side;
                    vertices[a] = new Vector3(x * sign.x, y, z * sign.y);
                    int b = ring * 8 + (side + 1) % 8;
                    if (ring == 0)
                        Add(32, b, a);
                    if (ring < 3)
                    {
                        Add(a, b, a + 8);
                        Add(b, b + 8, a + 8);
                    }
                    else
                        Add(33, a, b);
                }
            }
            vertices[32] = Vector3.down * extent.y;
            vertices[33] = Vector3.up * extent.y;
            mesh.vertices = vertices;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return part;

            void Add(int a, int b, int c)
            {
                indices[next++] = a;
                indices[next++] = b;
                indices[next++] = c;
            }
        }
    }
}
