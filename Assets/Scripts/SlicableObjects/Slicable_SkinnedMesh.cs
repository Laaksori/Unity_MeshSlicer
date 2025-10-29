using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using Unity.Mathematics;

public class Slicable_SkinnedMesh : SlicableBase
{
    [Serializable]
    public class DebugData
    {
        public List<int> boneIndices;
    }
    public struct IntersectedMesh
    {
        public int[] pos_triangles;
        public int[] neg_triangles;
        public Vector3[] vertices;
        public Vector2[] uvs;
        public Vector3[] normals;
        public Vector4[] tangents;
        public byte[] bonesPerVertex;
        public BoneWeight1[] boneweights;
    }
    [Serializable]
    public struct BoundsPoints
    {
        public Vector3[] points;

        public bool IntersectedByPlane(Plane plane)
        {
            bool side1 = plane.GetSide(points[0]);
            for (int i = 1; i < points.Length; i++)
            {
                bool side = plane.GetSide(points[i]);
                if (side != side1)
                {
                    return true;
                }
            }
            return false;
        }
        //    a1 - 0          b1 - 2
        //     /^^^^^^^^^^^^^/|
        //    /  |          / |
        // c1/ - 4       d1/  | - 6
        //   --------------   |
        //   |   |        |   |
        //   |            |   |
        //   |   |        |   |
        //   |            |   |
        //   | a2 - 1-  - | - /b2 - 3
        //   |  /         |  /
        //   |            | /
        // c2|/_5_________|/d2 - 7
        public void DrawBounds(Transform transform)
        {
            DrawEdge(transform, points[0], points[2], Color.green, 1f);
            DrawEdge(transform, points[0], points[4], Color.green, 1f);
            DrawEdge(transform, points[0], points[1], Color.green, 1f);

            DrawEdge(transform, points[6], points[4], Color.blue, 1f);
            DrawEdge(transform, points[6], points[2], Color.blue, 1f);
            DrawEdge(transform, points[6], points[7], Color.blue, 1f);

            DrawEdge(transform, points[5], points[4], Color.red, 1f);
            DrawEdge(transform, points[5], points[7], Color.red, 1f);
            DrawEdge(transform, points[5], points[1], Color.red, 1f);

            DrawEdge(transform, points[3], points[7], Color.yellow, 1f);
            DrawEdge(transform, points[3], points[1], Color.yellow, 1f);
            DrawEdge(transform, points[3], points[2], Color.yellow, 1f);
        }
        private void DrawEdge(Transform transform, Vector3 a, Vector3 b, Color color = default, float duration = 100f)
        {
            Debug.DrawLine(transform.TransformPoint(a), transform.TransformPoint(b), color, duration);
        }
    }
    [Tooltip("If either side of the split mesh has less bones than this, create a normal mesh instead of a skinned mesh")]
    public int min_boneAmountForSides = 3;
    [Tooltip("Objects in this array are not sliced and are added to the side they are more in")]
    public SkinnedMeshRenderer[] ignoreSlice;
    [Tooltip("Creates a ragdoll from both sides")]
    public bool createRagdoll = false;

    public List<int> _positiveBoneIndices;
    public List<int> _negativeBoneIndices;
    public List<SkinnedMeshRenderer> _posMeshes;
    public List<SkinnedMeshRenderer> _negMeshes;

    public SkinnedMeshRenderer[] skinnedMeshes;
    public BoundsPoints[] boundsPoints;
    public List<int>[] boneIndices;
    public GameObject[] meshGameObjects;
    public List<DebugData> debugData;
    // Start is called before the first frame update

