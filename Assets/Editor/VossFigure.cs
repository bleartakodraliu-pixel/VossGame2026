using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using K = Voss.EditorTools.VossBuildKit;

namespace Voss.EditorTools
{
    /// <summary>
    /// Edwin Voss as a full 3D character. The body is not assembled from primitives: every part is a
    /// smooth lofted mesh (elliptical cross-sections along a path) with human proportions - tapered
    /// legs with knees and calves, a tailcoat torso with chest, waist and shoulders, arms with elbows,
    /// gloved hands with a thumb, a shaped head with brow, nose, ears and moustache, a standing cape
    /// collar, coat tails, a cape with red lining and a top hat. Feet at local y 0, faces +z, ~1.83 m
    /// tall (2 m with the hat). Meshes are saved under VossGenerated/Meshes so scenes keep them.
    /// </summary>
    public static class VossFigure
    {
        private const string MeshFolder = K.GeneratedFolder + "/Meshes";
        private static Material skin, suit, satin, cape, capeLining, shirt, glove, bow, hair, shoe, band, eyeWhite, iris, lips;

        private static void LoadMaterials()
        {
            skin = K.Lit("VossSkin", new Color(0.74f, 0.58f, 0.48f), 0f, 0.38f);
            suit = K.Lit("VossSuit", new Color(0.045f, 0.045f, 0.055f), 0f, 0.32f);
            satin = K.Lit("VossLapel", new Color(0.03f, 0.03f, 0.035f), 0.1f, 0.75f);
            cape = K.Lit("VossCape", new Color(0.025f, 0.025f, 0.035f), 0f, 0.28f);
            capeLining = K.Lit("VossCapeLining", new Color(0.42f, 0.04f, 0.05f), 0f, 0.55f);
            shirt = K.Lit("VossShirt", new Color(0.86f, 0.84f, 0.78f), 0f, 0.3f);
            glove = K.Lit("VossGlove", new Color(0.9f, 0.89f, 0.85f), 0f, 0.25f);
            bow = K.Lit("VossBowTie", new Color(0.5f, 0.05f, 0.06f), 0f, 0.45f);
            hair = K.Lit("VossHair", new Color(0.08f, 0.065f, 0.06f), 0f, 0.35f);
            shoe = K.Lit("VossShoe", new Color(0.02f, 0.02f, 0.022f), 0f, 0.85f);
            band = K.Lit("VossHatBand", new Color(0.36f, 0.05f, 0.06f), 0f, 0.5f);
            eyeWhite = K.Lit("VossEyeWhite", new Color(0.86f, 0.84f, 0.8f), 0f, 0.7f);
            iris = K.Lit("VossEye", new Color(0.05f, 0.04f, 0.035f), 0f, 0.9f);
            lips = K.Lit("VossLips", new Color(0.52f, 0.33f, 0.3f), 0f, 0.4f);
        }

        // Tailcoat torso: height, half-width, half-depth, depth offset. Overlays (shirt, lapels, tails)
        // are laid on this same surface so they follow its shape.
        private static readonly float[] TorsoY = { 0.84f, 0.92f, 1.02f, 1.1f, 1.2f, 1.3f, 1.38f, 1.43f, 1.47f, 1.5f };
        private static readonly float[] TorsoX = { 0.165f, 0.17f, 0.16f, 0.155f, 0.17f, 0.185f, 0.19f, 0.175f, 0.12f, 0.06f };
        private static readonly float[] TorsoZ = { 0.105f, 0.11f, 0.105f, 0.1f, 0.112f, 0.118f, 0.115f, 0.1f, 0.08f, 0.055f };
        private static readonly float[] TorsoC = { -0.005f, 0f, 0f, 0.005f, 0.01f, 0.01f, 0f, -0.005f, -0.01f, -0.01f };

