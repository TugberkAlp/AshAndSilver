using System.Text.Json.Serialization;

namespace AshAndSilverGame.Models;

public sealed class CharacterProfile
{
  public const string DefaultHairStyleId = "short";
  public const string DefaultOutfitId = "default";
  public const int MinRgbValue = 0;
  public const int MaxRgbValue = 255;

  public string Id { get; set; } = Guid.NewGuid().ToString("N");
  public string Name { get; set; } = "Gezgin";
  public string HairStyleId { get; set; } = DefaultHairStyleId;
  public RgbColor HairColorRgb { get; set; } = new(120, 80, 50);
  public string OutfitId { get; set; } = DefaultOutfitId;

  public void Normalize()
  {
    Name = string.IsNullOrWhiteSpace(Name) ? "Gezgin" : Name.Trim();
    if (Name.Length > 24)
      Name = Name[..24];

    if (string.IsNullOrWhiteSpace(HairStyleId))
      HairStyleId = DefaultHairStyleId;

    if (string.IsNullOrWhiteSpace(OutfitId))
      OutfitId = DefaultOutfitId;

    HairColorRgb ??= new RgbColor(120, 80, 50);
    HairColorRgb.Clamp();
  }
}

public sealed class RgbColor
{
  public RgbColor() { }

  public RgbColor(int r, int g, int b)
  {
    R = r;
    G = g;
    B = b;
  }

  [JsonPropertyName("r")]
  public int R { get; set; }

  [JsonPropertyName("g")]
  public int G { get; set; }

  [JsonPropertyName("b")]
  public int B { get; set; }

  public void Clamp()
  {
    R = Math.Clamp(R, CharacterProfile.MinRgbValue, CharacterProfile.MaxRgbValue);
    G = Math.Clamp(G, CharacterProfile.MinRgbValue, CharacterProfile.MaxRgbValue);
    B = Math.Clamp(B, CharacterProfile.MinRgbValue, CharacterProfile.MaxRgbValue);
  }
}