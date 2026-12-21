using System.Collections.Generic;
using UnityEngine;

namespace BoxBoxBox
{
    /// <summary>
    /// PitGarage runs towards -X. Both ends share the same geometry, mirrored
    /// about the box. Only the original playable lane has collision geometry.
    /// </summary>
    internal static class PitLaneRoute
    {
        internal const float WallEnd = 84f, Blend = 52f, Join = WallEnd + Blend;
        internal const float FastLane = 7.905f, TrackLane = 12.35f;

        // The first bend crosses the working-lane divider beyond the garage.
        // Beyond the wall the centerline joins the inside edge of the straight.
        internal static float Center(float distance, float boxZ, out float slope)
        {
            bool outside = distance >= WallEnd;
            float length = outside ? Blend : 26f;
            float t = Mathf.Clamp01((distance - (outside ? WallEnd : 10f)) / length);
            float from = outside ? FastLane : boxZ;
            float to = outside ? TrackLane : FastLane;
            slope = (to - from) * 6f * t * (1f - t) / length;
            return Mathf.SmoothStep(from, to, t);
        }

        internal static Mesh Build(Transform chassis)
        {
            var lane = GameObject.Find("PitLane_E");
            var track = GameObject.Find("Track");
            var markings = GameObject.Find("Markings");
            var wall = GameObject.Find("PitWall");
            if (!lane || !track || !markings || !wall) return null;
            var white = markings.GetComponent<MeshRenderer>().sharedMaterial;
            var orange = white;
            foreach (var material in chassis.Find("Body").GetComponent<MeshRenderer>().sharedMaterials)
                if (material.name == "M_Pit_fa7222") { orange = material; break; }

            var vertices = new List<Vector3>(1600);
            var faces = new List<int>[5];
            for (int i = 0; i < faces.Length; i++) faces[i] = new List<int>();
            const int asphalt = 0, circuit = 1, paint = 2, concrete = 3, amber = 4;
            const float lineY = 0.008f;

            // One shared-material mesh, generated once, with mirrored winding.
            void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool reverse)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(reverse ? d : b);
                vertices.Add(c); vertices.Add(reverse ? b : d);
                var t = faces[slot];
                t.Add(n); t.Add(n + 1); t.Add(n + 2);
                t.Add(n); t.Add(n + 2); t.Add(n + 3);
            }

            float Outside(float s) => Mathf.SmoothStep(0f, 4.7f, s / 18f) + Mathf.SmoothStep(0f, 6.3f, (s - 18f) / (Blend - 18f));
            float WorkLine(float s) => Mathf.SmoothStep(4.94f, 11.30f, s / Blend);
            float Divider(float s) => Mathf.SmoothStep(9.78f, 13.60f, s / Blend);
            float RunningLine(float s) => Center(WallEnd + s, 0f, out _);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 P(float s, float y, float z) => new Vector3(side * (WallEnd + s), y, z);
                void Strip(int slot, float s, float e, float low0, float low1, float high0, float high1, float y)
                {
                    Quad(slot, P(s,y,low0), P(s,y,high0), P(e,y,high1), P(e,y,low1), side < 0);
                }
                void Line(float s, float e, float z0, float z1, float width)
                {
                    float w = width * 0.5f;
                    Strip(paint, s, e, z0 - w, z1 - w, z0 + w, z1 + w, lineY);
                }

                // Interrupt the straight's existing white limit only where cars
                // actually cross it. The original batched environment stays intact.
                Strip(circuit, 7f, Blend, 11.14f, 11.14f, 11.46f, 11.46f, 0.003f);
                for (int s = 0; s < Blend; s++)
                {
                    float e = s + 1;
                    Strip(asphalt, s, e, Outside(s), Outside(e), 11.01f, 11.01f, -0.006f);
                    Line(s, e, Outside(s) + 0.3f, Outside(e) + 0.3f, 0.14f);
                    if (s < Blend - 6) Line(s, e, WorkLine(s), WorkLine(e), 0.10f);
                    Line(s, e, Divider(s), Divider(e), 0.14f);
                }
                for (float s = 0.8f; s < Blend - 10f; s += 1.6f)
                    Line(s, s + 0.91f, RunningLine(s), RunningLine(s + 0.91f), 0.13f);
                for (float s = Blend + 1f; s < Blend + 18f; s += 4f)
                    Line(s, s + 2f, Divider(s), Divider(s), 0.14f);

                // A hatched shoulder closes off the service bays. It narrows
                // before the first trees at the east end of the pit buildings.
                for (float s = 0.8f; s < Blend - 8f; s += 2.6f)
                {
                    float e = s + 1.5f;
                    float lo = Outside(s) + 0.52f, hi = WorkLine(e) - 0.22f;
                    if (hi > lo + 0.45f) Line(s, e, lo, hi, 0.20f);
                }

                // Small directional arrows point down the course on both ends.
                foreach (float s in new[] { 10f, 39f })
                {
                    float tip = s - side * 1.35f;
                    float rear = s + side * 1.35f;
                    float lo = Mathf.Min(rear, tip), hi = Mathf.Max(rear, tip);
                    Line(lo, hi, RunningLine(lo), RunningLine(hi), 0.15f);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        float baseZ = RunningLine(s) + k * 0.55f;
                        if (s < tip) Line(s, tip, baseZ, RunningLine(tip), 0.20f);
                        else Line(tip, s, RunningLine(tip), baseZ, 0.20f);
                    }
                }

                // Taper the existing concrete wall into a low striped terminal.
                for (int j = 0; j < 6; j++)
                {
                    float s = j * 0.7f, e = s + 0.7f;
                    int slot = j < 2 ? concrete : j % 2 == 0 ? paint : amber;
                    float h = 0.87f - 0.08f * j, next = h - 0.08f;
                    float w = 0.31f - j * 0.018f, w2 = w - 0.018f;
                    float z = 10.5f;
                    Quad(slot, P(s,h,z-w), P(s,h,z+w), P(e,next,z+w2), P(e,next,z-w2), side < 0);
                    foreach (int edge in new[] { -1, 1 })
                        Quad(slot, P(s,0,z+edge*w), P(s,h,z+edge*w), P(e,next,z+edge*w2), P(e,0,z+edge*w2), side == edge);
                    if (j == 5)
                        Quad(amber, P(e,0,z-w2), P(e,next,z-w2), P(e,next,z+w2), P(e,0,z+w2), side < 0);
                }
            }

            var mesh = new Mesh { name = "Pit entry and exit", subMeshCount = faces.Length };
            mesh.SetVertices(vertices);
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var links = new GameObject("Pit entry and exit");
            links.transform.SetParent(wall.transform.parent, true);
            links.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = links.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { lane.GetComponent<MeshRenderer>().sharedMaterial,
                track.GetComponent<MeshRenderer>().sharedMaterial, white, wall.GetComponent<MeshRenderer>().sharedMaterial, orange };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mesh;
        }
    }
}
