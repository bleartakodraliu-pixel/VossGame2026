using UnityEngine;
using K = Voss.EditorTools.VossBuildKit;

namespace Voss.EditorTools
{
    /// <summary>
    /// Edwin Voss as a full 3D character built from primitives: tailcoat and cape, shirt and bow tie,
    /// head with face, hair and moustache, top hat, arms, hands, trousers and shoes. Faces +z.
    /// </summary>
    public static class VossFigure
    {
        private static Material skin, suit, cape, capeLining, shirt, bow, hair, shoe, band, eye;

        private static void LoadMaterials()
        {
            skin = K.Lit("VossSkin", new Color(0.72f, 0.56f, 0.46f), 0f, 0.35f);
            suit = K.Lit("VossSuit", new Color(0.035f, 0.035f, 0.045f), 0f, 0.3f);
            cape = K.Lit("VossCape", new Color(0.02f, 0.02f, 0.03f), 0f, 0.2f);
            capeLining = K.Lit("VossCapeLining", new Color(0.36f, 0.04f, 0.05f), 0f, 0.3f);
            shirt = K.Lit("VossShirt", new Color(0.82f, 0.8f, 0.74f), 0f, 0.25f);
            bow = K.Lit("VossBowTie", new Color(0.5f, 0.05f, 0.06f), 0f, 0.3f);
            hair = K.Lit("VossHair", new Color(0.07f, 0.055f, 0.05f), 0f, 0.3f);
            shoe = K.Lit("VossShoe", new Color(0.02f, 0.02f, 0.022f), 0f, 0.7f);
            band = K.Lit("VossHatBand", new Color(0.46f, 0.36f, 0.19f), 0.6f, 0.5f);
            eye = K.Lit("VossEye", new Color(0.03f, 0.025f, 0.02f), 0f, 0.8f);
        }

        /// <summary>Fills an existing group with the figure's parts, feet at local y 0.</summary>
        public static void Populate(Transform t)
        {
            LoadMaterials();

            foreach (float s in new[] { -1f, 1f })
            {
                K.Box(t, "Shoe", new Vector3(s * 0.1f, 0.045f, 0.04f), new Vector3(0.11f, 0.09f, 0.28f), shoe, false);
                K.Prim(t, "Leg", PrimitiveType.Capsule, new Vector3(s * 0.1f, 0.52f, 0f), new Vector3(0.15f, 0.44f, 0.15f), suit, false);
            }

            // Torso: tailcoat over a white shirt front.
            K.Prim(t, "Torso", PrimitiveType.Capsule, new Vector3(0f, 1.2f, 0f), new Vector3(0.38f, 0.3f, 0.22f), suit, false);
            K.Box(t, "Shirt", new Vector3(0f, 1.24f, 0.108f), new Vector3(0.15f, 0.34f, 0.02f), shirt, false);
            K.Box(t, "BowL", new Vector3(-0.03f, 1.43f, 0.125f), new Vector3(0.05f, 0.035f, 0.02f), bow, false);
            K.Box(t, "BowR", new Vector3(0.03f, 1.43f, 0.125f), new Vector3(0.05f, 0.035f, 0.02f), bow, false);
            K.Box(t, "Tails", new Vector3(0f, 0.88f, -0.07f), new Vector3(0.3f, 0.34f, 0.08f), suit, false).transform.localRotation = Quaternion.Euler(8f, 0f, 0f);

            // Cape hanging from the shoulders, red lining facing the viewer.
            K.Box(t, "Cape", new Vector3(0f, 1.0f, -0.17f), new Vector3(0.62f, 0.95f, 0.025f), cape, false).transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
            K.Box(t, "CapeLining", new Vector3(0f, 1.0f, -0.152f), new Vector3(0.58f, 0.9f, 0.01f), capeLining, false).transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
            K.Box(t, "Collar", new Vector3(0f, 1.5f, -0.1f), new Vector3(0.42f, 0.1f, 0.1f), cape, false);

            // Arms hanging relaxed, hands slightly forward.
            foreach (float s in new[] { -1f, 1f })
            {
                K.Prim(t, "UpperArm", PrimitiveType.Capsule, new Vector3(s * 0.25f, 1.27f, 0.01f), new Vector3(0.1f, 0.17f, 0.1f), suit, false)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, s * 6f);
                K.Prim(t, "Forearm", PrimitiveType.Capsule, new Vector3(s * 0.275f, 0.99f, 0.05f), new Vector3(0.085f, 0.16f, 0.085f), suit, false)
                    .transform.localRotation = Quaternion.Euler(-12f, 0f, s * 3f);
                K.Prim(t, "Cuff", PrimitiveType.Cylinder, new Vector3(s * 0.28f, 0.84f, 0.07f), new Vector3(0.09f, 0.02f, 0.09f), shirt, false);
                K.Prim(t, "Hand", PrimitiveType.Sphere, new Vector3(s * 0.28f, 0.78f, 0.08f), new Vector3(0.08f, 0.11f, 0.05f), skin, false);
            }

            // Head.
            K.Prim(t, "Neck", PrimitiveType.Cylinder, new Vector3(0f, 1.55f, 0f), new Vector3(0.075f, 0.05f, 0.075f), skin, false);
            K.Prim(t, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.69f, 0.01f), new Vector3(0.19f, 0.24f, 0.21f), skin, false);
            K.Prim(t, "Jaw", PrimitiveType.Sphere, new Vector3(0f, 1.62f, 0.03f), new Vector3(0.15f, 0.12f, 0.15f), skin, false);
            K.Prim(t, "Nose", PrimitiveType.Sphere, new Vector3(0f, 1.675f, 0.115f), new Vector3(0.03f, 0.05f, 0.04f), skin, false);
            foreach (float s in new[] { -1f, 1f })
            {
                K.Prim(t, "Eye", PrimitiveType.Sphere, new Vector3(s * 0.04f, 1.715f, 0.095f), new Vector3(0.022f, 0.016f, 0.012f), eye, false);
                K.Box(t, "Brow", new Vector3(s * 0.04f, 1.74f, 0.1f), new Vector3(0.05f, 0.01f, 0.012f), hair, false);
                K.Prim(t, "Ear", PrimitiveType.Sphere, new Vector3(s * 0.095f, 1.69f, 0.01f), new Vector3(0.02f, 0.05f, 0.035f), skin, false);
            }
            K.Box(t, "Moustache", new Vector3(0f, 1.63f, 0.112f), new Vector3(0.08f, 0.014f, 0.012f), hair, false);
            K.Prim(t, "Hair", PrimitiveType.Sphere, new Vector3(0f, 1.71f, -0.03f), new Vector3(0.2f, 0.23f, 0.19f), hair, false);

            // Top hat.
            K.Prim(t, "HatBrim", PrimitiveType.Cylinder, new Vector3(0f, 1.82f, 0.005f), new Vector3(0.34f, 0.008f, 0.34f), suit, false);
            K.Prim(t, "HatCrown", PrimitiveType.Cylinder, new Vector3(0f, 1.95f, 0.005f), new Vector3(0.21f, 0.13f, 0.21f), suit, false);
            K.Prim(t, "HatBand", PrimitiveType.Cylinder, new Vector3(0f, 1.845f, 0.005f), new Vector3(0.215f, 0.018f, 0.215f), band, false);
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
                r.sharedMaterial = projectionMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return g;
        }
    }
}
