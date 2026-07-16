using System.Collections;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class EvaluationMetricsTracker : MonoBehaviour
{
    public Transform cube;
    public Transform bucket;
    public Transform gripper; // To detect if cube is grabbed

    private Rigidbody cubeRb;
    private string csvFilePath;
    private int attemptCount = 0;

    private enum EvalState { WaitingForPick, Grabbed, Dropped, Settling }
    private EvalState currentState = EvalState.WaitingForPick;

    private Vector3 initialCubePosition;
    private Quaternion initialCubeRotation;
    
    private float settleTimer = 0f;
    private bool initializationLogged = false;

    // We use a manual Menu Item because AutoStart fails if Unity has "Domain Reload" disabled.
#if UNITY_EDITOR
    [MenuItem("Tools/Start Evaluation Metrics Tracker")]
    public static void CreateTracker()
    {
        GameObject existing = GameObject.Find("EvaluationTracker");
        if (existing != null) DestroyImmediate(existing);

        GameObject trackerObj = new GameObject("EvaluationTracker");
        trackerObj.AddComponent<EvaluationMetricsTracker>();
        Debug.Log("<color=cyan>[EvaluationTracker] Tracker created manually via Menu!</color>");
    }
#endif

    void Start()
    {
        if (cube == null)
        {
            GameObject c = GameObject.Find("Cube (1)");
            if (c == null) c = GameObject.Find("Cube");
            if (c != null) cube = c.transform;
        }

        if (bucket == null)
        {
            GameObject b = GameObject.Find("Wooden_Bucket");
            if (b != null) bucket = b.transform;
        }

        if (gripper == null)
        {
            GameObject g = GameObject.Find("Finger1");
            if (g == null) g = GameObject.Find("Greifer");
            if (g != null) gripper = g.transform;
        }

        if (cube != null)
        {
            cubeRb = cube.GetComponent<Rigidbody>();
            initialCubePosition = cube.position;
            initialCubeRotation = cube.rotation;
        }

        string projectPath = Directory.GetParent(Application.dataPath).FullName;
        csvFilePath = Path.Combine(projectPath, "evaluation_metrics.csv");

        if (!File.Exists(csvFilePath))
        {
            File.WriteAllText(csvFilePath, "Attempt,Success,Error_Distance_m,Drop_X,Drop_Y,Drop_Z,Timestamp\n");
        }
        else
        {
            File.AppendAllText(csvFilePath, "\n--- NEW EVALUATION SESSION ---\n");
        }

        Debug.Log($"<color=cyan>[EvaluationTracker] Tracker AUTO-STARTED! Metrics will be saved to: {csvFilePath}</color>");
    }

    void Update()
    {
        if (cube == null || bucket == null || gripper == null)
        {
            if (!initializationLogged)
            {
                Debug.LogWarning($"<color=orange>[EvaluationTracker] Missing references! Cube: {cube!=null}, Bucket: {bucket!=null}, Gripper: {gripper!=null}</color>");
                initializationLogged = true;
            }
            return;
        }

        switch (currentState)
        {
            case EvalState.WaitingForPick:
                if (cube.parent != null)
                {
                    currentState = EvalState.Grabbed;
                    Debug.Log("<color=yellow>[EvaluationTracker] Cube picked up! Waiting for drop...</color>");
                }
                break;

            case EvalState.Grabbed:
                if (cube.parent == null)
                {
                    currentState = EvalState.Dropped;
                    settleTimer = 0f;
                    Debug.Log("<color=yellow>[EvaluationTracker] Cube dropped! Waiting for physics to settle...</color>");
                }
                break;

            case EvalState.Dropped:
                settleTimer += Time.deltaTime;
                if ((cubeRb.linearVelocity.magnitude < 0.01f && cubeRb.angularVelocity.magnitude < 0.01f && settleTimer > 1.0f) || settleTimer > 4.0f)
                {
                    currentState = EvalState.Settling;
                    LogMetrics();
                }
                break;

            case EvalState.Settling:
                settleTimer += Time.deltaTime;
                if (settleTimer > 6.0f) 
                {
                    ResetCube();
                }
                break;
        }
    }

    private void LogMetrics()
    {
        attemptCount++;
        
        Vector3 bucketCenter = bucket.position + new Vector3(0, 0.1f, 0); 
        float distance = Vector3.Distance(cube.position, bucketCenter);
        
        bool success = distance < 0.15f;
        string result = success ? "SUCCESS" : "FAILED";
        string logColor = success ? "green" : "red";

        Debug.Log($"<color={logColor}><b>[EvaluationTracker] Attempt {attemptCount}: {result} | Distance Error: {distance:F3} m</b></color>");

        string csvLine = $"{attemptCount},{success},{distance:F3},{cube.position.x:F3},{cube.position.y:F3},{cube.position.z:F3},{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
        File.AppendAllText(csvFilePath, csvLine);
    }

    private void ResetCube()
    {
        Debug.Log("<color=cyan>[EvaluationTracker] Resetting cube for next continuous attempt...</color>");
        
        cubeRb.isKinematic = true; 
        cube.position = initialCubePosition;
        cube.rotation = initialCubeRotation;
        cubeRb.isKinematic = false; 
        cubeRb.linearVelocity = Vector3.zero;
        cubeRb.angularVelocity = Vector3.zero;

        currentState = EvalState.WaitingForPick;
    }
}
