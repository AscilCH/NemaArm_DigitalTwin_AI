using UnityEngine;

public class BucketTrigger : MonoBehaviour
{
    public EvaluationManager manager;

    void OnTriggerEnter(Collider other)
    {
        if (other.name.Contains("Cube"))
        {
            if (manager != null)
            {
                manager.OnBucketTriggered();
            }
        }
    }
}
