using UnityEngine;
using System.Collections.Generic;

public class Road : MonoBehaviour
{
    [HideInInspector] public int gridX, gridZ;
    [HideInInspector] public List<RoadNode> nodes = new List<RoadNode>();

    void Awake()
    {
        nodes.AddRange(GetComponentsInChildren<RoadNode>());

        foreach (var node in nodes)
        {
            node.parentRoad = this;           // cache
            RoadSystem.Instance?.AddNode(node);
        }
    }

    void OnDestroy()
    {
        if (RoadSystem.Instance == null) return;

        foreach (var node in nodes)
        {
            if (node != null)
                RoadSystem.Instance.RemoveNode(node);
        }
        
        nodes.Clear();
    }
}