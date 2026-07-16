using UnityEngine;

[ExecuteAlways]
public class HitboxFollower : MonoBehaviour
{
    public Transform target;

    void Start()
    {
        // Place hitbox in the "Water" layer (Layer 4)
        gameObject.layer = 4;

        // Hide Layer 4 from the AI's cameras so it doesn't mess up the computer vision
        HideFromCamera("Digital Camera 1 (1)");
        HideFromCamera("top_view_camera");
    }

    void HideFromCamera(string camName)
    {
        GameObject camObj = GameObject.Find(camName);
        if (camObj != null)
        {
            Camera cam = camObj.GetComponent<Camera>();
            if (cam != null)
            {
                cam.cullingMask &= ~(1 << 4); // Remove layer 4 from culling mask
            }
        }
    }

    void Update()
    {
        if (target != null)
        {
            transform.position = target.position;
        }
    }
}
