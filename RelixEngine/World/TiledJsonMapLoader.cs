using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;

namespace RelixEngine.World
{
  public sealed class TiledJsonMapLoader
  {
    private sealed class TilesetDefinition
    {
      public int FirstGid { get; set; } = 1;
      public int TileWidth { get; set; }
      public int TileHeight { get; set; }
      public int Columns { get; set; }
      public string? SheetImagePath { get; set; }
      public int SheetImageWidth { get; set; }
      public int SheetImageHeight { get; set; }
      public Dictionary<int, string> CollectionImages { get; } = new();
      public HashSet<int> CollisionLocalIds { get; } = new();
    }

    public WorldMap Load(string mapId, string jsonPath)
    {
      if (string.IsNullOrWhiteSpace(jsonPath))
      {
        throw new FileNotFoundException("Harita JSON dosyası bulunamadı.", jsonPath);
      }

      string? resolvedMapPath = ResolveFilePath(jsonPath);
      if (resolvedMapPath == null || !File.Exists(resolvedMapPath))
      {
        throw new FileNotFoundException("Harita JSON dosyası bulunamadı.", jsonPath);
      }

      string mapDirectory = Path.GetDirectoryName(resolvedMapPath) ?? AppContext.BaseDirectory;
      string jsonText = File.ReadAllText(resolvedMapPath);
      using JsonDocument doc = JsonDocument.Parse(jsonText);
      JsonElement root = doc.RootElement;

      int widthInTiles = root.GetProperty("width").GetInt32();
      int heightInTiles = root.GetProperty("height").GetInt32();
      int tileSize = root.GetProperty("tilewidth").GetInt32();

      var tilesets = new List<TilesetDefinition>();
      var collisionGids = new HashSet<int>();
      var resolvedTiles = new Dictionary<int, ResolvedTileDef>();

      if (root.TryGetProperty("tilesets", out JsonElement tilesetsElement) &&
          tilesetsElement.ValueKind == JsonValueKind.Array)
      {
        foreach (JsonElement tilesetElem in tilesetsElement.EnumerateArray())
        {
          TilesetDefinition def = ParseTileset(tilesetElem, mapDirectory, tileSize);
          tilesets.Add(def);

          foreach (int localId in def.CollisionLocalIds)
          {
            collisionGids.Add(def.FirstGid + localId);
          }

          BuildResolvedTilesForTileset(def, resolvedTiles);
        }
      }

      var layers = new List<TileLayerData>();
      var colliders = new List<WorldRect>();
      var portals = new List<MapPortal>();
      var npcSpawns = new List<MapNpcSpawn>();

      if (root.TryGetProperty("layers", out JsonElement layersElement) &&
          layersElement.ValueKind == JsonValueKind.Array)
      {
        foreach (JsonElement layer in layersElement.EnumerateArray())
        {
          string layerType = layer.TryGetProperty("type", out JsonElement typeProp)
              ? typeProp.GetString() ?? string.Empty
              : string.Empty;

          if (layerType == "objectgroup")
          {
            string objectLayerName = layer.TryGetProperty("name", out JsonElement objNameProp)
                ? objNameProp.GetString() ?? string.Empty
                : string.Empty;

            if (string.Equals(objectLayerName, "npcs", StringComparison.OrdinalIgnoreCase))
            {
              ParseNpcSpawnsFromObjectLayer(layer, npcSpawns);
            }
            else if (IsCollisionObjectLayer(objectLayerName, layer))
            {
              ParseCollidersFromObjectLayer(layer, tileSize, colliders);
            }
            else
            {
              ParsePortalsAndCollidersFromObjectLayer(layer, tileSize, portals, colliders);
            }

            continue;
          }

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

          bool layerHasCollision = HasBoolProperty(layer, "collision");
          bool layerDepthSort = HasBoolProperty(layer, "depthSort") || HasBoolProperty(layer, "ysort");

          int[] tileIndices = new int[layerWidth * layerHeight];
          int i = 0;

          foreach (JsonElement gidElement in dataElement.EnumerateArray())
          {
            int gid = gidElement.GetInt32();

            // gid == 0 boş hücre; pozitif gid değerini doğrudan anahtar olarak saklıyoruz
            tileIndices[i] = gid == 0 ? -1 : gid;

            if (gid != 0 && (layerHasCollision || collisionGids.Contains(gid)))
            {
              int col = i % layerWidth;
              int row = i / layerWidth;

              float worldX = col * tileSize;
              float worldY = row * tileSize;

              if (resolvedTiles.TryGetValue(gid, out ResolvedTileDef? tileDef) &&
                  (tileDef.Width > tileSize || tileDef.Height > tileSize))
              {
                float rectW = tileDef.Width;
                float rectH = Math.Min(tileDef.Height, tileSize * 3f);
                float rectX = worldX;
                float rectY = ((row + 1) * tileSize) - rectH;
                colliders.Add(new WorldRect(rectX, rectY, rectW, rectH));
              }
              else
              {
                colliders.Add(new WorldRect(worldX, worldY, tileSize, tileSize));
              }
            }

            i++;
          }

          layers.Add(new TileLayerData(layerName, layerWidth, layerHeight, tileIndices, layerDepthSort));
        }
      }

      return new WorldMap(
          mapId,
          widthInTiles,
          heightInTiles,
          tileSize,
          layers,
          colliders,
          resolvedTiles,
          portals,
          npcSpawns);
    }

