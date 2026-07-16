using UnityEngine;
using System.Collections;
using System;

public class UnityCameraPublisher : MonoBehaviour
{
    [Header("Camera Settings")]
    public Camera targetCamera;
    public int width = 640;
    public int height = 480;
    public int fps = 30;
    [Range(10, 100)]
    public int jpegQuality = 75;

    [Header("ROS Settings")]
    public string topicName = "/camera/top/image_raw";

    private RenderTexture renderTexture;
    private Texture2D texture2D;
    private WaitForSeconds waitTime;

    void Start()
    {
        if (targetCamera == null)
        {
            targetCamera = GetComponent<Camera>();
        }

        // URP Fix: Use the texture assigned in the editor if it exists
        if (targetCamera.targetTexture != null)
        {
            renderTexture = targetCamera.targetTexture;
            width = renderTexture.width;
            height = renderTexture.height;
        }
        else
        {
            renderTexture = new RenderTexture(width, height, 24);
            targetCamera.targetTexture = renderTexture;
        }

        texture2D = new Texture2D(width, height, TextureFormat.RGB24, false);
        waitTime = new WaitForSeconds(1f / fps);

        StartCoroutine(CaptureAndPublish());
    }

    IEnumerator CaptureAndPublish()
    {
        while (true)
        {
            if (RosConnector.Instance != null && RosConnector.Instance.IsConnected)
            {
                // Read pixels directly from the permanent renderTexture
                RenderTexture.active = renderTexture;
                texture2D.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture2D.Apply();
                RenderTexture.active = null;

                // Encode to JPG
                byte[] bytes = texture2D.EncodeToJPG(jpegQuality);
                string base64String = Convert.ToBase64String(bytes);

                // Publish via RosConnector
                string msgJson = "{\"data\":\"" + base64String + "\"}";
                RosConnector.Instance.Publish(topicName, "sensor_msgs/CompressedImage", msgJson);
            }

            yield return waitTime;
        }
    }

    void OnDestroy()
    {
        if (renderTexture != null) renderTexture.Release();
        if (texture2D != null) Destroy(texture2D);
    }
}
