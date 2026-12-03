using UnityEngine;

namespace Baggage.Editor
{
    public static partial class BeamLabBuilder
    {
        private static void BuildTerminalController(Transform model, BeamHandInput hand, string usage, Material accent)
        {
            var rubber = TerminalRubber;
            var shell = TerminalIvory;
            float side = usage == "LeftHand" ? -1f : 1f;
            var grip = Chamfer(model, "Sculpted grip", new Vector3(0, -0.039f, -0.021f),
                new Vector3(0.047f, 0.096f, 0.051f), 0.011f, shell);
            grip.transform.localRotation = Quaternion.Euler(21f, 0f, 0f);
            Chamfer(model, "Tracking head", new Vector3(0, 0.012f, 0.021f),
                new Vector3(0.060f, 0.041f, 0.085f), 0.014f, shell);
            Chamfer(model, "Face plate", new Vector3(0, 0.032f, 0.023f),
                new Vector3(0.054f, 0.014f, 0.066f), 0.008f, rubber);
            Chamfer(model, "Index trigger", new Vector3(0, -0.025f, 0.055f),
                new Vector3(0.024f, 0.032f, 0.018f), 0.006f, rubber).transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            Chamfer(model, "Grip button", new Vector3(-side * 0.023f, -0.039f, 0.003f),
                new Vector3(0.009f, 0.026f, 0.019f), 0.003f, TerminalInk);
            Detail(model, "Hand color stripe", new Vector3(side * 0.022f, 0.027f, 0.022f),
                new Vector3(0.010f, 0.017f, 0.051f), accent);
            Visual(model, "Thumbstick", PrimitiveType.Cylinder, new Vector3(side * 0.011f, 0.041f, 0.010f),
                new Vector3(0.018f, 0.006f, 0.018f), shell);
            for (int i = 0; i < 2; i++)
                Visual(model, "Face button", PrimitiveType.Cylinder, new Vector3(-side * 0.011f, 0.039f, 0.022f + i * 0.013f),
                    new Vector3(0.010f, 0.003f, 0.010f), i == 0 ? accent : shell);
            Detail(model, "Wrist loop", new Vector3(0, -0.089f, -0.050f), new Vector3(0.018f, 0.018f, 0.005f), rubber);
            BakeTerminalModel(model, $"{TerminalMeshes}/{usage} Controller.asset");

            var white = Material("Terminal Beam Reticle", Color.white, "Universal Render Pipeline/Unlit");
            var dot = Visual(hand.transform, "Beam contact marker", PrimitiveType.Sphere,
                Vector3.zero, Vector3.one * 0.014f, white).GetComponent<Renderer>();
            dot.enabled = false;
            hand.ConfigureReticle(dot, usage);
        }

