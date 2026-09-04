using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;
using System.Globalization;

[Serializable]
public class RosBridgeMsg
{
    public string op;
    public string topic;
    public JointStateMsg msg;
}

[Serializable]
public class JointStateMsg
{
    public HeaderMsg header;
    public string[] name;
    public float[] position;
}

[Serializable]
public class HeaderMsg
{
    public string frame_id;
}

public class RobotStateReceiver : MonoBehaviour
{
    [System.Serializable]
    public class JointLink
    {
        public string rosJointName;
        public Transform unityObject;
        public Vector3 rotationAxis = new Vector3(0, 0, 1);
        public float offset = 0f;
        [Tooltip("Prismatisches Gelenk = Translation statt Rotation")]
        public bool isPrismatic = false;
    }

    [Header("Konfiguration")]
    public List<JointLink> robotJoints = new List<JointLink>();

    private Dictionary<string, JointLink> _jointMap = new Dictionary<string, JointLink>();
    private Dictionary<string, Quaternion> _initialRotations = new Dictionary<string, Quaternion>();
    private Dictionary<string, Vector3> _initialPositions = new Dictionary<string, Vector3>();
    private Dictionary<string, float> _currentPositionsRad = new Dictionary<string, float>();

    // Target values set by HandleMessage, applied every LateUpdate
    public Dictionary<string, float> _targetAngles = new Dictionary<string, float>();
    public Dictionary<string, Vector3> _targetPositions = new Dictionary<string, Vector3>();
    public bool _hasTargets = false;

    // Fake Grasping variables
    private Transform _grabbedObject = null;
    private Rigidbody _grabbedRb = null;
    private Vector3 _initialCubePos = Vector3.zero;
    private Quaternion _initialCubeRot = Quaternion.identity;
    private bool _gripperWasOpened = false; // Must open gripper FIRST before grab is allowed

    // Visual Hitbox
    private GameObject _hitboxSphere = null;
    private Material _hitboxMat = null;
    private const float GRAB_RADIUS = 0.05f;

    public float GetPositionRad(string jointName)
    {
        if (_currentPositionsRad.TryGetValue(jointName, out float val)) return val;
        return 0f;
    }

    private float _lastLogTime = 0f;
    private const float LOG_INTERVAL = 2f;
    private int _messageCount = 0;

    private void AutoMapJoint(string rosName, string tName, Vector3 axis, bool prismatic)
    {
        Transform root = GameObject.Find("Roboterarm_mit_Objs")?.transform ?? GameObject.Find("Roboterarm")?.transform ?? GameObject.Find("Roboterarm_inkl_Origins")?.transform;
        if (root == null)
        {
            Debug.LogError($"[RobotStateReceiver] ROOT NICHT GEFUNDEN FÜR {tName}!");
            return;
        }
        
        Transform[] allChildren = root.GetComponentsInChildren<Transform>(true);
        Transform found = null;
        foreach (var c in allChildren)
        {
            if (c.name == tName) { found = c; break; }
        }

        if (found != null)
        {
            robotJoints.Add(new JointLink { rosJointName = rosName, unityObject = found, rotationAxis = axis, isPrismatic = prismatic });
            Debug.Log($"[RobotStateReceiver] AUTO-MAPPED: {rosName} -> {found.name}");
        }
        else
        {
            Debug.LogError($"[RobotStateReceiver] KONNTE {tName} NICHT FINDEN!");
        }
    }

        void Awake()
    {
        // Kill Teleop UI and Scripts!
        MonoBehaviour[] allMonos = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
        foreach (var mono in allMonos) {
            if (mono != null && mono.GetType().Name == "RobotManualTeleop") {
                Destroy(mono); // Destroy the whole UI object if necessary, or just the script
            }
        }
        // Strip Physics to stop all shaking and drifting!
                GameObject robot = GameObject.Find("Roboterarm_mit_Objs");
        if (robot != null) {
            MonoBehaviour[] allScripts = robot.GetComponentsInChildren<MonoBehaviour>(true);
            foreach (var script in allScripts) {
                if (script != null) {
                    string name = script.GetType().Name;
                    if (name == "Controller" || name.Contains("UrdfJoint") || name.Contains("UrdfRobot")) {
                        Destroy(script);
                    }
                }
            }

            ArticulationBody[] abs = robot.GetComponentsInChildren<ArticulationBody>(true);
            for (int i = abs.Length - 1; i >= 0; i--) {
                if (abs[i] != null) Destroy(abs[i]);
            }

            Rigidbody[] rbs = robot.GetComponentsInChildren<Rigidbody>(true);
            for (int i = rbs.Length - 1; i >= 0; i--) {
                if (rbs[i] != null) Destroy(rbs[i]);
            }
        }
        
        Debug.Log("<color=green>[Physics Fix]</color> Stripped all Unity physics from the robot in Awake!");
    }

