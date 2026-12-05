using RelixEngine;
using RelixEngine.World;

namespace AshAndSilver.World
{
  public sealed class WorldMapRenderer
  {
    private readonly string _tilesetTexturePath;
    private readonly int _tilesetColumns;

    public WorldMapRenderer(string tilesetTexturePath, int tilesetColumns)
    {
      _tilesetTexturePath = tilesetTexturePath;
      _tilesetColumns = tilesetColumns > 0 ? tilesetColumns : 1;
    }

    public void Draw(
      IGameWindow window,
      WorldMap map,
      float renderScale = 1f,
      int cameraX = 0,
      int cameraY = 0)
    {
      if (window == null || map == null || string.IsNullOrWhiteSpace(_tilesetTexturePath))
      {
        return;
      }

      int tileSize = map.TileSize;
      int scaledTileSize = (int)(tileSize * renderScale);

      foreach (TileLayerData layer in map.Layers)
      {
        for (int row = 0; row < layer.Height; row++)
        {
          for (int col = 0; col < layer.Width; col++)
          {
            int tileId = layer.GetTileId(col, row);
            if (tileId < 0)
            {
              continue;
            }

            int srcCol = tileId % _tilesetColumns;
            int srcRow = tileId / _tilesetColumns;

            int srcX = srcCol * tileSize;
            int srcY = srcRow * tileSize;

            int dstX = (int)(col * tileSize * renderScale) - cameraX;
            int dstY = (int)(row * tileSize * renderScale) - cameraY;

            window.QueueSprite(
              _tilesetTexturePath,
              srcX,
              srcY,
              tileSize,
              tileSize,
              dstX,
              dstY,
              scaledTileSize,
              scaledTileSize);
          }
        }
      }
    }
  }
}