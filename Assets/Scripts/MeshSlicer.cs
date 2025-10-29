using UnityEngine;


public class RexSlicer : MonoBehaviour
{
    public bool destroyOnSlice = false;
    public float timer = 0f;

    private void OnTriggerEnter(Collider other)
    {

        if (other.gameObject.TryGetComponent<SlicableBase>(out var cuttable) && timer <= 0)
        {
            Plane slicingPlane = new Plane(this.transform.up, this.transform.position);
            cuttable.SliceObject(slicingPlane);
            if (destroyOnSlice)
            {
                Destroy(this.gameObject);
            }
            timer = 1f;
        }
    }
}

