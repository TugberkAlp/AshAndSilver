using RelixEngine;
using RelixEngine.World;

namespace AshAndSilver.World
{
  public sealed class WorldMapRenderer
  {
    private readonly string? _fallbackTilesetTexturePath;
    private readonly int _fallbackTilesetColumns;

    public WorldMapRenderer(string? tilesetTexturePath = null, int tilesetColumns = 8)
    {
      _fallbackTilesetTexturePath = tilesetTexturePath;
      _fallbackTilesetColumns = tilesetColumns > 0 ? tilesetColumns : 1;
    }

    public void DrawGroundLayers(
      IGameWindow window,
      WorldMap map,
      float renderScale = 1f,
      int cameraX = 0,
      int cameraY = 0)
    {
      DrawInternal(window, map, renderScale, cameraX, cameraY, skipDepthSortedLayers: true);
    }

    public void Draw(
      IGameWindow window,
      WorldMap map,
      float renderScale = 1f,
      int cameraX = 0,
      int cameraY = 0)
    {
      DrawInternal(window, map, renderScale, cameraX, cameraY, skipDepthSortedLayers: false);
    }

    private void DrawInternal(
      IGameWindow window,
      WorldMap map,
      float renderScale,
      int cameraX,
      int cameraY,
      bool skipDepthSortedLayers)
    {
      if (window == null || map == null)
      {
        return;
      }

      int tileSize = map.TileSize;
      int scaledTileSize = (int)(tileSize * renderScale);

      foreach (TileLayerData layer in map.Layers)
      {
        if (skipDepthSortedLayers && layer.DepthSort)
        {
          continue;
        }

        for (int row = 0; row < layer.Height; row++)
        {
          for (int col = 0; col < layer.Width; col++)
          {
            int gid = layer.GetTileId(col, row);
            if (gid <= 0)
            {
              continue;
            }

            if (map.ResolvedTiles.TryGetValue(gid, out ResolvedTileDef? tileDef))
            {
              int scaledW = (int)(tileDef.Width * renderScale);
              int scaledH = (int)(tileDef.Height * renderScale);

              int dstX = (int)(col * tileSize * renderScale) - cameraX;
              int dstY = (int)(((row + 1) * tileSize) * renderScale) - scaledH - cameraY;

              window.QueueSprite(
                tileDef.TexturePath,
                tileDef.SrcX,
                tileDef.SrcY,
                tileDef.Width,
                tileDef.Height,
                dstX,
                dstY,
                scaledW,
                scaledH,
                EngineColor.White);
            }
            else if (!string.IsNullOrWhiteSpace(_fallbackTilesetTexturePath))
            {
              int localIndex = gid - 1;
              int srcCol = localIndex % _fallbackTilesetColumns;
              int srcRow = localIndex / _fallbackTilesetColumns;

              int srcX = srcCol * tileSize;
              int srcY = srcRow * tileSize;

              int dstX = (int)(col * tileSize * renderScale) - cameraX;
              int dstY = (int)(row * tileSize * renderScale) - cameraY;

              window.QueueSprite(
                _fallbackTilesetTexturePath,
                srcX,
                srcY,
                tileSize,
                tileSize,
                dstX,
                dstY,
                scaledTileSize,
                scaledTileSize,
                EngineColor.White);
            }
          }
        }
      }
    }
  }
}