        // Head: height, half-width, half-depth, depth offset (chin to crown).
        private static readonly float[] HeadY = { 1.565f, 1.575f, 1.595f, 1.62f, 1.65f, 1.69f, 1.73f, 1.77f, 1.8f, 1.825f, 1.84f };
        private static readonly float[] HeadX = { 0.012f, 0.035f, 0.055f, 0.068f, 0.074f, 0.079f, 0.083f, 0.081f, 0.07f, 0.045f, 0.012f };
        private static readonly float[] HeadZ = { 0.012f, 0.03f, 0.055f, 0.075f, 0.088f, 0.097f, 0.1f, 0.097f, 0.084f, 0.055f, 0.015f };
        private static readonly float[] HeadC = { 0.045f, 0.04f, 0.03f, 0.02f, 0.012f, 0.006f, 0f, -0.005f, -0.008f, -0.01f, -0.01f };

        /// <summary>Fills an existing group with the figure's parts, feet at local y 0.</summary>
        public static void Populate(Transform t)
        {
            LoadMaterials();
            K.EnsureFolder(MeshFolder);

            foreach (float s in new[] { -1f, 1f })
            {
                string side = s < 0f ? "L" : "R";
                // Trouser leg: hip, thigh, knee, calf, ankle (slight forward knee, back-set calf).
                Loft(t, "Leg", "Leg" + side, new[]
                {
                    P(s * 0.095f, 0.95f, 0f), P(s * 0.098f, 0.8f, 0.005f), P(s * 0.1f, 0.62f, 0.01f), P(s * 0.1f, 0.5f, 0.016f),
                    P(s * 0.1f, 0.33f, 0f), P(s * 0.1f, 0.16f, -0.005f), P(s * 0.1f, 0.07f, -0.005f),
                }, new[] { R(0.088f, 0.092f), R(0.08f, 0.085f), R(0.068f, 0.072f), R(0.06f, 0.063f), R(0.058f, 0.064f), R(0.05f, 0.054f), R(0.054f, 0.058f) },
                    suit, Vector3.right, capEnd: true);
                // Shoe: heel to pointed toe, flat underneath.
                Loft(t, "Shoe", "Shoe" + side, new[]
                {
                    P(s * 0.1f, 0.045f, -0.065f), P(s * 0.1f, 0.05f, -0.01f), P(s * 0.1f, 0.045f, 0.07f), P(s * 0.1f, 0.032f, 0.14f), P(s * 0.1f, 0.022f, 0.18f),
                }, new[] { R(0.045f, 0.04f), R(0.05f, 0.046f), R(0.044f, 0.048f), R(0.028f, 0.04f), R(0.012f, 0.018f) },
                    shoe, Vector3.up, capStart: true, capEnd: true);
            }

            // Tailcoat torso.
            var torso = new Vector3[TorsoY.Length];
            var torsoR = new Vector2[TorsoY.Length];
            for (int i = 0; i < TorsoY.Length; i++) { torso[i] = P(0f, TorsoY[i], TorsoC[i]); torsoR[i] = R(TorsoX[i], TorsoZ[i]); }
            Loft(t, "Torso", "Torso", torso, torsoR, suit, Vector3.right, capStart: true, capEnd: true);

            // Shirt front in the V of the coat, satin lapels either side, two studs.
            Overlay(t, "Shirt", "Shirt", 1.12f, 1.47f, 0.004f, y => 90f - Mathf.Lerp(5f, 32f, Mathf.InverseLerp(1.12f, 1.47f, y)), y => 90f + Mathf.Lerp(5f, 32f, Mathf.InverseLerp(1.12f, 1.47f, y)), shirt);
            Overlay(t, "Lapel", "LapelL", 1.14f, 1.46f, 0.008f, y => 90f + Mathf.Lerp(5f, 32f, Mathf.InverseLerp(1.12f, 1.47f, y)), y => 90f + Mathf.Lerp(18f, 50f, Mathf.InverseLerp(1.12f, 1.47f, y)), satin);
            Overlay(t, "Lapel", "LapelR", 1.14f, 1.46f, 0.008f, y => 90f - Mathf.Lerp(18f, 50f, Mathf.InverseLerp(1.12f, 1.47f, y)), y => 90f - Mathf.Lerp(5f, 32f, Mathf.InverseLerp(1.12f, 1.47f, y)), satin);
            foreach (float sy in new[] { 1.26f, 1.34f })
                K.Prim(t, "Stud", PrimitiveType.Sphere, new Vector3(0f, sy, TorsoSurfaceZ(sy) + 0.005f), Vector3.one * 0.012f, iris, false);

            // Coat tails: two panels hanging behind, double-sided.
            foreach (var tail in new[] { new Vector2(200f, 262f), new Vector2(278f, 340f) })
            {
                string id = tail.x < 270f ? "TailL" : "TailR";
                // Listed bottom to top: arcs are measured with the path running upward (90 = front).
                var c = new[] { P(0f, 0.55f, -0.035f), P(0f, 0.66f, -0.025f), P(0f, 0.86f, -0.01f), P(0f, 1.06f, 0f) };
                var r = new[] { R(0.16f, 0.12f), R(0.168f, 0.122f), R(0.172f, 0.118f), R(0.163f, 0.108f) };
                float narrow = (tail.y - tail.x) * 0.25f;
                var a0 = new[] { tail.x + narrow, tail.x + narrow * 0.4f, tail.x, tail.x };
                var a1 = new[] { tail.y - narrow, tail.y - narrow * 0.4f, tail.y, tail.y };
                Loft(t, "Tail", id, c, r, suit, Vector3.right, arcStart: a0, arcEnd: a1, doubleSided: true);
            }

            // Arms: shoulder (deltoid), upper arm, elbow, forearm, wrist; relaxed, hands slightly forward.
            foreach (float s in new[] { -1f, 1f })
            {
                string side = s < 0f ? "L" : "R";
                Loft(t, "Arm", "Arm" + side, new[]
                {
                    P(s * 0.13f, 1.45f, -0.005f), P(s * 0.19f, 1.418f, 0f), P(s * 0.222f, 1.33f, 0f), P(s * 0.238f, 1.14f, 0f),
                    P(s * 0.252f, 0.99f, 0.03f), P(s * 0.262f, 0.885f, 0.058f),
                }, new[] { R(0.03f, 0.03f), R(0.062f, 0.064f), R(0.058f, 0.058f), R(0.051f, 0.049f), R(0.047f, 0.045f), R(0.043f, 0.041f) },
                    suit, Vector3.forward, capStart: true); // forward: the shoulder runs along x, so x is no stable reference
                Loft(t, "Cuff", "Cuff" + side, new[] { P(s * 0.262f, 0.9f, 0.056f), P(s * 0.264f, 0.862f, 0.066f) },
                    new[] { R(0.043f, 0.045f), R(0.04f, 0.042f) }, shirt, Vector3.right, capEnd: true);
                // White gloved hand: wrist, palm, knuckles, fingers, fingertips; palm turned to the body.
                Loft(t, "Hand", "Hand" + side, new[]
                {
                    P(s * 0.264f, 0.875f, 0.064f), P(s * 0.268f, 0.83f, 0.074f), P(s * 0.27f, 0.785f, 0.079f), P(s * 0.27f, 0.74f, 0.077f), P(s * 0.268f, 0.716f, 0.073f),
                }, new[] { R(0.03f, 0.036f), R(0.024f, 0.046f), R(0.021f, 0.045f), R(0.016f, 0.037f), R(0.006f, 0.016f) },
                    glove, Vector3.right, capEnd: true);
                Loft(t, "Thumb", "Thumb" + side, new[] { P(s * 0.252f, 0.85f, 0.088f), P(s * 0.248f, 0.818f, 0.103f), P(s * 0.248f, 0.797f, 0.106f) },
                    new[] { R(0.014f, 0.014f), R(0.011f, 0.012f), R(0.005f, 0.005f) }, glove, Vector3.right, capEnd: true);
            }

            // Neck, shirt collar and bow tie.
            Loft(t, "Neck", "Neck", new[] { P(0f, 1.47f, -0.005f), P(0f, 1.6f, 0.005f) }, new[] { R(0.055f, 0.058f), R(0.05f, 0.054f) }, skin, Vector3.right);
            Loft(t, "Collar", "Collar", new[] { P(0f, 1.49f, 0.002f), P(0f, 1.538f, 0.004f) }, new[] { R(0.064f, 0.066f), R(0.061f, 0.063f) }, shirt, Vector3.right, doubleSided: true);
            foreach (float s in new[] { -1f, 1f })
                Loft(t, "Bow", s < 0f ? "BowL" : "BowR", new[] { P(s * 0.058f, 1.502f, 0.066f), P(s * 0.032f, 1.502f, 0.07f), P(s * 0.008f, 1.502f, 0.073f) },
                    new[] { R(0.024f, 0.007f), R(0.016f, 0.008f), R(0.008f, 0.007f) }, bow, Vector3.up, capStart: true, capEnd: true);
            K.Prim(t, "BowKnot", PrimitiveType.Sphere, new Vector3(0f, 1.502f, 0.074f), new Vector3(0.018f, 0.016f, 0.012f), bow, false);

            // Head.
            var head = new Vector3[HeadY.Length];
            var headR = new Vector2[HeadY.Length];
            for (int i = 0; i < HeadY.Length; i++) { head[i] = P(0f, HeadY[i], HeadC[i]); headR[i] = R(HeadX[i], HeadZ[i]); }
            Loft(t, "Head", "Head", head, headR, skin, Vector3.right, capStart: true, capEnd: true);
            // Hair: the head's own shape a little larger, leaving the face open.
            var hairC = new List<Vector3>();
            var hairR = new List<Vector2>();
            for (int i = 3; i < HeadY.Length; i++) { hairC.Add(P(0f, HeadY[i] + 0.004f, HeadC[i] - 0.004f)); hairR.Add(R(HeadX[i] * 1.06f, HeadZ[i] * 1.05f)); }
            var hairA0 = new float[hairC.Count];
            var hairA1 = new float[hairC.Count];
            // Half-angle left open around the face: wide low down (hair only at the back of the head),
            // narrowing up to the hairline under the hat brim.
            float[] opens = { 110f, 95f, 62f, 45f, 30f, 20f, 15f, 12f };
            for (int i = 0; i < hairC.Count; i++) { float open = opens[Mathf.Min(i, opens.Length - 1)]; hairA0[i] = 90f + open; hairA1[i] = 450f - open; }
            Loft(t, "Hair", "Hair", hairC.ToArray(), hairR.ToArray(), hair, Vector3.right, arcStart: hairA0, arcEnd: hairA1, doubleSided: true);

            // Face: nose, eyes, brows, moustache, mouth, ears.
            Loft(t, "Nose", "Nose", new[] { P(0f, 1.712f, 0.096f), P(0f, 1.684f, 0.111f), P(0f, 1.664f, 0.119f), P(0f, 1.655f, 0.112f) },
                new[] { R(0.008f, 0.008f), R(0.011f, 0.011f), R(0.014f, 0.012f), R(0.008f, 0.007f) }, skin, Vector3.right, capEnd: true);
            foreach (float s in new[] { -1f, 1f })
            {
                float ex = s * 0.032f, ez = HeadSurfaceZ(1.706f, ex);
                K.Prim(t, "EyeWhite", PrimitiveType.Sphere, new Vector3(ex, 1.706f, ez - 0.006f), new Vector3(0.024f, 0.016f, 0.016f), eyeWhite, false);
                K.Prim(t, "Eye", PrimitiveType.Sphere, new Vector3(ex, 1.706f, ez + 0.0005f), new Vector3(0.011f, 0.011f, 0.006f), iris, false);
                Loft(t, "Lid", s < 0f ? "LidL" : "LidR", new[] { P(s * 0.018f, 1.716f, ez - 0.002f), P(ex, 1.719f, ez + 0.001f), P(s * 0.047f, 1.714f, ez - 0.006f) },
                    new[] { R(0.003f, 0.004f), R(0.004f, 0.006f), R(0.003f, 0.004f) }, skin, Vector3.up, capStart: true, capEnd: true);
                Loft(t, "Brow", s < 0f ? "BrowL" : "BrowR", new[] { P(s * 0.014f, 1.731f, HeadSurfaceZ(1.731f, s * 0.014f)), P(s * 0.035f, 1.737f, HeadSurfaceZ(1.737f, s * 0.035f)), P(s * 0.056f, 1.731f, HeadSurfaceZ(1.731f, s * 0.056f) - 0.002f) },
                    new[] { R(0.004f, 0.004f), R(0.005f, 0.005f), R(0.0025f, 0.003f) }, hair, Vector3.up, capStart: true, capEnd: true);
                Loft(t, "Ear", s < 0f ? "EarL" : "EarR", new[] { P(s * 0.079f, 1.66f, 0.006f), P(s * 0.084f, 1.69f, 0f), P(s * 0.082f, 1.718f, -0.004f) },
                    new[] { R(0.008f, 0.014f), R(0.011f, 0.022f), R(0.006f, 0.014f) }, skin, Vector3.right, capStart: true, capEnd: true);
            }
            Loft(t, "Moustache", "Moustache", new[]
            {
                P(-0.056f, 1.648f, 0.083f), P(-0.044f, 1.636f, 0.096f), P(-0.022f, 1.641f, 0.109f), P(0f, 1.645f, 0.114f),
                P(0.022f, 1.641f, 0.109f), P(0.044f, 1.636f, 0.096f), P(0.056f, 1.648f, 0.083f),
            }, new[] { R(0.002f, 0.002f), R(0.005f, 0.005f), R(0.008f, 0.007f), R(0.009f, 0.008f), R(0.008f, 0.007f), R(0.005f, 0.005f), R(0.002f, 0.002f) },
                hair, Vector3.up, capStart: true, capEnd: true);
            Loft(t, "Mouth", "Mouth", new[] { P(-0.022f, 1.623f, 0.098f), P(0f, 1.621f, 0.106f), P(0.022f, 1.623f, 0.098f) },
                new[] { R(0.002f, 0.003f), R(0.004f, 0.005f), R(0.002f, 0.003f) }, lips, Vector3.up, capStart: true, capEnd: true);

            // Cape: a high standing collar, then the cape falling from the shoulders behind the arms.
            Loft(t, "CapeCollar", "CapeCollar", new[] { P(0f, 1.44f, -0.01f), P(0f, 1.53f, -0.025f), P(0f, 1.63f, -0.045f) },
                new[] { R(0.14f, 0.1f), R(0.13f, 0.1f), R(0.16f, 0.12f) }, cape, Vector3.right, arcStart: new[] { 195f, 195f, 190f }, arcEnd: new[] { 345f, 345f, 350f },
                innerMaterial: capeLining);
            Loft(t, "Cape", "Cape", new[] { P(0f, 0.42f, -0.06f), P(0f, 0.7f, -0.05f), P(0f, 1.0f, -0.035f), P(0f, 1.3f, -0.02f), P(0f, 1.47f, -0.01f) },
                new[] { R(0.33f, 0.24f), R(0.3f, 0.21f), R(0.27f, 0.18f), R(0.235f, 0.15f), R(0.205f, 0.135f) }, cape, Vector3.right,
                arcStart: new[] { 195f, 195f, 195f, 196f, 200f }, arcEnd: new[] { 345f, 345f, 345f, 344f, 340f }, innerMaterial: capeLining);

            // Top hat: brim, crown, band.
            Loft(t, "HatBrim", "HatBrim", new[] { P(0f, 1.783f, -0.004f), P(0f, 1.79f, -0.004f), P(0f, 1.795f, -0.004f) },
                new[] { R(0.15f, 0.166f), R(0.156f, 0.172f), R(0.152f, 0.168f) }, suit, Vector3.right, capStart: true, capEnd: true);
            Loft(t, "HatCrown", "HatCrown", new[] { P(0f, 1.79f, -0.004f), P(0f, 1.88f, -0.004f), P(0f, 1.972f, -0.004f) },
                new[] { R(0.094f, 0.104f), R(0.092f, 0.102f), R(0.1f, 0.11f) }, suit, Vector3.right, capStart: true, capEnd: true);
            Loft(t, "HatBand", "HatBand", new[] { P(0f, 1.797f, -0.004f), P(0f, 1.828f, -0.004f) },
                new[] { R(0.0955f, 0.1055f), R(0.0945f, 0.1045f) }, band, Vector3.right);
        }

