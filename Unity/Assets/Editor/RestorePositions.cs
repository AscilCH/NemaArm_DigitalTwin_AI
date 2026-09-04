using UnityEngine;
using UnityEditor;

public class RestorePositions : EditorWindow
{
    [MenuItem("Tools/Restore Original Dataset Positions")]
    public static void Restore()
    {
        // Restore Robot
        GameObject robot = GameObject.Find("Roboterarm_mit_Objs");
        if (robot != null) {
            robot.transform.position = new Vector3(0.13222f, 0.809f, 0.1606f);
            robot.transform.rotation = Quaternion.identity;
            Debug.Log("<color=cyan>[Restore]</color> Restored Robot position!");
        }

        // Restore Cube
        GameObject cube = GameObject.Find("Cube (1)");
        if (cube != null) {
            cube.transform.position = new Vector3(0.363f, 0.7633f, 0.01f);
            cube.transform.rotation = Quaternion.identity;
            Debug.Log("<color=cyan>[Restore]</color> Restored Cube position!");
        }
    }
}
