using System.Text.Json;

namespace RelixEngine.World
{
  public sealed class TiledJsonMapLoader
  {
    public WorldMap Load(string mapId, string jsonPath)
    {
      if (string.IsNullOrWhiteSpace(jsonPath))
      {
        throw new FileNotFoundException("Harita JSON dosyası bulunamadı.", jsonPath);
      }

      string? resolvedPath = ResolveFilePath(jsonPath);
      if (resolvedPath == null || !File.Exists(resolvedPath))
      {
        throw new FileNotFoundException("Harita JSON dosyası bulunamadı.", jsonPath);
      }

      string jsonText = File.ReadAllText(resolvedPath);
      using JsonDocument doc = JsonDocument.Parse(jsonText);
      JsonElement root = doc.RootElement;

      int widthInTiles = root.GetProperty("width").GetInt32();
      int heightInTiles = root.GetProperty("height").GetInt32();
      int tileSize = root.GetProperty("tilewidth").GetInt32();

      var collisionGids = new HashSet<int>();
      int firstGid = 1;

      // 1. Tilesets içinden collision = true olan tile'ların global ID'lerini (gid) bul
      if (root.TryGetProperty("tilesets", out JsonElement tilesetsElement) &&
          tilesetsElement.ValueKind == JsonValueKind.Array)
      {
        foreach (JsonElement tileset in tilesetsElement.EnumerateArray())
        {
          int currentFirstGid = tileset.TryGetProperty("firstgid", out JsonElement fgProp)
              ? fgProp.GetInt32()
              : 1;

          // İlk tileset'in firstgid değerini katman indeks dönüşümü için saklıyoruz
          if (firstGid == 1)
          {
            firstGid = currentFirstGid;
          }

          if (!tileset.TryGetProperty("tiles", out JsonElement tilesElement) ||
              tilesElement.ValueKind != JsonValueKind.Array)
          {
            continue;
          }

          foreach (JsonElement tile in tilesElement.EnumerateArray())
          {
            if (!tile.TryGetProperty("id", out JsonElement idProp) ||
                !tile.TryGetProperty("properties", out JsonElement propsElement) ||
                propsElement.ValueKind != JsonValueKind.Array)
            {
              continue;
            }

            int localId = idProp.GetInt32();

            foreach (JsonElement prop in propsElement.EnumerateArray())
            {
              string? propName = prop.TryGetProperty("name", out JsonElement nameProp)
                  ? nameProp.GetString()
                  : null;

              if (propName == "collision" &&
                  prop.TryGetProperty("value", out JsonElement valProp) &&
                  valProp.ValueKind == JsonValueKind.True)
              {
                int globalId = currentFirstGid + localId;
                collisionGids.Add(globalId);
              }
            }
          }
        }
      }

      var layers = new List<TileLayerData>();
      var colliders = new List<WorldRect>();

      // 2. Katmanları (Ground, Wall vb.) oku ve collision özelliği aktifse çarpışma kutuları üret
      if (root.TryGetProperty("layers", out JsonElement layersElement) &&
          layersElement.ValueKind == JsonValueKind.Array)
      {
        foreach (JsonElement layer in layersElement.EnumerateArray())
        {
          string layerType = layer.TryGetProperty("type", out JsonElement typeProp)
              ? typeProp.GetString() ?? string.Empty
              : string.Empty;

          if (layerType != "tilelayer")
          {
            continue;
          }

          string layerName = layer.TryGetProperty("name", out JsonElement nameProp)
              ? nameProp.GetString() ?? string.Empty
              : string.Empty;

          int layerWidth = layer.TryGetProperty("width", out JsonElement lwProp)
              ? lwProp.GetInt32()
              : widthInTiles;

          int layerHeight = layer.TryGetProperty("height", out JsonElement lhProp)
              ? lhProp.GetInt32()
              : heightInTiles;

          if (!layer.TryGetProperty("data", out JsonElement dataElement) ||
              dataElement.ValueKind != JsonValueKind.Array)
          {
            continue;
          }

          // Katmanın kendi properties alanında collision = true var mı kontrol et
          bool layerHasCollision = false;
          if (layer.TryGetProperty("properties", out JsonElement layerProps) &&
              layerProps.ValueKind == JsonValueKind.Array)
          {
            foreach (JsonElement prop in layerProps.EnumerateArray())
            {
              string? propName = prop.TryGetProperty("name", out JsonElement pNameProp)
                  ? pNameProp.GetString()
                  : null;

              if (propName == "collision" &&
                  prop.TryGetProperty("value", out JsonElement valProp) &&
                  valProp.ValueKind == JsonValueKind.True)
              {
                layerHasCollision = true;
                break;
              }
            }
          }

          int[] tileIndices = new int[layerWidth * layerHeight];
          int i = 0;

          foreach (JsonElement gidElement in dataElement.EnumerateArray())
          {
            int gid = gidElement.GetInt32();

            // Tiled'da 0 = boş karo; çizim için 0-tabanlı index'e (-1 = boş) çeviriyoruz
            tileIndices[i] = gid == 0 ? -1 : gid - firstGid;

            // Katmanda collision = true varsa veya tile bazında collisionGids içindeyse kutu üret
            if (gid != 0 && (layerHasCollision || collisionGids.Contains(gid)))
            {
              int col = i % layerWidth;
              int row = i / layerWidth;

              float worldX = col * tileSize;
              float worldY = row * tileSize;

              colliders.Add(new WorldRect(worldX, worldY, tileSize, tileSize));
            }

            i++;
          }

          layers.Add(new TileLayerData(layerName, layerWidth, layerHeight, tileIndices));
        }
      }

      return new WorldMap(
          mapId,
          widthInTiles,
          heightInTiles,
          tileSize,
          layers,
          colliders);
    }

    private static string? ResolveFilePath(string path)
    {
      if (Path.IsPathRooted(path))
      {
        return File.Exists(path) ? path : null;
      }

      if (File.Exists(path))
      {
        return path;
      }

      string baseDirPath = Path.Combine(AppContext.BaseDirectory, path);
      if (File.Exists(baseDirPath))
      {
        return baseDirPath;
      }

      return null;
    }
  }
}