    private static bool IsCollisionObjectLayer(string layerName, JsonElement layer)
    {
      if (HasBoolProperty(layer, "collision"))
      {
        return true;
      }

      return layerName.Equals("collision", StringComparison.OrdinalIgnoreCase) ||
             layerName.Equals("collisions", StringComparison.OrdinalIgnoreCase) ||
             layerName.Equals("collider", StringComparison.OrdinalIgnoreCase) ||
             layerName.Equals("colliders", StringComparison.OrdinalIgnoreCase);
    }

    private static void ParseCollidersFromObjectLayer(
      JsonElement layer,
      int tileSize,
      List<WorldRect> colliders)
    {
      if (!layer.TryGetProperty("objects", out JsonElement objectsElement) ||
          objectsElement.ValueKind != JsonValueKind.Array)
      {
        return;
      }

      foreach (JsonElement obj in objectsElement.EnumerateArray())
      {
        float x = obj.TryGetProperty("x", out JsonElement xProp) ? xProp.GetSingle() : 0f;
        float y = obj.TryGetProperty("y", out JsonElement yProp) ? yProp.GetSingle() : 0f;
        float w = obj.TryGetProperty("width", out JsonElement wProp) ? wProp.GetSingle() : tileSize;
        float h = obj.TryGetProperty("height", out JsonElement hProp) ? hProp.GetSingle() : tileSize;

        if (w <= 0f || h <= 0f)
        {
          continue;
        }

        colliders.Add(new WorldRect(x, y, w, h));
      }
    }

    private static void ParsePortalsAndCollidersFromObjectLayer(
      JsonElement layer,
      int tileSize,
      List<MapPortal> portals,
      List<WorldRect> colliders)
    {
      if (!layer.TryGetProperty("objects", out JsonElement objectsElement) ||
          objectsElement.ValueKind != JsonValueKind.Array)
      {
        return;
      }

      foreach (JsonElement obj in objectsElement.EnumerateArray())
      {
        float x = obj.TryGetProperty("x", out JsonElement xProp) ? xProp.GetSingle() : 0f;
        float y = obj.TryGetProperty("y", out JsonElement yProp) ? yProp.GetSingle() : 0f;
        float w = obj.TryGetProperty("width", out JsonElement wProp) ? wProp.GetSingle() : tileSize;
        float h = obj.TryGetProperty("height", out JsonElement hProp) ? hProp.GetSingle() : tileSize;

        string? targetMap = GetStringProperty(obj, "targetMap");
        if (!string.IsNullOrWhiteSpace(targetMap))
        {
          float spawnX = GetFloatProperty(obj, "spawnX", x);
          float spawnY = GetFloatProperty(obj, "spawnY", y);
          portals.Add(new MapPortal(new WorldRect(x, y, w, h), targetMap, spawnX, spawnY));
          continue;
        }

        if (HasBoolProperty(obj, "collision") && w > 0f && h > 0f)
        {
          colliders.Add(new WorldRect(x, y, w, h));
        }
      }
    }

