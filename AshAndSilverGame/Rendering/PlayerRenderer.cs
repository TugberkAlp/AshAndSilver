using AshAndSilverGame.Entities;
using AshAndSilverGame.Models;
using RelixEngine;

namespace AshAndSilverGame.Rendering;

public sealed class PlayerRenderer
{
  private const string DefaultSpritePath = "Assets/Sprites/Player/player_walk.png";
  private const int DefaultFrameWidth = 16;
  private const int DefaultFrameHeight = 32;
  private const float DefaultVisualWorldWidth = 32f;
  private const float DefaultVisualWorldHeight = 32f;
  private const int FrameColumns = 2;
  private const int MinValidFrameSize = 1;
  private const float BreathHeightRatio = 0.04f;
  private const float BreathWidthRatio = 0.02f;
  private const float HalfFactor = 0.5f;
  private const float MinBreathThreshold = 0f;

  private readonly string _spritePath;
  private readonly int _frameWidth;
  private readonly int _frameHeight;

  public PlayerRenderer(
    string spritePath = DefaultSpritePath,
    int frameWidth = DefaultFrameWidth,
    int frameHeight = DefaultFrameHeight)
  {
    _spritePath = spritePath;
    _frameWidth = frameWidth;
    _frameHeight = frameHeight;
  }

  public void Draw(
    IGameWindow window,
    Entity entity,
    float renderScale,
    float collisionWidth,
    float? collisionHeight = null,
    float? visualWorldWidth = null,
    float? visualWorldHeight = null,
    float cameraX = 0f,
    float cameraY = 0f,
    CharacterProfile? profile = null,
    CharacterAppearanceCatalog? appearanceCatalog = null)
  {
    bool isNpc = entity is Npc npc && !string.IsNullOrWhiteSpace(npc.SpritePath);
    string activeSpritePath = isNpc
      ? ((Npc)entity).SpritePath!
      : _spritePath;

    int frameWidth = isNpc && entity.SpriteFrameWidth >= MinValidFrameSize
      ? entity.SpriteFrameWidth
      : _frameWidth;

    int frameHeight = isNpc && entity.SpriteFrameHeight >= MinValidFrameSize
      ? entity.SpriteFrameHeight
      : _frameHeight;

    int col = Math.Abs(entity.AnimationFrame) % FrameColumns;
    int srcX = col * frameWidth;
    int srcY = GetRowIndexForDirection(entity.Direction) * frameHeight;

    float worldWidth = visualWorldWidth ?? DefaultVisualWorldWidth;
    float worldHeight = visualWorldHeight ?? DefaultVisualWorldHeight;
    float boxHeight = collisionHeight ?? collisionWidth;

    float offsetXWorld = (worldWidth - collisionWidth) * HalfFactor;
    float offsetYWorld = worldHeight - boxHeight;

    float drawXWorld = entity.X - offsetXWorld - cameraX;
    float drawYWorld = entity.Y - offsetYWorld - cameraY;
    float drawWidthWorld = worldWidth;
    float drawHeightWorld = worldHeight;

    if (!entity.IsMoving && entity.BreathAmount > MinBreathThreshold)
    {
      float extraWidthWorld = drawWidthWorld * BreathWidthRatio * entity.BreathAmount;
      float extraHeightWorld = drawHeightWorld * BreathHeightRatio * entity.BreathAmount;

      drawXWorld -= extraWidthWorld * HalfFactor;
      drawYWorld -= extraHeightWorld;
      drawWidthWorld += extraWidthWorld;
      drawHeightWorld += extraHeightWorld;
    }

    int dstX = (int)MathF.Round(drawXWorld * renderScale);
    int dstY = (int)MathF.Round(drawYWorld * renderScale);
    int dstWidth = (int)MathF.Round(drawWidthWorld * renderScale);
    int dstHeight = (int)MathF.Round(drawHeightWorld * renderScale);

    // Oyuncu ayak alti golgesi
    int shadowW = Math.Max(12, dstWidth / 2);
    int shadowH = Math.Max(4, dstHeight / 16);
    int shadowX = dstX + ((dstWidth - shadowW) / 2);
    int verticalOffsetPx = entity.Direction is FacingDirection.Up or FacingDirection.Down
        ? -Math.Max(2, (int)MathF.Round(3f * (renderScale / 2f)))
        : 0;

    int shadowY = dstY + dstHeight - shadowH - 1 + verticalOffsetPx;

    window.QueueRectangle(shadowX, shadowY, shadowW, shadowH, new EngineColor(8, 11, 16, 135));

    window.QueueSprite(
      activeSpritePath,
      srcX,
      srcY,
      frameWidth,
      frameHeight,
      dstX,
      dstY,
      dstWidth,
      dstHeight,
      EngineColor.White);

    if (!isNpc && entity is Player && profile != null && appearanceCatalog != null)
    {
      profile.Normalize();
      string hairMaskPath = appearanceCatalog.ResolveHairMaskPath(profile.HairStyleId);
      var hairTint = new EngineColor(
        (byte)profile.HairColorRgb.R,
        (byte)profile.HairColorRgb.G,
        (byte)profile.HairColorRgb.B,
        255);

      if (!string.IsNullOrWhiteSpace(hairMaskPath))
      {
        window.QueueSprite(
        hairMaskPath,
        srcX,
        srcY,
        frameWidth,
        frameHeight,
        dstX,
        dstY,
        dstWidth,
        dstHeight,
        hairTint);
      }
    }
  }

  private static int GetRowIndexForDirection(FacingDirection direction)
  {
    return direction switch
    {
      FacingDirection.Down => 0,
      FacingDirection.Up => 1,
      FacingDirection.Left => 2,
      FacingDirection.Right => 3,
      _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
    };
  }
}