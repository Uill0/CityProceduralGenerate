using UnityEngine;
using TMPro;

// ─────────────────────────────────────────────────────────────────────────────
// Settlement
// Representa uma cidade no mundo. Contém apenas população e visual por enquanto.
// ─────────────────────────────────────────────────────────────────────────────
public class Settlement : MonoBehaviour
{
    [Header("Info")]
    public string settlementName = "Vila";
    public int    population     = 10;

    [Header("Visual (opcional)")]
    public TextMeshProUGUI nameLabel; // arraste um TextMeshPro acima da cidade, se quiser

    [Header("Componentes de Controle")]
    public SettlementGrowthEngine growthEngine;
    public CityGenerate spawner;

    void Start()
    {
        // if (nameLabel != null)
        //     nameLabel.text = settlementName;
    }

    // Chamado pelo SettlementGrowthEngine a cada tile conquistado
    public void AddPopulation(int amount)
    {
        // population += amount;

        // if (nameLabel != null)
        //     nameLabel.text = $"{settlementName}\n{population} hab";
    }

    public int GetPopulation()
    {
        return this.population;
    }

}