    private static void ParseNpcSpawnsFromObjectLayer(
      JsonElement layer,
      List<MapNpcSpawn> npcSpawns)
    {
      if (!layer.TryGetProperty("objects", out JsonElement objectsElement) ||
          objectsElement.ValueKind != JsonValueKind.Array)
      {
        return;
      }

      foreach (JsonElement obj in objectsElement.EnumerateArray())
      {
        string? npcKey = GetStringProperty(obj, "npcKey");
        string? spritePath = GetStringProperty(obj, "sprite");

        if (string.IsNullOrWhiteSpace(npcKey) || string.IsNullOrWhiteSpace(spritePath))
        {
          continue;
        }

        float x = obj.TryGetProperty("x", out JsonElement xProp) ? xProp.GetSingle() : 0f;
        float y = obj.TryGetProperty("y", out JsonElement yProp) ? yProp.GetSingle() : 0f;

        string? rawDisplayName = GetStringProperty(obj, "displayName");
        string displayName = string.IsNullOrWhiteSpace(rawDisplayName) ? npcKey : rawDisplayName;
        if (string.IsNullOrWhiteSpace(displayName))
        {
          displayName = npcKey;
        }

        string? facing = GetStringProperty(obj, "facing");
        float speed = GetFloatProperty(obj, "speed", 0f);
        string? colliderProfile = GetStringProperty(obj, "colliderProfile");

        npcSpawns.Add(new MapNpcSpawn(
          npcKey: npcKey,
          displayName: displayName,
          spritePath: spritePath,
          x: x,
          y: y,
          facing: facing,
          speed: speed,
          colliderProfile: colliderProfile));
      }
    }

    private static string? GetStringProperty(JsonElement element, string propName)
    {
      if (!element.TryGetProperty("properties", out JsonElement propsElement) ||
          propsElement.ValueKind != JsonValueKind.Array)
      {
        return null;
      }

      foreach (JsonElement prop in propsElement.EnumerateArray())
      {
        string? name = prop.TryGetProperty("name", out JsonElement nameProp)
            ? nameProp.GetString()
            : null;

        if (name == propName && prop.TryGetProperty("value", out JsonElement valProp))
        {
          return valProp.GetString();
        }
      }

      return null;
    }

    private static float GetFloatProperty(JsonElement element, string propName, float fallback)
    {
      if (!element.TryGetProperty("properties", out JsonElement propsElement) ||
          propsElement.ValueKind != JsonValueKind.Array)
      {
        return fallback;
      }

      foreach (JsonElement prop in propsElement.EnumerateArray())
      {
        string? name = prop.TryGetProperty("name", out JsonElement nameProp)
            ? nameProp.GetString()
            : null;

        if (name != propName || !prop.TryGetProperty("value", out JsonElement valProp))
        {
          continue;
        }

        if (valProp.ValueKind == JsonValueKind.Number && valProp.TryGetSingle(out float numVal))
        {
          return numVal;
        }

        if (valProp.ValueKind == JsonValueKind.String &&
            float.TryParse(valProp.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out float strVal))
        {
          return strVal;
        }
      }

      return fallback;
    }

