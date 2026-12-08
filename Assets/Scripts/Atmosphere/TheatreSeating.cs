using System.Collections.Generic;
using UnityEngine;

namespace Voss.Atmosphere
{
    /// <summary>
    /// Configurable auditorium seating. Lays out <see cref="rowCount"/> gently curved rows of
    /// <see cref="seatsPerRow"/> seats, split by a centre aisle of <see cref="aisleWidth"/>, and turns
    /// every seat so its visual front faces <see cref="stageTarget"/> (the centre of the stage). The
    /// seat model's own forward axis is +z; <see cref="modelForwardYaw"/> corrects a model that is
    /// built facing another way. Seats are generated in the editor by the scene builders (or with the
    /// context menu) and saved with the scene; nothing is generated at runtime.
    /// </summary>
    public class TheatreSeating : MonoBehaviour
    {
        [Header("Layout")]
        [Min(1)] public int rowCount = 12;
        [Min(2)] public int seatsPerRow = 18;
        [Tooltip("Distance between rows, front edge to front edge (m).")]
        public float rowSpacing = 1.0f;
        [Tooltip("Centre-to-centre distance between neighbouring seats (m).")]
        public float seatSpacing = 0.64f;
        [Tooltip("Width of the centre aisle (m).")]
        public float aisleWidth = 2.2f;
        [Tooltip("Distance from the curvature focus to the front row, along the centre line (m).")]
        public float frontRowRadius = 17f;
        [Tooltip("Rows curve around this point (local space). Far behind the stage = gentle curve.")]
        public Vector3 curvatureFocus = new Vector3(0f, 0f, 14f);
        [Tooltip("What every seat faces: the centre of the stage (local space).")]
        public Vector3 stageTarget = new Vector3(0f, 1f, 6.5f);
        [Tooltip("Yaw that turns the seat model's native forward onto +z.")]
        public float modelForwardYaw = 0f;
        [Tooltip("Raise each row by this much (m) for a raked floor; 0 keeps the floor flat.")]
        public float rowRise = 0f;

        [Header("Look")]
        public Material upholstery;
        public Material frame;

        public int SeatCount => transform.childCount;

        /// <summary>Every seat position (local space) in row-major order, front row first.</summary>
        public List<Pose> ComputeLayout()
        {
            var poses = new List<Pose>(rowCount * seatsPerRow);
            int half = seatsPerRow / 2;
            for (int r = 0; r < rowCount; r++)
            {
                float radius = frontRowRadius + r * rowSpacing;
                for (int s = 0; s < seatsPerRow; s++)
                {
                    // Left block fills from the aisle outward, as does the right; odd counts go right.
                    bool left = s < half;
                    int k = left ? half - 1 - s : s - half;
                    float along = (left ? -1f : 1f) * (aisleWidth * 0.5f + seatSpacing * (k + 0.5f));
                    float theta = along / radius; // equal spacing measured along the arc
                    var pos = curvatureFocus + new Vector3(Mathf.Sin(theta) * radius, r * rowRise, -Mathf.Cos(theta) * radius);
                    poses.Add(new Pose(pos, FacingStage(pos)));
                }
            }
            return poses;
        }

        /// <summary>Rotation that turns a seat at <paramref name="localPos"/> to face the stage centre.</summary>
        public Quaternion FacingStage(Vector3 localPos)
        {
            Vector3 to = stageTarget - localPos;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) to = Vector3.forward;
            return Quaternion.LookRotation(to.normalized, Vector3.up) * Quaternion.Euler(0f, modelForwardYaw, 0f);
        }

        /// <summary>Clears and rebuilds every seat. Editor-time only.</summary>
        [ContextMenu("Regenerate Seats")]
        public void Generate()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            var layout = ComputeLayout();
            for (int i = 0; i < layout.Count; i++)
            {
                int row = i / seatsPerRow, seat = i % seatsPerRow;
                var t = BuildSeat(transform, $"Seat_R{row + 1:00}_{seat + 1:00}", upholstery, frame).transform;
                t.localPosition = layout[i].position;
                t.localRotation = layout[i].rotation;
            }
        }

        /// <summary>
        /// One theatre seat, front toward local +z: upholstered cushion and back, a wooden back shell and
        /// two armrest standards that reach the floor. One box collider for the whole seat.
        /// </summary>
        public static GameObject BuildSeat(Transform parent, string name, Material upholstery, Material frame)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            Part(root.transform, "Cushion", new Vector3(0f, 0.44f, 0.04f), new Vector3(0.52f, 0.1f, 0.46f), new Vector3(-4f, 0f, 0f), upholstery);
            Part(root.transform, "Back", new Vector3(0f, 0.83f, -0.22f), new Vector3(0.52f, 0.62f, 0.08f), new Vector3(-10f, 0f, 0f), upholstery);
            Part(root.transform, "BackShell", new Vector3(0f, 0.8f, -0.27f), new Vector3(0.54f, 0.68f, 0.03f), new Vector3(-10f, 0f, 0f), frame);
            foreach (float s in new[] { -1f, 1f })
            {
                // Thin parts cast no shadows: hundreds of them would cost more than they show.
                Part(root.transform, s < 0f ? "StandardL" : "StandardR", new Vector3(s * 0.295f, 0.31f, -0.03f), new Vector3(0.04f, 0.62f, 0.5f), Vector3.zero, frame, false);
                Part(root.transform, s < 0f ? "ArmL" : "ArmR", new Vector3(s * 0.295f, 0.635f, 0.0f), new Vector3(0.06f, 0.035f, 0.46f), Vector3.zero, frame, false);
            }
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, -0.04f);
            col.size = new Vector3(0.62f, 1.0f, 0.58f);
            return root;
        }

        private static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Vector3 euler, Material mat, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            var c = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            var r = go.GetComponent<Renderer>();
            if (mat != null) r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.TransformPoint(stageTarget), 0.3f);
        }
    }
}
