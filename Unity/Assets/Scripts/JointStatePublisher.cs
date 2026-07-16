using UnityEngine;
using System;
using System.Collections;
using System.Text;
using System.Globalization;

/// <summary>
/// Publishes /joint_states to ROS via rosbridge at a fixed rate.
///
/// Data flow:
///   Xbox → joy_to_tcp_jac_node → /servo_joint_target
///       → RobotStateReceiver (drives Unity joints, stores posRad)
///           → JointStatePublisher (reads posRad back, publishes /joint_states)
///               → robot_state_publisher (TF) + LeRobot NemaArm (observation)
///
/// Setup in Unity Inspector:
///   1. Add this component to the same GameObject as RobotStateReceiver
///      (or assign the Receiver field manually).
///   2. Verify jointNames matches your URDF (order does not matter for ROS).
/// </summary>
public class JointStatePublisher : MonoBehaviour
{
    private const string TOPIC   = "/joint_states";
    private const string MSG_TYPE = "sensor_msgs/msg/JointState";

    [Header("Publish Settings")]
    [Tooltip("How many /joint_states messages to send per second")]
    public float publishRateHz = 50f;

    [Header("Joint Source")]
    [Tooltip("The RobotStateReceiver on this robot. Auto-found if left empty.")]
    public RobotStateReceiver receiver;

    [Header("Joint Names (must match URDF exactly)")]
    public string[] jointNames = new string[]
    {
        "joint_basis_arm1",
        "joint_arm1_arm2",
        "joint_arm2_arm3",
        "joint_arm3_greifer",
        "joint_greifer_finger1",
        "joint_greifer_finger2",
        "joint_greifer_finger3",
    };

    // ── internals ──────────────────────────────────────────────────────────
    private bool  _advertised = false;
    private float _nextPublishTime;

    private bool debugWritten = false;

    void Start()
    {
        if (receiver == null)
            receiver = GetComponent<RobotStateReceiver>();

        if (receiver == null)
            receiver = FindObjectOfType<RobotStateReceiver>();

        if (receiver == null)
            Debug.LogError("[JointStatePublisher] No RobotStateReceiver found! Assign it in the Inspector.");

        // --- CAMERA FIX REMOVED ---
        // (Les caméras "top_view" ont besoin de rester activées pour envoyer leurs images à Python !)
        // ------------------

        _nextPublishTime = Time.time + 1f; // 1 s startup grace period

        StartCoroutine(AdvertiseOnConnect());
    }

    IEnumerator AdvertiseOnConnect()
    {
        while (RosConnector.Instance == null)
            yield return new WaitForSeconds(0.5f);
        while (!RosConnector.Instance.IsConnected)
            yield return new WaitForSeconds(0.5f);

        RosConnector.Instance.Advertise(TOPIC, MSG_TYPE);
        _advertised = true;
        Debug.Log("[JointStatePublisher] Advertised " + TOPIC);
    }

    public static bool isGripping = false;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            isGripping = !isGripping;
        }

        if (!_advertised) return;
        if (receiver == null) return;
        if (RosConnector.Instance == null || !RosConnector.Instance.IsConnected) return;

        if (Time.time < _nextPublishTime) return;
        _nextPublishTime = Time.time + (1f / publishRateHz);

        PublishJointStates();
    }

    void PublishJointStates()
    {
        int extra = 4; // cube_r, cube_angle, cube_h, is_gripping
        string[] names = new string[jointNames.Length + extra];
        float[] positions = new float[jointNames.Length + extra];
        
        for (int i = 0; i < jointNames.Length; i++) {
            names[i] = jointNames[i];
            positions[i] = receiver.GetPositionRad(jointNames[i]);
        }

        float cubeR = 0.2875f;
        float cubeAngle = 0.0f;
        
        // L'erreur de parallaxe venait du fait qu'on mesurait depuis "Basis" (le centre de la boîte grise),
        // alors que le bras ("Arm1") tourne depuis un point complètement décalé sur la droite de la boîte !
        // En mesurant depuis "Arm1", on obtient l'angle et la distance exacts du pivot.
        GameObject baseObj = GameObject.Find("Arm1");
        if (baseObj == null) baseObj = GameObject.Find("Basis"); // Fallback
        
        GameObject cubeObj = GameObject.Find("Cube (1)");
        if (cubeObj == null) cubeObj = GameObject.Find("Cube");
        
        if (baseObj != null && cubeObj != null) {
            // Utiliser l'espace LOCAL du parent du bras pour annuler l'orientation de la scène !
            Transform parentBase = baseObj.transform.parent != null ? baseObj.transform.parent : baseObj.transform;
            
            Vector3 localCubePos = parentBase.InverseTransformPoint(cubeObj.transform.position);
            Vector3 localBasePivot = parentBase.InverseTransformPoint(baseObj.transform.position);
            float localDx = localCubePos.x - localBasePivot.x;
            float localDz = localCubePos.z - localBasePivot.z;
            
            cubeR = Mathf.Sqrt(localDx*localDx + localDz*localDz);
            cubeAngle = -Mathf.Atan2(localDz, localDx);
            
            // IMPORTANT : L'axe de rotation du robot est (0, -1, 0).
            // Atan2 tourne dans le sens trigonométrique (anti-horaire),
            // mais l'axe -Y tourne dans le sens horaire !
            // Il faut donc INVERSER le signe pour que le robot tourne du bon côté !
            
            // Si le robot pointe de base vers Z au lieu de X, on peut avoir besoin d'ajouter un offset (- Mathf.PI / 2f)
            // Mais inverser le signe devrait déjà corriger le sens de rotation !
        }

        names[jointNames.Length] = "cube_r";
        positions[jointNames.Length] = cubeR;
        names[jointNames.Length + 1] = "cube_angle";
        positions[jointNames.Length + 1] = cubeAngle;
        names[jointNames.Length + 2] = "cube_h";
        positions[jointNames.Length + 2] = baseObj != null && cubeObj != null ? (cubeObj.transform.position.y - baseObj.transform.position.y) : -0.14f;
        names[jointNames.Length + 3] = "is_gripping";
        positions[jointNames.Length + 3] = isGripping ? 1.0f : 0.0f;

        long unixMs    = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long stampSec  = unixMs / 1000L;
        long stampNsec = (unixMs % 1000L) * 1_000_000L;

        string json = BuildMsg(names, positions, stampSec, stampNsec);
        RosConnector.Instance.Publish(TOPIC, MSG_TYPE, json);
    }

    // Builds the JointState msg body (the part that goes into "msg": {...}).
    // Uses manual string building — JsonUtility cannot serialize string[].
    static string BuildMsg(string[] names, float[] positions, long stampSec, long stampNsec)
    {
        var sb = new StringBuilder(512);

        // header with real Unix wall-clock time so RSP publishes valid TF
        sb.Append("{\"header\":{\"stamp\":{\"sec\":");
        sb.Append(stampSec);
        sb.Append(",\"nanosec\":");
        sb.Append(stampNsec);
        sb.Append("},\"frame_id\":\"\"},");

        // name array
        sb.Append("\"name\":[");
        for (int i = 0; i < names.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('"'); sb.Append(names[i]); sb.Append('"');
        }
        sb.Append("],");

        // position array
        sb.Append("\"position\":[");
        for (int i = 0; i < positions.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(positions[i].ToString("F6", CultureInfo.InvariantCulture));
        }
        sb.Append("],");

        // velocity and effort (empty — robot_state_publisher only needs position)
        sb.Append("\"velocity\":[],\"effort\":[]}");

        return sb.ToString();
    }
}
