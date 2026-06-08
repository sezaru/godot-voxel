using Godot;
using System;
using System.Collections.Generic;

namespace GreedyVoxel
{
    public static class GreedyMesher
    {
        public struct Quad
        {
            public Vector3 P0, P1, P2, P3; // CCW from outside
            public Vector3 Normal;
            public int Type;               // block type magnitude
        }

        public struct MeshStats
        {
            public int QuadCount;      // merged faces (facesAfter)
            public int FacesBefore;    // naive hidden-face-culled count
        }

        // --- Public API -------------------------------------------------

        /// <summary>
        /// Run greedy meshing and return an ArrayMesh with vertex colors.
        /// palette[type] → Color; falls back to white for unknown types.
        /// Call this on the main thread (Godot API).
        /// </summary>
        public static ArrayMesh BuildMesh(VoxelVolume vol, Color[] palette = null)
        {
            var (quads, _) = GetQuads(vol);
            return QuadsToMesh(quads, palette);
        }

        /// <summary>
        /// Pure-C# step — safe to call from a background thread.
        /// Returns quads + reduction statistics.
        /// </summary>
        public static (List<Quad> quads, MeshStats stats) GetQuads(VoxelVolume vol)
        {
            var dims = new int[] { vol.SizeX, vol.SizeY, vol.SizeZ };
            var quads = new List<Quad>(256);
            int facesBefore = 0;

            for (int d = 0; d < 3; d++)
            {
                int u = (d + 1) % 3;
                int v = (d + 2) % 3;
                var x = new int[3];
                var q = new int[3];
                q[d] = 1;

                var mask = new int[dims[u] * dims[v]];

                for (x[d] = -1; x[d] < dims[d];)
                {
                    // Build face mask for this slice.
                    int n = 0;
                    for (x[v] = 0; x[v] < dims[v]; x[v]++)
                    {
                        for (x[u] = 0; x[u] < dims[u]; x[u]++, n++)
                        {
                            int a = x[d] >= 0 ? vol.Get(x[0], x[1], x[2]) : 0;
                            int b = x[d] < dims[d] - 1
                                ? vol.Get(x[0] + q[0], x[1] + q[1], x[2] + q[2])
                                : 0;

                            if ((a != 0) == (b != 0))
                            {
                                mask[n] = 0;
                            }
                            else if (a != 0)
                            {
                                mask[n] = a;   // face pointing +d
                                facesBefore++;
                            }
                            else
                            {
                                mask[n] = -b;  // face pointing -d
                                facesBefore++;
                            }
                        }
                    }

                    x[d]++;

                    // Greedy rectangle extraction.
                    n = 0;
                    for (int j = 0; j < dims[v]; j++)
                    {
                        for (int i = 0; i < dims[u];)
                        {
                            int c = mask[n];
                            if (c == 0) { i++; n++; continue; }

                            // Step 1 — width along u.
                            int w = 1;
                            while (i + w < dims[u] && mask[n + w] == c)
                                w++;

                            // Step 2 — height along v.
                            int h = 1;
                            bool stop = false;
                            while (j + h < dims[v])
                            {
                                for (int k = 0; k < w; k++)
                                {
                                    if (mask[n + k + h * dims[u]] != c)
                                    {
                                        stop = true;
                                        break;
                                    }
                                }
                                if (stop) break;
                                h++;
                            }

                            // Emit merged quad.
                            x[u] = i;
                            x[v] = j;
                            var du = new int[3];
                            var dv_ = new int[3];
                            du[u] = w;
                            dv_[v] = h;
                            quads.Add(MakeQuad(x, du, dv_, d, c));

                            // Step 3 — mark consumed.
                            for (int l = 0; l < h; l++)
                                for (int k = 0; k < w; k++)
                                    mask[n + k + l * dims[u]] = 0;

                            i += w;
                            n += w;
                        }
                    }
                }
            }

            var stats = new MeshStats { QuadCount = quads.Count, FacesBefore = facesBefore };
            return (quads, stats);
        }

        /// <summary>
        /// Convert quads to an ArrayMesh. Must run on the main Godot thread.
        /// </summary>
        public static ArrayMesh QuadsToMesh(List<Quad> quads, Color[] palette = null)
        {
            if (quads.Count == 0)
                return new ArrayMesh();

            int vc = quads.Count * 4;
            var verts   = new Vector3[vc];
            var normals = new Vector3[vc];
            var colors  = new Color[vc];
            var indices = new int[quads.Count * 6];

            for (int qi = 0; qi < quads.Count; qi++)
            {
                ref var q  = ref System.Runtime.CompilerServices.Unsafe.AsRef(quads[qi]);  // avoid struct copy
                int vi = qi * 4;
                int ii = qi * 6;

                verts[vi]     = q.P0;
                verts[vi + 1] = q.P1;
                verts[vi + 2] = q.P2;
                verts[vi + 3] = q.P3;

                var col = palette != null && q.Type < palette.Length
                    ? palette[q.Type]
                    : Colors.White;
                for (int k = 0; k < 4; k++)
                {
                    normals[vi + k] = q.Normal;
                    colors[vi + k]  = col;
                }

                indices[ii]     = vi;
                indices[ii + 1] = vi + 1;
                indices[ii + 2] = vi + 2;
                indices[ii + 3] = vi;
                indices[ii + 4] = vi + 2;
                indices[ii + 5] = vi + 3;
            }

            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = new PackedVector3Array(verts);
            arrays[(int)Mesh.ArrayType.Normal] = new PackedVector3Array(normals);
            arrays[(int)Mesh.ArrayType.Color]  = new PackedColorArray(colors);
            arrays[(int)Mesh.ArrayType.Index]  = new PackedInt32Array(indices);

            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }

        // --- Internal ---------------------------------------------------

        private static Quad MakeQuad(int[] b, int[] du, int[] dv, int d, int c)
        {
            bool pos = c > 0;
            var p0 = new Vector3(b[0],           b[1],           b[2]);
            var p1 = new Vector3(b[0] + du[0],   b[1] + du[1],   b[2] + du[2]);
            var p2 = new Vector3(b[0] + du[0] + dv[0], b[1] + du[1] + dv[1], b[2] + du[2] + dv[2]);
            var p3 = new Vector3(b[0] + dv[0],   b[1] + dv[1],   b[2] + dv[2]);

            var normal = d switch
            {
                0 => new Vector3(pos ? 1 : -1, 0, 0),
                1 => new Vector3(0, pos ? 1 : -1, 0),
                _ => new Vector3(0, 0, pos ? 1 : -1),
            };

            // Winding: CCW from outside.
            return pos
                ? new Quad { P0 = p0, P1 = p1, P2 = p2, P3 = p3, Normal = normal, Type = Math.Abs(c) }
                : new Quad { P0 = p0, P1 = p3, P2 = p2, P3 = p1, Normal = normal, Type = Math.Abs(c) };
        }
    }
}