    void Start()
    {
        Debug.Log("<color=magenta>==================== ROBOTSTATE RECEIVER START ====================</color>");

        // --- SÉCURITÉ PHYSIQUE : Rendre le cube KINEMATIC pour que rien ne le pousse ---
        GameObject table = GameObject.Find("Table 1");
        if (table != null && table.GetComponent<Collider>() == null)
        {
            table.AddComponent<BoxCollider>();
            Debug.Log("[RobotStateReceiver] Ajout d'un BoxCollider à la table.");
        }
        
         GameObject cube = GameObject.Find("Cube (1)");
        if (cube == null) cube = GameObject.Find("Cube");
        if (cube != null)
        {
            // SUPPRIMER le collider du cube — ça empêche TOUTE interaction physique avec le robot
            Collider cubeCollider = cube.GetComponent<Collider>();
            if (cubeCollider != null)
                Destroy(cubeCollider);
            
            // Rendre kinematic aussi par sécurité
            Rigidbody cubeRb = cube.GetComponent<Rigidbody>();
            if (cubeRb != null)
            {
                cubeRb.isKinematic = true;
                cubeRb.detectCollisions = false; // Aucune détection de collision !
            }
            Debug.Log("<color=green>[RobotStateReceiver] Cube : Collider DÉTRUIT + Kinematic + detectCollisions=false. RIEN ne peut le bouger !</color>");
        }
        // ------------------------------------------------------------------

        // --- HITBOX VISUELLE (sphère rouge/verte autour du gripper) ---
        _hitboxSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        _hitboxSphere.name = "GrabHitbox";
        _hitboxSphere.transform.localScale = Vector3.one * GRAB_RADIUS * 2f;
        Destroy(_hitboxSphere.GetComponent<Collider>()); // Pas de collider physique !
        _hitboxMat = new Material(Shader.Find("Standard"));
        _hitboxMat.SetFloat("_Mode", 3); // Transparent
        _hitboxMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        _hitboxMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        _hitboxMat.SetInt("_ZWrite", 0);
        _hitboxMat.DisableKeyword("_ALPHATEST_ON");
        _hitboxMat.EnableKeyword("_ALPHABLEND_ON");
        _hitboxMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        _hitboxMat.renderQueue = 3000;
        _hitboxMat.color = new Color(1f, 0f, 0f, 0.15f); // Rouge transparent
        _hitboxSphere.GetComponent<Renderer>().material = _hitboxMat;
        _hitboxSphere.GetComponent<Renderer>().enabled = false; // CACHÉ par défaut
        // ------------------------------------------------------------------

        // ==========================================
        // AUTO-MAPPING
        // ==========================================
        if (robotJoints == null || robotJoints.Count == 0 || robotJoints[0].unityObject == null)
        {
            robotJoints = new List<JointLink>();
            AutoMapJoint("joint_basis_arm1", "Arm1", new Vector3(0, -1, 0), false);
            AutoMapJoint("joint_arm1_arm2", "Arm2", new Vector3(0, -1, 0), false);
            AutoMapJoint("joint_arm2_arm3", "Arm3", new Vector3(0, -1, 0), false);
            AutoMapJoint("joint_arm3_greifer", "Basis_Greifer", new Vector3(0, -1, 0), false);
            AutoMapJoint("joint_greifer_finger1", "Finger1", new Vector3(0, 1, 0), false);
            AutoMapJoint("joint_greifer_finger2", "Finger2", new Vector3(0, 1, 0), false);
            AutoMapJoint("joint_greifer_finger3", "Finger3", new Vector3(0, 1, 0), false);
        }

        _jointMap.Clear();
        _initialRotations.Clear();
        _initialPositions.Clear();
        _targetAngles.Clear();
        _targetPositions.Clear();

        Debug.Log($"<color=cyan>[RobotStateReceiver] Starte Initialisierung von {robotJoints.Count} Gelenken...</color>");

        for (int i = 0; i < robotJoints.Count; i++)
        {
            var j = robotJoints[i];
            if (j == null) continue;

            try
            {
                if (j.unityObject == null || j.unityObject.Equals(null))
                {
                    Debug.LogWarning($"[RobotStateReceiver] Gelenk {i} ({j.rosJointName}): Unity Object fehlt!");
                    continue;
                }

                if (string.IsNullOrEmpty(j.rosJointName))
                {
                    Debug.LogWarning($"[RobotStateReceiver] Gelenk {i}: Kein ROS-Name!");
                    continue;
                }

                if (!_jointMap.ContainsKey(j.rosJointName))
                {
                    _jointMap.Add(j.rosJointName, new JointLink { unityObject = j.unityObject, rotationAxis = j.rotationAxis, isPrismatic = j.isPrismatic, offset = j.offset });
                    _initialRotations[j.rosJointName] = j.unityObject.localRotation;
                    _initialPositions[j.rosJointName] = j.unityObject.localPosition;

                    if (j.unityObject.name.Contains("Greifer") || j.unityObject.name.Contains("greifer"))
                    {
                        ArticulationBody ab = j.unityObject.GetComponent<ArticulationBody>();
                        if (ab != null)
                        {
                            DestroyImmediate(ab);
                            Debug.Log($"[RobotStateReceiver] Removed physics from {j.unityObject.name} to fix gripper.");
                        }
                    }

                    Debug.Log($"<color=cyan>[RobotStateReceiver] OK: {j.rosJointName} -> {j.unityObject.name} (Achse: {j.rotationAxis}, Prismatisch: {j.isPrismatic})</color>");
                }
            }
            catch (Exception ex) { Debug.LogError($"[Init] Error joint {i}: {ex}"); }
        }

        Debug.Log($"<color=cyan>[RobotStateReceiver] Init fertig. {_jointMap.Count} Gelenke gemappt.</color>");
        //StartCoroutine(SubscribeGeneric());
    }

