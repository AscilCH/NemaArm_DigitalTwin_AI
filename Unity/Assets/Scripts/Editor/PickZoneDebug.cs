using UnityEngine;
using UnityEditor;

#if UNITY_EDITOR
[InitializeOnLoad]
public static class PickZoneDebug
{
    static PickZoneDebug()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        GameObject robot = GameObject.Find("Roboterarm");
        if (robot == null) return;

        // Position of the base
        Vector3 center = robot.transform.position;
        // In Unity, let's assume the robot faces the negative Z axis based on standard setups, 
        // or positive Z. Let's use robot.transform.forward.
        Vector3 forward = robot.transform.forward; 
        Vector3 up = robot.transform.up;

        // The angle in the Python script is -0.5 to 0.5 rad (approx -28.6 to 28.6 degrees).
        float minAngleRad = -0.5f;
        float maxAngleRad = 0.5f;
        float minRadius = 0.26f;
        float maxRadius = 0.34f;

        // Convert to degrees
        float minAngleDeg = minAngleRad * Mathf.Rad2Deg;
        float maxAngleDeg = maxAngleRad * Mathf.Rad2Deg;
        float totalAngle = maxAngleDeg - minAngleDeg;

        // Direction of the start of the arc
        Vector3 fromDirection = Quaternion.AngleAxis(minAngleDeg, up) * forward;

        Handles.color = new Color(1f, 0f, 0f, 0.2f); // Transparent red
        
        // Draw the outer arc (solid)
        Handles.DrawSolidArc(center, up, fromDirection, totalAngle, maxRadius);

        // Draw a hole for the inner arc by drawing over it with a slightly different color or just outline it.
        // To make it look like a ring segment, it's better to just draw thick lines for the border.
        Handles.color = Color.red;
        
        Vector3 toDirection = Quaternion.AngleAxis(maxAngleDeg, up) * forward;
        
        // Inner and outer points
        Vector3 p1 = center + fromDirection * minRadius;
        Vector3 p2 = center + fromDirection * maxRadius;
        Vector3 p3 = center + toDirection * minRadius;
        Vector3 p4 = center + toDirection * maxRadius;

        // Draw boundaries
        Handles.DrawLine(p1, p2, 3f);
        Handles.DrawLine(p3, p4, 3f);
        Handles.DrawWireArc(center, up, fromDirection, totalAngle, minRadius);
        Handles.DrawWireArc(center, up, fromDirection, totalAngle, maxRadius);

        // Draw a label
        GUIStyle style = new GUIStyle();
        style.normal.textColor = Color.red;
        style.fontStyle = FontStyle.Bold;
        Handles.Label(center + forward * maxRadius, " PICK ZONE ", style);

        // Force repaint so it updates instantly
        sceneView.Repaint();
    }
}
#endif