        public static GameObject Build(Transform parent, string name, Vector3 pos)
        {
            var g = K.Group(parent, name, pos);
            Populate(g.transform);
            return g;
        }

        /// <summary>
        /// The same figure as a projection: identical geometry and proportions, every part drawn with
        /// <paramref name="projectionMaterial"/> (translucent light) and casting no shadow. Use this
        /// wherever Voss appears as projected light, so his identity never changes with the medium.
        /// </summary>
        public static GameObject BuildProjection(Transform parent, string name, Vector3 pos, Material projectionMaterial)
        {
            var g = Build(parent, name, pos);
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = projectionMaterial;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return g;
        }

        // ------------------------------------------------------------------ shape helpers

        private static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector2 R(float x, float z) => new Vector2(x, z);

        private static float Interp(float[] ys, float[] vs, float y)
        {
            if (y <= ys[0]) return vs[0];
            for (int i = 1; i < ys.Length; i++)
                if (y <= ys[i]) return Mathf.Lerp(vs[i - 1], vs[i], Mathf.InverseLerp(ys[i - 1], ys[i], y));
            return vs[vs.Length - 1];
        }

        private static float TorsoSurfaceZ(float y) => Interp(TorsoY, TorsoC, y) + Interp(TorsoY, TorsoZ, y);

