using System;
using System.Collections.Generic;

namespace RelixEngine.World
{
  public sealed class ResolvedTileDef
  {
    public string TexturePath { get; }
    public int SrcX { get; }
    public int SrcY { get; }
    public int Width { get; }
    public int Height { get; }

    public ResolvedTileDef(
      string texturePath,
      int srcX,
      int srcY,
      int width,
      int height)
    {
      TexturePath = texturePath;
      SrcX = srcX;
      SrcY = srcY;
      Width = width;
      Height = height;
    }
  }

  public sealed class TileLayerData
  {
    public string Name { get; }
    public int Width { get; }
    public int Height { get; }
    public int[] TileIndices { get; }
    public bool DepthSort { get; }

    public TileLayerData(string name, int width, int height, int[] tileIndices, bool depthSort = false)
    {
      Name = name;
      Width = width;
      Height = height;
      TileIndices = tileIndices;
      DepthSort = depthSort;
    }

    public int GetTileIndex(int col, int row)
    {
      if (col < 0 || col >= Width || row < 0 || row >= Height)
      {
        return -1;
      }

      return (row * Width) + col;
    }

    public int GetTileId(int col, int row)
    {
      int index = GetTileIndex(col, row);
      if (index < 0 || TileIndices == null || index >= TileIndices.Length)
      {
        return -1;
      }

      return TileIndices[index];
    }
  }

  public sealed class WorldMap
  {
    public string Id { get; }
    public int WidthInTiles { get; }
    public int HeightInTiles { get; }
    public int TileSize { get; }
    public IReadOnlyList<TileLayerData> Layers { get; }
    public IReadOnlyList<WorldRect> Colliders { get; }
    public IReadOnlyDictionary<int, ResolvedTileDef> ResolvedTiles { get; }
    public IReadOnlyList<MapPortal> Portals { get; }
    public IReadOnlyList<MapNpcSpawn> NpcSpawns { get; }

    public WorldMap(
      string id,
      int widthInTiles,
      int heightInTiles,
      int tileSize,
      IReadOnlyList<TileLayerData> layers,
      IReadOnlyList<WorldRect> colliders,
      IReadOnlyDictionary<int, ResolvedTileDef>? resolvedTiles = null,
      IReadOnlyList<MapPortal>? portals = null,
      IReadOnlyList<MapNpcSpawn>? npcSpawns = null)
    {
      Id = id;
      WidthInTiles = widthInTiles;
      HeightInTiles = heightInTiles;
      TileSize = tileSize;
      Layers = layers;
      Colliders = colliders;
      ResolvedTiles = resolvedTiles ?? new Dictionary<int, ResolvedTileDef>();
      Portals = portals ?? Array.Empty<MapPortal>();
      NpcSpawns = npcSpawns ?? Array.Empty<MapNpcSpawn>();
    }
  }
}