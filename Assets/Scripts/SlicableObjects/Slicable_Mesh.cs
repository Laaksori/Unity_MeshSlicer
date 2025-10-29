using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class Slicable_Mesh : SlicableBase
{
    public bool createPosSide = true;
    public bool createNegSide = true;
    public SplitMeshData _posSideData;
    public SplitMeshData _negSideData;
    public List<int> _posTris = new List<int>();
    public List<Vector3> _sortedVerts;

    public void Start()
    {

    }

    [Serializable]
    public class SplitMeshData
    {

        public List<Vector3> Vertices = new List<Vector3>();
        public List<Vector2> Uvs = new List<Vector2>();
        public List<Vector3> Normals = new List<Vector3>();
        public List<Vector4> Tangents = new List<Vector4>();
        public List<int> Triangles = new List<int>();
        //public List<List<int>> Submeshes = new List<List<int>>();

        public int AddValues(Vector3 vertex, Vector2 uv, Vector3 normal, Vector4 tangent)
        {
            int index = Vertices.Count;

            Vertices.Add(vertex);
            Uvs.Add(uv);
            Normals.Add(normal);
            Tangents.Add(tangent);

            return index;
        }
        public Mesh GetMesh()
        {

            var shape = new Mesh();
            shape.name = "Generated Mesh " + shape.GetInstanceID();
            shape.SetVertices(Vertices);
            shape.SetNormals(Normals);
            shape.SetUVs(0, Uvs);
            shape.SetTangents(Tangents);
            return shape;
        }
    }
    public override void SliceObject(Plane slicingPlane)
    {

        Stopwatch stopwatch = Stopwatch.StartNew();

        SplitMeshData originalObject = new SplitMeshData();
        SplitMeshData positiveObject = new SplitMeshData();
        SplitMeshData negativeObject = new SplitMeshData();

        Vector3 localNormal = transform.InverseTransformDirection(slicingPlane.normal);
        Vector3 worldPoint = slicingPlane.ClosestPointOnPlane(Vector3.zero);
        Vector3 localPoint = transform.InverseTransformPoint(worldPoint);
        Plane localPlane = new Plane(localNormal, localPoint);

        Mesh mesh = GetComponent<MeshFilter>().mesh;

        originalObject.Triangles = mesh.triangles.ToList();
        originalObject.Vertices = mesh.vertices.ToList();
        originalObject.Uvs = mesh.uv.ToList();
        originalObject.Normals = mesh.normals.ToList();
        originalObject.Tangents = mesh.tangents.ToList();

        List<int> cutTriangles = GetIntersectedTriangles(localPlane, originalObject.Triangles, originalObject.Vertices,
                                                                              out var positiveTriangles, out var negativeTriangles);

        int index_1, index_2, index_3;
        //Plane localPlane = new Plane(transform.InverseTransformDirection(slicingObject.transform.right), transform.InverseTransformPoint(slicingObject.transform.position));
        // triangle values
        // when a triangle is cut, two new points are made
        // each has a vertex, uv, normal, and tangent 
        Vector3 A_Vertex, B_Vertex, C_Vertex;
        Vector2 A_Uv, B_Uv, C_Uv;
        Vector3 A_Normal, B_Normal, C_Normal;
        Vector4 A_Tangent, B_Tangent, C_Tangent;


        bool side_1, side_2, side_3;
        int rotation, rotations, index_temp;

        // intersection values
        Vector3 AB, AC;
        float t1, t2;
        Ray ray = new Ray();


        // new points will be added to the end
        int createdCount = 0;

        // Triangles come in threes
        for (int i = 0; i < cutTriangles.Count; i += 3)
        {

            // indices 
            index_1 = cutTriangles[i];
            index_2 = cutTriangles[i + 1];
            index_3 = cutTriangles[i + 2];

            // which side are the vertices on
            side_1 = localPlane.GetSide(mesh.vertices[index_1]);
            side_2 = localPlane.GetSide(mesh.vertices[index_2]);
            side_3 = localPlane.GetSide(mesh.vertices[index_3]);


            // make the solo vert the first
            rotations = 0; // 1st
            if (side_2 != side_1
             && side_2 != side_3)
                rotations = 2; // 2nd
            else if (side_3 != side_1
                  && side_3 != side_2)
                rotations = 1; // 3rd

            // rotation to keep order
            // for rendering
            for (rotation = 0; rotation < rotations; rotation++)
            {
                index_temp = index_3;
                index_3 = index_2;
                index_2 = index_1;
                index_1 = index_temp;
            }

            // Get Values
            A_Vertex = originalObject.Vertices[index_1];
            A_Uv = originalObject.Uvs[index_1];
            A_Normal = originalObject.Normals[index_1];
            A_Tangent = originalObject.Tangents[index_1];

            B_Vertex = originalObject.Vertices[index_2];
            B_Uv = originalObject.Uvs[index_2];
            B_Normal = originalObject.Normals[index_2];
            B_Tangent = originalObject.Tangents[index_2];

            C_Vertex = originalObject.Vertices[index_3];
            C_Uv = originalObject.Uvs[index_3];
            C_Normal = originalObject.Normals[index_3];
            C_Tangent = originalObject.Tangents[index_3];
            // now to find the intersection values
            // between the solo point and the others

            // direction and length
            AB = B_Vertex - A_Vertex;
            ray.origin = A_Vertex;
            ray.direction = AB.normalized; // direction
            localPlane.Raycast(ray, out float distance_1);

            AC = C_Vertex - A_Vertex;
            ray.direction = AC.normalized;
            localPlane.Raycast(ray, out float distance_2);

            t1 = distance_1 / AB.magnitude; // length
            t2 = distance_2 / AC.magnitude;

            Vector3 newVertexA = Vector3.Lerp(A_Vertex, B_Vertex, t1);
            Vector3 newA_UV = Vector2.Lerp(A_Uv, B_Uv, t1);
            Vector3 newA_normal = Vector3.Lerp(A_Normal, B_Normal, t1);
            Vector3 newA_tangent = Vector4.Lerp(A_Tangent, B_Tangent, t1);


            Vector3 newVertexB = Vector3.Lerp(A_Vertex, C_Vertex, t2);
            Vector3 newB_UV = Vector2.Lerp(A_Uv, C_Uv, t2);
            Vector3 newB_normal = Vector3.Lerp(A_Normal, C_Normal, t2);
            Vector3 newB_tangent = Vector4.Lerp(A_Tangent, C_Tangent, t2);

            originalObject.Vertices.Add(newVertexA);
            originalObject.Uvs.Add(newA_UV);
            originalObject.Normals.Add(newA_normal);
            originalObject.Tangents.Add(newA_tangent);

            originalObject.Vertices.Add(newVertexB);
            originalObject.Uvs.Add(newB_UV);
            originalObject.Normals.Add(newB_normal);
            originalObject.Tangents.Add(newB_tangent);


            int newIndexA = originalObject.Vertices.Count - 2;
            int newIndexB = originalObject.Vertices.Count - 1;

            createdCount += 2;

            // save triangles
            if (localPlane.GetSide(A_Vertex))
            {
                positiveTriangles.Add(index_1);
                positiveTriangles.Add(newIndexA);
                positiveTriangles.Add(newIndexB);

                negativeTriangles.Add(newIndexA);
                negativeTriangles.Add(index_2);
                negativeTriangles.Add(index_3);

                negativeTriangles.Add(index_3);
                negativeTriangles.Add(newIndexB);
                negativeTriangles.Add(newIndexA);
            }
            else
            {
                negativeTriangles.Add(index_1);
                negativeTriangles.Add(newIndexA);
                negativeTriangles.Add(newIndexB);

                positiveTriangles.Add(newIndexA);
                positiveTriangles.Add(index_2);
                positiveTriangles.Add(index_3);

                positiveTriangles.Add(index_3);
                positiveTriangles.Add(newIndexB);
                positiveTriangles.Add(newIndexA);
            }

        } // intersection forloop end
        _negSideData = negativeObject;
        _posSideData = positiveObject;

        if (createPosSide)
        {
            Mesh posMesh = originalObject.GetMesh();
            posMesh.triangles = positiveTriangles.ToArray();

            GameObject posGO = new GameObject("Pos_" + gameObject.name);
            posGO.transform.position = transform.position;
            posGO.transform.rotation = transform.rotation;
            posGO.transform.localScale = transform.localScale;
            var meshFilter = posGO.AddComponent<MeshFilter>();
            meshFilter.mesh = posMesh;
            var meshRenderer = posGO.AddComponent<MeshRenderer>();
            meshRenderer.material = GetComponent<MeshRenderer>().material;
        }
        if (createNegSide)
        {
            Mesh negMesh = originalObject.GetMesh();
            negMesh.triangles = negativeTriangles.ToArray();

            GameObject negGO = new GameObject("Neg_" + gameObject.name);
            negGO.transform.position = transform.position;
            negGO.transform.rotation = transform.rotation;
            negGO.transform.localScale = transform.localScale;
            var meshFilter1 = negGO.AddComponent<MeshFilter>();
            meshFilter1.mesh = negMesh;
            var meshRenderer1 = negGO.AddComponent<MeshRenderer>();
            meshRenderer1.material = GetComponent<MeshRenderer>().material;
        }
        stopwatch.Stop();
        Debug.Log("FAST MS: " + stopwatch.ElapsedMilliseconds);

        gameObject.SetActive(false);
    }

    List<int> GetIntersectedTriangles(Plane localPlane, List<int> triangles, List<Vector3> vertices,
            out List<int> positiveTriangles, out List<int> negativeTriangles)
    {
        positiveTriangles = new List<int>();
        negativeTriangles = new List<int>();

        List<int> cutTriangles = new List<int>();
        int index_1, index_2, index_3;
        bool side_1, side_2, side_3;
        for (int i = 0; i < triangles.Count; i += 3)
        {
            index_1 = triangles[i];
            index_2 = triangles[i + 1];
            index_3 = triangles[i + 2];

            side_1 = localPlane.GetSide(vertices[index_1]);
            side_2 = localPlane.GetSide(vertices[index_2]);
            side_3 = localPlane.GetSide(vertices[index_3]);

            if (side_1 == side_2
            && side_2 == side_3)
            {
                // Right side
                if (side_1)
                {
                    positiveTriangles.Add(index_1);
                    positiveTriangles.Add(index_2);
                    positiveTriangles.Add(index_3);
                }
                else
                {
                    negativeTriangles.Add(index_1);
                    negativeTriangles.Add(index_2);
                    negativeTriangles.Add(index_3);
                }
            }
            else
            {
                cutTriangles.Add(index_1);
                cutTriangles.Add(index_2);
                cutTriangles.Add(index_3);
            }
        }

        return cutTriangles;
    }
}

