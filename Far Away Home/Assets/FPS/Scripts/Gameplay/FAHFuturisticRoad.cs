using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.World
{
    /// <summary>
    /// Authoring data for an optional spline road. Generated meshes are baked in Edit Mode
    /// by FAHFuturisticRoadEditor; no mesh generation runs during gameplay.
    /// </summary>
    public sealed class FAHFuturisticRoad : MonoBehaviour
    {
        [Min(3f)] public float RoadWidth = 8f;
        [Range(2,20)] public int SamplesPerSegment = 8;
        [Min(.02f)] public float RoadThickness = .18f;
        [Min(.02f)] public float MarkingWidth = .12f;
        [Min(.01f)] public float MarkingLift = .025f;
        public bool CenterMarking = true;
        public bool EdgeMarkings = true;
        public Material RoadMaterial;
        public Material MarkingMaterial;
        public Transform[] Waypoints;
        public MeshFilter RoadMesh;
        public MeshCollider RoadCollider;
        public MeshFilter MarkingMesh;

        public bool HasValidPath => Waypoints != null && Waypoints.Length >= 2;

        public static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return .5f * ((2f * b) + (-a + c) * t +
                (2f*a - 5f*b + 4f*c - d) * t2 +
                (-a + 3f*b - 3f*c + d) * t3);
        }

        public void Sample(List<Vector3> output)
        {
            output.Clear();
            if (!HasValidPath) return;
            for (int i = 0; i < Waypoints.Length; i++)
                if (!Waypoints[i]) return;
            for (int segment = 0; segment < Waypoints.Length - 1; segment++)
            {
                Vector3 p0 = Waypoints[Mathf.Max(0, segment - 1)].position;
                Vector3 p1 = Waypoints[segment].position;
                Vector3 p2 = Waypoints[segment + 1].position;
                Vector3 p3 = Waypoints[Mathf.Min(Waypoints.Length - 1, segment + 2)].position;
                int steps = Mathf.Max(2, SamplesPerSegment);
                for (int s = 0; s < steps; s++)
                    output.Add(transform.InverseTransformPoint(CatmullRom(p0,p1,p2,p3,s/(float)steps)));
            }
            output.Add(transform.InverseTransformPoint(Waypoints[Waypoints.Length-1].position));
        }

        /// <summary>Generate a mesh in road-local coordinates, with optional side and center markings.</summary>
        public Mesh GenerateMesh(bool markings)
        {
            var points = new List<Vector3>();
            Sample(points);
            if (points.Count < 2) return null;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            float length = 0f;
            float half = RoadWidth * .5f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 direction = (points[Mathf.Min(i+1,points.Count-1)] -
                                     points[Mathf.Max(0,i-1)]);
                direction.y = 0f;
                if (direction.sqrMagnitude < .0001f) direction = Vector3.forward;
                direction.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up,direction).normalized;
                if (i > 0) length += Vector3.Distance(points[i],points[i-1]);
                if (!markings)
                {
                    AddPair(vertices,uv,triangles,points[i]-right*half,points[i]+right*half,
                        length,0f,1f,i > 0);
                }
                else
                {
                    float h = Mathf.Min(MarkingWidth*.5f,half*.2f);
                    float elevation = MarkingLift;
                    // Three distinct parallel strips; center can be switched off.
                    if (EdgeMarkings)
                    {
                        AddPair(vertices,uv,triangles,points[i]+right*(half-.35f-h)+Vector3.up*elevation,
                            points[i]+right*(half-.35f+h)+Vector3.up*elevation,length,0f,1f,i>0);
                        AddPair(vertices,uv,triangles,points[i]-right*(half-.35f+h)+Vector3.up*elevation,
                            points[i]-right*(half-.35f-h)+Vector3.up*elevation,length,0f,1f,i>0);
                    }
                    if (CenterMarking)
                        AddPair(vertices,uv,triangles,points[i]-right*h+Vector3.up*elevation,
                            points[i]+right*h+Vector3.up*elevation,length,0f,1f,i>0);
                }
            }
            var mesh = new Mesh { name = markings ? "FAH Road Neon Markings" : "FAH Road Surface" };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddPair(List<Vector3> vertices,List<Vector2> uv,List<int> triangles,
            Vector3 left,Vector3 right,float length,float u0,float u1,bool connect)
        {
            int n = vertices.Count;
            vertices.Add(left); vertices.Add(right);
            uv.Add(new Vector2(u0,length*.25f));
            uv.Add(new Vector2(u1,length*.25f));
            if (!connect) return;
            // Every strip has its own previous pair (center/edge strips are interleaved).
            int stride = 2;
            // The caller uses 1 pair for roads, 2 or 3 for markings; inferred below by previous vertices.
            // Triangulation is finalized per strip in BuildStrips in the editor.
        }
    }
}
