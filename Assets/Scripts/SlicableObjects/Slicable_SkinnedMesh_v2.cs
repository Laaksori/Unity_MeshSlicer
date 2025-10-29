using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using Unity.Mathematics;
public class Slicable_SkinnedMesh_v2 : SlicableBase
{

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
    }
    [Tooltip("If either side of the split mesh has less bones than this, create a normal mesh instead of a skinned mesh")]
    public int min_boneAmountForSides = 3;
    [Tooltip("Objects in this array are not sliced and are added to the side they are more in")]
    public SkinnedMeshRenderer[] ignoreSlice;
    [Tooltip("Creates a ragdoll from both sides")]
    public bool createRagdoll = false;
    [Tooltip("Copies the original animator to the new positive side mesh. Continues animation.")]
    public bool copyAnimatorPositive = false;
    [Tooltip("Copies the original animator to the new  side mesh. Continues animation.")]
    public bool copyAnimatorNegative = false;
    [Tooltip("Material of the intersection cap area.")]
    public Material sliceCapMaterial;
    public bool createSliceCap = false;
    public bool sliceIntoNormalMeshes = false;
    public Rigidbody[] ragdollBodies;
    public GameObject rigParent;

    public List<int> _positiveBoneIndices;
    public List<int> _negativeBoneIndices;
    public List<SkinnedMeshRenderer> _posMeshes;
    public List<SkinnedMeshRenderer> _negMeshes;

    public SkinnedMeshRenderer[] skinnedMeshes;
    public BoundsPoints[] boundsPoints;
    public List<int>[] boneIndices;
    public GameObject[] meshGameObjects;
    // Start is called before the first frame update

    private void Reset()
    {
        skinnedMeshes = GetComponentsInChildren<SkinnedMeshRenderer>();
        ragdollBodies = rigParent.GetComponentsInChildren<Rigidbody>();
        boundsPoints = new BoundsPoints[skinnedMeshes.Length];
        meshGameObjects = new GameObject[skinnedMeshes.Length];
        boneIndices = new List<int>[skinnedMeshes.Length];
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

            foreach (var ragdoll in ragdollBodies)
            {
                ragdoll.isKinematic = true;
            }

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

        HashSet<int> positiveBoneIndices = new HashSet<int>();
        HashSet<int> negativeBoneIndices = new HashSet<int>();
        List<SkinnedMeshRenderer> positiveSideMeshes = new List<SkinnedMeshRenderer>();
        List<SkinnedMeshRenderer> negativeSideMeshes = new List<SkinnedMeshRenderer>();
        List<SkinnedMeshRenderer> intersectedMeshes = new List<SkinnedMeshRenderer>();
        //List<GameObject> positiveGameObjects = new List<GameObject>();
        //List<GameObject> negativeGameObjects = new List<GameObject>();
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

        if (sliceIntoNormalMeshes)
        {
            foreach (SkinnedMeshRenderer intersectedMesh in intersectedMeshes)
            {
                Mesh bakedMesh = new Mesh();
                intersectedMesh.BakeMesh(bakedMesh);
                SliceIntoBakedMeshes(localPlane, bakedMesh, intersectedMesh.material, sliceCapMaterial, intersectedMesh.name);
            }
            foreach (var posSideMesh in positiveSideMeshes)
            {
                Mesh bakedMesh = new Mesh();
                posSideMesh.BakeMesh(bakedMesh);
                GameObject newObject = new GameObject(posSideMesh.name + "_positive");
                newObject.transform.position = posSideMesh.transform.position;
                newObject.transform.rotation = posSideMesh.transform.rotation;
                newObject.transform.localScale = posSideMesh.transform.localScale;
                newObject.AddComponent<MeshFilter>().mesh = bakedMesh;
                newObject.AddComponent<MeshRenderer>().material = posSideMesh.material;
                newObject.AddComponent<Rigidbody>();
                var col = newObject.AddComponent<MeshCollider>().convex = true;

            }
            foreach (var negSideMesh in negativeSideMeshes)
            {
                Mesh bakedMesh = new Mesh();
                negSideMesh.BakeMesh(bakedMesh);
                GameObject newObject = new GameObject(negSideMesh.name + "_positive");
                newObject.transform.position = negSideMesh.transform.position;
                newObject.transform.rotation = negSideMesh.transform.rotation;
                newObject.transform.localScale = negSideMesh.transform.localScale;
                newObject.AddComponent<MeshFilter>().mesh = bakedMesh;
                newObject.AddComponent<MeshRenderer>().material = negSideMesh.material;
                newObject.AddComponent<Rigidbody>();
                newObject.AddComponent<MeshCollider>().convex = true;
            }
        }

        else
        {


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
            List<int> capTriangles = new List<int>();
            foreach (SkinnedMeshRenderer intersectedMesh in intersectedMeshes)
            {
                Mesh mesh = intersectedMesh.sharedMesh;
                var triangles = mesh.triangles;
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var uvs = mesh.uv;
                var tangents = mesh.tangents;

                byte[] bonesPerVertex = mesh.GetBonesPerVertex().ToArray();
                BoneWeight1[] boneweights = mesh.GetAllBoneWeights().ToArray();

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
                Vector3 ip1, ip2;
                Vector2 newUV_1, newUV_2;
                Vector3 newNormal_1, newNormal_2;
                Vector4 newTangent_1, newTangent_2;
                // new points will be added to the end
                int createdIndexA, createdIndexB;
                int v1_bones, v2_bones, v3_bones;
                int startIndex;

                //List<int> cutTriangles = MeshSlicerUtility.GetIntersectedTriangles(localPlane, triangles, vertices,
                //                                                                  out var positiveTriangles, out var negativeTriangles);
                Vector3 centerVertex = Vector3.zero;
                Vector2 centerUV = Vector2.zero;
                Vector3 centerNormal = Vector3.zero;
                Vector4 centerTangent = Vector4.zero;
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

                        ip1 = math.lerp(A_Vertex, B_Vertex, t1);
                        ip2 = math.lerp(A_Vertex, C_Vertex, t2);

                        newUV_1 = math.lerp(A_Uv, B_Uv, t1);
                        newNormal_1 = math.lerp(A_Normal, B_Normal, t1);
                        newTangent_1 = math.lerp(A_Tangent, B_Tangent, t1);

                        newUV_2 = math.lerp(A_Uv, C_Uv, t2);
                        newNormal_2 = math.lerp(A_Normal, C_Normal, t2);
                        newTangent_2 = math.lerp(A_Tangent, C_Tangent, t2);

                        createdIndexA = mesh.vertices.Length + newVertices.Count;
                        newVertices.Add(ip1);
                        newUVs.Add(newUV_1);
                        newNormals.Add(newNormal_1);
                        newTangents.Add(newTangent_1);

                        createdIndexB = mesh.vertices.Length + newVertices.Count;
                        newVertices.Add(ip2);
                        newUVs.Add(newUV_2);
                        newNormals.Add(newNormal_2);
                        newTangents.Add(newTangent_2);

                        centerVertex += ip1;
                        centerVertex += ip2;
                        centerUV += newUV_1;
                        centerUV += newUV_2;
                        centerNormal += newNormal_1;
                        centerNormal += newNormal_2;
                        centerTangent += newTangent_1;
                        centerTangent += newTangent_2;
                        //createdIndexA = mesh.vertices.Length + newVertices.Count;
                        //newVertices.Add(math.lerp(A_Vertex, B_Vertex, t1));
                        //newUVs.Add(math.lerp(A_Uv, B_Uv, t1));
                        //newNormals.Add(math.lerp(A_Normal, B_Normal, t1));
                        //newTangents.Add(math.lerp(A_Tangent, B_Tangent, t1));

                        //createdIndexB = mesh.vertices.Length + newVertices.Count;
                        //newVertices.Add(math.lerp(A_Vertex, C_Vertex, t2));
                        //newUVs.Add(math.lerp(A_Uv, C_Uv, t2));
                        //newNormals.Add(math.lerp(A_Normal, C_Normal, t2));
                        //newTangents.Add(math.lerp(A_Tangent, C_Tangent, t2));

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
                            AddBoneIndicesToSide(v2_bones, index_2, positiveBoneIndices, boneweights, bonesPerVertex);
                            AddBoneIndicesToSide(v3_bones, index_3, positiveBoneIndices, boneweights, bonesPerVertex);
                            AddBoneIndicesToSide(v1_bones, index_1, negativeBoneIndices, boneweights, bonesPerVertex);


                            //BoneWeight1 newBW2 = new BoneWeight1();
                            //newBW2.weight = 1;
                            //newBW2.boneIndex = -2;
                            //newBonesPerVertexPositive.Add(1);
                            //newBonesPerVertexPositive.Add(1);
                            //newBoneweightsPositive.Add(newBW2);
                            //newBoneweightsPositive.Add(newBW2);
                            //newBonesPerVertexNegative.Add(1);
                            //newBonesPerVertexNegative.Add(1);
                            //newBoneweightsNegative.Add(newBW2);
                            //newBoneweightsNegative.Add(newBW2);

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

                            if (createSliceCap)
                            {
                                capTriangles.Add(-3);
                                capTriangles.Add(createdIndexB);
                                capTriangles.Add(createdIndexA);
                            }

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
                            AddBoneIndicesToSide(v2_bones, index_2, negativeBoneIndices, boneweights, bonesPerVertex);
                            AddBoneIndicesToSide(v3_bones, index_3, negativeBoneIndices, boneweights, bonesPerVertex);
                            AddBoneIndicesToSide(v1_bones, index_1, positiveBoneIndices, boneweights, bonesPerVertex);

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

                            if (createSliceCap)
                            {
                                capTriangles.Add(-3);
                                capTriangles.Add(createdIndexA);
                                capTriangles.Add(createdIndexB);
                            }

                        }

                    }


                } // intersection forloop end
                centerVertex /= newVertices.Count;
                centerUV /= newUVs.Count;
                centerNormal /= newNormals.Count;
                centerTangent /= newTangents.Count;

                newVertices.InsertRange(0, vertices);
                newUVs.InsertRange(0, uvs);
                newNormals.InsertRange(0, normals);
                newTangents.InsertRange(0, tangents);

                newBonesPerVertexPositive.InsertRange(0, bonesPerVertex);
                newBoneweightsPositive.InsertRange(0, boneweights);
                newBonesPerVertexNegative.InsertRange(0, bonesPerVertex);
                newBoneweightsNegative.InsertRange(0, boneweights);

                newVertices.Add(centerVertex);
                newUVs.Add(centerUV);
                newNormals.Add(centerNormal);
                newTangents.Add(centerTangent);


                BoneWeight1 newBW = new BoneWeight1();
                newBW.weight = 1f;
                newBonesPerVertexPositive.Add(1);
                //newBonesPerVertexPositive.Add(2);
                newBW.boneIndex = newBoneweightsPositive[newBoneweightsPositive.Count - 1].boneIndex;
                newBoneweightsPositive.Add(newBW);
                //newBW.boneIndex = newBoneweightsPositive[newBoneweightsPositive.Count-2].boneIndex;
                //newBoneweightsPositive.Add(newBW);

                newBonesPerVertexNegative.Add(1);
                newBW.boneIndex = newBoneweightsNegative[newBoneweightsNegative.Count - 1].boneIndex;
                newBoneweightsNegative.Add(newBW);
                //newBW.boneIndex = newBoneweightsNegative[newBoneweightsNegative.Count - 2].boneIndex;
                //newBoneweightsNegative.Add(newBW);

                if (positiveBoneIndices.Count < min_boneAmountForSides)
                {
                    //Mesh bakedMesh = new Mesh();
                    //intersectedMesh.BakeMesh(bakedMesh);

                    var posObject = CreateNormalMeshObject(intersectedMesh, trianglesPositive, newVertices, newNormals, newUVs, newTangents);
                    //positiveGameObjects.Add(posObject);
                }
                else
                {
                    //var newPosMesh = CreateNewSuperMesh(trianglesPositive, newVertices, newNormals, newUVs, newTangents, intersectedMesh,
                    //                                           newBonesPerVertexPositive, newBoneweightsPositive, capTriangles, sliceCapMaterial, "_pos");
                    var newPosMesh = CreateSkinnedMeshRendererWithCap(trianglesPositive, newVertices, newNormals, newUVs, newTangents, intersectedMesh,
                                                               newBonesPerVertexPositive, newBoneweightsPositive, capTriangles);
                    newPositiveMeshes.Add(newPosMesh);
                }
                FlipTriangles(capTriangles);
                if (negativeBoneIndices.Count < min_boneAmountForSides)
                {
                    var negObject = CreateNormalMeshObject(intersectedMesh, trianglesNegative, newVertices, newNormals, newUVs, newTangents);
                    //negativeGameObjects.Add(negObject);
                }
                else
                {
                    var newNegMesh = CreateSkinnedMeshRendererWithCap(trianglesNegative, newVertices, newNormals, newUVs, newTangents, intersectedMesh,
                                                               newBonesPerVertexNegative, newBoneweightsNegative, capTriangles);
                    newNegativeMeshes.Add(newNegMesh);

                }

                //bonesPerVertex.Dispose();
                //boneweights.Dispose();
                newVertices.Clear();
                newUVs.Clear();
                newNormals.Clear();
                newTangents.Clear();
                trianglesPositive.Clear();
                trianglesNegative.Clear();
                capTriangles.Clear();
            } // intersected meshes foreach loop end

            //_animator.Rebind();
            //gameObject.SetActive(false);

            var newPositiveObject = CreateNewSideHierarchyParent(transform.name + "_positive");

            var newPositiveMeshParent = CreateNewMeshParentObject(newPositiveObject.transform, "MeshParent_positive");

            var newNegativeObject = CreateNewSideHierarchyParent(transform.name + "_negative");

            var newNegativeMeshParent = CreateNewMeshParentObject(newNegativeObject.transform, "MeshParent_negative");



            var positiveBones = CreateSplitRig2(positiveBoneIndices, bones, bindposes, out var newPositiveBindposes, out var positiveBoneCypher);
            newPositiveObject.transform.position = positiveBones[0].position;
            //positiveBones[0].parent = newPositiveObject.transform;
            //positiveBones[0].localRotation = quaternion.identity;
            //positiveBones[0].localPosition = Vector3.zero;
            //newPositiveBindposes[0] = positiveBones[0].worldToLocalMatrix * newPositiveObject.transform.localToWorldMatrix;

            var negativeBones = CreateSplitRig(negativeBoneIndices, bones, bindposes, out var newNegativeBindposes, out var negativeBoneCypher);
            negativeBones[0].parent = newNegativeObject.transform;

            List<SkinnedMeshRenderer> originalPositiveCopies;
            if (positiveSideMeshes.Count > 0)
            {
                originalPositiveCopies = CopyOriginalMeshObjects(positiveSideMeshes, newPositiveMeshParent.transform, positiveBones[0], positiveBones.ToArray(), newPositiveBindposes);
                originalPositiveCopies.AddRange(newPositiveMeshes);
            }
            else
            {
                originalPositiveCopies = newPositiveMeshes;
            }
            foreach (var mesh in originalPositiveCopies)
            {
                mesh.transform.parent = newPositiveMeshParent.transform;
                mesh.rootBone = positiveBones[0];
            }

            List<SkinnedMeshRenderer> originalNegativeCopies;
            if (negativeSideMeshes.Count > 0)
            {
                originalNegativeCopies = CopyOriginalMeshObjects(negativeSideMeshes, newNegativeMeshParent.transform, negativeBones[0], negativeBones.ToArray(), newNegativeBindposes);
                originalNegativeCopies.AddRange(newNegativeMeshes);
            }
            else
            {
                originalNegativeCopies = newNegativeMeshes;
            }
            foreach (var mesh in originalNegativeCopies)
            {
                mesh.transform.parent = newNegativeMeshParent.transform;
                mesh.rootBone = negativeBones[0];
            }
            ReassignBoneIndices(originalPositiveCopies, positiveBoneCypher, positiveBones.ToArray(), newPositiveBindposes, true);
            ReassignBoneIndices(originalNegativeCopies, negativeBoneCypher, negativeBones.ToArray(), newNegativeBindposes, false);

            if (copyAnimatorPositive)
            {
                CopyAnimator(newPositiveObject, GetComponent<Animator>());
            }
            if (copyAnimatorNegative)
            {
                CopyAnimator(newNegativeObject, GetComponent<Animator>());
            }
            gameObject.SetActive(false);
        }
    }

    public GameObject CreateNewSideHierarchyParent(string name)
    {
        GameObject newHierarchyParent = new GameObject();
        newHierarchyParent.name = name;
        //CopyAnimator(this.gameObject, newHierarchyParent);
        newHierarchyParent.transform.position = transform.position;
        newHierarchyParent.transform.rotation = transform.rotation;
        newHierarchyParent.transform.localScale = transform.localScale;
        return newHierarchyParent;
    }
    public GameObject CreateNewMeshParentObject(Transform parent, string name)
    {
        GameObject newMeshParent = new GameObject();
        newMeshParent.name = name;
        newMeshParent.transform.parent = parent;
        newMeshParent.transform.position = Vector3.zero;
        newMeshParent.transform.rotation = quaternion.identity;
        newMeshParent.transform.localScale = Vector3.one;
        //newMeshParent.transform.position = transform.position;
        //newMeshParent.transform.rotation = transform.rotation;
        //newMeshParent.transform.localScale = transform.localScale;
        return newMeshParent;
    }
    private void SliceIntoBakedMeshes(Plane localPlane, Mesh mesh, Material originalMaterial, Material capMaterial, string newObjectName = null)
    {

        List<Vector3> newVertices = new List<Vector3>();
        List<Vector2> newUVs = new List<Vector2>();
        List<Vector3> newNormals = new List<Vector3>();
        List<Vector4> newTangents = new List<Vector4>();
        List<int> trianglesPositive = new List<int>();
        List<int> trianglesNegative = new List<int>();
        List<int> capTriangles = new List<int>();

        var triangles = mesh.triangles;
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var uvs = mesh.uv;
        var tangents = mesh.tangents;

        byte[] bonesPerVertex = mesh.GetBonesPerVertex().ToArray();
        BoneWeight1[] boneweights = mesh.GetAllBoneWeights().ToArray();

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
        Vector3 ip1, ip2;
        Vector2 newUV_1, newUV_2;
        Vector3 newNormal_1, newNormal_2;
        Vector4 newTangent_1, newTangent_2;
        // new points will be added to the end
        int createdIndexA, createdIndexB;

        Vector3 centerVertex = Vector3.zero;
        Vector2 centerUV = Vector2.zero;
        Vector3 centerNormal = Vector3.zero;
        Vector4 centerTangent = Vector4.zero;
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

                }
                else // Left side
                {
                    trianglesNegative.Add(index_1);
                    trianglesNegative.Add(index_2);
                    trianglesNegative.Add(index_3);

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

                ip1 = math.lerp(A_Vertex, B_Vertex, t1);
                ip2 = math.lerp(A_Vertex, C_Vertex, t2);

                newUV_1 = math.lerp(A_Uv, B_Uv, t1);
                newNormal_1 = math.lerp(A_Normal, B_Normal, t1);
                newTangent_1 = math.lerp(A_Tangent, B_Tangent, t1);

                newUV_2 = math.lerp(A_Uv, C_Uv, t2);
                newNormal_2 = math.lerp(A_Normal, C_Normal, t2);
                newTangent_2 = math.lerp(A_Tangent, C_Tangent, t2);

                createdIndexA = mesh.vertices.Length + newVertices.Count;
                newVertices.Add(ip1);
                newUVs.Add(newUV_1);
                newNormals.Add(newNormal_1);
                newTangents.Add(newTangent_1);

                createdIndexB = mesh.vertices.Length + newVertices.Count;
                newVertices.Add(ip2);
                newUVs.Add(newUV_2);
                newNormals.Add(newNormal_2);
                newTangents.Add(newTangent_2);

                centerVertex += ip1;
                centerVertex += ip2;
                centerUV += newUV_1;
                centerUV += newUV_2;
                centerNormal += newNormal_1;
                centerNormal += newNormal_2;
                centerTangent += newTangent_1;
                centerTangent += newTangent_2;
                //createdIndexA = mesh.vertices.Length + newVertices.Count;
                //newVertices.Add(math.lerp(A_Vertex, B_Vertex, t1));
                //newUVs.Add(math.lerp(A_Uv, B_Uv, t1));
                //newNormals.Add(math.lerp(A_Normal, B_Normal, t1));
                //newTangents.Add(math.lerp(A_Tangent, B_Tangent, t1));

                //createdIndexB = mesh.vertices.Length + newVertices.Count;
                //newVertices.Add(math.lerp(A_Vertex, C_Vertex, t2));
                //newUVs.Add(math.lerp(A_Uv, C_Uv, t2));
                //newNormals.Add(math.lerp(A_Normal, C_Normal, t2));
                //newTangents.Add(math.lerp(A_Tangent, C_Tangent, t2));

                if (localPlane.GetSide(A_Vertex))
                {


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

                    capTriangles.Add(-3);
                    capTriangles.Add(createdIndexB);
                    capTriangles.Add(createdIndexA);
                }
                else
                {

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

                    capTriangles.Add(-3);
                    capTriangles.Add(createdIndexA);
                    capTriangles.Add(createdIndexB);
                }

            }


        } // intersection forloop end
        centerVertex /= newVertices.Count;
        centerUV /= newUVs.Count;
        centerNormal /= newNormals.Count;
        centerTangent /= newTangents.Count;

        newVertices.InsertRange(0, vertices);
        newUVs.InsertRange(0, uvs);
        newNormals.InsertRange(0, normals);
        newTangents.InsertRange(0, tangents);

        newVertices.Add(centerVertex);
        newUVs.Add(centerUV);
        newNormals.Add(centerNormal);
        newTangents.Add(centerTangent);

        Mesh posMesh = CreateMesh(trianglesPositive, newVertices, newNormals, newUVs, newTangents, capTriangles);
        //FlipTriangles(capTriangles);
        Mesh negMesh = CreateMesh(trianglesNegative, newVertices, newNormals, newUVs, newTangents, capTriangles);

        GameObject posObject = CreateGameObject(posMesh, originalMaterial, capMaterial, newObjectName + "_positive");
        GameObject negObject = CreateGameObject(negMesh, originalMaterial, capMaterial, newObjectName + "_negative");

        posObject.AddComponent<Rigidbody>();
        posObject.AddComponent<MeshCollider>().convex = true;

        negObject.AddComponent<Rigidbody>();
        negObject.AddComponent<MeshCollider>().convex = true;
        gameObject.SetActive(false);
    }
    private Mesh CreateMesh(List<int> triangles, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<Vector4> tangents,
                            List<int> capTriangles)
    {
        var newMesh = new Mesh();

        List<int> indices = triangles;
        List<int> newTriangles = new List<int>();
        List<int> newCapTriangles = new List<int>();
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

        newVertices.Add(vertices[vertices.Count - 1]);
        newUVs.Add(uvs[uvs.Count - 1]);
        newNormals.Add(normals[normals.Count - 1]);
        newTangents.Add(tangents[tangents.Count - 1]);
        int temp = -1;
        for (int i = 0; i < capTriangles.Count; i += 3)
        {
            newCapTriangles.Add(newVertices.Count - 1);
            newCapTriangles.Add(cypher[capTriangles[i + 1]]);
            newCapTriangles.Add(cypher[capTriangles[i + 2]]);

            temp = capTriangles[i + 1];
            capTriangles[i + 1] = capTriangles[i + 2];
            capTriangles[i + 2] = temp;
        }
        newMesh.SetVertices(newVertices);
        newMesh.SetUVs(0, newUVs);
        newMesh.SetNormals(newNormals);
        newMesh.SetTangents(newTangents);
        newMesh.SetTriangles(newTriangles, 0);
        newMesh.subMeshCount = 2;
        newMesh.SetTriangles(newCapTriangles, 1);
        newMesh.RecalculateBounds();
        return newMesh;
    }
    private GameObject CreateGameObject(Mesh mesh, Material originalMaterial, Material capMaterial, string name = null)
    {
        GameObject splitObject = new GameObject(name);
        splitObject.transform.position = transform.position;
        splitObject.transform.rotation = transform.rotation;
        splitObject.transform.localScale = transform.localScale;
        var meshFilter = splitObject.AddComponent<MeshFilter>();
        meshFilter.mesh = mesh;
        var meshRenderer = splitObject.AddComponent<MeshRenderer>();
        Material[] materials = new Material[2] { originalMaterial, capMaterial };
        meshRenderer.materials = materials;

        return splitObject;
    }

    private void ReassignBoneIndices(List<SkinnedMeshRenderer> meshes, Dictionary<int, int> boneCypher, Transform[] bones, Matrix4x4[] bindposes, bool side)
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

            List<byte> newBonesPerVertex = bonesPerVertex.ToList();
            var newBoneWeights = new List<BoneWeight1>();

            for (int bw = 0; bw < boneWeights.Length; bw++)
            {
                BoneWeight1 bw1 = boneWeights[bw];
                if (boneCypher.TryGetValue(bw1.boneIndex, out int newIndex))
                {
                    bw1.boneIndex = newIndex;

                }
                else
                {
                    Debug.Log("Value not found " + bw + " bi: " + bw1.boneIndex + " " + smr.name + " - " + side);
                    bw1.boneIndex = 2;
                    bw1.weight = 1;
                }
                newBoneWeights.Add(bw1);
            }

            //mesh.SetBoneWeights(bonesPerVertex, newBoneWeights.ToNativeArray(Allocator.Temp));
            mesh.SetBoneWeights(newBonesPerVertex.ToNativeArray(Allocator.Temp), newBoneWeights.ToNativeArray(Allocator.Temp));

            smr.bones = bones;
            mesh.bindposes = bindposes;

            //smr.gameObject.AddComponent<SkinnedMeshInfo>();

            // Clear lists after processing each mesh
            newBonesPerVertex.Clear();
            newBoneWeights.Clear();
        }
    }


    private List<SkinnedMeshRenderer> CopyOriginalMeshObjects(List<SkinnedMeshRenderer> originalMeshes, Transform meshObjectParent, Transform rootbone, Transform[] bones,
       Matrix4x4[] bindposes)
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
            newMesh.SetTriangles(original.triangles, 0, false);
            newMesh.SetBoneWeights(originalMesh.sharedMesh.GetBonesPerVertex(), originalMesh.sharedMesh.GetAllBoneWeights());
            newMesh.bounds = originalMesh.bounds;
            GameObject newMeshObject = new GameObject(originalMesh.name);
            SkinnedMeshRenderer newSmr = newMeshObject.AddComponent<SkinnedMeshRenderer>();
            newSmr.sharedMesh = newMesh;
            newSmr.material = originalMesh.material;
            //newMesh.RecalculateBounds();
            newMeshObject.transform.position = originalMesh.transform.InverseTransformPoint(originalMesh.transform.position);
            newMeshObject.transform.rotation = originalMesh.transform.rotation;
            newMeshObject.transform.localScale = originalMesh.transform.localScale;
            newSmr.bones = bones;
            newMesh.bindposes = bindposes;
            //originalMesh.gameObject.SetActive(false);
            newSmr.rootBone = rootbone;
            newMeshes.Add(newSmr);
        }
        return newMeshes;
    }
    public int GetBoneWeightStartIndex(byte[] bonesPerVertex, int vertexIndex)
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

    private void AddBoneIndicesToSide(int boneAmount, int vertexIndex, HashSet<int> sideIndices, BoneWeight1[] boneweights, byte[] bonesPerVertex)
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

    private SkinnedMeshRenderer CreateSkinnedMeshRenderer(List<int> triangles, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<Vector4> tangents,
                                                          SkinnedMeshRenderer smr, List<byte> sideBonesPerVertex, List<BoneWeight1> sideBoneweights)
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
                startIndex += sideBonesPerVertex[j];
            }
            for (int i = 0; i < sideBonesPerVertex[index]; i++)
            {
                BoneWeight1 newBW1 = sideBoneweights[startIndex + i];
                newBoneWeights.Add(newBW1);

            }
            //newBonesPerVertex.Add(originalBonesPerVertex[index]);
            newBonesPerVertex.Add(sideBonesPerVertex[index]);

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
        newMesh.SetTriangles(newTriangles, 0, false);
        newMesh.SetBoneWeights(newBonesPerVertex.ToNativeArray(Allocator.Temp), newBoneWeights.ToNativeArray(Allocator.Temp));
        newMesh.name = smr.name;

        GameObject newMeshObject = new GameObject(name);
        SkinnedMeshRenderer newSmr = newMeshObject.AddComponent<SkinnedMeshRenderer>();
        CopyTransform(smr.transform, newSmr.transform);
        newSmr.sharedMesh = newMesh;
        newSmr.material = smr.material;
        newSmr.bounds = smr.bounds;
        return newSmr;
    }
    private SkinnedMeshRenderer CreateSkinnedMeshRendererWithCap(List<int> triangles, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<Vector4> tangents,
                                                          SkinnedMeshRenderer smr, List<byte> sideBonesPerVertex, List<BoneWeight1> sideBoneweights, List<int> capTriangles)
    {
        var newMesh = new Mesh();

        List<byte> newBonesPerVertex = new List<byte>();
        List<BoneWeight1> newBoneWeights = new List<BoneWeight1>();

        int[] indices = triangles.ToArray();
        List<int> newTriangles = new List<int>();
        List<Vector3> newVertices = new List<Vector3>();
        List<Vector2> newUVs = new List<Vector2>();
        List<Vector3> newNormals = new List<Vector3>();
        List<Vector4> newTangents = new List<Vector4>();

        List<int> newCapTriangles = new List<int>();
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
                startIndex += sideBonesPerVertex[j];
            }
            for (int i = 0; i < sideBonesPerVertex[index]; i++)
            {
                BoneWeight1 newBW1 = sideBoneweights[startIndex + i];
                newBoneWeights.Add(newBW1);

            }
            //newBonesPerVertex.Add(originalBonesPerVertex[index]);
            newBonesPerVertex.Add(sideBonesPerVertex[index]);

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

        newVertices.Add(vertices[vertices.Count - 1]);
        newUVs.Add(uvs[uvs.Count - 1]);
        newNormals.Add(normals[normals.Count - 1]);
        newTangents.Add(tangents[tangents.Count - 1]);
        newBonesPerVertex.Add(sideBonesPerVertex[sideBonesPerVertex.Count - 1]);
        newBoneWeights.Add(sideBoneweights[sideBoneweights.Count - 1]);

        for (int i = 0; i < capTriangles.Count; i += 3)
        {
            newCapTriangles.Add(newVertices.Count - 1);
            newCapTriangles.Add(cypher[capTriangles[i + 1]]);
            newCapTriangles.Add(cypher[capTriangles[i + 2]]);
        }
        List<Material> newMaterials = new List<Material> { smr.material, sliceCapMaterial };
        newMesh.subMeshCount = 2;
        newMesh.SetVertices(newVertices);
        newMesh.SetUVs(0, newUVs);
        newMesh.SetNormals(newNormals);
        newMesh.SetTangents(newTangents);
        newMesh.SetTriangles(newTriangles, 0, false);
        newMesh.SetTriangles(newCapTriangles, 1, false);
        newMesh.SetBoneWeights(newBonesPerVertex.ToNativeArray(Allocator.Temp), newBoneWeights.ToNativeArray(Allocator.Temp));

        GameObject newMeshObject = new GameObject(smr.name);
        SkinnedMeshRenderer newSmr = newMeshObject.AddComponent<SkinnedMeshRenderer>();
        CopyTransform(smr.transform, newSmr.transform);
        newSmr.sharedMesh = newMesh;
        newSmr.materials = newMaterials.ToArray();
        newMesh.bounds = smr.bounds;
        return newSmr;
    }

    private void FlipTriangles(List<int> trianglesToModify)
    {
        for (int i = 0; i < trianglesToModify.Count; i += 3)
        {
            int temp = trianglesToModify[i + 1];
            trianglesToModify[i + 1] = trianglesToModify[i + 2];
            trianglesToModify[i + 2] = temp;
        }
    }
    public void CopyAnimator(GameObject targetGameObject, Animator sourceAnimator)
    {
        // Get the Animator component from the source GameObject
        //Animator sourceAnimator = ;// sourceGameObject.GetComponent<Animator>();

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
        Dictionary<Transform, string> newConnectedBodies = new Dictionary<Transform, string>();
        Transform newRoot;
        //newRoot = CopyTransform(bones[0]);
        newRoot = CopyRagdollBone(bones[0], newConnectedBodies);
        newBones.Add(newRoot);
        _newBindposes.Add(originalBindposes[0]);
        boneCypher.Add(0, 0);
        boneIndices.Remove(0);
        ProcessRigChildren(bones[0], boneIndices, newRoot, bones, newBones, originalBindposes, _newBindposes, boneCypher, newConnectedBodies);

        newBindposes = _newBindposes.ToArray();

        foreach (var connected in newConnectedBodies)
        {
            var joint = connected.Key.GetComponent<CharacterJoint>();
            foreach (var bone in newBones)
            {
                if (bone.name == connected.Value)
                {
                    joint.connectedBody = bone.GetComponent<Rigidbody>();
                    break;
                }
            }
        }

        return newBones;
    }

    private bool ProcessRigChildren(Transform currentTransform, HashSet<int> boneIndices, Transform latestCorrectParent, Transform[] bones,
        List<Transform> newBones, Matrix4x4[] originalBindposes, List<Matrix4x4> newBindposes, Dictionary<int, int> boneCypher, Dictionary<Transform, string> connections)
    {
        int currentIndex = System.Array.IndexOf(bones, currentTransform);

        if (!boneIndices.Contains(currentIndex) && !HasRelevantDescendants(currentTransform, boneIndices, bones))
        {
            return false;
        }

        if (!boneCypher.ContainsKey(currentIndex))
        {
            //Transform newChildTransform = CopyTransform(currentTransform);
            Transform newChildTransform = CopyRagdollBone(currentTransform, connections);
            newChildTransform.parent = latestCorrectParent;
            newBones.Add(newChildTransform);
            newBindposes.Add(originalBindposes[currentIndex]);
            boneCypher.Add(currentIndex, newBones.Count - 1);  // Use newBones.Count - 1 because the index starts from 0
        }

        foreach (Transform child in currentTransform)
        {
            ProcessRigChildren(child, boneIndices, newBones[boneCypher[currentIndex]], bones, newBones, originalBindposes, newBindposes, boneCypher, connections);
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
    public List<Transform> CreateSplitRig2(HashSet<int> boneIndices, Transform[] bones, Matrix4x4[] originalBindposes, out Matrix4x4[] newBindposes, out Dictionary<int, int> boneCypher)
    {
        List<Transform> newBones = new List<Transform>();
        newBindposes = new Matrix4x4[boneIndices.Count];
        boneCypher = new Dictionary<int, int>();
        Dictionary<Transform, string> connections = new Dictionary<Transform, string>();
        Transform newRoot;

        if (boneIndices.Contains(0))
        {
            Debug.Log("Contains root");
            newRoot = CopyRagdollBone(bones[0], connections);
            newBones.Add(newRoot);
            newBindposes[0] = originalBindposes[0];
            boneCypher.Add(0, 0);
            boneIndices.Remove(0);
            ProcessRigChildren2(bones[0], boneIndices, newRoot, bones, newBones, originalBindposes, newBindposes, boneCypher, connections);
        }
        else
        {
            Debug.Log("No root");
            int newRootIndex = boneIndices.Min();
            newRoot = CopyRagdollBone(bones[newRootIndex], connections);
            //Destroy(newRoot.GetComponent<CharacterJoint>());
            //Destroy(newRoot.GetComponent<Collider>());
            newBones.Add(newRoot);
            newBindposes[0] = originalBindposes[newRootIndex];
            boneCypher.Add(newRootIndex, 0);
            boneIndices.Remove(newRootIndex);
            ProcessRigChildren2(bones[0], boneIndices, newRoot, bones, newBones, originalBindposes, newBindposes, boneCypher, connections);
        }
        Debug.Log(connections.Count);
        foreach (var connected in connections)
        {

            var joint = connected.Key.GetComponent<CharacterJoint>();
            //if(connections.Count == 1)
            //{
            //    Destroy(joint);
            //    break;
            //}
            foreach (var bone in newBones)
            {
                if (bone.name == connected.Value)
                {
                    joint.connectedBody = bone.GetComponent<Rigidbody>();
                    break;
                }
            }
        }
        return newBones;
    }
    private void ProcessRigChildren2(Transform currentTransform, HashSet<int> boneIndices, Transform latestCorrectParent, Transform[] bones,
        List<Transform> newBones, Matrix4x4[] originalBindposes, Matrix4x4[] newBindposes, Dictionary<int, int> boneCypher, Dictionary<Transform, string> connections)
    {
        int currentIndex = System.Array.IndexOf(bones, currentTransform);

        if (boneIndices.Contains(currentIndex))
        {
            Transform newChildTransform = CopyRagdollBone(currentTransform, connections);
            newChildTransform.parent = latestCorrectParent;
            newBindposes[newBones.Count] = originalBindposes[currentIndex];
            boneCypher.Add(currentIndex, newBones.Count);
            newBones.Add(newChildTransform);
            latestCorrectParent = newChildTransform;
        }
        foreach (Transform child in currentTransform)
        {
            ProcessRigChildren2(child, boneIndices, latestCorrectParent, bones, newBones, originalBindposes, newBindposes, boneCypher, connections);
        }
    }
    private Transform CopyRagdollBone(Transform original, Dictionary<Transform, string> connections, string name = null)
    {
        var newObject = Instantiate(original, original.transform.position, original.transform.rotation);
        foreach (Transform child in newObject)
        {
            Destroy(child.gameObject);
        }
        newObject.name = name == null ? original.name : name;
        newObject.position = original.position;
        newObject.rotation = original.rotation;
        newObject.localScale = original.localScale;
        if (newObject.TryGetComponent<Rigidbody>(out var rb) && createRagdoll)
        {
            rb.isKinematic = false;
        }
        if (newObject.TryGetComponent<CharacterJoint>(out var joint))
        {
            connections.Add(newObject, joint.connectedBody.name);
        }
        return newObject.transform;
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

