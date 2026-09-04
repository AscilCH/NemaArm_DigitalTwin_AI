using UnityEngine;
using UnityEditor;

public class SnapCamera : EditorWindow
{
    [MenuItem("Tools/Fix My Camera")]
    public static void Snap()
    {
        GameObject sideCam = GameObject.Find("side_view_camera");
        GameObject tripod = GameObject.Find("Mini Tripod");
        GameObject robot = GameObject.Find("Roboterarm_mit_Objs");

        if (sideCam != null && tripod != null) {
            sideCam.transform.SetParent(tripod.transform);
            sideCam.transform.localPosition = new Vector3(-0.1f, 0.05f, 0f);
            sideCam.transform.localRotation = Quaternion.identity;
            Debug.Log("<color=cyan>[Camera]</color> Parented side camera to Mini Tripod!");
        }

        GameObject topCam = GameObject.Find("top_view_camera");
        if (topCam != null && robot != null) {
            // Snap relative to the robot so it works no matter where the table is!
            topCam.transform.position = robot.transform.position + new Vector3(0.136f, 0.876f, -0.061f);
            topCam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Debug.Log("<color=cyan>[Camera]</color> Snapped top camera relative to Robot!");
        }
    }
}
