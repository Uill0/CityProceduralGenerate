using UnityEngine;

public enum BuildingType { Extrator, Factory, Garage, Market, Road }

[CreateAssetMenu(fileName = "BuildingData", menuName = "Buildings/BuildingData")]
public class BuildingData : ScriptableObject
{
    [Header("Identificação")]
    public string displayName = "Construção";
    public BuildingType buildingType;
    public Sprite icon;                  // ícone para o botão na UI
    public string category;

    [Header("Prefab")]
    public GameObject prefab;

    [Header("Grade")]
    public int widthInTiles = 1;
    public int depthInTiles = 1;
}