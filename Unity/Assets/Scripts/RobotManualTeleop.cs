using UnityEngine;

public class RobotManualTeleop : MonoBehaviour
{
    public enum KeyboardLayout { AZERTY, QWERTY, QWERTZ_German }

    [Header("Input Settings")]
    public KeyboardLayout keyboardLayout = KeyboardLayout.AZERTY;

    [Header("Speeds")]
    public float rotationSpeed = 60f;
    public float gripperSpeed = 0.5f;

    private Transform baseJoint, arm1, arm2, arm3, finger1, finger2, finger3;
    private float gripperPos = 0f;

    void Start()
    {
        Transform[] transforms = GetComponentsInChildren<Transform>();
        foreach (Transform t in transforms)
        {
            if (t.name == "Basis") baseJoint = t;
            if (t.name == "Arm1") arm1 = t;
            if (t.name == "Arm2") arm2 = t;
            if (t.name == "Arm3") arm3 = t;
            if (t.name == "Finger1") finger1 = t;
            if (t.name == "Finger2") finger2 = t;
            if (t.name == "Finger3") finger3 = t;
        }
    }

    void Update()
    {
        float moveBase = Input.GetAxis("Horizontal");
        float moveArm1 = Input.GetAxis("Vertical");

        if (keyboardLayout == KeyboardLayout.AZERTY)
        {
            if (Input.GetKey(KeyCode.Q)) moveBase = -1f;
            if (Input.GetKey(KeyCode.D)) moveBase = 1f;
            if (Input.GetKey(KeyCode.Z)) moveArm1 = 1f;
            if (Input.GetKey(KeyCode.S)) moveArm1 = -1f;
        }
        else
        {
            if (Input.GetKey(KeyCode.A)) moveBase = -1f;
            if (Input.GetKey(KeyCode.D)) moveBase = 1f;
            if (Input.GetKey(KeyCode.W)) moveArm1 = 1f;
            if (Input.GetKey(KeyCode.S)) moveArm1 = -1f;
        }

        float moveArm2 = 0f;
        if (Input.GetKey(KeyCode.R) || Input.GetKey(KeyCode.JoystickButton5)) moveArm2 = 1f;
        if (Input.GetKey(KeyCode.V) || Input.GetKey(KeyCode.JoystickButton4)) moveArm2 = -1f;

        float moveArm3 = 0f;
        if (Input.GetKey(KeyCode.T) || Input.GetKey(KeyCode.JoystickButton3)) moveArm3 = 1f;
        if (Input.GetKey(KeyCode.B) || Input.GetKey(KeyCode.JoystickButton2)) moveArm3 = -1f;

        float moveGripper = 0f;
        if (Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.JoystickButton0)) moveGripper = 1f;
        if (Input.GetKey(KeyCode.G) || Input.GetKey(KeyCode.JoystickButton1)) moveGripper = -1f;

        if (baseJoint) RotateJoint(baseJoint, Vector3.up, moveBase * rotationSpeed * Time.deltaTime);
        if (arm1) RotateJoint(arm1, Vector3.right, moveArm1 * rotationSpeed * Time.deltaTime);
        if (arm2) RotateJoint(arm2, Vector3.right, moveArm2 * rotationSpeed * Time.deltaTime);
        if (arm3) RotateJoint(arm3, Vector3.up, moveArm3 * rotationSpeed * Time.deltaTime);

        float fingerDelta = moveGripper * rotationSpeed * Time.deltaTime;
        if (finger1) RotateJoint(finger1, Vector3.right, fingerDelta);
        if (finger2) RotateJoint(finger2, Vector3.right, fingerDelta);
        if (finger3) RotateJoint(finger3, Vector3.right, fingerDelta);
    }

    private void RotateJoint(Transform t, Vector3 axis, float angleDelta)
    {
        ArticulationBody ab = t.GetComponent<ArticulationBody>();
        if (ab != null)
        {
            var drive = ab.xDrive;
            drive.stiffness = 100000f;
            drive.damping = 10000f;
            drive.forceLimit = 100000f;
            drive.target += angleDelta; 
            ab.xDrive = drive;
        }
        else
        {
            t.Rotate(axis, angleDelta);
        }
    }
}
