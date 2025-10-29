using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class LaunchObject : MonoBehaviour
{
    public float velocity;
    // Start is called before the first frame update
    void Start()
    {
        GetComponent<Rigidbody>().AddForce(transform.forward * velocity, ForceMode.Impulse);
    }

    // Update is called once per frame
    void Update()
    {

    }


}

