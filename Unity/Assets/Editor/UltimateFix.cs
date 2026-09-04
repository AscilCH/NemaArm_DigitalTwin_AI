using UnityEngine;
using UnityEditor;

public class UltimateFix
{
    [MenuItem("Tools/Fix Robot Scripts")]
    public static void RunFix()
    {
        GameObject robot = GameObject.Find("Roboterarm_mit_Objs");
        if (robot == null) robot = GameObject.Find("Roboterarm_inkl_Origins");
        
        if (robot == null) return;

        // 1. Bolt it to the table (Immovable)
        ArticulationBody[] bodies = robot.GetComponentsInChildren<ArticulationBody>();
        if (bodies.Length > 0)
        {
            bodies[0].immovable = true;
        }

        // Removed position override so the user can place it anywhere they want!

        // 2. Find joints
        Transform arm1 = FindRecursive(robot.transform, "Arm1");
        Transform arm2 = FindRecursive(robot.transform, "Arm2");
        Transform arm3 = FindRecursive(robot.transform, "Arm3");
        Transform basisGreifer = FindRecursive(robot.transform, "Basis_Greifer");
        Transform finger1 = FindRecursive(robot.transform, "Finger1");
        Transform finger2 = FindRecursive(robot.transform, "Finger2");
        Transform finger3 = FindRecursive(robot.transform, "Finger3");
        
        // 3. Rewire RosReceiver
        GameObject rosReceiver = GameObject.Find("RosReceiver");
        if (rosReceiver != null)
        {
            var rsr = rosReceiver.GetComponent<RobotStateReceiver>();
            if (rsr != null && rsr.robotJoints != null)
            {
                foreach (var joint in rsr.robotJoints)
                {
                    if (joint.rosJointName == "joint_basis_arm1") joint.unityObject = arm1;
                    if (joint.rosJointName == "joint_arm1_arm2") joint.unityObject = arm2;
                    if (joint.rosJointName == "joint_arm2_arm3") joint.unityObject = arm3;
                    if (joint.rosJointName == "joint_arm3_greifer") joint.unityObject = basisGreifer;
                    if (joint.rosJointName == "joint_greifer_finger1") joint.unityObject = finger1;
                    if (joint.rosJointName == "joint_greifer_finger2") joint.unityObject = finger2;
                    if (joint.rosJointName == "joint_greifer_finger3") joint.unityObject = finger3;
                }
                EditorUtility.SetDirty(rsr);
            }
        }

        // 4. Add/Update Robot API Controller
        var api = robot.GetComponent<RobotAPIController>();
        if (api == null) api = robot.AddComponent<RobotAPIController>();
        
        api.disabledForTwinMode = true;
        api.topicName = "/robot_cmd";
        api.messageType = "my_robot_interfaces/msg/RobotCommand";
        api.stepsPerDegree = 88.888f;

        api.joint1 = arm1;
        api.joint2 = arm2;
        api.joint3 = arm3;
        api.joint4 = basisGreifer;
        api.gripperFingers = new Transform[] { finger1, finger2, finger3 };

        EditorUtility.SetDirty(api);

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
    }

    static Transform FindRecursive(Transform parent, string name)
    {
        if (parent.name == name) return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform result = FindRecursive(parent.GetChild(i), name);
            if (result != null) return result;
        }
        return null;
    }
}
