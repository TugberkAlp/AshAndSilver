namespace AshAndSilverGame.Rendering;

public sealed class CharacterAppearanceCatalog
{
  private const string DefaultHairId = "short";

  private readonly Dictionary<string, string> _hairMaskRelativePaths;

  public CharacterAppearanceCatalog(string? assetsRoot = null)
  {
    string root = assetsRoot ?? Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites", "Player", "Hairs");

    _hairMaskRelativePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["short"] = Path.Combine(root, "hair_short_mask.png")
    };
  }

  public string ResolveHairMaskPath(string? hairStyleId)
  {
    if (!string.IsNullOrWhiteSpace(hairStyleId) &&
        _hairMaskRelativePaths.TryGetValue(hairStyleId, out string? path) &&
        File.Exists(path))
    {
      return path;
    }

    return _hairMaskRelativePaths[DefaultHairId];
  }
}