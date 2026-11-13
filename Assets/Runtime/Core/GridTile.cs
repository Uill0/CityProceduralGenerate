    using UnityEngine;

    public enum TileType { Empty, Road, Building, Resource, Mountain }

    public enum UrbanType  { None, Road, Residential }
    
    // ajustar os dois tipos para evitar duplicação de tipos
   // public enum TileType { Grass, Resource, Mountain }


    [System.Serializable]
    public class GridTile
    {   
        // determina o tipo do tile
        public TileType type = TileType.Empty;
        public UrbanType urbanType  = UrbanType.None;

        // posição do tile no grid
        public int x;
        public int z;

        // posição no mundo (centro do tile)
        public Vector3 worldPosition;

        // --- CONSTRUÇÃO ---

        // tile está ocupado por alguma construção
        public bool isOccupied;

        // building que ocupa o tile
        public GameObject building;

        // istancia dos building (para destruição)
        public GameObject buildingInstance;

        // permite construir neste tile
        public bool buildable = true;

        // informação do scritable de cada construção do jogador (extrator, garagem...)
        public BuildingData buildingData;

        // --- RECURSOS ---

        // existe recurso neste tile
        public bool hasResource = false;

        // quantidade máxima de recurso
        public int maxResourceAmount;

        // quantidade restante do recurso
        public int currentResourceAmount;

        public ResourceDefinition resourceType;

        // cidade dona do tile
        public Settlement ownerSettlement;

        // se existe estrutura de mineração
        public bool hasMiningStructure;
    
        public int localX;
        public int localZ;

        // --- UTILIDADE FUTURA ---

        // estrada
        public bool hasRoad = false;

        // bloqueio de movimentação
        public bool blocked;

        // evita recalcular tiles que já foram upados
        public bool isUpgraded = false;

        public GridTile(int x, int z, Vector3 worldPos)
        {   
            this.x = x;
            this.z = z;
            worldPosition = worldPos;
            this.isOccupied = false;
            this.buildable = true;
        }
    }