    private void Reset()
    {
        skinnedMeshes = GetComponentsInChildren<SkinnedMeshRenderer>();
        boundsPoints = new BoundsPoints[skinnedMeshes.Length];
        meshGameObjects = new GameObject[skinnedMeshes.Length];
        boneIndices = new List<int>[skinnedMeshes.Length];
        debugData = new List<DebugData>();
        for (int i = 0; i < skinnedMeshes.Length; i++)
        {
            debugData.Add(new DebugData());
        }
        for (int i = 0; i < skinnedMeshes.Length; i++)
        {

            Bounds bounds = skinnedMeshes[i].bounds;
            BoundsPoints bp = new BoundsPoints();
            var b1 = transform.InverseTransformPoint(bounds.max);
            var c2 = transform.InverseTransformPoint(bounds.min);
            var a2 = new Vector3(c2.x, c2.y, b1.z);
            var b2 = new Vector3(b1.x, c2.y, b1.z);
            var d2 = new Vector3(b1.x, c2.y, c2.z);
            var a1 = new Vector3(c2.x, b1.y, b1.z);
            var c1 = new Vector3(c2.x, b1.y, c2.z);
            var d1 = new Vector3(b1.x, b1.y, c2.z);
            bp.points = new Vector3[] { a1, a2, b1, b2, c1, c2, d1, d2 };
            boundsPoints[i] = bp;
            boneIndices[i] = GetBoneIndices(skinnedMeshes[i]);
            meshGameObjects[i] = skinnedMeshes[i].gameObject;

            DebugData data = new DebugData();
            data.boneIndices = GetBoneIndices(skinnedMeshes[i]);
            debugData[i] = data;
        }
    }
    private List<int> GetBoneIndices(SkinnedMeshRenderer smr)
    {
        Mesh mesh = smr.sharedMesh;
        var bonesPerVertex = mesh.GetBonesPerVertex();
        var boneWeights = mesh.GetAllBoneWeights();

        List<int> boneIndices = new List<int>();
        int boneWeightIndex = 0;
        for (int i = 0; i < mesh.vertexCount; i++)
        {
            int numberOfBonesForThisVertex = bonesPerVertex[i];
            for (var j = 0; j < numberOfBonesForThisVertex; j++)
            {
                var currentBoneWeight = boneWeights[boneWeightIndex];
                if (!boneIndices.Contains(currentBoneWeight.boneIndex))
                {
                    boneIndices.Add(currentBoneWeight.boneIndex);
                }
                boneWeightIndex++;
            }
        }
        return boneIndices;
    }
    void Start()
    {
        Reset();

    }

    public Animator _animator;

