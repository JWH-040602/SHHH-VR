using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class LowCenterOfMass : MonoBehaviour
{
    public Vector3 centerOfMass = new Vector3(0f, 0.2f, 0f);
    void Start() => GetComponent<Rigidbody>().centerOfMass = centerOfMass;
}