using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class SkinnedMeshInfo : MonoBehaviour
{
    public bool drawBounds = false;
    public Vector3[] vertices;
    public int[] triangles;
    public Transform[] bones;
    public List<byte> bonesPerVertex;
    public List<BoneWeight1> boneWeights;
    public List<int> uniqueBoneIndices;
    public List<Matrix4x4> bindposes;
    private SkinnedMeshRenderer _smr;
    // Start is called before the first frame update
    void Start()
    {

        GetData();
        //DrawStuff();
        //var jeh = Instantiate(bones[0]);
        //jeh.name = "BoneTest";
        List<int> allBoneIndices = new List<int>();
        var boneWeightIndex = 0;
        for (int vertIndex = 0; vertIndex < vertices.Length; vertIndex++)
        {
            var totalWeight = 0f;
            if (bonesPerVertex.Count < 1)
            {
                return;
            }
            var numberOfBonesForThisVertex = bonesPerVertex[vertIndex];

            //Debug.Log("This vertex " + vertIndex + " has " + numberOfBonesForThisVertex + " bone influences");

            // For each vertex, iterate over its BoneWeights
            for (var i = 0; i < numberOfBonesForThisVertex; i++)
            {
                BoneWeight1 currentBoneWeight = boneWeights[boneWeightIndex];
                //Debug.Log(currentBoneWeight.boneIndex);
                if (!uniqueBoneIndices.Contains(currentBoneWeight.boneIndex))
                {
                    uniqueBoneIndices.Add(currentBoneWeight.boneIndex);
                }
                allBoneIndices.Add(currentBoneWeight.boneIndex);
                //Debug.Log("ver: " + vertIndex + " bi: " + boneWeights[boneWeightIndex].boneIndex + " w: " + currentBoneWeight.weight);
                //Debug.Log(smrend.bones[currentBoneWeight.boneIndex].name);
                totalWeight += currentBoneWeight.weight;
                if (i > 0)
                {
                    Debug.Assert(boneWeights[boneWeightIndex - 1].weight >= currentBoneWeight.weight);
                }
                boneWeightIndex++;
            }
            if (totalWeight < 0.9)
            {
                //Debug.Log(vertIndex + " weight is: " + totalWeight);
            }
            //Debug.Assert(Mathf.Approximately(1f, totalWeight));

        }
        List<int> notIncludedBones = new List<int>();
        foreach (var bone in allBoneIndices)
        {
            if (!uniqueBoneIndices.Contains(bone))
            {
                notIncludedBones.Add(bone);
            }
        }
        //Debug.Log(notIncludedBones.Count);
        foreach (var notIncluded in notIncludedBones)
        {
            Debug.Log(notIncluded + " " + bones[notIncluded].name);
        }

    }
    private void Update()
    {
        if (drawBounds)
        {
            DrawStuff();
        }

    }
    public void DrawStuff()
    {
        _smr = GetComponent<SkinnedMeshRenderer>();
        Bounds bounds = _smr.bounds;
        //var b1 = transform.InverseTransformPoint(bounds.max);
        //var c2 = transform.InverseTransformPoint(bounds.min);
        var b1 = (bounds.max);
        var c2 = (bounds.min);
        var a2 = new Vector3(c2.x, c2.y, b1.z);
        var b2 = new Vector3(b1.x, c2.y, b1.z);
        var d2 = new Vector3(b1.x, c2.y, c2.z);
        var a1 = new Vector3(c2.x, b1.y, b1.z);
        var c1 = new Vector3(c2.x, b1.y, c2.z);
        var d1 = new Vector3(b1.x, b1.y, c2.z);
        float dur = Time.deltaTime / 2;

        DrawEdge(transform, a1, b1, Color.green, dur);
        DrawEdge(transform, a1, c1, Color.green, dur);
        DrawEdge(transform, a1, a2, Color.green, dur);

        DrawEdge(transform, d1, c1, Color.blue, dur);
        DrawEdge(transform, d1, b1, Color.blue, dur);
        DrawEdge(transform, d1, d2, Color.blue, dur);

        DrawEdge(transform, c2, c1, Color.red, dur);
        DrawEdge(transform, c2, d2, Color.red, dur);
        DrawEdge(transform, c2, b1, Color.red, dur);

        DrawEdge(transform, b2, d2, Color.yellow, dur);
        DrawEdge(transform, b2, a2, Color.yellow, dur);
        DrawEdge(transform, b2, b1, Color.yellow, dur);


    }
    private void DrawEdge(Transform transform, Vector3 a, Vector3 b, Color color = default, float duration = 100f)
    {
        //Debug.DrawLine(transform.TransformPoint(a), transform.TransformPoint(b), color, duration);
        Debug.DrawLine(a, b, color, duration);
    }
    public void GetData()
    {
        var smrend = GetComponent<SkinnedMeshRenderer>();
        _smr = smrend;
        Mesh mesh = smrend.sharedMesh;
        vertices = mesh.vertices;
        triangles = mesh.triangles;
        bones = smrend.bones;
        var bpv = mesh.GetBonesPerVertex();
        var bw = mesh.GetAllBoneWeights();
        bonesPerVertex = bpv.ToList();
        boneWeights = bw.ToList();
        uniqueBoneIndices = new List<int>();
        bindposes = mesh.bindposes.ToList();
    }
    public void Reset()
    {
        GetData();
    }
}

