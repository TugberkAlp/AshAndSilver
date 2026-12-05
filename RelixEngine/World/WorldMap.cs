using System.Collections.Generic;

namespace RelixEngine.World
{
    public sealed class TileLayerData
    {
        public string Name { get; }
        public int Width { get; }
        public int Height { get; }
        public int[] TileIndices { get; }

        public TileLayerData(string name, int width, int height, int[] tileIndices)
        {
            Name = name;
            Width = width;
            Height = height;
            TileIndices = tileIndices;
        }

        public int GetTileIndex(int col, int row)
        {
            if (col < 0 || col >= Width || row < 0 || row >= Height)
            {
                return -1;
            }
            return row * Width + col;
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

        public WorldMap(
            string id,
            int widthInTiles,
            int heightInTiles,
            int tileSize,
            IReadOnlyList<TileLayerData> layers,
            IReadOnlyList<WorldRect> colliders)
        {
            Id = id;
            WidthInTiles = widthInTiles;
            HeightInTiles = heightInTiles;
            TileSize = tileSize;
            Layers = layers;
            Colliders = colliders;
        }
    }
}