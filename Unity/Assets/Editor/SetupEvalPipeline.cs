using UnityEngine;
using UnityEditor;

public class SetupEvalPipeline
{
    [MenuItem("Tools/Setup Evaluation Pipeline")]
    public static void Setup()
    {
        GameObject evalObj = GameObject.Find("EvalManager");
        if (evalObj == null) evalObj = new GameObject("EvalManager");
        
        EvaluationManager eval = evalObj.GetComponent<EvaluationManager>();
        if (eval == null) eval = evalObj.AddComponent<EvaluationManager>();

        GameObject cube = GameObject.Find("Cube (1)");
        if (cube == null) cube = GameObject.Find("Cube");
        GameObject bucket = GameObject.Find("Wooden_Bucket");

        if (cube != null) eval.cube = cube.transform;
        if (bucket != null) eval.bucket = bucket.transform;

        if (bucket != null)
        {
            BoxCollider trigger = bucket.GetComponent<BoxCollider>();
            if (trigger == null) trigger = bucket.AddComponent<BoxCollider>();
            
            trigger.isTrigger = true;
            trigger.center = new Vector3(0, 0.5f, 0);
            trigger.size = new Vector3(0.5f, 0.5f, 0.5f);

            BucketTrigger bt = bucket.GetComponent<BucketTrigger>();
            if (bt == null) bt = bucket.AddComponent<BucketTrigger>();
            bt.manager = eval;
        }

        Debug.Log("<color=green>Evaluation Pipeline Setup Complete for Interactive Mode!</color>");
    }
}
