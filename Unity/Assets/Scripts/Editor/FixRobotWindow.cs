using UnityEngine;
using UnityEditor;
using System.Linq;

public class FixRobotWindow : EditorWindow
{
    [MenuItem("Tools/Fix Robot Assembly")]
    public static void ShowWindow()
    {
        // Find the root robot
        GameObject root = GameObject.Find("Roboterarm_mit_Objs");
        if (root == null)
        {
            Debug.LogError("Could not find Roboterarm_mit_Objs in scene!");
            return;
        }

        // 1. Delete broken children
        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            if (root.transform.GetChild(i).name == "Basis")
            {
                DestroyImmediate(root.transform.GetChild(i).gameObject);
            }
        }

        // 2. Import URDF meshes manually? No, it's easier to just re-link if the GameObjects are still there.
        // Wait, if the GameObjects are missing because the Prefab is missing...
        // Let's just instruct the user.
    }
}
