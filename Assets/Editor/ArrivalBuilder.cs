using UnityEngine;
using UnityEngine.SceneManagement;
using Voss.Atmosphere;
using Voss.Audio;
using Voss.Interaction;
using Voss.Narrative;
using Voss.Player;
using K = Voss.EditorTools.VossBuildKit;

namespace Voss.EditorTools
{
    /// <summary>
    /// 01b_TheatreArrival: the Voss Theatre twenty years on. An open lobby with a wide arch into the
    /// house (no doors, no lift: the way in is simply open), an empty house lit by a single ghost light,
    /// the glass chamber still on stage, and a steel stage door that a spotlight finds once the player is
    /// inside. Driven by TheatreArrivalSequence.
    /// </summary>
    public static class ArrivalBuilder
    {
        public static void Build(Scene scene)
        {
            K.DarkAmbient(new Color(0.022f, 0.022f, 0.028f));
            K.Fog(new Color(0.012f, 0.012f, 0.016f), 0.035f);
            var root = K.Group(null, "TheatreArrival").transform;
            K.GlobalVolume(root, K.HorrorProfile("Arrival", 0.9f, 0.42f, 0.42f, new Color(0.92f, 0.95f, 1f)));
            K.Group(root, "Soundscape").AddComponent<AmbientSoundscape>().Configure(
                new[] { SfxId.Creak, SfxId.Creak, SfxId.Drip, SfxId.WindGust, SfxId.Debris }, new Vector2(10f, 22f), new Vector2(5f, 10f), 1f, true, 0.25f);

            var house = TheatreBuilder.BuildHouse(root, seats: true, lobbyDoorway: true);
            house.Silhouette.SetActive(false); // the chamber has been empty for twenty years

            // The side exit is chained shut.
            K.Box(root, "SideExitClosed", new Vector3(14f, 1.5f, -19f), new Vector3(0.3f, 3f, 2f), K.Mats.BlackMetal);
            K.Box(root, "Chain", new Vector3(13.82f, 1.3f, -19f), new Vector3(0.04f, 0.06f, 1.8f), K.Mats.Steel, false);
            K.PointLight(root, "ExitLight", new Vector3(13.4f, 3f, -19f), new Color(1f, 0.3f, 0.2f), 0.5f, 5f);

            // The lobby: an open, generous room with a theatre arch into the house - no doors that open by
            // themselves, no small box to stand in. The way in is simply open.
            BuildLobby(root);

            // A ghost light: the single bulb theatres leave burning on an empty stage.
            var ghost = K.Group(root, "GhostLight", new Vector3(-2.4f, 1f, 3.6f)).transform;
            K.Prim(ghost, "Base", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(0.4f, 0.03f, 0.4f), K.Mats.BlackMetal);
            K.Prim(ghost, "Pole", PrimitiveType.Cylinder, new Vector3(0f, 0.8f, 0f), new Vector3(0.04f, 0.8f, 0.04f), K.Mats.Steel, false);
            K.Prim(ghost, "Bulb", PrimitiveType.Sphere, new Vector3(0f, 1.68f, 0f), Vector3.one * 0.12f, K.Mats.WarmBulb, false);
            K.Box(ghost, "CageA", new Vector3(0f, 1.68f, 0f), new Vector3(0.16f, 0.2f, 0.01f), K.Mats.BlackMetal, false);
            K.Box(ghost, "CageB", new Vector3(0f, 1.68f, 0f), new Vector3(0.01f, 0.2f, 0.16f), K.Mats.BlackMetal, false);
            var ghostLight = K.PointLight(ghost, "Light", new Vector3(0f, 1.68f, 0f), new Color(1f, 0.8f, 0.55f), 1.1f, 10f, true);
            ghostLight.gameObject.AddComponent<LightFlicker>().Configure(0.06f, new Vector2(8f, 16f), 0.15f);
            K.PointLight(root, "Moonlight", new Vector3(0f, 9f, -9f), new Color(0.55f, 0.65f, 1f), 0.35f, 22f);

            // The hidden stage door at the back of the stage, the way down to the laboratory.
            var stageDoor = BuildStageDoor(root, new Vector3(5.5f, 1f, 11.55f), out var doorZone);
            var spot = K.SpotLight(root, "StageDoorSpot", new Vector3(5.5f, 8.2f, 5.6f), new Vector3(5.5f, 1.8f, 11.6f), new Color(0.88f, 0.94f, 1f), 26f, 14f, 26f);

            K.Dust(root, "Dust", new Vector3(0f, 4f, -5f), new Vector3(24f, 7f, 24f), 20f, new Color(0.9f, 0.9f, 0.95f, 0.2f));

            var inside = K.TriggerBox(root, "InsideZone", new Vector3(0f, 1.2f, -19.6f), new Vector3(6f, 2.4f, 1.6f)).gameObject.AddComponent<PlayerTriggerZone>();
            var steps = K.Group(root, "FootstepsOnStage", new Vector3(-5f, 1.6f, 7f));

            // In the lobby, facing the arch and, through it, the stage.
            var player = K.Player(root, new Vector3(0f, 0f, -26.2f), 0f);
            root.gameObject.AddComponent<TheatreArrivalSequence>().Configure(null, null, inside, doorZone, spot, steps.transform,
                stageDoor, player.GetComponent<FirstPersonController>());
            root.gameObject.AddComponent<GameRestartController>();
        }