        private static float HeadSurfaceZ(float y, float x)
        {
            float rx = Interp(HeadY, HeadX, y), rz = Interp(HeadY, HeadZ, y);
            float k = Mathf.Clamp01(1f - (x / rx) * (x / rx));
            return Interp(HeadY, HeadC, y) + rz * Mathf.Sqrt(k);
        }

        /// <summary>A band laid on the torso between two heights, between two angles (90 = front) that may change with height.</summary>
        private static void Overlay(Transform t, string name, string id, float y0, float y1, float lift,
            System.Func<float, float> angleStart, System.Func<float, float> angleEnd, Material mat)
        {
            const int rows = 8;
            var c = new Vector3[rows];
            var r = new Vector2[rows];
            var a0 = new float[rows];
            var a1 = new float[rows];
            for (int i = 0; i < rows; i++)
            {
                float y = Mathf.Lerp(y0, y1, i / (rows - 1f));
                c[i] = P(0f, y, Interp(TorsoY, TorsoC, y));
                r[i] = R(Interp(TorsoY, TorsoX, y) + lift, Interp(TorsoY, TorsoZ, y) + lift);
                a0[i] = angleStart(y);
                a1[i] = angleEnd(y);
            }
            Loft(t, name, id, c, r, mat, Vector3.right, seg: 10, arcStart: a0, arcEnd: a1);
        }