    private static TilesetDefinition ParseTileset(
      JsonElement tilesetElem,
      string mapDirectory,
      int defaultTileSize)
    {
      int firstGid = tilesetElem.TryGetProperty("firstgid", out JsonElement fgProp)
          ? fgProp.GetInt32()
          : 1;

      var def = new TilesetDefinition
      {
        FirstGid = firstGid,
        TileWidth = tilesetElem.TryGetProperty("tilewidth", out JsonElement twProp) ? twProp.GetInt32() : defaultTileSize,
        TileHeight = tilesetElem.TryGetProperty("tileheight", out JsonElement thProp) ? thProp.GetInt32() : defaultTileSize,
        Columns = tilesetElem.TryGetProperty("columns", out JsonElement colProp) ? colProp.GetInt32() : 0
      };

      string? sourceAttr = tilesetElem.TryGetProperty("source", out JsonElement srcProp)
          ? srcProp.GetString()
          : null;

      if (!string.IsNullOrWhiteSpace(sourceAttr))
      {
        string? tsxPath = ResolveRelativePath(mapDirectory, sourceAttr);
        if (tsxPath != null && File.Exists(tsxPath))
        {
          ParseExternalTsx(tsxPath, def);
          return def;
        }
      }

      if (tilesetElem.TryGetProperty("image", out JsonElement imgProp))
      {
        string? rawImg = imgProp.GetString();
        def.SheetImagePath = ResolveRelativePath(mapDirectory, rawImg);
        def.SheetImageWidth = tilesetElem.TryGetProperty("imagewidth", out JsonElement iwProp) ? iwProp.GetInt32() : 0;
        def.SheetImageHeight = tilesetElem.TryGetProperty("imageheight", out JsonElement ihProp) ? ihProp.GetInt32() : 0;
      }

      if (tilesetElem.TryGetProperty("tiles", out JsonElement tilesArr) &&
          tilesArr.ValueKind == JsonValueKind.Array)
      {
        foreach (JsonElement tileObj in tilesArr.EnumerateArray())
        {
          if (!tileObj.TryGetProperty("id", out JsonElement idProp))
          {
            continue;
          }

          int localId = idProp.GetInt32();

          if (tileObj.TryGetProperty("image", out JsonElement tileImgProp))
          {
            string? resolvedTileImg = ResolveRelativePath(mapDirectory, tileImgProp.GetString());
            if (!string.IsNullOrWhiteSpace(resolvedTileImg))
            {
              def.CollectionImages[localId] = resolvedTileImg;
            }
          }

          if (HasBoolProperty(tileObj, "collision"))
          {
            def.CollisionLocalIds.Add(localId);
          }
        }
      }

      return def;
    }

    private static void ParseExternalTsx(string tsxPath, TilesetDefinition def)
    {
      string tsxDir = Path.GetDirectoryName(tsxPath) ?? AppContext.BaseDirectory;
      XDocument xdoc = XDocument.Load(tsxPath);
      XElement? tilesetNode = xdoc.Root;
      if (tilesetNode == null)
      {
        return;
      }

      def.TileWidth = ParseIntAttr(tilesetNode, "tilewidth", def.TileWidth);
      def.TileHeight = ParseIntAttr(tilesetNode, "tileheight", def.TileHeight);
      def.Columns = ParseIntAttr(tilesetNode, "columns", def.Columns);

      XElement? imageNode = tilesetNode.Element("image");
      if (imageNode != null)
      {
        string? imgSource = imageNode.Attribute("source")?.Value;
        def.SheetImagePath = ResolveRelativePath(tsxDir, imgSource);
        def.SheetImageWidth = ParseIntAttr(imageNode, "width", 0);
        def.SheetImageHeight = ParseIntAttr(imageNode, "height", 0);
      }

      foreach (XElement tileNode in tilesetNode.Elements("tile"))
      {
        int localId = ParseIntAttr(tileNode, "id", -1);
        if (localId < 0)
        {
          continue;
        }

        XElement? tileImageNode = tileNode.Element("image");
        if (tileImageNode != null)
        {
          string? tileImgSource = tileImageNode.Attribute("source")?.Value;
          string? resolvedImg = ResolveRelativePath(tsxDir, tileImgSource);
          if (!string.IsNullOrWhiteSpace(resolvedImg))
          {
            def.CollectionImages[localId] = resolvedImg;
          }
        }

        if (HasXmlCollisionProperty(tileNode))
        {
          def.CollisionLocalIds.Add(localId);
        }
      }
    }

    private static void BuildResolvedTilesForTileset(
      TilesetDefinition def,
      Dictionary<int, ResolvedTileDef> target)
    {
      foreach (var pair in def.CollectionImages)
      {
        int localId = pair.Key;
        string imagePath = pair.Value;
        int gid = def.FirstGid + localId;

        int imgW = def.TileWidth > 0 ? def.TileWidth : 16;
        int imgH = def.TileHeight > 0 ? def.TileHeight : 16;

        if (TryGetPngDimensions(imagePath, out int pngW, out int pngH))
        {
          imgW = pngW;
          imgH = pngH;
        }

        target[gid] = new ResolvedTileDef(imagePath, 0, 0, imgW, imgH);
      }

      if (string.IsNullOrWhiteSpace(def.SheetImagePath))
      {
        return;
      }

      int tileW = def.TileWidth > 0 ? def.TileWidth : 16;
      int tileH = def.TileHeight > 0 ? def.TileHeight : 16;
      int cols = def.Columns;

      if (cols <= 0 && def.SheetImageWidth > 0)
      {
        cols = Math.Max(1, def.SheetImageWidth / tileW);
      }

      if (cols <= 0)
      {
        return;
      }

      int rows = def.SheetImageHeight > 0 ? Math.Max(1, def.SheetImageHeight / tileH) : 16;
      int totalTiles = cols * rows;

      for (int localId = 0; localId < totalTiles; localId++)
      {
        int gid = def.FirstGid + localId;
        if (target.ContainsKey(gid))
        {
          continue;
        }

        int srcCol = localId % cols;
        int srcRow = localId / cols;
        int srcX = srcCol * tileW;
        int srcY = srcRow * tileH;

        target[gid] = new ResolvedTileDef(def.SheetImagePath, srcX, srcY, tileW, tileH);
      }
    }

