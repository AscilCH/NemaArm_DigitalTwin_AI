using UnityEngine;
using UnityEditor;

public class AddHitboxToCubeMenu
{
    [MenuItem("Tools/Add Hitbox To Cube")]
    public static void AddHitbox()
    {
        // Find the cube
        GameObject cube = GameObject.Find("Cube (1)");
        if (cube == null) cube = GameObject.Find("Cube");
        
        if (cube == null)
        {
            Debug.LogError("Could not find the Cube in the scene!");
            return;
        }

        // Check if hitbox already exists
        Transform existingHitbox = cube.transform.Find("CubeHitboxVisual");
        if (existingHitbox != null)
        {
            Undo.DestroyObjectImmediate(existingHitbox.gameObject);
        }

        // Create a Sphere primitive
        GameObject hitbox = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        hitbox.name = "CubeHitboxVisual";
        Undo.RegisterCreatedObjectUndo(hitbox, "Add Hitbox To Cube");

        // Remove the collider so it doesn't interfere with physics
        Collider col = hitbox.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);

        // Add the follower script instead of parenting it
        HitboxFollower follower = hitbox.AddComponent<HitboxFollower>();
        follower.target = cube.transform;
        
        // Reset local position (will be updated by Follower anyway)
        hitbox.transform.position = cube.transform.position;

        // Set global scale to 0.07 (radius 0.035m means diameter 0.07m)
        hitbox.transform.localScale = new Vector3(0.07f, 0.07f, 0.07f);

        // Create a transparent red material
        MeshRenderer mr = hitbox.GetComponent<MeshRenderer>();
        Material redMat = new Material(Shader.Find("Standard"));
        redMat.color = new Color(1f, 0f, 0f, 0.4f); // Transparent red
        redMat.SetFloat("_Mode", 3); // Transparent mode
        redMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        redMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        redMat.SetInt("_ZWrite", 0);
        redMat.DisableKeyword("_ALPHATEST_ON");
        redMat.EnableKeyword("_ALPHABLEND_ON");
        redMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        redMat.renderQueue = 3000;
        mr.sharedMaterial = redMat;
        
        Selection.activeGameObject = hitbox;
        Debug.Log("Cube Hitbox successfully created!");
    }
}