        private static void BuildTerminalBag(Transform root, BagDesign design, Material shell)
        {
            Vector3 size = design.Size;
            float w = size.x, h = size.y, d = size.z;
            var trim = TerminalRubber;
            var metal = TerminalAlloy;
            var tag = TerminalIvory;
            var seam = TerminalPaint(design.Name + " Piping", Color.Lerp(design.Color, new Color(0.10f, 0.11f, 0.12f), 0.35f));

            switch (design.Shape)
            {
                case ShellShape.Duffle:
                    var canvas = Visual(root, "Rounded canvas", PrimitiveType.Capsule, Vector3.zero,
                        new Vector3(h * 0.90f, w * 0.49f, d * 0.96f), shell);
                    canvas.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                    foreach (float side in new[] { -0.25f, 0.25f })
                    {
                        Visual(root, "Webbing wrap", PrimitiveType.Sphere, new Vector3(w * side, 0, 0),
                            new Vector3(w * 0.12f, h * 0.93f, d * 0.99f), trim);
                        Chamfer(root, "Stitched anchor", new Vector3(w * side, h * 0.17f, d * 0.445f),
                            new Vector3(w * 0.15f, h * 0.24f, 0.015f), 0.006f, seam);
                    }
                    Detail(root, "Long zip", new Vector3(0, h * 0.447f, 0),
                        new Vector3(w * 0.53f, 0.007f, 0.012f), trim);
                    break;
                case ShellShape.Pack:
                    Chamfer(root, "Contoured main pocket", new Vector3(0, 0.003f, -d * 0.08f),
                        new Vector3(w * 0.91f, h * 0.92f, d * 0.82f), Mathf.Min(w, d) * 0.20f, shell);
                    Chamfer(root, "Front zip pocket", new Vector3(0, -h * 0.15f, d * 0.30f),
                        new Vector3(w * 0.72f, h * 0.53f, d * 0.36f), 0.026f, seam);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Chamfer(root, "Shoulder pad", new Vector3(w * side * 0.22f, 0, -d * 0.475f),
                            new Vector3(w * 0.13f, h * 0.73f, 0.024f), 0.009f, trim)
                            .transform.localRotation = Quaternion.Euler(0, 0, -side * 12f);
                        Detail(root, "Webbing and buckle", new Vector3(w * side * 0.27f, -h * 0.17f, d * 0.484f),
                            new Vector3(0.015f, h * 0.37f, 0.006f), trim);
                        Detail(root, "Buckle frame", new Vector3(w * side * 0.27f, -h * 0.10f, d * 0.492f),
                            new Vector3(0.020f, 0.015f, 0.007f), metal);
                    }
                    break;
                case ShellShape.Roller:
                    Chamfer(root, "Moulded two-piece shell", new Vector3(0, h * 0.042f, 0),
                        new Vector3(w * 0.97f, h * 0.83f, d * 0.95f), 0.023f, shell);
                    Chamfer(root, "Zip seam", new Vector3(0, h * 0.041f, -d * 0.12f),
                        new Vector3(w * 0.973f, h * 0.831f, 0.016f), 0.006f, trim);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var wheel = Visual(root, "Wheel and tire", PrimitiveType.Cylinder, new Vector3(w * s * 0.38f, -h * 0.403f, -d * 0.29f),
                            new Vector3(h * 0.20f, w * 0.06f, h * 0.20f), trim);
                        wheel.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                        var hub = Visual(root, "Wheel hub", PrimitiveType.Cylinder, wheel.transform.localPosition + Vector3.right * (s * w * 0.053f),
                            new Vector3(h * 0.112f, 0.004f, h * 0.112f), metal);
                        hub.transform.localRotation = wheel.transform.localRotation;
                        Detail(root, "Retractable rails", new Vector3(w * s * 0.18f, 0, -d * 0.47f),
                            new Vector3(0.010f, h * 0.60f, 0.008f), metal);
                    }
                    for (int rib = -2; rib <= 2; rib++)
                        Chamfer(root, "Pressed front rib", new Vector3(rib * w * 0.145f, h * 0.04f, d * 0.472f),
                            new Vector3(w * 0.046f, h * (0.65f - Mathf.Abs(rib) * 0.05f), 0.014f), 0.004f, seam);
                    break;
                default:
                    bool folio = design.Shape == ShellShape.Folio;
                    bool trunk = design.Shape == ShellShape.Trunk;
                    Chamfer(root, "Main case", Vector3.zero,
                        new Vector3(w * 0.97f, h * 0.91f, d * 0.94f), folio ? 0.021f : 0.014f, shell);
                    Chamfer(root, folio ? "Document sleeve" : "Gasket line",
                        folio ? new Vector3(0, -h * 0.11f, d * 0.446f) : new Vector3(0, h * 0.20f, 0),
                        folio ? new Vector3(w * 0.84f, h * 0.51f, d * 0.10f) : new Vector3(w * 0.97f, 0.017f, d * 0.96f), 0.006f, trim);
                    foreach (float s in new[] { -0.29f, 0.29f })
                    {
                        if (folio)
                        {
                            Detail(root, "Sleeve stitched edge", new Vector3(s * w, -h * 0.13f, d * 0.499f),
                                new Vector3(0.004f, h * 0.37f, 0.003f), seam);
                            continue;
                        }
                        Chamfer(root, "Toggle latch", new Vector3(s * w, h * 0.20f, d * 0.482f),
                            new Vector3(w * 0.16f, h * 0.23f, 0.018f), 0.005f, trunk ? metal : trim);
                        Detail(root, "Latch pin", new Vector3(s * w, h * 0.228f, d * 0.533f),
                            new Vector3(w * 0.10f, 0.006f, 0.003f), trunk ? trim : metal);
                        Detail(root, "Stamped base corner", new Vector3(s * w * 1.38f, -h * 0.36f, d * 0.455f),
                            new Vector3(w * 0.12f, h * 0.15f, 0.020f), seam);
                    }
                    break;
            }

            foreach (float side in new[] { -0.18f, 0.18f })
                Chamfer(root, "Handle mount", new Vector3(w * side, h * 0.45f, 0),
                    new Vector3(0.026f, 0.025f, d * 0.18f), 0.006f, trim);
            Chamfer(root, "Carry handle", new Vector3(0, h * 0.52f, 0),
                new Vector3(w * 0.47f, 0.018f, d * 0.125f), 0.006f, trim);
            Detail(root, "Routing tag", new Vector3(w * 0.25f, h * 0.19f, d * 0.50f),
                new Vector3(0.027f, 0.044f, 0.006f), tag, -8f);
            for (int stripe = 0; stripe < 3; stripe++)
                Detail(root, "Routing tag stripe", new Vector3(w * 0.25f + (stripe - 1) * 0.0055f, h * 0.19f, d * 0.52f),
                    new Vector3(0.0025f, 0.024f, 0.003f), trim, -8f);
        }
    }
}
