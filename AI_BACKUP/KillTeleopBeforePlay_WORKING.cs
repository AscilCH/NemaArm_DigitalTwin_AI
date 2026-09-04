using UnityEngine;
using UnityEditor;

[InitializeOnLoad]
public class KillTeleopBeforePlay
{
    static KillTeleopBeforePlay()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        // MUST run in EnteredPlayMode, otherwise Unity reloads the original scene!
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            // 1. Kill Teleop
            Object[] allMonos = Resources.FindObjectsOfTypeAll(typeof(MonoBehaviour));
            foreach (var mono in allMonos) {
                if (mono != null && mono.GetType().Name == "RobotManualTeleop") {
                    Object.Destroy(mono);
                }
            }

            // 2. Strip Physics to stop all shaking and drifting!
            GameObject robot = GameObject.Find("Roboterarm_mit_Objs");
            if (robot != null) {
                
                // Remove URDF Scripts that rely on physics
                MonoBehaviour[] allScripts = robot.GetComponentsInChildren<MonoBehaviour>(true);
                foreach (var script in allScripts) {
                    if (script != null) {
                        string name = script.GetType().Name;
                        if (name == "Controller" || name.Contains("UrdfJoint") || name.Contains("UrdfRobot")) {
                            Object.Destroy(script);
                        }
                    }
                }

                // Destroy all ArticulationBodies
                ArticulationBody[] abs = robot.GetComponentsInChildren<ArticulationBody>(true);
                for (int i = abs.Length - 1; i >= 0; i--) {
                    if (abs[i] != null) Object.Destroy(abs[i]);
                }

                // Destroy all Rigidbodies
                Rigidbody[] rbs = robot.GetComponentsInChildren<Rigidbody>(true);
                for (int i = rbs.Length - 1; i >= 0; i--) {
                    if (rbs[i] != null) Object.Destroy(rbs[i]);
                }
                
                Debug.Log("<color=green>[Physics Fix]</color> Stripped all Unity physics from the robot so it moves perfectly smoothly and stays bolted in place!");
            }
        }
    }
}