        /// <summary>
        /// A smooth tube along <paramref name="centers"/>, with an elliptical cross-section per point
        /// (x = half-size along the reference axis, y = the perpendicular half-size). Angles are measured
        /// from the reference axis toward the side 90 degrees on (for a vertical part, 90 = front, +z).
        /// Optional per-ring arcs make open surfaces (shirt fronts, tails, cape); those can be double-sided
        /// or carry a second material on the inside.
        /// </summary>
        private static GameObject Loft(Transform parent, string name, string id, Vector3[] centers, Vector2[] radii, Material mat,
            Vector3 reference, int seg = 28, bool capStart = false, bool capEnd = false,
            float[] arcStart = null, float[] arcEnd = null, bool doubleSided = false, Material innerMaterial = null)
        {
            bool open = arcStart != null;
            bool inside = doubleSided || innerMaterial != null;
            var mesh = GetMesh("Voss_" + id, m => BuildLoft(m, centers, radii, reference, open ? 12 : seg, capStart && !open, capEnd && !open, arcStart, arcEnd, inside, innerMaterial != null));
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = innerMaterial != null ? new[] { mat, innerMaterial } : new[] { mat };
            return go;
        }

        private static void BuildLoft(Mesh mesh, Vector3[] c, Vector2[] r, Vector3 reference, int seg, bool capStart, bool capEnd,
            float[] arcStart, float[] arcEnd, bool inside, bool separateInside)
        {
            int n = c.Length, cols = seg + 1;
            bool closed = arcStart == null;
            var verts = new List<Vector3>();
            var outer = new List<int>();
            var inner = new List<int>();
            var frames = new (Vector3 a, Vector3 b)[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 tan = (c[Mathf.Min(i + 1, n - 1)] - c[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 a = (reference - tan * Vector3.Dot(reference, tan)).normalized;
                frames[i] = (a, Vector3.Cross(a, tan));
            }

            Vector3 Ring(int i, float deg)
            {
                float th = deg * Mathf.Deg2Rad;
                return c[i] + frames[i].a * (r[i].x * Mathf.Cos(th)) + frames[i].b * (r[i].y * Mathf.Sin(th));
            }

            float A0(int i) => closed ? 0f : arcStart[i];
            float A1(int i) => closed ? 360f : arcEnd[i];

            // Outer surface.
            for (int i = 0; i < n; i++)
                for (int j = 0; j < cols; j++)
                    verts.Add(Ring(i, Mathf.Lerp(A0(i), A1(i), j / (float)seg)));
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = i * cols + j, b = (i + 1) * cols + j;
                    outer.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
                }

            // Inner surface (open parts seen from both sides): same points, reversed winding.
            if (inside)
            {
                int baseIndex = verts.Count;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < cols; j++)
                        verts.Add(Ring(i, Mathf.Lerp(A0(i), A1(i), j / (float)seg)) - (verts[i * cols + j] - c[i]).normalized * 0.002f);
                var target = separateInside ? inner : outer;
                for (int i = 0; i < n - 1; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = baseIndex + i * cols + j, b = baseIndex + (i + 1) * cols + j;
                        target.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                    }
            }

            void Cap(int i, bool start)
            {
                int centre = verts.Count;
                verts.Add(c[i]);
                int first = verts.Count;
                for (int j = 0; j < cols; j++) verts.Add(Ring(i, Mathf.Lerp(A0(i), A1(i), j / (float)seg)));
                for (int j = 0; j < seg; j++)
                    outer.AddRange(start ? new[] { centre, first + j, first + j + 1 } : new[] { centre, first + j + 1, first + j });
            }
            if (capStart) Cap(0, true);
            if (capEnd) Cap(n - 1, false);

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.subMeshCount = separateInside ? 2 : 1;
            mesh.SetTriangles(outer, 0);
            if (separateInside) mesh.SetTriangles(inner, 1);
            mesh.RecalculateNormals();
            // Close the seam of a full tube: the first and last column share a position, so share a normal.
            if (closed)
            {
                var normals = mesh.normals;
                for (int i = 0; i < n; i++)
                {
                    int a = i * cols, b = i * cols + seg;
                    var nn = (normals[a] + normals[b]).normalized;
                    normals[a] = normals[b] = nn;
                }
                mesh.normals = normals;
            }
            mesh.RecalculateBounds();
        }

        private static Mesh GetMesh(string name, System.Action<Mesh> build)
        {
            // Regenerated every time (cheap) into the same asset, so a changed shape is never stale.
            string path = MeshFolder + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = name };
            build(mesh);
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
