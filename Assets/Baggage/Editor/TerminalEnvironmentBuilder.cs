using TMPro;
using UnityEngine;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private static void FinishTerminal(Transform room,
            (WorkshopPath Route, BeltLoader Loader, Transform Rig, Transform Belt) equipment,
            FlightBoard board, ShiftSession session, Light workLight)
        {
            equipment.Route.EnableAnalogMovement();
            session.EnableGuidedStart();
            board.UseTerminalDisplay();
            workLight.color = new Color(0.94f, 0.97f, 1f);
            workLight.intensity = 1.33f;
            RenderSettings.ambientLight = new Color(0.60f, 0.65f, 0.70f);

            room.Find("Floor").GetComponent<Renderer>().sharedMaterial = TerminalPaint("Floor", new Color(0.36f, 0.42f, 0.47f));
            room.Find("Cargo wall").GetComponent<Renderer>().sharedMaterial = TerminalInk;
            BuildTerminalInterior(room);
            BuildTerminalChute(room);
            BuildTerminalLoader(equipment.Rig, equipment.Belt, equipment.Loader);
            BuildTerminalAircraft(equipment.Rig.Find("Aircraft"));
            BuildTerminalSigns(room, equipment.Rig);
        }

        private static void BuildTerminalInterior(Transform room)
        {
            var interior = Child(room, "Hangar structure", Vector3.zero);
            var ink = TerminalInk;
            var teal = TerminalTeal;
            var ivory = TerminalIvory;
            var steel = TerminalPaint("Steel Blue", new Color(0.29f, 0.41f, 0.50f));
            Detail(interior, "Ceiling", new Vector3(1.4f, 3.58f, 0.76f), new Vector3(7.0f, 0.12f, 6.3f), ink);
            Detail(interior, "Rear wall", new Vector3(1.4f, 1.77f, -2.04f), new Vector3(7f, 3.56f, 0.12f), steel);
            Detail(interior, "Left return wall", new Vector3(-1.95f, 1.78f, 0.71f), new Vector3(0.12f, 3.57f, 5.5f), steel);
            Detail(interior, "Right return wall", new Vector3(5.26f, 1.78f, 0.71f), new Vector3(0.12f, 3.57f, 5.5f), steel);

            for (int panel = 0; panel < 12; panel++)
            {
                float x = -1.70f + panel * 0.57f;
                Detail(interior, "Corrugated wall cladding", new Vector3(x, 2.41f, 3.32f),
                    new Vector3(0.555f, 1.78f, 0.085f), panel % 3 == 0 ? teal : steel);
                Detail(interior, "Lower steel skirt", new Vector3(x, 0.51f, 3.30f),
                    new Vector3(0.557f, 1f, 0.10f), teal);
                Detail(interior, "Cladding rib", new Vector3(x - 0.21f, 2.39f, 3.255f),
                    new Vector3(0.037f, 1.77f, 0.08f), ink);
            }

            for (int frame = 0; frame < 5; frame++)
            {
                float x = -1.58f + frame * 1.63f;
                Detail(interior, "Portal steel", new Vector3(x, 1.68f, 3.18f), new Vector3(0.16f, 3.36f, 0.23f), ink);
                Detail(interior, "Ceiling truss", new Vector3(x, 3.30f, 0.70f), new Vector3(0.21f, 0.20f, 5.14f), steel);
                Detail(interior, "Recessed work light", new Vector3(x + 0.38f, 3.35f, 0.64f),
                    new Vector3(0.19f, 0.11f, 1.86f), ivory);
            }

            Detail(interior, "Observation window header", new Vector3(-1.86f, 2.51f, 0.95f),
                new Vector3(0.09f, 0.15f, 2.42f), ink);
            for (int pane = 0; pane < 4; pane++)
            {
                float z = 0.09f + pane * 0.57f;
                Detail(interior, "Inspection glazing frame", new Vector3(-1.86f, 1.99f, z),
                    new Vector3(0.13f, 0.96f, 0.55f), ink);
                Detail(interior, "Inspection glazing", new Vector3(-1.78f, 1.99f, z),
                    new Vector3(0.05f, 0.82f, 0.43f), TerminalPaint("Window Blue", new Color(0.41f, 0.61f, 0.70f)));
                Detail(interior, "Glazing reflection", new Vector3(-1.75f, 2.27f, z),
                    new Vector3(0.012f, 0.033f, 0.42f), TerminalAlloy);
            }

            for (int tile = 0; tile < 8; tile++)
            {
                float x = -1.43f + tile * 0.82f;
                Detail(interior, "Concrete expansion joint", new Vector3(x, 0.001f, 1.63f),
                    new Vector3(0.011f, 0.002f, 3.37f), ink);
            }

            foreach (float side in new[] { -0.46f, 0.46f })
            {
                Detail(interior, "Pedestrian lane edge", new Vector3(1.68f, 0.004f, side),
                    new Vector3(3.92f, 0.008f, 0.025f), TerminalAmber);
                Detail(interior, "Metal floor channel", new Vector3(1.58f, 0.005f, side * 1.43f),
                    new Vector3(3.85f, 0.009f, 0.073f), ink);
            }
            for (int stripe = 0; stripe < 10; stripe++)
                Detail(interior, "Chute boundary marking", new Vector3(-0.92f + stripe * 0.161f, 0.008f, 0.52f),
                    new Vector3(0.082f, 0.007f, 0.13f), TerminalAmber);
            for (int index = 0; index < 3; index++)
            {
                float x = 0.97f + index * 0.82f;
                foreach (float s in new[] { -1f, 1f })
                    Box(interior, "Lane direction", new Vector3(x, 0.008f, s * 0.059f),
                        new Vector3(0.17f, 0.008f, 0.028f), ivory, false)
                        .transform.localRotation = Quaternion.Euler(0, s * 38f, 0);
            }
            BakeTerminalModel(interior);
        }

        private static void BuildTerminalChute(Transform room)
        {
            var existing = room.Find("Chute");
            existing.Find("Overhead chute").GetComponent<Renderer>().enabled = false;
            var chute = Child(existing, "Sorter casing", new Vector3(-0.20f, 2.38f, 0.84f));
            Chamfer(chute, "Formed sheet-metal gantry", new Vector3(0, 0.12f, 0.025f),
                new Vector3(1.46f, 0.43f, 0.69f), 0.065f, TerminalTeal);
            Detail(chute, "Front steel fascia", new Vector3(0, 0.095f, -0.314f),
                new Vector3(1.43f, 0.23f, 0.064f), TerminalInk);
            Detail(chute, "Exposed drive rail", new Vector3(0, -0.045f, -0.293f),
                new Vector3(1.37f, 0.048f, 0.04f), TerminalAlloy);
            Detail(chute, "Rubber mouth", new Vector3(0, -0.10f, 0.026f),
                new Vector3(1.37f, 0.092f, 0.43f), TerminalRubber);
            foreach (float x in new[] { -0.63f, -0.28f, 0.11f, 0.61f })
            {
                Detail(chute, "Outlet separator", new Vector3(x, -0.155f, 0.021f),
                    new Vector3(0.049f, 0.17f, 0.53f), TerminalAlloy);
                Detail(chute, "Suspension", new Vector3(x, 0.62f, 0.16f),
                    new Vector3(0.075f, 0.85f, 0.13f), TerminalInk);
            }

            for (int slot = 0; slot < 22; slot++)
                Detail(chute, "Motor vent", new Vector3(-0.65f + slot * 0.062f, 0.137f, -0.352f),
                    new Vector3(0.028f, 0.049f, 0.014f), TerminalAlloy, -18f);
            BakeTerminalModel(chute);

            var gate = room.Find("Chute shutter");
            gate.GetComponent<Renderer>().sharedMaterial = TerminalTeal;
            var closed = WorldText(room, "Chute closed lettering", new Vector3(-0.53f, 2.204f, 0.558f), 0.68f, 0.21f);
            closed.text = "<b>SORTER CLOSED</b>";
            closed.transform.SetParent(gate, true);
            Detail(room, "Sorter stencil plaque", new Vector3(-0.20f, 2.49f, 0.485f),
                new Vector3(1.03f, 0.145f, 0.022f), DisplayGlass);
            var bay = WorldText(room, "Sorter identification", new Vector3(-0.675f, 2.548f, 0.467f), 1.0f, 0.58f);
            bay.text = "<b>UNLOAD</b>  /  SORTER 03";
        }

        private static void BuildTerminalLoader(Transform rig, Transform belt, BeltLoader loader)
        {
            rig.Find("Loader alarm sign panel").gameObject.SetActive(false);
            var intake = rig.Find("Intake volume").GetComponent<BoxCollider>();
            intake.size = new Vector3(0.92f, 0.60f, 0.60f);

            rig.Find("Belt base").GetComponent<Renderer>().enabled = false;
            belt.Find("Belt").GetComponent<Renderer>().sharedMaterial = TerminalRubber;
            var conveyors = Child(belt, "Rollers and belt guards", Vector3.zero);
            for (int index = 0; index < 21; index++)
            {
                bool driveRoller = index % 7 == 0;
                Detail(conveyors, driveRoller ? "Drive roller" : "Belt cleat",
                    new Vector3(0, 0.053f, -0.037f + index * 0.091f),
                    new Vector3(0.83f, driveRoller ? 0.021f : 0.007f, driveRoller ? 0.048f : 0.018f),
                    driveRoller ? TerminalAlloy : TerminalInk);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Detail(conveyors, "Brushed guard rail", new Vector3(side * 0.459f, 0.116f, 0.88f),
                    new Vector3(0.070f, 0.040f, 1.99f), TerminalAlloy);
                for (int index = 0; index < 9; index++)
                    Detail(conveyors, "Side panel fastener", new Vector3(side * 0.500f, 0.035f, 0.02f + index * 0.208f),
                        new Vector3(0.016f, 0.026f, 0.031f), TerminalAlloy);
                Detail(conveyors, "Intake edge marker", new Vector3(side * 0.413f, 0.087f, 0.18f),
                    new Vector3(0.050f, 0.018f, 0.58f), TerminalAmber);
            }
            for (int index = -4; index <= 4; index++)
                Detail(conveyors, "Intake boundary", new Vector3(index * 0.095f, 0.081f, -0.055f),
                    new Vector3(0.065f, 0.012f, 0.033f), TerminalAmber);
            BakeTerminalModel(conveyors);

            var chassis = Child(rig, "Loader chassis and gantry", Vector3.zero);
            Chamfer(chassis, "Drive housing", new Vector3(0, 0.36f, 0.74f),
                new Vector3(0.78f, 0.54f, 1.10f), 0.08f, TerminalTeal);
            foreach (float side in new[] { -0.31f, 0.31f })
            {
                Chamfer(chassis, "Hydraulic leg", new Vector3(side, 0.36f, 0.19f),
                    new Vector3(0.10f, 0.66f, 0.16f), 0.03f, TerminalAlloy);
                Detail(chassis, "Anchor foot", new Vector3(side, 0.03f, 0.19f),
                    new Vector3(0.19f, 0.066f, 0.25f), TerminalInk);
            }
            for (int index = -4; index <= 4; index++)
                Detail(chassis, "Caution stripe", new Vector3(index * 0.078f, 0.34f, 0.185f),
                    new Vector3(0.045f, 0.17f, 0.012f), TerminalAmber, -24f);
            BakeTerminalModel(chassis);

            Detail(rig, "Intake display post", new Vector3(-0.69f, 0.74f, 0.66f),
                new Vector3(0.11f, 1.50f, 0.13f), TerminalTeal);
            Chamfer(rig, "Intake display housing", new Vector3(-0.78f, 1.47f, 0.60f),
                new Vector3(0.67f, 0.28f, 0.11f), 0.026f, TerminalAlloy);
            var displayHousing = rig.Find("Intake display housing");
            // The display housing shares the loader's baked render material.
            var displayMesh = Child(rig, "Display pedestal", Vector3.zero);
            displayHousing.SetParent(displayMesh, true);
            BakeTerminalModel(displayMesh);
            Detail(rig, "Intake display glass", new Vector3(-0.78f, 1.47f, 0.540f),
                new Vector3(0.63f, 0.23f, 0.019f), DisplayGlass);
            var state = WorldText(rig, "Loader status", new Vector3(-1.076f, 1.560f, 0.526f), 0.59f, 0.55f);
            state.text = "<b>STAND BY</b>";
            var feedback = WorldText(rig, "Loader feedback", new Vector3(-1.076f, 1.478f, 0.526f), 0.59f, 0.38f);
            feedback.rectTransform.sizeDelta = new Vector2(0.59f, 0.12f);
            var speaker = Child(rig, "Loader feedback speaker", new Vector3(0f, 1.13f, 0.10f)).gameObject.AddComponent<AudioSource>();
            speaker.spatialBlend = 1;
            speaker.playOnAwake = false;
            speaker.minDistance = 0.7f;
            speaker.maxDistance = 5f;
            rig.gameObject.AddComponent<TerminalLoaderFeedback>().Configure(loader, state, feedback, speaker);
        }

        private static void BuildTerminalAircraft(Transform aircraft)
        {
            aircraft.Find("Upper fuselage").gameObject.SetActive(false);
            aircraft.Find("Lower fuselage").gameObject.SetActive(false);
            var shell = Child(aircraft, "Aircraft skin, frames and windows", Vector3.zero);
            Visual(shell, "Aircraft fuselage", PrimitiveType.Sphere, new Vector3(0.3f, 1.78f, 3.10f),
                new Vector3(5.5f, 2.24f, 2.38f), TerminalIvory);
            Visual(shell, "Aircraft belly", PrimitiveType.Sphere, new Vector3(0.33f, 1.21f, 3.11f),
                new Vector3(5.05f, 1.13f, 2.15f), TerminalTeal);
            Detail(shell, "Cargo door header", new Vector3(0f, 1.86f, 1.87f),
                new Vector3(1.33f, 0.16f, 0.19f), TerminalAlloy);
            Detail(shell, "Cargo bay black floor", new Vector3(0f, 0.83f, 1.95f),
                new Vector3(1.25f, 0.15f, 0.42f), TerminalRubber);
            Detail(shell, "Cargo bay recess", new Vector3(0f, 1.33f, 1.96f),
                new Vector3(1.13f, 0.91f, 0.05f), TerminalInk);
            foreach (float side in new[] { -0.64f, 0.64f })
            {
                Chamfer(shell, "Cargo door jamb", new Vector3(side, 1.34f, 1.86f),
                    new Vector3(0.15f, 1.05f, 0.17f), 0.057f, TerminalAlloy);
                Detail(shell, "Door seal", new Vector3(side * 0.87f, 1.34f, 1.816f),
                    new Vector3(0.034f, 0.91f, 0.037f), TerminalRubber);
            }
            for (int index = -3; index <= 4; index++)
            {
                float x = index * 0.36f;
                float z = 2.005f + 0.06f * index * index;
                var window = Chamfer(shell, "Passenger window gasket", new Vector3(x, 2.33f, z),
                    new Vector3(0.18f, 0.24f, 0.11f), 0.049f, TerminalInk);
                window.transform.localRotation = Quaternion.Euler(0f, -index * 7f, 0f);
                Chamfer(shell, "Passenger glazing", new Vector3(x, 2.35f, z - 0.055f),
                    new Vector3(0.128f, 0.16f, 0.035f), 0.019f, TerminalTeal);
            }
            BakeTerminalModel(shell);

            var shutter = aircraft.Find("Cargo shutter");
            shutter.GetComponent<Renderer>().sharedMaterial = TerminalInk;
            var shutterTrim = Child(aircraft, "Cargo shutter cladding", Vector3.zero);
            shutterTrim.SetParent(shutter, true);
            shutterTrim.position = shutter.position;
            for (int index = -4; index <= 4; index++)
                Detail(shutterTrim, "Shutter stiffener", new Vector3(0f, 0.099f * index, -0.042f),
                    new Vector3(1.06f, 0.018f, 0.015f), TerminalAlloy);
            BakeTerminalModel(shutterTrim);
        }

        private static Material DisplayGlass => Material("Terminal Display Glass",
            new Color(0.047f, 0.092f, 0.12f), "Universal Render Pipeline/Unlit");

        private static void BuildTerminalSigns(Transform room, Transform rig)
        {
            Detail(room, "Gate identity fascia", new Vector3(0.10f, 2.82f, 3.06f), new Vector3(2.85f, 0.35f, 0.18f), TerminalTeal);
            var title = WorldText(room, "Wall gate identification", new Vector3(-1.18f, 2.96f, 2.96f), 2.56f, 1.60f);
            title.text = "<b>BAGGAGE</b>  <color=#FFC161>/ B03</color>";

            Vector3 departuresCenter = new(-0.46f, 2.19f, 2.99f);
            SetPanel(room.Find("Departures panel"), departuresCenter, new Vector3(1.87f, 0.40f, 0.07f));
            FrameDisplay(room, departuresCenter, 1.87f, 0.40f, "Departures");
            PlaceText(room.Find("Departures").GetComponent<TMP_Text>(), new Vector3(-1.28f, 2.35f, 2.944f), 1.65f, 0.87f);

            Vector3 resultsCenter = new(1.27f, 2.19f, 2.99f);
            SetPanel(room.Find("Pay and performance panel"), resultsCenter, new Vector3(1.43f, 0.40f, 0.07f));
            FrameDisplay(room, resultsCenter, 1.43f, 0.40f, "Pay");
            PlaceText(room.Find("Pay and performance").GetComponent<TMP_Text>(), new Vector3(0.625f, 2.35f, 2.944f), 1.33f, 0.65f);

            Vector3 briefingCenter = new(-0.46f, 1.68f, 2.99f);
            Detail(room, "Shift briefing panel", briefingCenter, new Vector3(1.87f, 0.46f, 0.07f), DisplayGlass);
            FrameDisplay(room, briefingCenter, 1.87f, 0.46f, "Briefing");
            PlaceText(room.Find("Station instructions").GetComponent<TMP_Text>(), new Vector3(-1.28f, 1.873f, 2.944f), 1.68f, 0.66f);

            Vector3 controlsCenter = new(1.27f, 1.68f, 2.99f);
            var controls = Sign(room, "Quick reference", new Vector3(0.625f, 1.87f, 2.944f), 1.31f, 0.62f, DisplayGlass);
            controls.text = "<b>TRIGGERS</b>  Heavy bags use both\n<b>LEFT STICK</b>  Move / click for comfort\n<b>HOLD B</b>  Restart shift";
            SetPanel(room.Find("Quick reference panel"), controlsCenter, new Vector3(1.43f, 0.46f, 0.07f));
            FrameDisplay(room, controlsCenter, 1.43f, 0.46f, "Controls");

            var isolation = rig.Find("Lighter isolation bin");
            var isolationLabel = isolation.Find("Isolation label").GetComponent<TMP_Text>();
            PlaceText(isolationLabel, new Vector3(-0.235f, 0.020f, -0.275f), 0.50f, 0.45f);
            isolationLabel.text = "<b>LIGHTERS ONLY</b>";
            var tally = rig.Find("Loading tally").GetComponent<TMP_Text>();
            PlaceText(tally, new Vector3(0.54f, 1.49f, -0.095f), 0.40f, 0.42f);
            Detail(isolation, "Isolation bin front fascia", new Vector3(0, -0.008f, -0.25f),
                new Vector3(0.57f, 0.13f, 0.025f), TerminalInk);
            for (int stripe = -3; stripe <= 3; stripe++)
                Detail(isolation, "Isolation caution marking", new Vector3(stripe * 0.069f, 0f, -0.271f),
                    new Vector3(0.039f, 0.089f, 0.007f), TerminalAmber, -18f);

            var pallet = room.Find("Storage pallet");
            for (int slat = -3; slat <= 3; slat++)
                Detail(pallet, "Storage deck slat", new Vector3(slat * 0.225f, 0.003f, 0f),
                    new Vector3(0.199f, 0.013f, 1.01f), TerminalPaint("Storage Deck", new Color(0.59f, 0.50f, 0.36f)));
            Detail(pallet, "Storage capacity placard", new Vector3(0.24f, 0.71f, 0.393f),
                new Vector3(0.84f, 0.35f, 0.048f), TerminalInk);

            static void SetPanel(Transform panel, Vector3 center, Vector3 size)
            {
                panel.localPosition = center;
                panel.localScale = size;
                panel.GetComponent<Renderer>().sharedMaterial = DisplayGlass;
            }

            static void PlaceText(TMP_Text text, Vector3 position, float width, float size)
            {
                text.transform.localPosition = position;
                text.rectTransform.sizeDelta = new Vector2(width, 0.44f);
                text.fontSize = size;
            }

            static void FrameDisplay(Transform parent, Vector3 center, float width, float height, string label)
            {
                Detail(parent, label + " steel housing", center + Vector3.forward * 0.08f,
                    new Vector3(width + 0.078f, height + 0.065f, 0.19f), TerminalInk);
                Detail(parent, label + " amber strip", center + new Vector3(-width / 2f + 0.021f, 0, -0.043f),
                    new Vector3(0.020f, height - 0.030f, 0.014f), TerminalAmber);
            }
        }
    }
}