    /// <summary>
    /// LateUpdate runs AFTER physics (FixedUpdate) and after Update().
    /// This means even if ArticulationBody tries to override localRotation,
    /// we get the LAST WORD by setting it here.
    /// </summary>
    private bool _subscribed = false;
    private bool _cubeReadyForPickup = false;
    private bool _triggersSet = false;
    private bool _lengthsLogged = false;

    void Update()
    {
        if (!_lengthsLogged && _jointMap != null && _jointMap.ContainsKey("joint_arm1_arm2") && _jointMap.ContainsKey("joint_arm2_arm3") && _jointMap.ContainsKey("joint_arm3_greifer") && _jointMap.ContainsKey("joint_greifer_finger1"))
        {
            Transform arm1 = _jointMap["joint_basis_arm1"].unityObject;
            Transform arm2 = _jointMap["joint_arm1_arm2"].unityObject;
            Transform arm3 = _jointMap["joint_arm2_arm3"].unityObject;
            Transform greifer = _jointMap["joint_arm3_greifer"].unityObject;
            Transform finger = _jointMap["joint_greifer_finger1"].unityObject;
            
            float L2_actual = Vector3.Distance(arm2.position, arm3.position);
            float L3_actual = Vector3.Distance(arm3.position, greifer.position);
            float L4_actual = Vector3.Distance(greifer.position, finger.position);
            
            Vector3 arm2_local = arm1.InverseTransformPoint(arm2.position);
            
            Debug.Log($"<color=magenta>[ROBOT GEOMETRY] EXACT UNITY LENGTHS: L2={L2_actual:F4}, L3={L3_actual:F4}, L4={L4_actual:F4} | Shoulder Offset (Arm2 from Arm1): X={arm2_local.x:F4}, Y={arm2_local.y:F4}, Z={arm2_local.z:F4}</color>");
            _lengthsLogged = true;
        }

        if (!_triggersSet && _jointMap != null && _jointMap.Count > 0)
        {
            Transform firstJoint = null;
            foreach (var kvp in _jointMap) { firstJoint = kvp.Value.unityObject; break; }
            
            if (firstJoint != null)
            {
                Transform robotRoot = firstJoint.root;
                Collider[] colls = robotRoot.GetComponentsInChildren<Collider>(true);
                int count = 0;
                foreach (var c in colls)
                {
                    // Ne pas détruire le collider de la table si elle est parente, on vérifie le nom
                    if (c.gameObject.name.Contains("Table") || c.gameObject.name.Contains("Cube")) continue;
                    Destroy(c);
                    count++;
                }
                Debug.Log($"<color=green>[RobotStateReceiver] COLLISIONS DÉSACTIVÉES : {count} colliders détruits sur TOUT LE ROBOT !</color>");
                _triggersSet = true;
            }
        }

        if (!_subscribed)
        {
            RosConnector connector = RosConnector.Instance;
            if (connector != null && connector.IsConnected)
            {
                connector.Subscribe("/servo_joint_target", "sensor_msgs/msg/JointState", HandleMessage);
                _subscribed = true;
            }
        }
    }

