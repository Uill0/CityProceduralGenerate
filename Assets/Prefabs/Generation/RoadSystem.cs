using UnityEngine;
using System.Collections.Generic;

public class RoadSystem : MonoBehaviour
{
    public static RoadSystem Instance { get; private set; }
    public static System.Action OnRoadMapChanged;

    public List<RoadNode> AllNodes { get; private set; } = new List<RoadNode>();

    private Dictionary<Vector3Int, List<RoadNode>> nodeGrid = new Dictionary<Vector3Int, List<RoadNode>>();
    private float tileSize = 1f;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        var gm = FindFirstObjectByType<GridManager>();
        if (gm != null) tileSize = gm.tileSize;
    }

    Vector3Int ToKey(Vector3 pos) => new Vector3Int(
        Mathf.RoundToInt(pos.x / tileSize),     
        Mathf.RoundToInt(pos.y / tileSize),
        Mathf.RoundToInt(pos.z / tileSize)
    );
 
    public void AddNode(RoadNode node)
    {
        if (node == null || AllNodes.Contains(node)) return;
        AllNodes.Add(node);

        var key = ToKey(node.transform.position);

        if (!nodeGrid.ContainsKey(key))
            nodeGrid[key] = new List<RoadNode>();
        nodeGrid[key].Add(node);
    }

    public void RegisterRoad(Road road)
    {
        if (road == null) return;
        foreach (var node in road.nodes)
            if (node != null)
                AddNode(node);
    }   

    public void RemoveNode(RoadNode node)
    {
        if (node == null) return;

        AllNodes.Remove(node);

        var key = ToKey(node.transform.position);
        if (nodeGrid.ContainsKey(key))
        {
            nodeGrid[key].Remove(node);
            if (nodeGrid[key].Count == 0)
                nodeGrid.Remove(key);
        }

        foreach (var other in AllNodes)
            other?.neighbors.Remove(node);

        node.neighbors.Clear();
    }

    private List<RoadNode> GetAdjacentNodes(RoadNode node)
    {
        var result = new List<RoadNode>();
        var key = ToKey(node.transform.position);

        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        {
            var neighborKey = key + new Vector3Int(x, 0, z);
            if (nodeGrid.TryGetValue(neighborKey, out var nodes))
                result.AddRange(nodes);
        }
        return result;
    }

    // public void ConnectNewRoad(Road newRoad)
    // {
    //     if (newRoad == null) return;

    //    // RegisterRoad(newRoad);

    //     foreach (var node in newRoad.nodes) 
    //     {
    //         foreach (var neighbor in GetAdjacentNodes(node))
    //         {
    //             if (neighbor.parentRoad == newRoad) continue;
    //             if (neighbor.role == RoadNode.Role.Exit)
    //                 TryConnectNode(neighbor);
    //         }
    //     }
    // }

    public void ConnectNewRoad(Road newRoad)
    {
        if (newRoad == null) return;

        foreach (var node in newRoad.nodes)
        {
            if (node == null) continue;
            if (node.role == RoadNode.Role.Both || node.role == RoadNode.Role.None)
                continue; // nós de prédio e waypoints internos não participam da malha entre tiles

            foreach (var neighbor in GetAdjacentNodes(node))
            {
                if (neighbor == null || neighbor.parentRoad == newRoad)
                    continue;
                if (neighbor.role == RoadNode.Role.Both || neighbor.role == RoadNode.Role.None)
                    continue; // idem para o vizinho

                if (node.role == RoadNode.Role.Exit)
                    TryConnectNode(node);

                if (neighbor.role == RoadNode.Role.Exit)
                    TryConnectNode(neighbor);
            }
        }
    }

    private void TryConnectNode(RoadNode node)
    {
        if (node.role != RoadNode.Role.Exit) return;

        var best = FindBestConnection(node);
        if (best != null)
            node.ConnectTo(best);
    }

    private RoadNode FindBestConnection(RoadNode exit)
    {
        float bestScore = float.MaxValue;
        RoadNode best = null;

        var candidates = GetAdjacentNodes(exit);

        foreach (var candidate in GetAdjacentNodes(exit))
        {
            if (candidate.role != RoadNode.Role.Entry) continue;
            if (candidate.parentRoad == exit.parentRoad) continue;

            float dist = Vector3.Distance(exit.transform.position, candidate.transform.position);
            if (dist > 0.5f) continue;

            Vector3 dir = (candidate.transform.position - exit.transform.position).normalized;
            float alignment = Vector3.Dot(exit.transform.forward, dir);

            float score = dist * 0.6f - alignment * 2f;

            if (score < bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    public void ConnectAllNodes()
    {
        var nodes = AllNodes.ToArray();

        foreach (var node in nodes)
            if (node != null)
                node.neighbors.Clear();

        foreach (var node in nodes)
        {
            foreach (var other in nodes)
            {
                if (node == other) continue;
                if (node.parentRoad == other.parentRoad) continue;

                float dist = Vector3.Distance(node.transform.position, other.transform.position);
                if (dist > 0.8f || dist < 0.5f) continue;

                if (node.role == RoadNode.Role.Exit && other.role == RoadNode.Role.Entry)
                {
                    Vector3 dir = (other.transform.position - node.transform.position).normalized;
                    if (Vector3.Dot(node.transform.forward, dir) > 0.3f)
                        node.ConnectTo(other);
                }
            }
        }
    }

    private bool AreNodesAdjacent(RoadNode a, RoadNode b)
    {
        if (a == null || b == null) return false;

        float dx = Mathf.Abs(a.transform.position.x - b.transform.position.x);
        float dz = Mathf.Abs(a.transform.position.z - b.transform.position.z);

        return (dx < tileSize * 0.25f && dz < tileSize * 1.0f) ||
               (dz < tileSize * 0.25f && dx < tileSize * 1.0f);
    }

    public bool CanConnectAt(Vector3 position, float maxDistance = 1.2f, RoadNode.Role preferredRole = RoadNode.Role.Entry)
    {
        if (AllNodes == null || AllNodes.Count == 0)
            return false;

        foreach (var node in AllNodes)
        {
            if (node == null) continue;

            float dist = Vector3.Distance(position, node.transform.position);
            if (dist > maxDistance) continue;

            // Aceita o role preferido ou Both
            if (node.role == preferredRole || node.role == RoadNode.Role.None)
                return true;
        }

        return false;
    }

    public void ConnectNodeToNearby(RoadNode node)
    {
        if (node == null) return;

        foreach (var other in AllNodes)
        {
            if (other == null || other == node || other.parentRoad == node.parentRoad) continue;

            float dist = Vector3.Distance(node.transform.position, other.transform.position);
            if (dist > 0.7f) continue;

            if (node.role == RoadNode.Role.Exit && other.role == RoadNode.Role.Entry)
                node.ConnectTo(other);
            else if (node.role == RoadNode.Role.Entry && other.role == RoadNode.Role.Exit)
                other.ConnectTo(node);
            else if (node.role == RoadNode.Role.Both && other.role != RoadNode.Role.Both)
            {
                // Both (prédio) só conecta com nó de ESTRADA (Exit/Entry/None-waypoint), nunca com outro Both
                node.ConnectTo(other);
                other.ConnectTo(node);
            }
            else if (other.role == RoadNode.Role.Both && node.role != RoadNode.Role.Both)
            {
                node.ConnectTo(other);
                other.ConnectTo(node);
            }
            // Both == Both: propositalmente NÃO conecta — dois prédios nunca se ligam direto
        }
    }

    // NOVO: registra e já conecta em um passo — é isso que o prédio vai chamar
    public void RegisterAndConnectNode(RoadNode node)
    {
        AddNode(node);
        ConnectNodeToNearby(node);
    }

    public void NotifyRoadMapChanged()
    {
        OnRoadMapChanged?.Invoke();
    }
}