using AshAndSilverGame.Entities;
using RelixEngine;

namespace AshAndSilverGame.Rendering;

public sealed class PlayerRenderer
{
  private const string DefaultSpritePath = "Assets/Sprites/Player/player_walk.png";
  private const int DefaultFrameSize = 32;
  private const float HalfFactor = 0.5f;

  private readonly string _spritePath;
  private readonly int _frameWidth;
  private readonly int _frameHeight;

  public PlayerRenderer(
    string spritePath = DefaultSpritePath,
    int frameWidth = DefaultFrameSize,
    int frameHeight = DefaultFrameSize)
  {
    _spritePath = spritePath;
    _frameWidth = frameWidth;
    _frameHeight = frameHeight;
  }

  public void Draw(
    IGameWindow window,
    Entity entity,
    float renderScale,
    float collisionSize,
    float? visualWorldWidth = null,
    float? visualWorldHeight = null,
    float cameraX = 0f,
    float cameraY = 0f)
  {
    string activeSpritePath = entity is Npc npc && !string.IsNullOrWhiteSpace(npc.SpritePath)
      ? npc.SpritePath
      : _spritePath;

    int srcX = entity.AnimationFrame * _frameWidth;
    int srcY = GetRowIndexForDirection(entity.Direction) * _frameHeight;

    float worldWidth = visualWorldWidth ?? _frameWidth;
    float worldHeight = visualWorldHeight ?? _frameHeight;

    // Çarpışma kutusunu yatayda ortalayıp dikeyde ayak hizasına oturtur
    float offsetXWorld = (worldWidth - collisionSize) * HalfFactor;
    float offsetYWorld = worldHeight - collisionSize;

    int dstX = (int)((entity.X - offsetXWorld - cameraX) * renderScale);
    int dstY = (int)((entity.Y - offsetYWorld - cameraY) * renderScale);
    int dstWidth = (int)(worldWidth * renderScale);
    int dstHeight = (int)(worldHeight * renderScale);

    window.QueueSprite(
      activeSpritePath,
      srcX,
      srcY,
      _frameWidth,
      _frameHeight,
      dstX,
      dstY,
      dstWidth,
      dstHeight);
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