    void LateUpdate()
    {
        if (_jointMap == null) return;
        if (!_hasTargets) return;

        // ==========================================
        // APPLIQUER TARGETS AUX JOINTS
        // ==========================================
        foreach (var kvp in _jointMap)
        {
            string jointName = kvp.Key;
            JointLink link = kvp.Value;
            if (link == null || link.unityObject == null) continue;
            if (link.isPrismatic)
            {
                if (_targetPositions.ContainsKey(jointName))
                {
                    link.unityObject.localPosition = Vector3.Lerp(link.unityObject.localPosition, _targetPositions[jointName], Time.deltaTime * 15f);
                }
            }
            else
            {
                if (_targetAngles.ContainsKey(jointName))
                {
                    float finalAngle = _targetAngles[jointName];
                    
                    // Clamp gripper fingers (NOT the wrist) so they don't open too wide.
                    // Note: finalAngle is in DEGREES! 0.4 rad = ~23 degrees.
                    if (jointName.Contains("finger"))
                    {
                        finalAngle = Mathf.Clamp(finalAngle, -5f, 30f);
                    }

                    Quaternion targetRot = _initialRotations[jointName] * Quaternion.AngleAxis(finalAngle, link.rotationAxis);
                    link.unityObject.localRotation = Quaternion.Slerp(link.unityObject.localRotation, targetRot, Time.deltaTime * 15f);

                    ArticulationBody ab = link.unityObject.GetComponent<ArticulationBody>();
                    if (ab != null)
                    {
                        var drive = ab.xDrive;
                        // Ne pas forcer la stiffness/damping, utiliser les valeurs par défaut de l'URDF (plus lentes et douces)
                        drive.target = finalAngle;
                        ab.xDrive = drive;
                    }
                }
            }
        }

        // ==========================================
        // FAKE PHYSICS GRASPING & AUTO-RESET DYNAMIQUE
        // ==========================================
        GameObject cubeObj = GameObject.Find("Cube (1)");
        if (cubeObj == null) cubeObj = GameObject.Find("Cube");

        // UPDATE HITBOX POSITION & COLOR
        if (_hitboxSphere != null && _jointMap.ContainsKey("joint_greifer_finger1"))
        {
            Transform finger1 = _jointMap["joint_greifer_finger1"].unityObject;
            if (finger1 != null)
            {
                _hitboxSphere.transform.position = finger1.parent != null ? finger1.parent.position : finger1.position;
                
                // Couleur : VERT si le cube est en portée, ROUGE sinon
                if (cubeObj != null)
                {
                    float d = Vector3.Distance(_hitboxSphere.transform.position, cubeObj.transform.position);
                    if (d < GRAB_RADIUS)
                        _hitboxMat.color = new Color(0f, 1f, 0f, 0.2f); // VERT
                    else
                        _hitboxMat.color = new Color(1f, 0f, 0f, 0.15f); // ROUGE
                }
                
                // Cacher quand le cube est attrapé
                _hitboxSphere.SetActive(_grabbedObject == null);
            }
        }

        if (cubeObj != null)
        {
            // Sauvegarder la position initiale du cube (une seule fois)
            if (_initialCubePos == Vector3.zero)
            {
                _initialCubePos = cubeObj.transform.position;
                _initialCubeRot = cubeObj.transform.rotation;
            }

            if (_jointMap.ContainsKey("joint_greifer_finger1"))
            {
                float fingerPos = _currentPositionsRad.ContainsKey("joint_greifer_finger1") ? _currentPositionsRad["joint_greifer_finger1"] : 0f;
                // GRIPPER: 0.0 = OUVERT, 0.7 = FERMÉ
                // Le gripper doit d'abord être OUVERT avant de pouvoir grab
                if (fingerPos < 0.15f) _gripperWasOpened = true; // Ouvert = valeur basse
                // Hysteresis: grab at > 0.5 (fermé), release at < 0.15 (ouvert)
                bool wantGrab = fingerPos > 0.5f && _gripperWasOpened;
                bool wantRelease = fingerPos < 0.15f;

                // DEBUG: Show fingerPos and distance every 30 frames
                Transform dbgFinger = _jointMap["joint_greifer_finger1"].unityObject;
                if (dbgFinger != null && Time.frameCount % 30 == 0)
                {
                    float dbgDist = Vector3.Distance(dbgFinger.position, cubeObj.transform.position);
                    float dbgDistParent = dbgFinger.parent != null ? Vector3.Distance(dbgFinger.parent.position, cubeObj.transform.position) : -1f;
                    Debug.Log($"[GRASP DEBUG] fingerPos={fingerPos:F3}, distFinger={dbgDist:F3}, distParent={dbgDistParent:F3}, wantGrab={wantGrab}, grabbed={_grabbedObject != null}");
                }

                // GRASPING — only if fingers are truly closed AND close to cube
                if (wantGrab && _grabbedObject == null)
                {
                    Transform finger1 = _jointMap["joint_greifer_finger1"].unityObject;
                    if (finger1 != null)
                    {
                        // Mesurer depuis le doigt ET le parent, prendre le plus petit
                        float distFinger = Vector3.Distance(finger1.position, cubeObj.transform.position);
                        float distParent = finger1.parent != null ? Vector3.Distance(finger1.parent.position, cubeObj.transform.position) : distFinger;
                        float dist = Mathf.Min(distFinger, distParent);

                        if (dist < GRAB_RADIUS)
                        {
                            _grabbedObject = cubeObj.transform;
                            _grabbedRb = cubeObj.GetComponent<Rigidbody>();

                            // Rendre kinematic pour que la physique ne le pousse pas pendant le transport
                            if (_grabbedRb != null)
                            {
                                _grabbedRb.isKinematic = true;
                                _grabbedRb.detectCollisions = false;
                            }

                            // Attach cube to gripper
                            _grabbedObject.SetParent(finger1.parent, true);
                            
                            _cubeReadyForPickup = false;
                            Debug.Log($"<color=green>[RobotStateReceiver] CUBE ATTRAPÉ ! (finger={fingerPos:F3}, dist={dist:F3})</color>");
                        }
                    }
                }
                // RELEASE — only if fingers are clearly open
                else if (wantRelease && _grabbedObject != null)
                {
                    _grabbedObject.SetParent(null);
                    
                    // Réactiver la gravité pour que le cube TOMBE !
                    if (_grabbedRb != null)
                    {
                        // Ajouter un collider s'il n'en a pas
                        if (_grabbedObject.GetComponent<Collider>() == null)
                            _grabbedObject.gameObject.AddComponent<BoxCollider>();
                        _grabbedRb.isKinematic = false;
                        _grabbedRb.detectCollisions = true;
                        _grabbedRb.linearVelocity = Vector3.zero;
                    }
                    
                    _grabbedObject = null;
                    _grabbedRb = null;
                    _gripperWasOpened = false;
                    Debug.Log($"<color=orange>[RobotStateReceiver] CUBE RELÂCHÉ + GRAVITÉ ! (finger={fingerPos:F3})</color>");
                }
            }
        }
    }

