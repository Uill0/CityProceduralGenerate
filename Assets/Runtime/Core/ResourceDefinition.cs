using UnityEngine;

[CreateAssetMenu(menuName = "RTS/Resource 3D")]
public class ResourceDefinition : ScriptableObject
{
    public string resourceName;

    public GameObject nodePrefab;

    public int nodesPerField = 1;

    public int nodeSize = 1;

    public float regionScale = 0.01f;
    public float depositScale = 0.09f;

    public float regionThreshold = 0.3f;
    public float depositThreshold = 0.3f;
    
    public int maxAmount = 500;
}