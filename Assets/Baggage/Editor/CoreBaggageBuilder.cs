using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private enum ShellShape { Roller, Duffle, Pack, Trunk, Folio, HardCase }

        private readonly struct BagDesign
        {
            public readonly string Name;
            public readonly ShellShape Shape;
            public readonly Vector3 Size;
            public readonly Color Color;

            public BagDesign(string name, ShellShape shape, Vector3 size, Color color)
            {
                Name = name;
                Shape = shape;
                Size = size;
                Color = color;
            }
        }

        private static BaggageItem[] CoreBags(BeamTuning tuning, Material trim, bool terminal)
        {
            string name = terminal ? "TerminalBaggage" : "CoreBaggage";
            string folder = Generated + "/" + name;
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(Generated, name);

            BagDesign[] light =
            {
                new("Cabin Spinner", ShellShape.Roller, new(0.23f, 0.22f, 0.19f), new(0.22f, 0.50f, 0.56f)),
                new("Canvas Weekender", ShellShape.Duffle, new(0.27f, 0.17f, 0.22f), new(0.54f, 0.34f, 0.22f)),
                new("Commuter Pack", ShellShape.Pack, new(0.20f, 0.23f, 0.18f), new(0.38f, 0.50f, 0.30f)),
                new("Vintage Valise", ShellShape.Trunk, new(0.26f, 0.17f, 0.22f), new(0.59f, 0.30f, 0.24f)),
                new("Laptop Folio", ShellShape.Folio, new(0.26f, 0.14f, 0.16f), new(0.42f, 0.43f, 0.52f)),
                new("Camera Case", ShellShape.HardCase, new(0.22f, 0.16f, 0.21f), new(0.62f, 0.49f, 0.24f))
            };
            BagDesign[] heavy =
            {
                new("Tall Ribbed Roller", ShellShape.Roller, new(0.35f, 0.28f, 0.28f), new(0.69f, 0.33f, 0.24f)),
                new("Expedition Duffle", ShellShape.Duffle, new(0.38f, 0.27f, 0.32f), new(0.44f, 0.39f, 0.23f)),
                new("External Frame Pack", ShellShape.Pack, new(0.32f, 0.29f, 0.29f), new(0.30f, 0.44f, 0.34f)),
                new("Equipment Trunk", ShellShape.Trunk, new(0.37f, 0.27f, 0.31f), new(0.51f, 0.50f, 0.57f)),
                new("Garment Hauler", ShellShape.Folio, new(0.36f, 0.25f, 0.30f), new(0.49f, 0.31f, 0.46f)),
                new("Cargo Hardcase", ShellShape.HardCase, new(0.38f, 0.27f, 0.34f), new(0.24f, 0.46f, 0.61f))
            };

            return light.Select(design => CoreBag(folder, ForTerminal(design, terminal), BaggageWeight.Light, tuning, trim, terminal))
                .Concat(heavy.Select(design => CoreBag(folder, ForTerminal(design, terminal), BaggageWeight.Heavy, tuning, trim, terminal))).ToArray();
        }

        private static BagDesign ForTerminal(BagDesign design, bool terminal)
        {
            if (!terminal)
                return design;
            Vector3 size = design.Size * 1.50f;
            if (design.Shape == ShellShape.Roller)
                size.y *= 1.20f;
            return new BagDesign(design.Name, design.Shape, size, design.Color);
        }

        private static BaggageItem CoreBag(string folder, BagDesign design, BaggageWeight weight, BeamTuning tuning, Material trim, bool terminal)
        {
            string path = $"{folder}/{design.Name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
                return existing.GetComponent<BaggageItem>();

            var shell = Material(design.Name + " Shell", design.Color);
            var root = new GameObject(design.Name);
            var body = root.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.isKinematic = true;
            var collider = root.AddComponent<BoxCollider>();
            collider.size = design.Size;
            root.AddComponent<BaggageItem>().Configure(weight, tuning);

            var visuals = Child(root.transform, "Replaceable Visual", Vector3.zero);
            if (terminal)
            {
                BuildTerminalBag(visuals, design, shell);
                BakeTerminalModel(visuals, $"{folder}/{design.Name}.asset");
            }
            else
            {
                BuildShell(visuals, design, shell, trim);
                BakeShell(visuals, $"{folder}/{design.Name}.asset");
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<BaggageItem>();
        }

        private static void BuildShell(Transform root, BagDesign design, Material shell, Material trim)
        {
            Vector3 size = design.Size;
            float width = size.x;
            float height = size.y;
            float depth = size.z;

            switch (design.Shape)
            {
                case ShellShape.Duffle:
                    var duffle = Visual(root, "Canvas body", PrimitiveType.Capsule, Vector3.zero,
                        new Vector3(height * 0.96f, width * 0.5f, depth), shell);
                    duffle.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    foreach (float side in new[] { -0.24f, 0.24f })
                    {
                        var strap = Visual(root, "Wrap strap", PrimitiveType.Sphere, new Vector3(width * side, 0, 0),
                            new Vector3(width * 0.095f, height * 1.02f, depth * 1.02f), trim);
                        strap.transform.localRotation = Quaternion.Euler(0, 0, side * 20f);
                    }
                    break;
                case ShellShape.Pack:
                    Visual(root, "Padded body", PrimitiveType.Sphere, new Vector3(0f, 0.01f, 0f),
                        new Vector3(width, height * 0.94f, depth), shell);
                    Box(root, "Front pocket", new Vector3(0, -height * 0.19f, depth * 0.24f),
                        new Vector3(width * 0.64f, height * 0.38f, depth * 0.48f), shell, false);
                    foreach (float side in new[] { -0.24f, 0.24f })
                        Box(root, "Shoulder strap", new Vector3(width * side, 0, -depth * 0.40f),
                            new Vector3(width * 0.14f, height * 0.84f, depth * 0.10f), trim, false);
                    break;
                case ShellShape.Roller:
                    Box(root, "Hard shell", new Vector3(0, height * 0.065f, 0),
                        new Vector3(width, height * 0.84f, depth * 0.94f), shell, false);
                    foreach (float side in new[] { -0.37f, 0.37f })
                        Visual(root, "Wheel", PrimitiveType.Sphere,
                            new Vector3(width * side, -height * 0.43f, -depth * 0.24f), Vector3.one * (height * 0.18f), trim);
                    for (int ridge = -1; ridge <= 1; ridge++)
                        Box(root, "Moulded rib", new Vector3(ridge * width * 0.24f, 0, depth * 0.46f),
                            new Vector3(width * 0.035f, height * 0.56f, depth * 0.075f), shell, false);
                    break;
                case ShellShape.Trunk:
                    Box(root, "Lower shell", new Vector3(0, -height * 0.10f, 0),
                        new Vector3(width, height * 0.78f, depth), shell, false);
                    Box(root, "Lid", new Vector3(0, height * 0.36f, 0),
                        new Vector3(width * 0.99f, height * 0.25f, depth * 0.98f), shell, false);
                    foreach (float side in new[] { -0.33f, 0.33f })
                        Box(root, "Corner binding", new Vector3(width * side, 0, 0),
                            new Vector3(width * 0.12f, height, depth * 1.015f), trim, false);
                    break;
                case ShellShape.Folio:
                    Box(root, "Padded case", Vector3.zero, new Vector3(width, height * 0.88f, depth * 0.94f), shell, false);
                    Box(root, "Full-width pocket", new Vector3(0, -height * 0.15f, depth * 0.40f),
                        new Vector3(width * 0.84f, height * 0.39f, depth * 0.20f), shell, false);
                    Box(root, "Zipper", new Vector3(0, height * 0.06f, depth * 0.49f),
                        new Vector3(width * 0.79f, height * 0.035f, depth * 0.025f), trim, false);
                    break;
                case ShellShape.HardCase:
                    Box(root, "Protective shell", Vector3.zero, new Vector3(width * 0.93f, height * 0.88f, depth), shell, false);
                    Box(root, "Rubber frame", new Vector3(0, 0, depth * 0.09f),
                        new Vector3(width, height, depth * 0.11f), trim, false);
                    foreach (float side in new[] { -0.28f, 0.28f })
                        Box(root, "Lock clasp", new Vector3(width * side, height * 0.28f, depth * 0.5f),
                            new Vector3(width * 0.11f, height * 0.14f, depth * 0.04f), trim, false);
                    break;
            }

            Box(root, "Carry handle", new Vector3(0f, height * 0.46f, 0f),
                new Vector3(width * 0.42f, 0.023f, depth * 0.17f), trim, false);
        }

        private static void BakeShell(Transform root, string meshPath)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            var groups = root.GetComponentsInChildren<MeshFilter>()
                .GroupBy(filter => filter.GetComponent<MeshRenderer>().sharedMaterial).ToArray();
            if (mesh == null)
            {
                var submeshes = groups.Select(group =>
                {
                    var submesh = new Mesh();
                    submesh.CombineMeshes(group.Select(filter => new CombineInstance
                    {
                        mesh = filter.sharedMesh,
                        transform = root.worldToLocalMatrix * filter.transform.localToWorldMatrix
                    }).ToArray());
                    return new CombineInstance { mesh = submesh, transform = Matrix4x4.identity };
                }).ToArray();

                mesh = new Mesh { name = Path.GetFileNameWithoutExtension(meshPath) };
                mesh.CombineMeshes(submeshes, false, false);
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, meshPath);
                foreach (var instance in submeshes)
                    Object.DestroyImmediate(instance.mesh);
            }

            while (root.childCount > 0)
                Object.DestroyImmediate(root.GetChild(0).gameObject);

            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterials = groups.Select(group => group.Key).ToArray();
        }
    }
}
