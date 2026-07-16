using UnityEngine;
using UnityEditor;

[ExecuteAlways]
public class CubeHitboxGizmo : MonoBehaviour
{
    private void OnDrawGizmos()
    {
        // Find the cube
        GameObject cube = GameObject.Find("Cube (1)");
        if (cube == null) cube = GameObject.Find("Cube");
        if (cube == null) return;

        // Set color to transparent red
        Gizmos.color = new Color(1f, 0f, 0f, 0.4f);

        // Draw a solid sphere to represent the grab distance (0.06m radius)
        Gizmos.DrawSphere(cube.transform.position, 0.06f);
        
        // Draw a wire sphere for clearer outline
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(cube.transform.position, 0.06f);
    }
}
