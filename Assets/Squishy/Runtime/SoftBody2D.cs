using System.Collections.Generic;
using UnityEngine;

namespace Squishy
{
    /// <summary>
    /// 2D XPBD soft-body solver — direct port of the web version's
    /// SoftBody2D class. Per-vertex edge compliance + per-vertex rest spring.
    /// Multi-vertex skin grab with cosine falloff and per-vertex stretch
    /// multiplier (bigger edgeC → pulls farther under the same grab).
    /// </summary>
    public class SoftBody2D
    {
        readonly int nV;
        readonly Vector3[] pos;       // live positions (shared with Mesh.vertices)
        readonly Vector3[] rest;      // rest positions
        readonly Vector3[] prev;
        readonly Vector3[] vel;
        readonly int[]    edgeIds;
        readonly Vector2[] imgUV;
        readonly float[]  restLengths;

        readonly float[] vEdgeC;
        readonly float[] vRestC;
        readonly float[] invMass;

        struct GrabPoint
        {
            public int id;
            public float weight;
            public Vector3 origPos;
            public float savedInvMass;
        }
        readonly List<GrabPoint> grab = new List<GrabPoint>(256);

        bool grabActive;
        Vector3 grabStart;
        Vector3 grabCurr;
        float   grabMaxDrag;

        public int VertexCount => nV;
        public Vector3[] Positions => pos;
        public Vector2[] ImgUV => imgUV;
        public bool GrabActive => grabActive;

        public SoftBody2D(GridMesh mesh, IList<RegionData> regions)
        {
            nV = mesh.NV;
            pos  = new Vector3[nV];
            rest = new Vector3[nV];
            prev = new Vector3[nV];
            vel  = new Vector3[nV];
            for (int i = 0; i < nV; i++)
            {
                pos[i]  = mesh.Positions[i];
                rest[i] = mesh.Positions[i];
                prev[i] = mesh.Positions[i];
            }
            edgeIds = mesh.EdgeIds;
            imgUV   = mesh.ImgUV;

            vEdgeC  = new float[nV];
            vRestC  = new float[nV];
            invMass = new float[nV];
            ApplyCompliance(regions);

            restLengths = new float[edgeIds.Length >> 1];
            ComputeRestLengths();
        }

        void ComputeRestLengths()
        {
            int nE = restLengths.Length;
            for (int e = 0; e < nE; e++)
            {
                int i0 = edgeIds[e * 2];
                int i1 = edgeIds[e * 2 + 1];
                float dx = pos[i1].x - pos[i0].x;
                float dy = pos[i1].y - pos[i0].y;
                restLengths[e] = Mathf.Sqrt(dx * dx + dy * dy);
            }
        }

        void ApplyCompliance(IList<RegionData> regions)
        {
            for (int i = 0; i < nV; i++)
            {
                RegionQuery.GetVertexCompliance(imgUV[i].x, imgUV[i].y, regions, out var eC, out var rC);
                vEdgeC[i]  = eC;
                vRestC[i]  = rC;
                invMass[i] = (eC == 0f) ? 0f : 1f;
            }
        }

        /// <summary>Call whenever the regions list changes while sim is running.
        /// Guards against clobbering grab-pinned invMasses.</summary>
        public void RefreshCompliance(IList<RegionData> regions)
        {
            if (grabActive) return;
            ApplyCompliance(regions);
        }

        public void Simulate(float dt, int substeps)
        {
            if (substeps < 1) substeps = 1;
            float sdt = dt / substeps;
            for (int s = 0; s < substeps; s++)
            {
                Predict(sdt);
                SolveEdges(sdt);
                SolveRestSprings(sdt);
                UpdateVelocities(sdt);
                ApplyGrab();
            }
        }

        void Predict(float sdt)
        {
            const float DAMP = 0.98f;
            for (int i = 0; i < nV; i++)
            {
                if (invMass[i] == 0f) continue;
                vel[i].x *= DAMP;
                vel[i].y *= DAMP;
                prev[i].x = pos[i].x;
                prev[i].y = pos[i].y;
                pos[i].x += vel[i].x * sdt;
                pos[i].y += vel[i].y * sdt;
            }
        }

        void SolveEdges(float sdt)
        {
            int nE = restLengths.Length;
            float sdt2 = sdt * sdt;
            for (int e = 0; e < nE; e++)
            {
                int i0 = edgeIds[e * 2];
                int i1 = edgeIds[e * 2 + 1];
                float w0 = invMass[i0], w1 = invMass[i1];
                if (w0 + w1 == 0f) continue;

                float dx = pos[i1].x - pos[i0].x;
                float dy = pos[i1].y - pos[i0].y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < 1e-10f) continue;

                float C = d - restLengths[e];
                float alpha = (vEdgeC[i0] + vEdgeC[i1]) * 0.5f / sdt2;
                float s = -C / (w0 + w1 + alpha);
                float nx = dx / d, ny = dy / d;

                pos[i0].x -= w0 * s * nx;
                pos[i0].y -= w0 * s * ny;
                pos[i1].x += w1 * s * nx;
                pos[i1].y += w1 * s * ny;
            }
        }

