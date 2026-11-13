using UnityEngine;
using System.Collections.Generic;

public class BiomeGrid
{
    public readonly int Width;
    public readonly int Depth;
    public readonly int RegionCount;   // quantidade de regiões (controla o tamanho)
    public readonly int BiomeTypeCount; // quantidade de cores (fixo)

    private readonly int[,] biomeTypeId; // o que o shader usa pra pintar (0..BiomeTypeCount-1)

    public BiomeGrid(int width, int depth, int regionCount, int biomeTypeCount, int seed = 0)
    {
        Width = width;
        Depth = depth;
        RegionCount = Mathf.Max(1, regionCount);
        BiomeTypeCount = Mathf.Max(1, biomeTypeCount);
        biomeTypeId = new int[width, depth];
        GenerateRegions(seed);
    }

    private void GenerateRegions(int seed)
    {
        var rng = new System.Random(seed);

        // regionId: usado só internamente pro BFS (define os "territórios")
        int[,] regionId = new int[Width, Depth];
        for (int x = 0; x < Width; x++)
            for (int z = 0; z < Depth; z++)
                regionId[x, z] = -1;

        // Sorteia N sementes de região e já associa cada região a um tipo de bioma
        var regionToType = new int[RegionCount];
        var queue = new Queue<(int x, int z, int regionId)>();

        for (int i = 0; i < RegionCount; i++)
        {
            int sx = rng.Next(Width);
            int sz = rng.Next(Depth);

            // evita desperdiçar seed em cima de outra já usada
            if (regionId[sx, sz] != -1) { i--; continue; }

            regionId[sx, sz] = i;
            regionToType[i] = rng.Next(BiomeTypeCount); // tipo aleatório entre os fixos
            queue.Enqueue((sx, sz, i));
        }

        int[] dx = { 1, -1, 0, 0 };
        int[] dz = { 0, 0, 1, -1 };

        while (queue.Count > 0)
        {
            var (x, z, id) = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                int nx = x + dx[d];
                int nz = z + dz[d];
                if (nx < 0 || nz < 0 || nx >= Width || nz >= Depth) continue;
                if (regionId[nx, nz] != -1) continue;

                regionId[nx, nz] = id;
                queue.Enqueue((nx, nz, id));
            }
        }

        // Converte regionId -> tipo de bioma (cor final que o shader usa)
        for (int x = 0; x < Width; x++)
            for (int z = 0; z < Depth; z++)
                biomeTypeId[x, z] = regionToType[regionId[x, z]];
    }

    public int GetBiome(int worldTileX, int worldTileZ)
    {
        worldTileX = Mathf.Clamp(worldTileX, 0, Width - 1);
        worldTileZ = Mathf.Clamp(worldTileZ, 0, Depth - 1);
        return biomeTypeId[worldTileX, worldTileZ];
    }
}