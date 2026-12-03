using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private static BaggageItem[] OptimizeCoreBags()
        {
            const string folder = Generated + "/CoreBaggage";
            var material = SharedBagMaterial();
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path).ToArray();
            var prefabs = new BaggageItem[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                var visual = prefab.transform.Find("Replaceable Visual");
                var mesh = visual.GetComponent<MeshFilter>().sharedMesh;
                var renderer = visual.GetComponent<MeshRenderer>();
                if (mesh.subMeshCount > 1)
                    BakeVertexColors(mesh, renderer.sharedMaterials);

                if (renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial != material)
                {
                    var contents = PrefabUtility.LoadPrefabContents(paths[i]);
                    try
                    {
                        var edited = contents.transform.Find("Replaceable Visual").GetComponent<MeshRenderer>();
                        edited.sharedMaterials = new[] { material };
                        edited.shadowCastingMode = ShadowCastingMode.Off;
                        edited.receiveShadows = false;
                        PrefabUtility.SaveAsPrefabAsset(contents, paths[i]);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(contents);
                    }
                }
                prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]).GetComponent<BaggageItem>();
            }
            AssetDatabase.SaveAssets();
            return prefabs;
        }

        private static void OptimizeLighterMarker()
        {
            const string path = Generated + "/Lighter Sticker.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var material = SharedBagMaterial();
            var existing = prefab.GetComponent<MeshRenderer>();
            if (existing != null && existing.sharedMaterial == material)
                return;

            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                BakeShell(contents.transform, Generated + "/Lighter Sticker Mesh.asset");
                var renderer = contents.GetComponent<MeshRenderer>();
                BakeVertexColors(contents.GetComponent<MeshFilter>().sharedMesh, renderer.sharedMaterials);
                renderer.sharedMaterials = new[] { material };
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static Material SharedBagMaterial()
        {
            const string path = Generated + "/Baggage Surface.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Baggage/Rendering/BaggageSurface.shader");
            if (shader == null)
                throw new FileNotFoundException("The BAGGAGE vertex color shader was not imported.");
            var material = new Material(shader) { enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void BakeVertexColors(Mesh mesh, Material[] materials)
        {
            var colors = new Color32[mesh.vertexCount];
            var indices = new int[Enumerable.Range(0, mesh.subMeshCount).Sum(index => (int)mesh.GetIndexCount(index))];
            int destination = 0;
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                var color = materials[submesh].color;
                Color32 tint = PlayerSettings.colorSpace == ColorSpace.Linear ? color.linear : color;
                var source = mesh.GetIndices(submesh);
                foreach (int index in source)
                {
                    colors[index] = tint;
                    indices[destination++] = index;
                }
            }

            mesh.colors32 = colors;
            mesh.subMeshCount = 1;
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
        }
    }
}
