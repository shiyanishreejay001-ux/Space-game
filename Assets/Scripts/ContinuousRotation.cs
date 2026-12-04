using UnityEngine;

public class ContinuousRotation : MonoBehaviour
{
    [SerializeField] private Vector3 rotationSpeed = new Vector3(15f, 30f, 45f);

    void Update()
    {
        transform.Rotate(rotationSpeed * Time.deltaTime);
    }
}