    public override void SliceObject(Plane slicingPlane)
    {
        Vector3 localNormal = transform.InverseTransformDirection(slicingPlane.normal);
        Vector3 worldPoint = slicingPlane.ClosestPointOnPlane(Vector3.zero);
        Vector3 localPoint = transform.InverseTransformPoint(worldPoint);
        Plane localPlane = new Plane(localNormal, localPoint);

        //Debug.Log("Sliced SkinnedMeshMulti");

        HashSet<int> positiveBoneIndices = new HashSet<int>();
        HashSet<int> negativeBoneIndices = new HashSet<int>();
        List<SkinnedMeshRenderer> positiveSideMeshes = new List<SkinnedMeshRenderer>();
        List<SkinnedMeshRenderer> negativeSideMeshes = new List<SkinnedMeshRenderer>();
        List<SkinnedMeshRenderer> intersectedMeshes = new List<SkinnedMeshRenderer>();
        List<GameObject> positiveGameObjects = new List<GameObject>();
        List<GameObject> negativeGameObjects = new List<GameObject>();
        List<SkinnedMeshRenderer> newPositiveMeshes = new List<SkinnedMeshRenderer>();
        List<SkinnedMeshRenderer> newNegativeMeshes = new List<SkinnedMeshRenderer>();

        for (int i = 0; i < boundsPoints.Length; i++)
        {
            if (!boundsPoints[i].IntersectedByPlane(localPlane))
            {
                if (localPlane.GetSide(boundsPoints[i].points[0]))
                {
                    positiveSideMeshes.Add(skinnedMeshes[i]);
                    positiveBoneIndices.UnionWith(boneIndices[i]);

                }
                else
                {
                    negativeSideMeshes.Add(skinnedMeshes[i]);
                    negativeBoneIndices.UnionWith(boneIndices[i]);
                }
            }
            else
            {

                intersectedMeshes.Add(skinnedMeshes[i]);
            }
        }
        var bones = skinnedMeshes[0].bones;
        var bindposes = skinnedMeshes[0].sharedMesh.bindposes;

        List<byte> newBonesPerVertexPositive = new List<byte>();
        List<byte> newBonesPerVertexNegative = new List<byte>();
        List<BoneWeight1> newBoneweightsPositive = new List<BoneWeight1>();
        List<BoneWeight1> newBoneweightsNegative = new List<BoneWeight1>();

        List<Vector3> newVertices = new List<Vector3>();
        List<Vector2> newUVs = new List<Vector2>();
        List<Vector3> newNormals = new List<Vector3>();
        List<Vector4> newTangents = new List<Vector4>();
        List<int> trianglesPositive = new List<int>();
        List<int> trianglesNegative = new List<int>();
        foreach (SkinnedMeshRenderer intersectedMesh in intersectedMeshes)
        {
            Mesh mesh = intersectedMesh.sharedMesh;
            var triangles = mesh.triangles;
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uvs = mesh.uv;
            var tangents = mesh.tangents;

            NativeArray<byte> bonesPerVertex = mesh.GetBonesPerVertex();
            NativeArray<BoneWeight1> boneweights = mesh.GetAllBoneWeights();

            int index_1, index_2, index_3;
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
            int createdIndexA, createdIndexB;
            int v1_bones, v2_bones, v3_bones;
            int startIndex;

            //List<int> cutTriangles = MeshSlicerUtility.GetIntersectedTriangles(localPlane, triangles, vertices,
            //                                                                  out var positiveTriangles, out var negativeTriangles);

            //trianglesPositive = positiveTriangles;
            //trianglesNegative = negativeTriangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                // indices 
                index_1 = triangles[i];
                index_2 = triangles[i + 1];
                index_3 = triangles[i + 2];

                // which side are the vertices on
                side_1 = localPlane.GetSide(vertices[index_1]);
                side_2 = localPlane.GetSide(vertices[index_2]);
                side_3 = localPlane.GetSide(vertices[index_3]);

                // bone stuff
                v1_bones = bonesPerVertex[index_1];
                v2_bones = bonesPerVertex[index_2];
                v3_bones = bonesPerVertex[index_3];



                // whole triangle
                if (side_1 == side_2
                 && side_2 == side_3)
                {
                    // Right side
                    if (side_1)
                    {
                        trianglesPositive.Add(index_1);
                        trianglesPositive.Add(index_2);
                        trianglesPositive.Add(index_3);

                        AddBoneIndicesToSide(v1_bones, index_1, positiveBoneIndices, boneweights, bonesPerVertex);
                        AddBoneIndicesToSide(v2_bones, index_2, positiveBoneIndices, boneweights, bonesPerVertex);
                        AddBoneIndicesToSide(v3_bones, index_3, positiveBoneIndices, boneweights, bonesPerVertex);

                    }
                    else // Left side
                    {
                        trianglesNegative.Add(index_1);
                        trianglesNegative.Add(index_2);
                        trianglesNegative.Add(index_3);


                        AddBoneIndicesToSide(v1_bones, index_1, negativeBoneIndices, boneweights, bonesPerVertex);
                        AddBoneIndicesToSide(v2_bones, index_2, negativeBoneIndices, boneweights, bonesPerVertex);
                        AddBoneIndicesToSide(v3_bones, index_3, negativeBoneIndices, boneweights, bonesPerVertex);
                    }
                }
                else // cut Triangle
                {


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
                    A_Vertex = mesh.vertices[index_1];
                    A_Uv = mesh.uv[index_1];
                    A_Normal = mesh.normals[index_1];
                    A_Tangent = mesh.tangents[index_1];

                    B_Vertex = mesh.vertices[index_2];
                    B_Uv = mesh.uv[index_2];
                    B_Normal = mesh.normals[index_2];
                    B_Tangent = mesh.tangents[index_2];

                    C_Vertex = mesh.vertices[index_3];
                    C_Uv = mesh.uv[index_3];
                    C_Normal = mesh.normals[index_3];
                    C_Tangent = mesh.tangents[index_3];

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

                    createdIndexA = mesh.vertices.Length + newVertices.Count;
                    newVertices.Add(math.lerp(A_Vertex, B_Vertex, t1));
                    newUVs.Add(math.lerp(A_Uv, B_Uv, t1));
                    newNormals.Add(math.lerp(A_Normal, B_Normal, t1));
                    newTangents.Add(math.lerp(A_Tangent, B_Tangent, t1));

                    createdIndexB = mesh.vertices.Length + newVertices.Count;
                    newVertices.Add(math.lerp(A_Vertex, C_Vertex, t2));
                    newUVs.Add(math.lerp(A_Uv, C_Uv, t2));
                    newNormals.Add(math.lerp(A_Normal, C_Normal, t2));
                    newTangents.Add(math.lerp(A_Tangent, C_Tangent, t2));

                    if (localPlane.GetSide(A_Vertex))
                    {

                        newBonesPerVertexPositive.Add(bonesPerVertex[index_2]);
                        startIndex = GetBoneWeightStartIndex(bonesPerVertex, index_2);
                        for (int bpv = 0; bpv < bonesPerVertex[index_2]; bpv++)
                        {
                            newBoneweightsPositive.Add(boneweights[startIndex + bpv]);
                        }
                        startIndex = GetBoneWeightStartIndex(bonesPerVertex, index_3);
                        newBonesPerVertexPositive.Add(bonesPerVertex[index_3]);
                        for (int bpv = 0; bpv < bonesPerVertex[index_3]; bpv++)
                        {
                            newBoneweightsPositive.Add(boneweights[startIndex + bpv]);
                        }

                        startIndex = GetBoneWeightStartIndex(bonesPerVertex, index_1);
                        newBonesPerVertexNegative.Add(bonesPerVertex[index_1]);
                        newBonesPerVertexNegative.Add(bonesPerVertex[index_1]);
                        for (int bpv = 0; bpv < bonesPerVertex[index_1]; bpv++)
                        {
                            newBoneweightsNegative.Add(boneweights[startIndex + bpv]);
                        }
                        for (int bpv = 0; bpv < bonesPerVertex[index_1]; bpv++)
                        {
                            newBoneweightsNegative.Add(boneweights[startIndex + bpv]);
                        }
                        AddBoneIndicesToSide(v1_bones, index_1, positiveBoneIndices, boneweights, bonesPerVertex);
                        AddBoneIndicesToSide(v2_bones, index_2, negativeBoneIndices, boneweights, bonesPerVertex);
                        AddBoneIndicesToSide(v3_bones, index_3, negativeBoneIndices, boneweights, bonesPerVertex);
                        //// Positive side
                        trianglesPositive.Add(index_1);
                        trianglesPositive.Add(createdIndexA);
                        trianglesPositive.Add(createdIndexB);

                        //// Negative side
                        trianglesNegative.Add(createdIndexA);
                        trianglesNegative.Add(index_2);
                        trianglesNegative.Add(index_3);

                        trianglesNegative.Add(index_3);
                        trianglesNegative.Add(createdIndexB);
                        trianglesNegative.Add(createdIndexA);


                    }
                    else
                    {
                        newBonesPerVertexNegative.Add(bonesPerVertex[index_2]);
                        startIndex = GetBoneWeightStartIndex(bonesPerVertex, index_2);
                        for (int bpv = 0; bpv < bonesPerVertex[index_2]; bpv++)
                        {
                            newBoneweightsNegative.Add(boneweights[startIndex + bpv]);
                        }
                        startIndex = GetBoneWeightStartIndex(bonesPerVertex, index_3);
                        newBonesPerVertexNegative.Add(bonesPerVertex[index_3]);
                        for (int bpv = 0; bpv < bonesPerVertex[index_3]; bpv++)
                        {
                            newBoneweightsNegative.Add(boneweights[startIndex + bpv]);
                        }

                        startIndex = GetBoneWeightStartIndex(bonesPerVertex, index_1);
                        newBonesPerVertexPositive.Add(bonesPerVertex[index_1]);
                        newBonesPerVertexPositive.Add(bonesPerVertex[index_1]);
                        for (int bpv = 0; bpv < bonesPerVertex[index_1]; bpv++)
                        {
                            newBoneweightsPositive.Add(boneweights[startIndex + bpv]);
                        }
                        for (int bpv = 0; bpv < bonesPerVertex[index_1]; bpv++)
                        {
                            newBoneweightsPositive.Add(boneweights[startIndex + bpv]);
                        }

                        AddBoneIndicesToSide(v1_bones, index_1, negativeBoneIndices, boneweights, bonesPerVertex);
                        AddBoneIndicesToSide(v2_bones, index_2, positiveBoneIndices, boneweights, bonesPerVertex);
                        AddBoneIndicesToSide(v3_bones, index_3, positiveBoneIndices, boneweights, bonesPerVertex);
                        // Negative side
                        trianglesNegative.Add(index_1);
                        trianglesNegative.Add(createdIndexA);
                        trianglesNegative.Add(createdIndexB);

                        //// Positive side
                        trianglesPositive.Add(createdIndexA);
                        trianglesPositive.Add(index_2);
                        trianglesPositive.Add(index_3);

                        trianglesPositive.Add(index_3);
                        trianglesPositive.Add(createdIndexB);
                        trianglesPositive.Add(createdIndexA);
                    }

                }


            } // intersection forloop end

            newVertices.InsertRange(0, vertices);
            newUVs.InsertRange(0, uvs);
            newNormals.InsertRange(0, normals);
            newTangents.InsertRange(0, tangents);

            newBonesPerVertexPositive.InsertRange(0, bonesPerVertex);
            newBoneweightsPositive.InsertRange(0, boneweights);
            newBonesPerVertexNegative.InsertRange(0, bonesPerVertex);
            newBoneweightsNegative.InsertRange(0, boneweights);

            if (positiveBoneIndices.Count < min_boneAmountForSides)
            {
                //Mesh bakedMesh = new Mesh();
                //intersectedMesh.BakeMesh(bakedMesh);

                var posObject = CreateNormalMeshObject(intersectedMesh, trianglesPositive, newVertices, newNormals, newUVs, newTangents);
                positiveGameObjects.Add(posObject);
            }
            else
            {
                var newPosMesh = CreateSkinnedMeshRenderer(trianglesPositive, newVertices, newNormals, newUVs, newTangents, intersectedMesh.name, intersectedMesh,
                                                           newBonesPerVertexPositive, newBoneweightsPositive);
                newPositiveMeshes.Add(newPosMesh);
            }
            if (negativeBoneIndices.Count < min_boneAmountForSides)
            {
                var negObject = CreateNormalMeshObject(intersectedMesh, trianglesNegative, newVertices, newNormals, newUVs, newTangents);
                negativeGameObjects.Add(negObject);
            }
            else
            {
                var newNegMesh = CreateSkinnedMeshRenderer(trianglesNegative, newVertices, newNormals, newUVs, newTangents, intersectedMesh.name, intersectedMesh,
                                                           newBonesPerVertexNegative, newBoneweightsNegative);
                newNegativeMeshes.Add(newNegMesh);

            }

            bonesPerVertex.Dispose();
            boneweights.Dispose();
            newVertices.Clear();
            newUVs.Clear();
            newNormals.Clear();
            newTangents.Clear();
            trianglesPositive.Clear();
            trianglesNegative.Clear();
        } // intersected meshes foreach loop end

