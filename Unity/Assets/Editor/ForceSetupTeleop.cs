using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public class ForceSetupTeleop
{
    [MenuItem("Tools/Fix Robot Teleop Now")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            Debug.LogError("YOU MUST EXIT PLAY MODE FIRST!");
            EditorApplication.isPlaying = false;
            return;
        }

        bool changed = false;

        GameObject rosRec = GameObject.Find("RosReceiver");
        if (rosRec != null && rosRec.activeSelf)
        {
            rosRec.SetActive(false);
            changed = true;
        }

        // Disable all ROS scripts anywhere in the scene!
        MonoBehaviour[] allScripts = Object.FindObjectsOfType<MonoBehaviour>();
        foreach (MonoBehaviour mb in allScripts)
        {
            string name = mb.GetType().Name;
            if (name == "RosConnector" || name == "RobotStateReceiver" || name == "JointStatePublisher" || name == "RobotAPIController")
            {
                mb.enabled = false;
                changed = true;
                Debug.Log($"[FixRobot] Disabled {name} on {mb.gameObject.name} to stop ROS connection spam.");
            }
        }

        GameObject robot = null;
        Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (Transform t in allTransforms)
        {
            if (t.gameObject.scene.name == null) continue;

            if (t.name == "Basis" || t.name == "Arm1" || t.name == "base_link")
            {
                Transform current = t;
                while (current.parent != null)
                {
                    current = current.parent;
                }
                robot = current.gameObject;
                break;
            }
        }

        if (robot != null)
        {
            robot.name = "Roboterarm";
            
            Component[] allComps = robot.GetComponentsInChildren<Component>(true);
            foreach (Component c in allComps)
            {
                if (c != null && c.GetType().Name == "Controller")
                {
                    Object.DestroyImmediate(c);
                    changed = true;
                }
            }

            if (robot.GetComponent<RobotManualTeleop>() == null)
            {
                robot.AddComponent<RobotManualTeleop>();
                changed = true;
            }
        }
        else
        {
            Debug.LogError("[FixRobot] Could not find the robot in the scene!");
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[FixRobot] SUCCESS! You can now hit PLAY and test it.");
        }
    }

    private static GameObject FindInactive(string name)
    {
        foreach (GameObject go in Object.FindObjectsOfType<GameObject>(true))
        {
            if (go.name == name) return go;
        }
        return null;
    }

    [MenuItem("Tools/Revert to Python ROS Teleop")]
    public static void RevertToROS()
    {
        if (Application.isPlaying)
        {
            Debug.LogError("YOU MUST EXIT PLAY MODE FIRST!");
            EditorApplication.isPlaying = false;
            return;
        }

        bool changed = false;

        GameObject rosRec = FindInactive("RosReceiver");
        if (rosRec != null)
        {
            rosRec.SetActive(true);
            changed = true;
        }

        RobotStateReceiver rsr = Object.FindObjectOfType<RobotStateReceiver>(true);
        if (rsr != null)
        {
            Transform root = GameObject.Find("Roboterarm")?.transform ?? GameObject.Find("Cube")?.transform;
            if (root != null)
            {
#if UNITY_EDITOR
                // Unpack prefab first, otherwise DestroyImmediate on components will fail!
                if (UnityEditor.PrefabUtility.IsPartOfAnyPrefab(root.gameObject))
                {
                    UnityEditor.PrefabUtility.UnpackPrefabInstance(root.gameObject, UnityEditor.PrefabUnpackMode.Completely, UnityEditor.InteractionMode.AutomatedAction);
                }
#endif

                // CRITICAL: We MUST destroy all URDF scripts first, because Unity prevents deleting ArticulationBody if UrdfJoint or UrdfInertial depend on it!
                MonoBehaviour[] urdfScripts = root.GetComponentsInChildren<MonoBehaviour>(true);
                foreach (var s in urdfScripts)
                {
                    if (s != null && s.GetType().FullName.Contains("Urdf"))
                    {
                        try { Object.DestroyImmediate(s, true); } catch {}
                    }
                }

                // STRIP PHYSICS SO LOCALROTATION WORKS FLAWLESSLY!
                ArticulationBody[] abs = root.GetComponentsInChildren<ArticulationBody>(true);
                System.Array.Reverse(abs); // Destroy from leaf to root
                foreach (var ab in abs)
                {
                    if (ab != null)
                    {
                        try { Object.DestroyImmediate(ab, true); } catch {}
                    }
                }

                rsr.robotJoints.Clear();
                AddJointLink(rsr, "joint_basis_arm1", root, "Basis", false, new Vector3(0, 1, 0));
                AddJointLink(rsr, "joint_arm1_arm2", root, "Arm1", false, new Vector3(1, 0, 0));
                AddJointLink(rsr, "joint_arm2_arm3", root, "Arm2", false, new Vector3(1, 0, 0));
                AddJointLink(rsr, "joint_arm3_greifer", root, "Arm3", false, new Vector3(0, 1, 0));
                AddJointLink(rsr, "joint_greifer_finger1", root, "Finger1", false, new Vector3(0, 0, 1));
                AddJointLink(rsr, "joint_greifer_finger2", root, "Finger2", false, new Vector3(0, 0, 1));
                AddJointLink(rsr, "joint_greifer_finger3", root, "Finger3", false, new Vector3(0, 0, 1));
                changed = true;
                Debug.Log("[Revert] Auto-configured RobotStateReceiver joints and STRIPPED physics.");
            }
        }

        MonoBehaviour[] allScripts = Object.FindObjectsOfType<MonoBehaviour>(true);
        foreach (MonoBehaviour mb in allScripts)
        {
            string name = mb.GetType().Name;
            if (name == "RosConnector" || name == "RobotStateReceiver" || name == "JointStatePublisher" || name == "RobotAPIController")
            {
                mb.enabled = true;
                changed = true;
            }
            if (name == "RobotManualTeleop")
            {
                Object.DestroyImmediate(mb);
                changed = true;
            }
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[Revert] SUCCESS! Unity is now listening to your external Python scripts!");
        }
    }

    private static void AddJointLink(RobotStateReceiver rsr, string rosName, Transform root, string tName, bool prismatic, Vector3 axis)
    {
        Transform[] allChildren = root.GetComponentsInChildren<Transform>(true);
        Transform found = null;
        foreach (var c in allChildren)
        {
            if (c.name == tName) { found = c; break; }
        }
        if (found != null)
        {
            rsr.robotJoints.Add(new RobotStateReceiver.JointLink { rosJointName = rosName, unityObject = found, rotationAxis = axis, isPrismatic = prismatic });
        }
    }

    [MenuItem("Tools/DIAGNOSE ROS")]
    public static void DiagnoseROS()
    {
        GameObject rosRec = FindInactive("RosReceiver");
        if (rosRec == null) { Debug.LogError("RosReceiver GameObject NOT FOUND EVEN WHEN SEARCHING INACTIVE!"); return; }
        
        var connector = rosRec.GetComponent<RosConnector>();
        var receiver = rosRec.GetComponent<RobotStateReceiver>();
        
        Debug.Log($"RosConnector attached: {connector != null}");
        Debug.Log($"RobotStateReceiver attached: {receiver != null}");

        if (receiver == null)
        {
            Debug.LogWarning("Adding missing RobotStateReceiver!");
            receiver = rosRec.AddComponent<RobotStateReceiver>();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        if (!rosRec.activeInHierarchy)
        {
            Debug.LogWarning("RosReceiver was inactive. Activating...");
            rosRec.SetActive(true);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        Debug.Log("DIAGNOSE COMPLETE. IF NO ERRORS, HIT PLAY!");
    }
}