    IEnumerator SubscribeGeneric()
    {
        RosConnector connector = RosConnector.Instance;
        while (connector == null) { Debug.Log("[RobotStateReceiver] Waiting for RosConnector FindObject..."); yield return new WaitForSeconds(0.5f); connector = FindObjectOfType<RosConnector>(); }
        while (!connector.IsConnected) { Debug.Log("[RobotStateReceiver] Waiting for IsConnected..."); yield return new WaitForSeconds(0.5f); }
        Debug.Log("<color=yellow>[RobotStateReceiver] Subscribing to /servo_joint_target...</color>");
        connector.Subscribe("/servo_joint_target", "sensor_msgs/msg/JointState", HandleMessage);
    }

    public void HandleMessagePublic(string jsonString) { HandleMessage(jsonString); }
    void HandleMessage(string jsonString)
    {
        _messageCount++;

        // === DIAGNOSE: Erste 3 Nachrichten komplett loggen ===
        if (_messageCount <= 3)
        {
            string preview = jsonString.Length > 500 ? jsonString.Substring(0, 500) + "..." : jsonString;
            Debug.Log($"<color=yellow>[RobotStateReceiver] RAW MSG #{_messageCount} (Len={jsonString.Length}): {preview}</color>");
        }

        try
        {
            // Versuch 1: JsonUtility
            RosBridgeMsg packet = JsonUtility.FromJson<RosBridgeMsg>(jsonString);

            if (packet != null && packet.msg != null && packet.msg.name != null && packet.msg.position != null
                && packet.msg.name.Length > 0 && packet.msg.position.Length > 0)
            {
                if (_messageCount <= 3)
                {
                    Debug.Log($"<color=green>[RobotStateReceiver] JsonUtility OK: {packet.msg.name.Length} names, {packet.msg.position.Length} positions</color>");
                    for (int i = 0; i < Mathf.Min(packet.msg.name.Length, packet.msg.position.Length); i++)
                        Debug.Log($"  [{i}] {packet.msg.name[i]} = {packet.msg.position[i]:F4}");
                }

                int count = Mathf.Min(packet.msg.name.Length, packet.msg.position.Length);
                for (int i = 0; i < count; i++)
                    UpdateJoint(packet.msg.name[i], packet.msg.position[i]);
            }
            else
            {
                // JsonUtility hat NICHT funktioniert -> manuelles Parsing
                if (_messageCount <= 3)
                {
                    Debug.LogWarning($"[RobotStateReceiver] JsonUtility FEHLGESCHLAGEN! packet={packet != null}, msg={packet?.msg != null}, names={packet?.msg?.name?.Length}, pos={packet?.msg?.position?.Length}");
                    Debug.Log("[RobotStateReceiver] Verwende manuellen JSON-Parser...");
                }
                ParseAndApplyManual(jsonString);
            }

            if (Time.time - _lastLogTime > LOG_INTERVAL)
                _lastLogTime = Time.time;
        }
        catch (Exception e)
        {
            Debug.LogError($"[RobotStateReceiver] HandleMessage Error: {e}");
            try { ParseAndApplyManual(jsonString); } catch { }
        }
    }

