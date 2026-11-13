using UnityEngine;
using System.Linq;
using UnityEngine.UI;
using System.Collections.Generic;

public class MapManager : MonoBehaviour
{
    [Header("Chão")]
    public Material groundMaterial;

    [Header("Configurações do Mapa")]
    public int chunkWidth = 20;
    public int chunkDepth = 20;
    public int gridWidth = 4;
    public int gridDepth = 4;

    [Header("Recursos")]
    public ResourceDefinition[] resourceTypes;

    [Header("Biomas")]
    public int regionCount = 40; 
    public int biomeTypeCount = 3; 
    public int biomeSeed = 0;

    [Header("Visibilidade")]
    public float viewDistance = 60f;
    public Transform cameraTransform;

    [Header("Grid")]
    public GridManager gridManager;

    // public TileColorPainter tileColorPainter;

    private List<GameObject> allChunks = new List<GameObject>();
    private BiomeGrid biomeGrid;

    void Awake()
    {
        int worldWidth = chunkWidth * gridWidth;
        int worldDepth = chunkDepth * gridDepth;

        gridManager?.Initialize(worldWidth, worldDepth);
    }

    void Start()
    {
        int worldTilesX = chunkWidth * gridWidth;
        int worldTilesZ = chunkDepth * gridDepth;
        biomeGrid = new BiomeGrid(worldTilesX, worldTilesZ, regionCount, biomeTypeCount, biomeSeed);

        for (int x = 0; x < gridWidth; x++)
        {
            for (int z = 0; z < gridDepth; z++)
            {
                CreateChunk(x, z);
            }
        }

        UpdateChunkVisibility();
    }

    void Update()
    {
        if (Time.frameCount % 15 == 0)
            UpdateChunkVisibility();
    }

    private void CreateChunk(int x, int z)
    {
        GameObject chunk = new GameObject($"Chunk_{x}_{z}");
        chunk.transform.position = new Vector3(x * chunkWidth, 0, z * chunkDepth);
        chunk.transform.parent = transform;

        Color[] tileColors;
        Mesh chunkMesh = CreateFlatTileMesh(x, z, chunkWidth, chunkDepth, 1f, biomeGrid, out tileColors);

        chunk.AddComponent<SectorMapGenerator>().Init(chunkMesh, groundMaterial);

        MeshFilter filter = chunk.GetComponent<MeshFilter>();
      
        chunk.AddComponent<ResourceChunk>().Initialize(x, z, chunkWidth, chunkDepth, resourceTypes, gridManager);

        allChunks.Add(chunk);
    }

    private void UpdateChunkVisibility()
    {
        Vector3 focusPoint = GetCameraFocusPoint();
        float viewDistSq = viewDistance * viewDistance;

        foreach (GameObject chunk in allChunks)
        {
            Vector3 chunkCenter = chunk.transform.position + new Vector3(chunkWidth * 0.5f, 0, chunkDepth * 0.5f);
            chunkCenter.y = 0;

            bool withinRange = (chunkCenter - focusPoint).sqrMagnitude <= viewDistSq;

            if (chunk.activeSelf != withinRange)
                chunk.SetActive(withinRange);
        }
    }

    private Vector3 GetCameraFocusPoint()
    {
        Ray ray = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

        if (groundPlane.Raycast(ray, out float dist))
            return new Vector3(ray.GetPoint(dist).x, 0, ray.GetPoint(dist).z);

        return new Vector3(cameraTransform.position.x, 0, cameraTransform.position.z);
    }

    private Mesh CreateFlatTileMesh(int chunkX, int chunkZ, int w, int d, float scale, BiomeGrid biomes, out Color[] outColors)
    {
        Mesh mesh = new Mesh();
        int quadCount = w * d;

        if (quadCount * 4 > 65000)
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        Vector3[] vertices = new Vector3[quadCount * 4];
        Vector2[] uv = new Vector2[vertices.Length];
        Color[] colors = new Color[vertices.Length];
        int[] triangles = new int[quadCount * 6];

        int originTileX = chunkX * w;
        int originTileZ = chunkZ * d;

        int v = 0, t = 0;
        for (int z = 0; z < d; z++)
        {
            for (int x = 0; x < w; x++)
            {
                int biomeId = biomes.GetBiome(originTileX + x, originTileZ + z);

                Vector3 p0 = new Vector3(x * scale, 0, z * scale);
                Vector3 p1 = new Vector3(x * scale, 0, (z + 1) * scale);
                Vector3 p2 = new Vector3((x + 1) * scale, 0, z * scale);
                Vector3 p3 = new Vector3((x + 1) * scale, 0, (z + 1) * scale);

                vertices[v + 0] = p0;
                vertices[v + 1] = p1;
                vertices[v + 2] = p2;
                vertices[v + 3] = p3;

                uv[v + 0] = new Vector2(0, 0);
                uv[v + 1] = new Vector2(0, 1);
                uv[v + 2] = new Vector2(1, 0);
                uv[v + 3] = new Vector2(1, 1);

                // Índice do bioma guardado no canal R. Os 4 cantos do
                // mesmo quad recebem o MESMO valor -> cor sólida, sem blend.
                Color idColor = new Color(biomeId, 0f, 0f, 1f);
                colors[v + 0] = idColor;
                colors[v + 1] = idColor;
                colors[v + 2] = idColor;
                colors[v + 3] = idColor;

                triangles[t++] = v + 0;
                triangles[t++] = v + 1;
                triangles[t++] = v + 2;

                triangles[t++] = v + 2;
                triangles[t++] = v + 1;
                triangles[t++] = v + 3;

                v += 4;
            }
        }

        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        
        outColors = colors;
        return mesh;
    }
}