    private static bool TryGetPngDimensions(string filePath, out int width, out int height)
    {
      width = 0;
      height = 0;

      try
      {
        if (!File.Exists(filePath))
        {
          return false;
        }

        using var stream = File.OpenRead(filePath);
        if (stream.Length < 24)
        {
          return false;
        }

        Span<byte> header = stackalloc byte[24];
        if (stream.Read(header) < 24)
        {
          return false;
        }

        if (header[0] != 0x89 || header[1] != 0x50 || header[2] != 0x4E || header[3] != 0x47)
        {
          return false;
        }

        width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
        height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
        return width > 0 && height > 0;
      }
      catch
      {
        return false;
      }
    }

    private static bool HasBoolProperty(JsonElement element, string propName)
    {
      if (!element.TryGetProperty("properties", out JsonElement propsElement) ||
          propsElement.ValueKind != JsonValueKind.Array)
      {
        return false;
      }

      foreach (JsonElement prop in propsElement.EnumerateArray())
      {
        string? name = prop.TryGetProperty("name", out JsonElement nameProp)
            ? nameProp.GetString()
            : null;

        if (!string.Equals(name, propName, StringComparison.OrdinalIgnoreCase) ||
            !prop.TryGetProperty("value", out JsonElement valProp))
        {
          continue;
        }

        if (valProp.ValueKind == JsonValueKind.True)
        {
          return true;
        }

        if (valProp.ValueKind == JsonValueKind.String &&
            bool.TryParse(valProp.GetString(), out bool parsed) &&
            parsed)
        {
          return true;
        }
      }

      return false;
    }

    private static bool HasXmlCollisionProperty(XElement tileNode)
    {
      XElement? propsNode = tileNode.Element("properties");
      if (propsNode == null)
      {
        return false;
      }

      foreach (XElement propNode in propsNode.Elements("property"))
      {
        string? name = propNode.Attribute("name")?.Value;
        string? type = propNode.Attribute("type")?.Value;
        string? value = propNode.Attribute("value")?.Value;

        if (name == "collision" &&
            (type == "bool" || string.IsNullOrEmpty(type)) &&
            bool.TryParse(value, out bool isCollision) &&
            isCollision)
        {
          return true;
        }
      }

      return false;
    }

    private static int ParseIntAttr(XElement element, string attrName, int fallback)
    {
      string? raw = element.Attribute(attrName)?.Value;
      return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int val)
          ? val
          : fallback;
    }

    private static string? ResolveRelativePath(string baseDirectory, string? rawPath)
    {
      if (string.IsNullOrWhiteSpace(rawPath))
      {
        return null;
      }

      if (Path.IsPathRooted(rawPath) && File.Exists(rawPath))
      {
        return rawPath;
      }

      string combined = Path.GetFullPath(Path.Combine(baseDirectory, rawPath));
      if (File.Exists(combined))
      {
        return combined;
      }

      string? fromBaseDir = ResolveFilePath(rawPath);
      if (fromBaseDir != null)
      {
        return fromBaseDir;
      }

      string fileName = Path.GetFileName(rawPath);
      if (!string.IsNullOrWhiteSpace(fileName))
      {
        string assetsMapsCandidate = Path.Combine(AppContext.BaseDirectory, "Assets", "Maps", fileName);
        if (File.Exists(assetsMapsCandidate))
        {
          return assetsMapsCandidate;
        }

        string? byFileName = ResolveFilePath(fileName);
        if (byFileName != null)
        {
          return byFileName;
        }
      }

      return combined;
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