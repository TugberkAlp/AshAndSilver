using RelixEngine;

namespace AshAndSilverGame.Rendering;

public sealed class PlayerRenderer
{
  private const string DefaultSpritePath = "Assets/Sprites/Player/player_walk.png";
  private const int DefaultFrameSize = 32;
  private const int DefaultFrameIndex = 0;
  private const int DefaultRowIndex = 0;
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
    Player player,
    float renderScale,
    float collisionSize,
    float? visualWorldWidth = null,
    float? visualWorldHeight = null)
  {
    int srcX = DefaultFrameIndex * _frameWidth;
    int srcY = DefaultRowIndex * _frameHeight;

    float worldWidth = visualWorldWidth ?? _frameWidth;
    float worldHeight = visualWorldHeight ?? _frameHeight;

    // Çarpışma kutusunu yatayda ortalayıp dikeyde ayak hizasına oturtur
    float offsetXWorld = (worldWidth - collisionSize) * HalfFactor;
    float offsetYWorld = worldHeight - collisionSize;

    int dstX = (int)((player.X - offsetXWorld) * renderScale);
    int dstY = (int)((player.Y - offsetYWorld) * renderScale);
    int dstWidth = (int)(worldWidth * renderScale);
    int dstHeight = (int)(worldHeight * renderScale);

    window.QueueSprite(
      _spritePath,
      srcX,
      srcY,
      _frameWidth,
      _frameHeight,
      dstX,
      dstY,
      dstWidth,
      dstHeight);
  }
}