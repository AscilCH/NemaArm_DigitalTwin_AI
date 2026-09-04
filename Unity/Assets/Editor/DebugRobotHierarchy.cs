using UnityEngine;
using UnityEditor;
public class DebugRobotHierarchy : EditorWindow {
    [MenuItem("Tools/Debug Robot Hierarchy")]
    public static void DoIt() {
        GameObject root = GameObject.Find("Roboterarm_mit_Objs");
        if (root == null) return;
        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        foreach (Transform t in children) {
            ArticulationBody ab = t.GetComponent<ArticulationBody>();
            if (ab != null) {
                Debug.Log($"[Hierarchy] {t.name} -> parent: {(t.parent ? t.parent.name : "null")}");
            }
        }
    }
}
