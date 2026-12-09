using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MeshTools
{
    public class MeshSubdivider : MonoBehaviour
    {
        public int levels = 1;
        public float smoothFactor = 0.0f;

        [ContextMenu("Subdivide")]
        public void SubdivideAttachedMesh()
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            mf.sharedMesh = Subdivide(mf.sharedMesh, levels, smoothFactor);
        }

        public static Mesh Subdivide(Mesh source, int levels = 1, float smoothFactor = 0.0f)
        {
            Mesh current = Object.Instantiate(source);
            current.name = source.name + "_Subdiv";

            int clampedLevels = Mathf.Clamp(levels, 1, 4);
            for (int l = 0; l < clampedLevels; l++)
            {
                current = SubdivideOnce(current, smoothFactor);
            }

            return current;
        }

        private static Mesh SubdivideOnce(Mesh mesh, float smoothFactor)
        {
            Vector3[] srcVerts = mesh.vertices;
            Vector3[] srcNorms = mesh.normals;
            Vector2[] srcUvs = mesh.uv;
            bool hasNorms = srcNorms.Length == srcVerts.Length;
            bool hasUvs = srcUvs.Length == srcVerts.Length;

            List<Vector3> verts = new List<Vector3>(srcVerts);
            List<Vector3> norms = hasNorms ? new List<Vector3>(srcNorms) : null;
            List<Vector2> uvs = hasUvs ? new List<Vector2>(srcUvs) : null;

            Dictionary<long, int> edgeMidpoints = new Dictionary<long, int>();

            int GetMidpoint(int i0, int i1)
            {
                int a = Mathf.Min(i0, i1);
                int b = Mathf.Max(i0, i1);
                long key = ((long)a << 32) | (uint)b;

                if (edgeMidpoints.TryGetValue(key, out int existing))
                    return existing;

                Vector3 p0 = verts[a];
                Vector3 p1 = verts[b];
                Vector3 mid = (p0 + p1) * 0.5f;

                if (hasNorms)
                {
                    Vector3 n0 = norms[a];
                    Vector3 n1 = norms[b];
                    Vector3 avgN = (n0 + n1).normalized;

                    if (smoothFactor > 0.0f)
                    {
                        float edgeLen = Vector3.Distance(p0, p1);
                        float dot = Mathf.Clamp(Vector3.Dot(n0, n1), -1.0f, 1.0f);
                        float bend = Mathf.Sqrt(Mathf.Max(0.0f, 1.0f - dot) * 0.5f);
                        mid += avgN * (edgeLen * bend * 0.25f * smoothFactor);
                    }

                    norms.Add(avgN);
                }

                if (hasUvs)
                    uvs.Add((uvs[a] + uvs[b]) * 0.5f);

                int newIdx = verts.Count;
                verts.Add(mid);
                edgeMidpoints[key] = newIdx;
                return newIdx;
            }

            int subMeshCount = mesh.subMeshCount;
            List<int[]> newSubMeshes = new List<int[]>(subMeshCount);

            for (int s = 0; s < subMeshCount; s++)
            {
                int[] tris = mesh.GetTriangles(s);
                List<int> outTris = new List<int>(tris.Length * 4);

                for (int i = 0; i < tris.Length; i += 3)
                {
                    int v0 = tris[i];
                    int v1 = tris[i + 1];
                    int v2 = tris[i + 2];

                    int m01 = GetMidpoint(v0, v1);
                    int m12 = GetMidpoint(v1, v2);
                    int m20 = GetMidpoint(v2, v0);

                    outTris.Add(v0); outTris.Add(m01); outTris.Add(m20);
                    outTris.Add(m01); outTris.Add(v1); outTris.Add(m12);
                    outTris.Add(m20); outTris.Add(m12); outTris.Add(v2);
                    outTris.Add(m01); outTris.Add(m12); outTris.Add(m20);
                }

                newSubMeshes.Add(outTris.ToArray());
            }

            Mesh result = new Mesh();
            result.name = mesh.name;
            result.indexFormat = verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            result.SetVertices(verts);
            if (hasNorms) result.SetNormals(norms);
            if (hasUvs) result.SetUVs(0, uvs);

            result.subMeshCount = subMeshCount;
            for (int s = 0; s < subMeshCount; s++)
                result.SetTriangles(newSubMeshes[s], s);

            if (!hasNorms || smoothFactor > 0.0f)
                result.RecalculateNormals();

            result.RecalculateBounds();
            return result;
        }

#if UNITY_EDITOR
        [MenuItem("Tools/Subdivide Selected Mesh")]
        private static void SubdivideSelected()
        {
            foreach (GameObject go in Selection.gameObjects)
            {
                MeshFilter mf = go.GetComponent<MeshFilter>();
                Undo.RecordObject(mf, "Subdivide Mesh");
                mf.sharedMesh = Subdivide(mf.sharedMesh, 1, 0.0f);
            }
        }
#endif
    }
}