    /// <summary>
    /// Manuelles Parsing der rosbridge JSON-Nachricht ohne JsonUtility.
    /// Extrahiert "name" und "position" Arrays direkt aus dem JSON-String.
    /// </summary>
    void ParseAndApplyManual(string json)
    {
        string[] names = ExtractStringArray(json, "name");
        float[] positions = ExtractFloatArray(json, "position");

        if (names == null || positions == null || names.Length == 0 || positions.Length == 0)
        {
            if (_messageCount <= 5)
                Debug.LogError($"[RobotStateReceiver] Manuelles Parsing fehlgeschlagen! names={names?.Length}, positions={positions?.Length}");
            return;
        }

        if (_messageCount <= 3)
        {
            Debug.Log($"<color=green>[RobotStateReceiver] Manuelles Parsing OK: {names.Length} names, {positions.Length} positions</color>");
            for (int i = 0; i < Mathf.Min(names.Length, positions.Length); i++)
                Debug.Log($"  [{i}] {names[i]} = {positions[i]:F4}");
        }

        int count = Mathf.Min(names.Length, positions.Length);
        for (int i = 0; i < count; i++)
            UpdateJoint(names[i], positions[i]);

        if (Time.time - _lastLogTime > LOG_INTERVAL)
            _lastLogTime = Time.time;
    }