        //_animator.Rebind();
        gameObject.SetActive(false);

        var newPositiveObject = CreateNewSideHierarchyParent(transform.name + "_positive");

        var newPositiveMeshParent = CreateNewMeshParentObject(newPositiveObject.transform, "MeshParent_positive");

        var newNegativeObject = CreateNewSideHierarchyParent(transform.name + "_negative");

        var newNegativeMeshParent = CreateNewMeshParentObject(newNegativeObject.transform, "MeshParent_negative");

        var positiveBones = CreateSplitRig(positiveBoneIndices, bones, bindposes, out var newPositiveBindposes, out var positiveBoneCypher);
        positiveBones[0].parent = newPositiveObject.transform;

        var negativeBones = CreateSplitRig(negativeBoneIndices, bones, bindposes, out var newNegativeBindposes, out var negativeBoneCypher);
        negativeBones[0].parent = newNegativeObject.transform;

        List<SkinnedMeshRenderer> originalPositiveCopies = CopyOriginalMeshObjects(positiveSideMeshes, newPositiveMeshParent.transform);
        originalPositiveCopies.AddRange(newPositiveMeshes);
        foreach (var mesh in originalPositiveCopies)
        {
            mesh.transform.parent = newPositiveMeshParent.transform;
        }

        List<SkinnedMeshRenderer> originalNegativeCopies = CopyOriginalMeshObjects(negativeSideMeshes, newNegativeMeshParent.transform);
        originalNegativeCopies.AddRange(newNegativeMeshes);
        foreach (var mesh in originalNegativeCopies)
        {
            mesh.transform.parent = newNegativeMeshParent.transform;
        }
        ReassignBoneIndices(originalPositiveCopies, positiveBoneCypher, positiveBones.ToArray(), newPositiveBindposes);
        ReassignBoneIndices(originalNegativeCopies, negativeBoneCypher, negativeBones.ToArray(), newNegativeBindposes);
        if (!createRagdoll)
        {
            CopyAnimator(this.gameObject, newPositiveObject);
            CopyAnimator(this.gameObject, newNegativeObject);
        }


    }
    private void ReuseOldHierarchy()
    {

    }
    public GameObject CreateNewSideHierarchyParent(string name)
    {
        GameObject newHierarchyParent = new GameObject();
        newHierarchyParent.name = name;
        CopyAnimator(this.gameObject, newHierarchyParent);
        newHierarchyParent.transform.position = transform.position;
        newHierarchyParent.transform.rotation = transform.rotation;
        newHierarchyParent.transform.localScale = transform.localScale;
        return newHierarchyParent;
    }
    public GameObject CreateNewMeshParentObject(Transform parent, string name)
    {
        GameObject newMeshParent = new GameObject();
        newMeshParent.name = name;
        newMeshParent.transform.position = transform.position;
        newMeshParent.transform.rotation = transform.rotation;
        newMeshParent.transform.localScale = transform.localScale;
        newMeshParent.transform.parent = parent;
        return newMeshParent;
    }
    private void ReassignBoneIndices(List<SkinnedMeshRenderer> meshes, Dictionary<int, int> boneCypher, Transform[] bones, Matrix4x4[] bindposes)
    {
        foreach (var smr in meshes)
        {
            Mesh mesh = smr.sharedMesh;

            var bonesPerVertex = mesh.GetBonesPerVertex();
            var boneWeights = mesh.GetAllBoneWeights();
            if (bonesPerVertex.Length == 0)
            {
                Debug.LogWarning(smr.name + " is missing bonesPerVertex");
                continue;
            }
            if (boneWeights.Length == 0)
            {
                Debug.LogWarning(smr.name + " is missing boneWeights");
                continue;
            }

            var newBonesPerVertex = new List<byte>(bonesPerVertex.Length);
            var newBoneWeights = new List<BoneWeight1>();

            int boneWeightIndex = 0;
            for (int i = 0; i < bonesPerVertex.Length; i++)
            {
                int numBonesForVertex = bonesPerVertex[i];
                byte newBonesForVertex = 0;

                for (int j = 0; j < numBonesForVertex; j++)
                {
                    BoneWeight1 bw1 = boneWeights[boneWeightIndex + j];
                    if (boneCypher.TryGetValue(bw1.boneIndex, out int newIndex))
                    {
                        bw1.boneIndex = newIndex;
                        newBoneWeights.Add(bw1);
                        newBonesForVertex++;
                    }
                }

                newBonesPerVertex.Add(newBonesForVertex);
                boneWeightIndex += numBonesForVertex;
            }

            mesh.SetBoneWeights(newBonesPerVertex.ToNativeArray(Allocator.Temp), newBoneWeights.ToNativeArray(Allocator.Temp));

            smr.bones = bones;
            mesh.bindposes = bindposes;

            smr.gameObject.AddComponent<SkinnedMeshInfo>();

            // Clear lists after processing each mesh
            newBonesPerVertex.Clear();
            newBoneWeights.Clear();
        }
    }

    private List<SkinnedMeshRenderer> CopyOriginalMeshObjects(List<SkinnedMeshRenderer> originalMeshes, Transform meshObjectParent)
    {
        List<SkinnedMeshRenderer> newMeshes = new List<SkinnedMeshRenderer>();
        foreach (var originalMesh in originalMeshes)
        {
            Mesh original = originalMesh.sharedMesh;
            Mesh newMesh = new Mesh();
            newMesh.SetVertices(original.vertices);
            newMesh.SetUVs(0, original.uv);
            newMesh.SetNormals(original.normals);
            newMesh.SetTangents(original.tangents);
            newMesh.SetTriangles(original.triangles, 0);
            newMesh.SetBoneWeights(originalMesh.sharedMesh.GetBonesPerVertex(), originalMesh.sharedMesh.GetAllBoneWeights());
            GameObject newMeshObject = new GameObject(originalMesh.name);
            //CopyTransform(meshObjectParent, newMeshObject.transform);
            //newMeshObject.transform.parent = meshObjectParent;
            SkinnedMeshRenderer newSmr = newMeshObject.AddComponent<SkinnedMeshRenderer>();
            newSmr.sharedMesh = newMesh;
            newSmr.material = originalMesh.material;
            newMesh.RecalculateBounds();

            newMeshObject.transform.position = originalMesh.transform.InverseTransformPoint(originalMesh.transform.position);
            newMeshObject.transform.rotation = originalMesh.transform.rotation;
            newMeshObject.transform.localScale = originalMesh.transform.localScale;
            //newSmr.bones = bones;
            //newMesh.bindposes = bindposes;
            originalMesh.gameObject.SetActive(false);
            newMeshes.Add(newSmr);
        }
        return newMeshes;
    }
    public int GetBoneWeightStartIndex(NativeArray<byte> bonesPerVertex, int vertexIndex)
    {
        int startIndex = 0;

        // Accumulate the number of bones influencing all previous vertices
        for (int i = 0; i < vertexIndex; i++)
        {
            startIndex += bonesPerVertex[i];
        }

        return startIndex;
    }

    private void CopyTransform(Transform target, Transform toModify)
    {
        toModify.position = target.position;
        toModify.rotation = target.rotation;
        toModify.localScale = target.localScale;
    }

    private void AddBoneIndicesToSide(int boneAmount, int vertexIndex, HashSet<int> sideIndices, NativeArray<BoneWeight1> boneweights, NativeArray<byte> bonesPerVertex)
    {
        // Get the correct starting index in the boneweights array for this vertex
        int startIndex = 0;
        for (int i = 0; i < vertexIndex; i++)
        {
            startIndex += bonesPerVertex[i];
        }

        for (int b = 0; b < boneAmount; b++)
        {
            int boneIndex = boneweights[startIndex + b].boneIndex;
            if (!sideIndices.Contains(boneIndex))
            {
                sideIndices.Add(boneIndex);
            }
        }
    }
    private GameObject CreateNormalMeshObject(SkinnedMeshRenderer originalMesh, List<int> triangles, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<Vector4> tangents)
    {
        var newMesh = new Mesh();
        Mesh convertedMesh = new Mesh();

        List<int> indices = triangles;
        List<int> newTriangles = new List<int>();
        List<Vector3> newVertices = new List<Vector3>();
        List<Vector2> newUVs = new List<Vector2>();
        List<Vector3> newNormals = new List<Vector3>();
        List<Vector4> newTangents = new List<Vector4>();
        // old, new
        var cypher = new Dictionary<int, int>();

        // get unique values
        var counter = 0;
        foreach (var index in indices.Distinct())
        {
            newVertices.Add(vertices[index]);
            newUVs.Add(uvs[index]);
            newNormals.Add(normals[index]);
            newTangents.Add(tangents[index]);

            // old, new
            cypher.Add(index, counter);
            counter++;
        }
        int triangleCount = triangles.Count;
        for (int i = 0; i < triangleCount; i += 3)
        {
            newTriangles.Add(cypher[triangles[i]]);
            newTriangles.Add(cypher[triangles[i + 1]]);
            newTriangles.Add(cypher[triangles[i + 2]]);
        }

        newMesh.SetVertices(newVertices);
        newMesh.SetUVs(0, newUVs);
        newMesh.SetNormals(newNormals);
        newMesh.SetTangents(newTangents);
        newMesh.SetTriangles(newTriangles, 0);

        GameObject splitObject = new GameObject("SplitObject_Normal");
        splitObject.transform.position = transform.position;
        splitObject.transform.rotation = transform.rotation;
        splitObject.transform.localScale = transform.localScale;

        splitObject.AddComponent<MeshFilter>().mesh = newMesh;
        var rend = splitObject.AddComponent<MeshRenderer>();
        rend.material = originalMesh.material;
        return splitObject;
    }

    private SkinnedMeshRenderer CreateSkinnedMeshRenderer(List<int> triangles, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<Vector4> tangents, string name,
                                                          SkinnedMeshRenderer smr, List<byte> originalBonesPerVertex, List<BoneWeight1> originalBoneWeights)
    {
        var newMesh = new Mesh();

        List<byte> newBonesPerVertex = new List<byte>();
        List<BoneWeight1> newBoneWeights = new List<BoneWeight1>();
        //Debug.Log(originalBonesPerVertex.Length + " obpv - obw " + originalBoneWeights.Length);
        List<int> indices = triangles;
        List<int> newTriangles = new List<int>();
        List<Vector3> newVertices = new List<Vector3>();
        List<Vector2> newUVs = new List<Vector2>();
        List<Vector3> newNormals = new List<Vector3>();
        List<Vector4> newTangents = new List<Vector4>();
        // old, new
        var cypher = new Dictionary<int, int>();

        // get unique values
        var counter = 0;
        foreach (var index in indices.Distinct())
        {
            newVertices.Add(vertices[index]);
            newUVs.Add(uvs[index]);
            newNormals.Add(normals[index]);
            newTangents.Add(tangents[index]);


            int startIndex = 0;
            for (int j = 0; j < index; j++)
            {
                startIndex += originalBonesPerVertex[j];
            }
            for (int i = 0; i < originalBonesPerVertex[index]; i++)
            {
                BoneWeight1 newBW1 = originalBoneWeights[startIndex + i];
                newBoneWeights.Add(newBW1);

            }
            //newBonesPerVertex.Add(originalBonesPerVertex[index]);
            newBonesPerVertex.Add(originalBonesPerVertex[index]);

            // old, new
            cypher.Add(index, counter);
            counter++;
        }
        int triangleCount = triangles.Count;
        for (int i = 0; i < triangleCount; i += 3)
        {
            newTriangles.Add(cypher[triangles[i]]);
            newTriangles.Add(cypher[triangles[i + 1]]);
            newTriangles.Add(cypher[triangles[i + 2]]);
        }

        newMesh.SetVertices(newVertices);
        newMesh.SetUVs(0, newUVs);
        newMesh.SetNormals(newNormals);
        newMesh.SetTangents(newTangents);
        newMesh.SetTriangles(newTriangles, 0);
        newMesh.SetBoneWeights(newBonesPerVertex.ToNativeArray(Allocator.Temp), newBoneWeights.ToNativeArray(Allocator.Temp));
        newMesh.name = name;
        GameObject newMeshObject = new GameObject(name);
        SkinnedMeshRenderer newSmr = newMeshObject.AddComponent<SkinnedMeshRenderer>();
        CopyTransform(smr.transform, newSmr.transform);
        newSmr.sharedMesh = newMesh;
        newSmr.material = smr.material;
        return newSmr;
    }

    public void CopyAnimator(GameObject sourceGameObject, GameObject targetGameObject)
    {
        // Get the Animator component from the source GameObject
        Animator sourceAnimator = _animator;// sourceGameObject.GetComponent<Animator>();

        if (sourceAnimator != null && targetGameObject != null)
        {
            // Check if the target already has an Animator component
            Animator targetAnimator = targetGameObject.GetComponent<Animator>();

            // If the target does not have an Animator, add one
            if (targetAnimator == null)
            {
                targetAnimator = targetGameObject.AddComponent<Animator>();
            }

            // Copy the settings from the source Animator to the target Animator
            targetAnimator.runtimeAnimatorController = sourceAnimator.runtimeAnimatorController;
            targetAnimator.avatar = sourceAnimator.avatar;
            targetAnimator.applyRootMotion = sourceAnimator.applyRootMotion;
            targetAnimator.updateMode = sourceAnimator.updateMode;
            targetAnimator.cullingMode = sourceAnimator.cullingMode;
            targetAnimator.Rebind();
        }
        else
        {
            Debug.LogError("Either the source GameObject doesn't have an Animator or the target GameObject is missing.");
        }
    }


    public List<Transform> CreateSplitRig(HashSet<int> boneIndices, Transform[] bones, Matrix4x4[] originalBindposes, out Matrix4x4[] newBindposes, out Dictionary<int, int> boneCypher)
    {
        List<Transform> newBones = new List<Transform>();
        List<Matrix4x4> _newBindposes = new List<Matrix4x4>();
        boneCypher = new Dictionary<int, int>();

        Transform newRoot;
        newRoot = CopyTransform(bones[0]);
        newBones.Add(newRoot);
        _newBindposes.Add(originalBindposes[0]);
        boneCypher.Add(0, 0);
        boneIndices.Remove(0);
        ProcessRigChildren(bones[0], boneIndices, newRoot, bones, newBones, originalBindposes, _newBindposes, boneCypher);
        newBindposes = _newBindposes.ToArray();
        return newBones;
    }

    private bool ProcessRigChildren(Transform currentTransform, HashSet<int> boneIndices, Transform latestCorrectParent, Transform[] bones,
        List<Transform> newBones, Matrix4x4[] originalBindposes, List<Matrix4x4> newBindposes, Dictionary<int, int> boneCypher)
    {
        int currentIndex = System.Array.IndexOf(bones, currentTransform);

        if (!boneIndices.Contains(currentIndex) && !HasRelevantDescendants(currentTransform, boneIndices, bones))
        {

            return false;
        }

        if (!boneCypher.ContainsKey(currentIndex))
        {
            Transform newChildTransform = CopyTransform(currentTransform);
            newChildTransform.parent = latestCorrectParent;
            newBones.Add(newChildTransform);
            newBindposes.Add(originalBindposes[currentIndex]);
            boneCypher.Add(currentIndex, newBones.Count - 1);  // Use newBones.Count - 1 because the index starts from 0
        }

        foreach (Transform child in currentTransform)
        {
            ProcessRigChildren(child, boneIndices, newBones[boneCypher[currentIndex]], bones, newBones, originalBindposes, newBindposes, boneCypher);
        }

        return true;
    }

    private bool HasRelevantDescendants(Transform currentTransform, HashSet<int> boneIndices, Transform[] bones)
    {
        foreach (Transform child in currentTransform)
        {
            int childIndex = System.Array.IndexOf(bones, child);
            if (boneIndices.Contains(childIndex) || HasRelevantDescendants(child, boneIndices, bones))
            {
                return true;
            }
        }
        return false;
    }

    // Utility method to copy the transform properties
    private Transform CopyTransform(Transform original, string name = null)
    {
        GameObject newObject = new GameObject();
        newObject.name = name == null ? original.name : name;
        newObject.transform.position = original.position;
        newObject.transform.rotation = original.rotation;
        newObject.transform.localScale = original.localScale;
        return newObject.transform;
    }
}


