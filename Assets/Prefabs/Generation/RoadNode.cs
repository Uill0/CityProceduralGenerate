using UnityEngine;
using System.Collections.Generic;

public class RoadNode : MonoBehaviour
{
    public enum Role { Entry, Exit, Both, None }

    public List<RoadNode> neighbors = new List<RoadNode>();

    public Role role { get; private set; } = Role.None;

    [HideInInspector] public Road parentRoad;
    
    public void SetRole(Role newRole) => role = newRole;

    void Awake()
    {
        parentRoad = GetComponentInParent<Road>();

        string n = gameObject.name.ToLower();
        role = n.Contains("exit") ? Role.Exit : n.Contains("entry") ? Role.Entry : n.Contains("both") ? Role.Both : Role.None;
    }

    public void CleanNeighbors()
    {
        neighbors.RemoveAll(n => n == null);
    }

    public void ConnectTo(RoadNode next)
    {   
        CleanNeighbors();
        
        if (next != null && !neighbors.Contains(next))
            neighbors.Add(next);
    }

    public void DisconnectFrom(RoadNode other)
    {
        neighbors.Remove(other);
        if (other != null) other.neighbors.Remove(this);
    }

    public float CostTo(RoadNode other)
    {
        if (other == null) return float.MaxValue;
        return Vector3.Distance(transform.position, other.transform.position);
    }

    void OnDrawGizmos()
    {
        string n = gameObject.name.ToLower();
        Role currentRole = n.Contains("exit") ? Role.Exit : n.Contains("entry") ? Role.Entry : n.Contains("both") ? Role.Both : Role.None;

        Gizmos.color = currentRole == Role.Exit ? Color.red : currentRole == Role.Entry ? Color.cyan : currentRole == Role.Both ? Color.yellow : Color.white;
        Gizmos.DrawSphere(transform.position, 0.08f);

        foreach (var nxt in neighbors)
        {
            if (nxt == null) continue;
            Gizmos.color = Color.green;
            Vector3 dir = nxt.transform.position - transform.position;

            Gizmos.DrawRay(transform.position, dir);

            Vector3 tip   = transform.position + dir * 0.4f;
            Vector3 right = Vector3.Cross(dir.normalized, Vector3.up) * 0.15f;
            Gizmos.DrawLine(tip, tip - dir.normalized * 0.2f + right);
            Gizmos.DrawLine(tip, tip - dir.normalized * 0.2f - right);
        }
    }
}