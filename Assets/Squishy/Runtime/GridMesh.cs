using System.Collections.Generic;
using UnityEngine;

namespace Squishy
{
    /// <summary>
    /// Pure data container for the soft-body grid mesh.
    /// Positions are in world-space (centred on origin).
    /// imgUV uses (0,0) = top-left of the source image (matches web version).
    /// texUV flips V so Unity's texture sampling looks right (Unity uv origin = bottom-left).
    /// </summary>
    public class GridMesh
    {
        public int NX;
        public int NY;
        public int NV;
        public float WorldW;
        public float WorldH;

        public Vector3[] Positions;   // length NV
        public Vector2[] ImgUV;       // length NV (0,0) = top-left
        public Vector2[] TexUV;       // length NV (0,0) = bottom-left (Unity)
        public int[]    Triangles;    // length segX*segY*6
        public int[]    EdgeIds;      // pairs, length 2 * edgeCount

        public static GridMesh Generate(float worldW, float worldH, int segX, int segY)
        {
            int nX = segX + 1, nY = segY + 1;
            int nV = nX * nY;
            var m = new GridMesh
            {
                NX = nX, NY = nY, NV = nV,
                WorldW = worldW, WorldH = worldH,
                Positions = new Vector3[nV],
                ImgUV = new Vector2[nV],
                TexUV = new Vector2[nV],
                Triangles = new int[segX * segY * 6],
            };

            for (int j = 0; j < nY; j++)
            for (int i = 0; i < nX; i++)
            {
                int idx = j * nX + i;
                float u = (float)i / segX;
                float v = (float)j / segY;
                m.Positions[idx] = new Vector3((u - 0.5f) * worldW, (0.5f - v) * worldH, 0f);
                m.ImgUV[idx] = new Vector2(u, v);
                m.TexUV[idx] = new Vector2(u, 1f - v);
            }

            int ti = 0;
            for (int j = 0; j < segY; j++)
            for (int i = 0; i < segX; i++)
            {
                int a = j * nX + i;
                int b = a + 1;
                int c = a + nX;
                int d = c + 1;
                // Unity default front face is CW in view space when using default culling;
                // we render this material double-sided so winding doesn't matter visually.
                m.Triangles[ti++] = a; m.Triangles[ti++] = b; m.Triangles[ti++] = c;
                m.Triangles[ti++] = b; m.Triangles[ti++] = d; m.Triangles[ti++] = c;
            }

            // Edges: H, V, and both diagonals per cell (same as web version)
            var edgeSet = new HashSet<long>();
            var edgeList = new List<int>();
            void AddEdge(int ia, int ib)
            {
                long k = ((long)Mathf.Min(ia, ib) * nV) + Mathf.Max(ia, ib);
                if (edgeSet.Add(k)) { edgeList.Add(ia); edgeList.Add(ib); }
            }
            for (int j = 0; j < nY; j++)
            for (int i = 0; i < nX; i++)
            {
                int idx = j * nX + i;
                if (i < segX)                 AddEdge(idx, idx + 1);
                if (j < segY)                 AddEdge(idx, idx + nX);
                if (i < segX && j < segY)     AddEdge(idx, idx + nX + 1);
                if (i > 0    && j < segY)     AddEdge(idx, idx + nX - 1);
            }
            m.EdgeIds = edgeList.ToArray();
            return m;
        }
    }
}