        void SolveRestSprings(float sdt)
        {
            float sdt2 = sdt * sdt;
            for (int i = 0; i < nV; i++)
            {
                if (invMass[i] == 0f) continue;
                float factor = vRestC[i] == 0f
                    ? 1f
                    : invMass[i] / (invMass[i] + vRestC[i] / sdt2);
                pos[i].x += factor * (rest[i].x - pos[i].x);
                pos[i].y += factor * (rest[i].y - pos[i].y);
            }
        }

        void UpdateVelocities(float sdt)
        {
            for (int i = 0; i < nV; i++)
            {
                if (invMass[i] == 0f) continue;
                vel[i].x = (pos[i].x - prev[i].x) / sdt;
                vel[i].y = (pos[i].y - prev[i].y) / sdt;
            }
        }

        /// <summary>
        /// Grab all verts within radius of (gx,gy) with cosine falloff.
        /// Returns true if anything was grabbed. Bails out if the nearest
        /// vertex is rigid (so a rigid region cannot pull surroundings).
        /// </summary>
        public bool StartGrab(float gx, float gy, float radius, float maxDrag)
        {
            EndGrab(); // safety: release any prior grab first

            grabActive = false;
            grab.Clear();
            grabStart   = new Vector3(gx, gy, 0f);
            grabCurr    = grabStart;
            grabMaxDrag = maxDrag;

            // If the grab centre lands on a rigid vertex, cancel entirely.
            float minD2 = float.PositiveInfinity;
            float nearestEdgeC = Presets.BG_EDGE_C;
            for (int i = 0; i < nV; i++)
            {
                float dx = pos[i].x - gx, dy = pos[i].y - gy;
                float d2 = dx * dx + dy * dy;
                if (d2 < minD2) { minD2 = d2; nearestEdgeC = vEdgeC[i]; }
            }
            if (nearestEdgeC == 0f) return false;

            float r2 = radius * radius;
            for (int i = 0; i < nV; i++)
            {
                if (invMass[i] == 0f) continue;
                float dx = pos[i].x - gx, dy = pos[i].y - gy;
                float d2 = dx * dx + dy * dy;
                if (d2 > r2) continue;

                float t = Mathf.Sqrt(d2) / radius;
                float distW = Mathf.Cos(t * Mathf.PI * 0.5f);

                float stretchMult = vEdgeC[i] == 0f
                    ? 0f
                    : Mathf.Min(2f, Mathf.Sqrt(vEdgeC[i] / Presets.BG_EDGE_C));
                float w = distW * stretchMult;
                if (w < 0.005f) continue;

                grab.Add(new GrabPoint
                {
                    id = i,
                    weight = w,
                    origPos = pos[i],
                    savedInvMass = invMass[i],
                });
                invMass[i] = 0f;
            }

            if (grab.Count > 0) { grabActive = true; return true; }
            return false;
        }

        public void MoveGrabbed(float wx, float wy)
        {
            if (!grabActive) return;
            float dx = wx - grabStart.x, dy = wy - grabStart.y;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d > grabMaxDrag)
            {
                dx *= grabMaxDrag / d;
                dy *= grabMaxDrag / d;
            }
            grabCurr = new Vector3(grabStart.x + dx, grabStart.y + dy, 0f);
        }

        public void EndGrab()
        {
            for (int k = 0; k < grab.Count; k++)
            {
                var gp = grab[k];
                invMass[gp.id] = gp.savedInvMass;
                var p = pos[gp.id]; p.z = 0f; pos[gp.id] = p;
            }
            grab.Clear();
            grabActive = false;
        }

        void ApplyGrab()
        {
            if (!grabActive) return;
            float dx = grabCurr.x - grabStart.x;
            float dy = grabCurr.y - grabStart.y;
            for (int k = 0; k < grab.Count; k++)
            {
                var gp = grab[k];
                pos[gp.id] = new Vector3(
                    gp.origPos.x + dx * gp.weight,
                    gp.origPos.y + dy * gp.weight,
                    gp.weight * 1.5f); // lift z so grabbed verts render in front
                vel[gp.id] = Vector3.zero;
            }
        }

        public void ResetToRest()
        {
            EndGrab();
            for (int i = 0; i < nV; i++)
            {
                pos[i]  = rest[i];
                prev[i] = rest[i];
                vel[i]  = Vector3.zero;
            }
        }
    }
}
