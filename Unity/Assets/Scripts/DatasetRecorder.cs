using UnityEngine;
using System.IO;
using System.Collections.Generic;

public class DatasetRecorder : MonoBehaviour
{
    [Header("Assign both cameras here!")]
    public Camera[] camerasToRecord;
    public int resWidth = 256;
    public int resHeight = 256;
    
    private string saveFolder;
    private int frameCounter = 0;
    
    public bool isRecording = false;

    [System.Serializable]
    public class FrameData
    {
        public int frame;
        public string[] image_paths;
        public float[] joint_positions;
        public float gripper_open;
        public Vector3 cube_position;
    }

    [System.Serializable]
    public class EpisodeData
    {
        public List<FrameData> frames = new List<FrameData>();
    }

    private EpisodeData currentEpisode;
    private string episodeFile;

    void Start()
    {
        // Si aucune caméra n'est assignée manuellement, on les trouve automatiquement !
        if (camerasToRecord == null || camerasToRecord.Length == 0)
        {
            List<Camera> foundCameras = new List<Camera>();
            
            // Cherche la caméra du dessus
            GameObject topCamObj = GameObject.Find("top_view_camera");
            if (topCamObj != null) foundCameras.Add(topCamObj.GetComponent<Camera>());
            
            // Cherche la caméra de côté (Main Camera)
            GameObject sideCamObj = GameObject.Find("Main Camera");
            if (sideCamObj != null) foundCameras.Add(sideCamObj.GetComponent<Camera>());

            camerasToRecord = foundCameras.ToArray();
        }
        
        saveFolder = Path.Combine(Application.dataPath, "../Dataset");
        if (!Directory.Exists(saveFolder))
        {
            Directory.CreateDirectory(saveFolder);
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            if (isRecording) StopRecording();
            else StartRecording();
        }
    }

    void StartRecording()
    {
        if (camerasToRecord == null || camerasToRecord.Length == 0)
        {
            Debug.LogError("[DatasetRecorder] AUCUNE CAMÉRA ASSIGNÉE ! Glissez les caméras dans l'inspecteur !");
            return;
        }

        isRecording = true;
        frameCounter = 0;
        currentEpisode = new EpisodeData();
        
        string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string episodeFolder = Path.Combine(saveFolder, "episode_" + timestamp);
        Directory.CreateDirectory(episodeFolder);
        
        episodeFile = Path.Combine(episodeFolder, "data.json");
        saveFolder = episodeFolder;
        
        Debug.Log($"<color=red>[DatasetRecorder] ENREGISTREMENT DÉMARRÉ ! {camerasToRecord.Length} caméras. Dossier: {episodeFolder}</color>");
        
        // Capture 10 frames par seconde
        InvokeRepeating("CaptureFrame", 0f, 0.1f);
    }

    void StopRecording()
    {
        isRecording = false;
        CancelInvoke("CaptureFrame");
        
        string json = JsonUtility.ToJson(currentEpisode, true);
        File.WriteAllText(episodeFile, json);
        
        Debug.Log($"<color=green>[DatasetRecorder] ENREGISTREMENT TERMINÉ ! ({frameCounter} frames sauvegardées)</color>");
        saveFolder = Path.Combine(Application.dataPath, "../Dataset"); // Reset
    }

    void CaptureFrame()
    {
        FrameData data = new FrameData();
        data.frame = frameCounter;
        data.image_paths = new string[camerasToRecord.Length];
        
        // 1. Sauvegarder l'image pour CHAQUE caméra
        for (int i = 0; i < camerasToRecord.Length; i++)
        {
            Camera cam = camerasToRecord[i];
            if (cam == null) continue;

            RenderTexture rt = new RenderTexture(resWidth, resHeight, 24);
            cam.targetTexture = rt;
            Texture2D screenShot = new Texture2D(resWidth, resHeight, TextureFormat.RGB24, false);
            cam.Render();
            RenderTexture.active = rt;
            screenShot.ReadPixels(new Rect(0, 0, resWidth, resHeight), 0, 0);
            cam.targetTexture = null;
            RenderTexture.active = null; 
            Destroy(rt);
            byte[] bytes = screenShot.EncodeToPNG();
            
            string filename = $"cam_{i}_frame_{frameCounter:D4}.png";
            File.WriteAllBytes(Path.Combine(saveFolder, filename), bytes);
            
            data.image_paths[i] = filename;
        }

        // 2. Récupérer les données de la scène
        RobotStateReceiver rsr = FindObjectOfType<RobotStateReceiver>();
        if (rsr != null)
        {
            data.joint_positions = new float[4];
            data.gripper_open = JointStatePublisher.isGripping ? 0.0f : 1.0f; 
        }

        GameObject cube = GameObject.Find("Cube (1)");
        if (cube == null) cube = GameObject.Find("Cube");
        if (cube != null)
        {
            data.cube_position = cube.transform.position;
        }

        currentEpisode.frames.Add(data);
        frameCounter++;
    }
}
