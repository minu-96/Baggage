using TMPro;
using UnityEditor;
using UnityEngine;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private static void ConfigureShift(Transform room, BeamSystem beams, BeamHandInput right,
            GameObject lightPrefab, GameObject heavyPrefab, Transform[] outlets, GameObject[] warnings,
            AudioSource cueSource, Light workLight, Material steel, Material deck, Material amber, BeamTuning tuning, bool core, bool terminal)
        {
            var equipment = ConfigureWorkshop(room, beams, steel, deck);
            var pile = room.gameObject.AddComponent<PileField>();
            equipment.Route.SetPileField(pile);
            var zones = AddZones(room, equipment.Rig, beams, steel, amber, terminal);
            var view = AddFlightBoard(room, equipment.Rig, equipment.Belt, workLight, steel, amber);
            var alarm = Child(equipment.Rig, "Hazard siren", new Vector3(0f, 1.45f, 0f)).gameObject.AddComponent<AudioSource>();
            alarm.playOnAwake = false;
            alarm.spatialBlend = 0.65f;
            var voice = terminal ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(Generated + "/Calibration.aiff");
            var session = room.gameObject.AddComponent<ShiftSession>();
            var flights = core ? new[] { FirstFlight(), SecondFlight(), ThirdFlight() } : new[] { FirstFlight(), SecondFlight() };
            session.ConfigureStage(flights, beams, right,
                equipment.Route, equipment.Loader, zones, pile, view);
            session.ConfigureDrops(lightPrefab.GetComponent<BaggageItem>(), heavyPrefab.GetComponent<BaggageItem>(),
                LighterMarker(amber, steel), outlets, warnings, cueSource, alarm, voice);
            if (core)
            {
                session.ConfigureVariants(CoreBags(tuning, steel, terminal));
                var loadingStation = room.Find("Loading station");
                var marker = Material("Path Marking", new Color(0.94f, 0.67f, 0.22f));
                foreach (float side in new[] { -0.35f, 0.35f })
                    Box(loadingStation, "Loading bay marking", new Vector3(0.13f, 0.007f, side),
                        new Vector3(0.35f, 0.01f, 0.07f), marker, false);
            }
            if (terminal)
                FinishTerminal(room, equipment, view, session, workLight);
        }

        private static ShiftZones AddZones(Transform room, Transform beltRig, BeamSystem beams, Material steel, Material amber, bool terminal)
        {
            float width = terminal ? 0.73f : 0.56f;
            float depth = terminal ? 0.65f : 0.50f;
            var isolation = Child(beltRig, "Lighter isolation bin", new Vector3(terminal ? 1.04f : 0.85f, 0.82f, -0.03f));
            Box(isolation, "Bin floor", Vector3.zero, new Vector3(width, 0.09f, depth), amber);
            Box(isolation, "Bin edge", new Vector3(0f, 0.1f, depth * 0.48f), new Vector3(width, 0.22f, 0.055f), steel);
            foreach (float side in new[] { -1f, 1f })
                Box(isolation, "Bin side", new Vector3(side * (width * 0.5f - 0.023f), 0.09f, 0f),
                    new Vector3(0.05f, 0.18f, depth - 0.02f), steel);
            var isolationLabel = WorldText(isolation, "Isolation label", new Vector3(-0.25f, 0.43f, 0.14f), 0.52f, 0.22f);
            isolationLabel.text = "LIGHTER ONLY";
            var intake = Zone(isolation, "Isolation volume", new Vector3(0f, 0.23f, 0f),
                new Vector3(width - 0.04f, terminal ? 0.62f : 0.42f, depth - 0.04f));

            var palletPosition = terminal ? new Vector3(-0.61f, 0.12f, -1.34f) : new Vector3(-1.02f, 0.12f, -1.12f);
            float palletWidth = terminal ? 2.52f : 1.64f;
            float palletDepth = terminal ? 1.56f : 1.06f;
            float palletHeight = terminal ? 1.25f : 0.92f;
            var pallet = Child(room, "Storage pallet", palletPosition);
            Box(pallet, "Pallet top", new Vector3(0f, -0.045f, 0f), new Vector3(palletWidth, 0.09f, palletDepth), steel);
            Box(pallet, "Storage marker", new Vector3(0f, 0.003f, palletDepth * 0.48f),
                new Vector3(palletWidth, 0.009f, 0.055f), amber, false);
            var storage = Zone(pallet, "Storage volume", new Vector3(0f, palletHeight * 0.5f, 0.04f),
                new Vector3(palletWidth + 0.04f, palletHeight, palletDepth + 0.07f));
            var label = WorldText(pallet, "Storage capacity", new Vector3(0.63f, 0.85f, 0.46f), 0.8f, 0.26f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            label.text = "STORAGE  0/24";

            var zones = room.gameObject.AddComponent<ShiftZones>();
            zones.Configure(beams, intake, storage, pallet, label);
            if (terminal)
                zones.ConfigureTerminalStorage(new Vector3(0.62f, 0.55f, 0.51f));
            return zones;
        }

        private static BoxCollider Zone(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var volume = Child(parent, name, center).gameObject.AddComponent<BoxCollider>();
            volume.size = size;
            volume.isTrigger = true;
            return volume;
        }

        private static FlightBoard AddFlightBoard(Transform room, Transform rig, Transform belt, Light workLight,
            Material steel, Material amber)
        {
            var departures = Sign(room, "Departures", new Vector3(-0.68f, 2.02f, 1.60f), 1.54f, 0.42f, steel);
            var results = Sign(room, "Pay and performance", new Vector3(1.50f, 1.96f, 1.57f), 1.62f, 0.33f, steel);
            var tutorial = WorldText(room, "Station instructions", new Vector3(-0.60f, 1.38f, 1.57f), 1.40f, 0.30f);
            var alarm = Sign(rig, "Loader alarm sign", new Vector3(-0.54f, 1.72f, -0.03f), 0.98f, 0.29f, steel);
            alarm.text = "LIGHTER DETECTED";
            alarm.color = new Color(1f, 0.36f, 0.20f);
            var aircraft = Child(rig, "Aircraft", new Vector3(0f, 0f, 0f));
            var exterior = Material("Aircraft shell", new Color(0.60f, 0.64f, 0.68f));
            Box(aircraft, "Upper fuselage", new Vector3(0.12f, 2.27f, 2.01f),
                new Vector3(2.85f, 0.55f, 0.34f), exterior, false);
            Box(aircraft, "Lower fuselage", new Vector3(0.12f, 0.72f, 2.03f),
                new Vector3(2.85f, 0.32f, 0.38f), exterior, false);
            var shutter = Box(aircraft, "Cargo shutter", new Vector3(0f, 1.30f, 1.76f),
                new Vector3(1.1f, 0.91f, 0.07f), steel, false).transform;
            var chuteGate = Box(room, "Chute shutter", new Vector3(-0.20f, 2.18f, 0.59f),
                new Vector3(1.23f, 0.23f, 0.05f), steel, false);
            var grab = WorldText(room, "Chute arrow", new Vector3(-0.37f, 2.12f, 0.61f), 0.4f, 0.49f);
            grab.text = "V";
            grab.color = new Color(1f, 0.74f, 0.18f);
            var look = WorldText(room, "Departures arrow", new Vector3(-0.39f, 1.78f, 1.56f), 0.4f, 0.45f);
            look.text = "^";
            look.color = grab.color;
            var footprints = Child(room, "Tutorial footsteps", Vector3.zero);
            for (int index = 1; index <= 8; index++)
            {
                var print = Visual(footprints, "Footstep", PrimitiveType.Sphere,
                    new Vector3(index * 0.34f, 0.007f, index % 2 == 0 ? -0.10f : 0.10f),
                    new Vector3(0.23f, 0.012f, 0.105f), amber);
                print.transform.localRotation = Quaternion.Euler(0f, index % 2 == 0 ? -9f : 9f, 0f);
            }

            var board = room.gameObject.AddComponent<FlightBoard>();
            board.Configure(departures, results, tutorial, alarm, shutter, belt, aircraft, workLight, chuteGate,
                new[] { grab.gameObject, footprints.gameObject, look.gameObject });
            return board;
        }

        private static TMP_Text Sign(Transform root, string name, Vector3 position, float width, float size, Material material)
        {
            Box(root, name + " panel", position + new Vector3(width * 0.5f, -0.15f, 0.035f),
                new Vector3(width + 0.08f, 0.37f, 0.055f), material, false);
            return WorldText(root, name, position, width, size);
        }

        private static GameObject LighterMarker(Material sticker, Material ink)
        {
            const string path = Generated + "/Lighter Sticker.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
                return existing;

            var mark = new GameObject("Lighter Sticker");
            Box(mark.transform, "Sticker", Vector3.zero, new Vector3(0.105f, 0.083f, 0.003f), sticker, false);
            Box(mark.transform, "Lighter body", new Vector3(0, -0.008f, 0.003f),
                new Vector3(0.025f, 0.044f, 0.004f), ink, false);
            Box(mark.transform, "Lighter cap", new Vector3(-0.003f, 0.017f, 0.003f),
                new Vector3(0.022f, 0.010f, 0.004f), ink, false);
            var flame = Box(mark.transform, "Flame symbol", new Vector3(0.005f, 0.028f, 0.003f),
                new Vector3(0.011f, 0.011f, 0.004f), ink, false);
            flame.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var prefab = PrefabUtility.SaveAsPrefabAsset(mark, path);
            UnityEngine.Object.DestroyImmediate(mark);
            return prefab;
        }

        private static ShiftSchedule FirstFlight() => Schedule("KE1207", 9 * 60 + 21,
            new float[] { 5, 14, 24, 32, 39.5f, 44, 47.5f, 51, 54.5f, 58, 61.5f, 65, 68.5f, 72,
                75.5f, 79, 82.5f, 86, 89.5f, 93, 96.5f, 100, 103.5f, 107, 110.5f, 114, 117, 119.1f,
                121.3f, 124.6f, 128, 131.3f, 134.6f, 138, 141.3f, 144.7f, 148 },
            new[] { 4, 9, 14, 19, 24, 30, 35 }, System.Array.Empty<int>());

        private static ShiftSchedule SecondFlight() => Schedule("OZ0341", 9 * 60 + 48,
            new float[] { 2.3f, 5.3f, 8.3f, 11.3f, 14.3f, 17.3f, 20.3f, 23.3f, 26.3f, 29.3f, 32.3f, 35.3f,
                38.3f, 41.3f, 44.3f, 47.3f, 50.3f, 53.3f, 56.3f, 59.3f, 62.3f, 65.3f, 68.3f, 71.3f,
                74.3f, 77.3f, 80.3f, 83.3f, 86.3f, 89.3f, 92.3f, 95.3f, 98.3f, 101.3f, 104.3f, 107.3f,
                110.3f, 113.3f, 116.3f, 119.3f, 120.9f, 123.2f, 125.5f, 127.8f, 130.1f, 132.4f, 134.7f,
                137, 139.3f, 141.6f, 143.9f, 146.2f, 148.5f },
            new[] { 5, 9, 14, 19, 24, 29, 34, 39, 44, 49, 53 },
            new[] { 3, 9, 12, 17, 24, 26, 31, 35, 41, 46, 51 });

        private static ShiftSchedule ThirdFlight() => Schedule("JL0954", 10 * 60 + 17,
            new float[] { 2.1f, 4.85f, 7.6f, 10.35f, 13.1f, 15.85f, 18.6f, 21.35f, 24.1f, 26.85f, 29.6f, 32.35f,
                35.1f, 37.85f, 40.6f, 43.35f, 46.1f, 48.85f, 51.6f, 54.35f, 57.1f, 59.85f, 62.6f, 65.35f,
                68.1f, 70.85f, 73.6f, 76.35f, 79.1f, 81.85f, 84.6f, 87.35f, 90.1f, 92.85f, 95.6f, 98.35f,
                101.1f, 103.85f, 106.6f, 109.35f, 111f, 113.3f, 115.6f, 117.9f, 120.2f, 122.5f, 124.8f,
                127.1f, 129.4f, 131.7f, 134f, 136.3f, 138.6f },
            new[] { 4, 7, 13, 18, 22, 28, 33, 37, 43, 47, 51 },
            new[] { 2, 7, 12, 16, 22, 27, 32, 38, 42, 47, 52 },
            workSeconds: 170, workDistance: 3.5f);

        private static ShiftSchedule Schedule(string flight, int departure, float[] times, int[] heavy, int[] hazards,
            float workSeconds = 180, float workDistance = 3f)
        {
            string path = $"{Generated}/{flight}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ShiftSchedule>(path);
            if (existing != null)
                return existing;
            var drops = new ScheduledBag[times.Length];
            int[] outlets = { 1, 0, 2, 0, 1, 2, 1, 2, 0 };
            float[] rotations = { 28, 171, -33, 97, 5, -120, 58, -160, 12, 112, 184 };
            for (int index = 0; index < times.Length; index++)
            {
                drops[index] = new ScheduledBag
                {
                    Seconds = times[index],
                    Weight = System.Array.IndexOf(heavy, index + 1) >= 0 ? BaggageWeight.Heavy : BaggageWeight.Light,
                    HasLighter = System.Array.IndexOf(hazards, index + 1) >= 0,
                    Outlet = outlets[index % outlets.Length],
                    Yaw = rotations[index % rotations.Length]
                };
            }

            var schedule = ScriptableObject.CreateInstance<ShiftSchedule>();
            schedule.Configure(flight, departure, drops, workSeconds, workDistance);
            AssetDatabase.CreateAsset(schedule, path);
            return schedule;
        }
    }
}