        /// <summary>
        /// The lobby south of the house (x -5..5, z -28.5..-22): wainscot, an old poster, two sconces, and
        /// the house entrance as an arch with a wooden surround and velvet portières tied back.
        /// </summary>
        private static void BuildLobby(Transform root)
        {
            const float h = 4.2f, x0 = -5f, x1 = 5f, z0 = -28.5f, z1 = -22f;
            var l = K.Group(root, "Lobby").transform;
            K.FloorAndCeiling(l, "Lobby", new Vector2(x0, z0), new Vector2(x1, z1), h, K.Mats.Wood, K.Mats.Ceiling);
            K.Wall(l, "Lobby_W", false, x0, z0, z1, h, K.Mats.Wall);
            K.Wall(l, "Lobby_E", false, x1, z0, z1, h, K.Mats.Wall);
            K.Wall(l, "Lobby_S", true, z0, x0, x1, h, K.Mats.Wall);
            K.Box(l, "Runner", new Vector3(0f, 0.012f, -25.2f), new Vector3(2.2f, 0.024f, 6.4f), K.Mats.Velvet, false);
            foreach (float side in new[] { -1f, 1f })
            {
                K.Box(l, "Wainscot", new Vector3(side * (x1 - 0.1f), 0.6f, -25.25f), new Vector3(0.06f, 1.2f, 6.5f), K.Mats.OldWood, false);
                K.Box(l, "WainscotRail", new Vector3(side * (x1 - 0.12f), 1.22f, -25.25f), new Vector3(0.08f, 0.05f, 6.5f), K.Mats.Brass, false);
            }
            K.Box(l, "Wainscot_S", new Vector3(0f, 0.6f, z0 + 0.1f), new Vector3(9.8f, 1.2f, 0.06f), K.Mats.OldWood, false);
            K.Poster(l, "OldPoster", "E. VOSS\n\nTHE\nIMPOSSIBLE\nEXIT\n\nONE NIGHT ONLY", new Vector3(x0 + 0.17f, 1.9f, -25.2f), Vector3.right,
                new Vector2(1.0f, 1.45f), new Color(0.7f, 0.55f, 0.3f), K.Mats.Velvet);

            // The arch: wooden surround on the lobby side, brass trim, a lamp above.
            float hw = TheatreBuilder.LobbyArchWidth * 0.5f, ah = TheatreBuilder.LobbyArchHeight;
            var a = K.Group(l, "HouseArch", new Vector3(0f, 0f, z1 - 0.17f)).transform;
            foreach (float side in new[] { -1f, 1f })
            {
                K.Box(a, "Pilaster", new Vector3(side * (hw + 0.16f), ah * 0.5f, 0f), new Vector3(0.32f, ah, 0.12f), K.Mats.OldWood, false);
                K.Box(a, "PilasterBase", new Vector3(side * (hw + 0.16f), 0.15f, -0.02f), new Vector3(0.4f, 0.3f, 0.14f), K.Mats.Brass, false);
                // Velvet portières on the house side of the opening, gathered back to the jambs.
                K.SurfaceBox(l, "Portiere", new Vector3(side * (hw - 0.25f), ah * 0.5f, z1 + 0.25f), new Vector3(0.5f, ah, 0.12f), K.Mats.Curtain, false);
                K.Box(l, "Tieback", new Vector3(side * (hw - 0.25f), 1.3f, z1 + 0.18f), new Vector3(0.56f, 0.05f, 0.18f), K.Mats.Brass, false);
                var sconce = K.PointLight(l, "LobbySconce", new Vector3(side * (hw + 0.9f), 2.6f, z1 - 0.5f), new Color(1f, 0.7f, 0.42f), 0.75f, 5.5f);
                sconce.gameObject.AddComponent<LightFlicker>().Configure(0.1f, new Vector2(4f, 10f), 0.3f);
                K.Prim(l, "SconceGlass", PrimitiveType.Sphere, new Vector3(side * (hw + 0.9f), 2.6f, z1 - 0.22f), Vector3.one * 0.14f, K.Mats.AmberGlass, false);
            }
            K.Box(a, "Entablature", new Vector3(0f, ah + 0.18f, 0f), new Vector3(TheatreBuilder.LobbyArchWidth + 0.8f, 0.36f, 0.14f), K.Mats.OldWood, false);
            K.Box(a, "Trim", new Vector3(0f, ah + 0.02f, -0.02f), new Vector3(TheatreBuilder.LobbyArchWidth + 0.6f, 0.04f, 0.16f), K.Mats.Brass, false);
            K.Box(l, "Pelmet", new Vector3(0f, ah - 0.15f, z1 + 0.25f), new Vector3(TheatreBuilder.LobbyArchWidth, 0.3f, 0.14f), K.Mats.Curtain, false);
            K.PointLight(l, "LobbyLight", new Vector3(0f, 3.8f, -26f), new Color(1f, 0.72f, 0.46f), 0.45f, 7f);
        }

