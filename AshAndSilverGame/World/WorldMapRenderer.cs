using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RelixEngine.World;

namespace AshAndSilver.World
{
  public sealed class WorldMapRenderer
  {
    private readonly Texture2D _tilesetTexture;
    private readonly int _tilesetColumns;

    public WorldMapRenderer(Texture2D tilesetTexture, int tilesetColumns)
    {
      _tilesetTexture = tilesetTexture;
      _tilesetColumns = tilesetColumns > 0 ? tilesetColumns : 1;
    }

    public void Draw(SpriteBatch spriteBatch, WorldMap map, float renderScale = 1f, Vector2? cameraOffset = null)
    {
      if (map == null || _tilesetTexture == null || spriteBatch == null)
      {
        return;
      }

      Vector2 offset = cameraOffset ?? Vector2.Zero;
      int tileSize = map.TileSize;
      int scaledTileSize = (int)(tileSize * renderScale);

      // Haritadaki katmanları sırayla (örneğin önce Ground, sonra Wall) çiziyoruz
      foreach (TileLayerData layer in map.Layers)
      {
        for (int row = 0; row < layer.Height; row++)
        {
          for (int col = 0; col < layer.Width; col++)
          {
            int tileId = layer.GetTileId(col, row);

            // -1 boş kare anlamına gelir, çizmeye gerek yok
            if (tileId < 0)
            {
              continue;
            }

            // 1. Kaynak dikdörtgen: tileset görselindeki 16x16 parçayı bul
            int srcCol = tileId % _tilesetColumns;
            int srcRow = tileId / _tilesetColumns;

            var sourceRect = new Rectangle(
                srcCol * tileSize,
                srcRow * tileSize,
                tileSize,
                tileSize);

            // 2. Hedef dikdörtgen: dünya koordinatını ölçekleyip ekrandaki yerine oturt
            int destX = (int)(col * tileSize * renderScale - offset.X);
            int destY = (int)(row * tileSize * renderScale - offset.Y);

            var destinationRect = new Rectangle(
                destX,
                destY,
                scaledTileSize,
                scaledTileSize);

            spriteBatch.Draw(_tilesetTexture, destinationRect, sourceRect, Color.White);
          }
        }
      }
    }
  }
}