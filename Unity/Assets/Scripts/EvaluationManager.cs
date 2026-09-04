using UnityEngine;
using System.IO;
using System.Globalization;

public class EvaluationManager : MonoBehaviour
{
    public Transform cube;
    public Transform bucket;
    
    private int currentEpisode = 1;
    private bool graspAchieved = false;
    private bool episodeFinished = false;
    private float initialCubeY;
    
    // Auto-tracking variables
    public int gripperCloses = 0;
    private bool isGripperCurrentlyClosed = false;
    
    private string csvPath;

    void Start()
    {
        csvPath = Path.Combine(Application.dataPath, "..", "Interactive_Evaluation.csv");
        if (!File.Exists(csvPath))
        {
            File.WriteAllText(csvPath, "Episode,TargetX,TargetZ,TargetRotY,Grasped,Success,Gripper_Closes,Estimated_Pick_Tries\n");
        }
        
        if (cube != null) initialCubeY = cube.position.y;
        Debug.Log("<color=cyan>Ready! I am now automatically tracking Gripper Closes!</color>");
    }

    void Update()
    {
        if (episodeFinished) return;

        // Check for grasp
        if (!graspAchieved && cube != null && cube.position.y > initialCubeY + 0.05f)
        {
            graspAchieved = true;
            Debug.Log("<color=yellow>Cube Grasped!</color>");
        }

        // Manual Failure Logging
        if (Input.GetKeyDown(KeyCode.F))
        {
            LogResult(false);
            ResetForNextEpisode();
            Debug.Log("<color=red>Logged FAILURE.</color>");
        }
    }
    
    public void UpdateGripperState(float fingerAngleRadians)
    {
        if (episodeFinished) return;
        
        // 0.0 is open, 0.7 is closed. Let's use 0.3 as the threshold.
        bool isClosed = fingerAngleRadians > 0.3f;
        
        if (isClosed && !isGripperCurrentlyClosed)
        {
            gripperCloses++;
            Debug.Log($"<color=white>[Tracker]</color> Gripper Closed! (Total this episode: {gripperCloses})");
        }
        
        isGripperCurrentlyClosed = isClosed;
    }

    public void OnBucketTriggered()
    {
        if (episodeFinished) return;
        
        Debug.Log("<color=green>SUCCESS! The cube is in the bucket!</color>");
        LogResult(true);
        ResetForNextEpisode();
    }

    private void LogResult(bool success)
    {
        int grasped = graspAchieved ? 1 : 0;
        int succeeded = success ? 1 : 0;
        string x = cube != null ? cube.localPosition.x.ToString(CultureInfo.InvariantCulture) : "0";
        string z = cube != null ? cube.localPosition.z.ToString(CultureInfo.InvariantCulture) : "0";
        
        // Use the user's heuristic
        int estimatedPickTries = 0;
        if (!success) {
            estimatedPickTries = gripperCloses; // Failed, all closes were failed picks
        } else {
            // Succeeded. Usually dropping in bucket is an OPEN, but if they want max(close-1, 1):
            estimatedPickTries = Mathf.Max(gripperCloses - 1, 1);
        }
        
                string rotY = cube != null ? cube.localEulerAngles.y.ToString(CultureInfo.InvariantCulture) : "0";
        string line = $"{currentEpisode},{x},{z},{rotY},{grasped},{succeeded},{gripperCloses},{estimatedPickTries}\n";
        File.AppendAllText(csvPath, line);
        
        episodeFinished = true;
    }

    private void ResetForNextEpisode()
    {
        currentEpisode++;
        graspAchieved = false;
        episodeFinished = false;
        gripperCloses = 0;
        isGripperCurrentlyClosed = false;
        
        if (cube != null)
        {
            initialCubeY = cube.position.y;
            Rigidbody rb = cube.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}