    /// <summary>
    /// Extrahiert ein JSON-String-Array: "key":["val1","val2",...]
    /// </summary>
    string[] ExtractStringArray(string json, string key)
    {
        string searchKey = "\"" + key + "\"";
        int keyIdx = json.IndexOf(searchKey);
        if (keyIdx < 0) return null;

        int bracketStart = json.IndexOf('[', keyIdx);
        if (bracketStart < 0) return null;

        int bracketEnd = FindMatchingBracket(json, bracketStart);
        if (bracketEnd < 0) return null;

        string arrayContent = json.Substring(bracketStart + 1, bracketEnd - bracketStart - 1).Trim();
        if (string.IsNullOrEmpty(arrayContent)) return new string[0];

        List<string> result = new List<string>();
        bool inQuote = false;
        int start = -1;

        for (int i = 0; i < arrayContent.Length; i++)
        {
            char c = arrayContent[i];
            if (c == '"' && !inQuote)
            {
                inQuote = true;
                start = i + 1;
            }
            else if (c == '"' && inQuote)
            {
                inQuote = false;
                result.Add(arrayContent.Substring(start, i - start));
            }
        }
        return result.ToArray();
    }

    /// <summary>
    /// Extrahiert ein JSON-Float-Array: "key":[1.23, -4.56, ...]
    /// </summary>
    float[] ExtractFloatArray(string json, string key)
    {
        string searchKey = "\"" + key + "\"";
        int keyIdx = json.IndexOf(searchKey);
        if (keyIdx < 0) return null;

        int bracketStart = json.IndexOf('[', keyIdx);
        if (bracketStart < 0) return null;

        int bracketEnd = FindMatchingBracket(json, bracketStart);
        if (bracketEnd < 0) return null;

        string arrayContent = json.Substring(bracketStart + 1, bracketEnd - bracketStart - 1).Trim();
        if (string.IsNullOrEmpty(arrayContent)) return new float[0];

        string[] parts = arrayContent.Split(',');
        List<float> result = new List<float>();
        for (int i = 0; i < parts.Length; i++)
        {
            string s = parts[i].Trim();
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
                result.Add(val);
        }
        return result.ToArray();
    }

    int FindMatchingBracket(string json, int openIdx)
    {
        int depth = 0;
        for (int i = openIdx; i < json.Length; i++)
        {
            if (json[i] == '[') depth++;
            else if (json[i] == ']') { depth--; if (depth == 0) return i; }
        }
        return -1;
    }

    /// <summary>
    /// UpdateJoint now just stores the target angle/position.
    /// The actual transform update happens in LateUpdate(), AFTER physics.
    /// This way ArticulationBody can never override our rotation.
    /// </summary>
    public void UpdateJoint(string jointName, float posRad)
    {
                if (jointName == "joint_greifer_finger1") {
            EvaluationManager eval = UnityEngine.Object.FindFirstObjectByType<EvaluationManager>();
            if (eval != null) eval.UpdateGripperState(posRad);
        }
        
        if (_jointMap.ContainsKey(jointName))
        {
            _currentPositionsRad[jointName] = posRad;
            _hasTargets = true;

            JointLink link = _jointMap[jointName];
            if (link == null || link.unityObject == null) return;

            if (link.isPrismatic)
            {
                float posMeters = posRad + link.offset;
                _targetPositions[jointName] = _initialPositions[jointName] + link.rotationAxis * posMeters;
            }
            else
            {
                float angleDeg = posRad * Mathf.Rad2Deg;
                float finalAngle = angleDeg + link.offset;
                _targetAngles[jointName] = finalAngle;

                if (Time.time - _lastLogTime > LOG_INTERVAL)
                {
                    Debug.Log($"<color=green>[UpdateJoint] ROTATING {jointName} (obj: {link.unityObject.name}) to {finalAngle} degrees on axis {link.rotationAxis}</color>");
                    _lastLogTime = Time.time;
                }
            }
        }
        else
        {
            if (Time.time - _lastLogTime > LOG_INTERVAL)
                Debug.LogWarning($"[RobotStateReceiver] Unbekanntes Gelenk: {jointName}");
        }
    }
}



