        /// <summary>
        /// A steel door in the back wall of the stage, standing proud of the velvet. Its leaf swings out
        /// toward the house; behind it is only darkness and a red lamp. Returns the hinged leaf.
        /// </summary>
        private static Transform BuildStageDoor(Transform parent, Vector3 at, out PlayerTriggerZone zone)
        {
            var d = K.Group(parent, "StageDoor", at).transform;
            K.Box(d, "Passage", new Vector3(0f, 1.5f, 0.29f), new Vector3(2f, 3f, 0.02f), K.Mats.Silhouette, false);
            foreach (float x in new[] { -1.1f, 1.1f })
                K.Box(d, "Frame", new Vector3(x, 1.6f, 0.15f), new Vector3(0.2f, 3.3f, 0.3f), K.Mats.Brass, false);
            K.Box(d, "Lintel", new Vector3(0f, 3.2f, 0.15f), new Vector3(2.4f, 0.2f, 0.3f), K.Mats.Brass, false);
            var plate = K.Group(d, "Plate", new Vector3(0f, 3.65f, 0.05f)).transform;
            K.Box(plate, "Body", Vector3.zero, new Vector3(1.8f, 0.4f, 0.04f), K.Mats.BlackMetal, false);
            K.Text3D(plate, "Text", "LABORATORY 7314", new Vector3(0f, 0f, -0.03f), Vector3.back, 0.14f, new Color(0.78f, 0.62f, 0.32f), TextAnchor.MiddleCenter, FontStyle.Bold, 48);
            K.Prim(d, "RedLamp", PrimitiveType.Sphere, new Vector3(0f, 3.05f, 0.05f), new Vector3(0.14f, 0.18f, 0.14f), K.Mats.SignRed, false);
            K.PointLight(d, "RedLight", new Vector3(0f, 2.4f, 0.1f), new Color(1f, 0.12f, 0.08f), 0.8f, 4f);

            var leaf = K.Group(d, "Leaf", new Vector3(-1f, 0f, 0.1f)).transform;
            K.Box(leaf, "Slab", new Vector3(1f, 1.5f, 0f), new Vector3(2f, 3f, 0.12f), K.Mats.DoorPaint);
            K.Box(leaf, "KickPlate", new Vector3(1f, 0.2f, -0.02f), new Vector3(1.9f, 0.32f, 0.14f), K.Mats.Steel, false);
            K.Box(leaf, "Handle", new Vector3(1.75f, 1.2f, -0.1f), new Vector3(0.05f, 0.4f, 0.05f), K.Mats.Steel, false);

            zone = K.TriggerBox(d, "StageDoorZone", new Vector3(0f, 1.2f, -0.1f), new Vector3(1.2f, 2.4f, 1.2f)).gameObject.AddComponent<PlayerTriggerZone>();
            return leaf;
        }
    }
}
