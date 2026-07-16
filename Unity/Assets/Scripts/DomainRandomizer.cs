using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

#if UNITY_EDITOR
[InitializeOnLoad]
#endif
public static class DomainRandomizer
{
#if UNITY_EDITOR
    // This runs instantly in the Editor without pressing Play!
    static DomainRandomizer()
    {
        EditorApplication.delayCall += EnhanceLighting;
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void EnhanceLighting()
    {
        // 1. Boost Ambient Lighting so shadows aren't pitch black
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.7f, 0.7f, 0.7f); // Bright grey ambient

        // 2. Check for an existing Directional Light and boost it, or create a new one
        Light[] lights = Object.FindObjectsOfType<Light>();
        bool hasDirectional = false;
        
        foreach (Light l in lights)
        {
            if (l.type == LightType.Directional)
            {
                hasDirectional = true;
                l.intensity = Mathf.Max(l.intensity, 1.8f); // Boost intensity significantly
                l.color = Color.white;
                l.shadows = LightShadows.Soft;
            }
        }

        // If no directional light exists in the scene, create a perfect one for the dataset
        if (!hasDirectional)
        {
            GameObject lightGo = new GameObject("Dataset_DirectionalLight");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.8f; // Strong brightness to clearly see the robot
            light.color = new Color(1f, 0.98f, 0.95f); // Slightly warm white
            
            // Angle the light nicely so it illuminates the table and robot from above/side
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f); 
            
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.5f; // Soft shadows so we can still see inside the shadows

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                // Mark scene as modified so the user can save the new light permanently
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            }
#endif
        }

        // 3. Object Randomization: Change the Cube color to Yellow!
        string[] targetNames = { "Cube (1)", "Cube" };
        foreach (string tName in targetNames)
        {
            GameObject targetObj = GameObject.Find(tName);
            if (targetObj != null)
            {
                Renderer r = targetObj.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    // Create a new material so we don't affect other objects, and it updates instantly in Editor
                    Material yellowMat = new Material(r.sharedMaterial);
                    yellowMat.color = Color.yellow;
                    if (yellowMat.HasProperty("_BaseColor")) 
                        yellowMat.SetColor("_BaseColor", Color.yellow);
                    
                    r.sharedMaterial = yellowMat;
                    Debug.Log($"[DomainRandomizer] Changed color of '{tName}' to Yellow!");
                }
            }
        }

        Debug.Log("[DomainRandomizer] Lighting and Colors enhanced automatically for better dataset visibility!");
    }
}
