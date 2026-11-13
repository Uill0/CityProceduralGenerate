using UnityEngine;
using System.Collections.Generic;

public class SettlementManager : MonoBehaviour
{
    public static SettlementManager Instance;

    [Tooltip("Tiles processados por frame no total entre todas as cidades")]
    public int maxTilesPerFrame = 3;

    private List<SettlementController> controllers = new List<SettlementController>();

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void Register(SettlementController c)
    {
        if (!controllers.Contains(c)) controllers.Add(c);
    }

    public void Unregister(SettlementController c) => controllers.Remove(c);

    void Update()
    {
        int budget = maxTilesPerFrame;

        for (int i = 0; i < controllers.Count && budget > 0; i++)
        {
            SettlementController c = controllers[i];
            if (!c.phase2Ready || !c.enabled) continue;

            c.timer += Time.deltaTime;
            if (c.timer < c.growthInterval) continue;
            c.timer = 0f;

            if (!c.ShouldGrowNow()) continue;

            c.GrowOneTile();
            budget--;
        }
    }
}