using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private static void CreatePerformance(Scene scene, string path)
        {
            var concrete = Material("Concrete", new Color(0.34f, 0.37f, 0.39f));
            var steel = Material("Steel", new Color(0.21f, 0.25f, 0.29f));
            var deck = Material("Tray", new Color(0.28f, 0.42f, 0.40f));
            var room = new GameObject("BAGGAGE Performance Lab");
            CreateWorkshopRoom(room.transform, concrete, steel, true);
            CreateLighting();
            var tuning = AssetDatabase.LoadAssetAtPath<BeamTuning>(Generated + "/BeamTuning.asset");
            var beam = Material("Beam", Color.white, "Universal Render Pipeline/Particles/Unlit");
            var system = CreateRig(tuning, beam, true, out var right);

            var pile = room.AddComponent<PileField>();
            var equipment = ConfigureWorkshop(room.transform, system, steel, deck);
            foreach (var collider in equipment.Rig.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            equipment.Loader.enabled = false;
            equipment.Route.enabled = false;

            var sign = Sign(room.transform, "Performance results", new Vector3(-0.69f, 2.15f, 2.12f),
                1.64f, 0.43f, steel);
            sign.text = "PERFORMANCE TEST\nLook toward the pile. B returns to R1.";
            var variants = path == TerminalPerformanceScene ? CoreBags(tuning, steel, true) : OptimizeCoreBags();
            var lab = room.AddComponent<PerformanceLab>();
            lab.Configure(variants, pile, right, sign);
            if (path == TerminalPerformanceScene)
            {
                var floor = room.transform.Find("Floor");
                floor.localPosition = new Vector3(0.56f, -0.075f, 1.70f);
                floor.localScale = new Vector3(7.1f, 0.15f, 6.25f);
                room.transform.Find("Cargo wall").localPosition = new Vector3(0.56f, 1.5f, 4.83f);
                lab.UseTerminalLayout();
            }

            if (!EditorSceneManager.SaveScene(scene, path))
                throw new IOException("Could not save the performance scene.");
            AssetDatabase.SaveAssets();
        }
    }
}
