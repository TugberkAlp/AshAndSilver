using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RelixEngine;

internal sealed class RenderQueue
{
  private readonly object _syncLock = new();
  private List<RectangleCommand> _pendingRectangles = new();
  private List<SpriteCommand> _pendingSprites = new();
  private List<RectangleCommand> _activeRectangles = new();
  private List<SpriteCommand> _activeSprites = new();

  private readonly struct RectangleCommand
  {
    public int X { get; }
    public int Y { get; }
    public int Width { get; }
    public int Height { get; }
    public EngineColor Color { get; }

    public RectangleCommand(int x, int y, int width, int height, EngineColor color)
    {
      X = x;
      Y = y;
      Width = width;
      Height = height;
      Color = color;
    }
  }

  private readonly struct SpriteCommand
  {
    public string TexturePath { get; }
    public int SrcX { get; }
    public int SrcY { get; }
    public int SrcWidth { get; }
    public int SrcHeight { get; }
    public int DstX { get; }
    public int DstY { get; }
    public int DstWidth { get; }
    public int DstHeight { get; }

    public SpriteCommand(
      string texturePath,
      int srcX,
      int srcY,
      int srcWidth,
      int srcHeight,
      int dstX,
      int dstY,
      int dstWidth,
      int dstHeight)
    {
      TexturePath = texturePath;
      SrcX = srcX;
      SrcY = srcY;
      SrcWidth = srcWidth;
      SrcHeight = srcHeight;
      DstX = dstX;
      DstY = dstY;
      DstWidth = dstWidth;
      DstHeight = dstHeight;
    }
  }

  public void EnqueueRectangle(int x, int y, int width, int height, EngineColor color)
  {
    lock (_syncLock)
    {
      _pendingRectangles.Add(new RectangleCommand(x, y, width, height, color));
    }
  }

  public void EnqueueSprite(
    string texturePath,
    int srcX,
    int srcY,
    int srcWidth,
    int srcHeight,
    int dstX,
    int dstY,
    int dstWidth,
    int dstHeight)
  {
    lock (_syncLock)
    {
      _pendingSprites.Add(new SpriteCommand(
        texturePath,
        srcX,
        srcY,
        srcWidth,
        srcHeight,
        dstX,
        dstY,
        dstWidth,
        dstHeight));
    }
  }

  public void Present()
  {
    lock (_syncLock)
    {
      _activeSprites.Clear();
      (_activeSprites, _pendingSprites) = (_pendingSprites, _activeSprites);

      _activeRectangles.Clear();
      (_activeRectangles, _pendingRectangles) = (_pendingRectangles, _activeRectangles);
    }
  }

  public void DrawAll(
    SpriteBatch spriteBatch,
    Texture2D pixelTexture,
    Func<string, Texture2D?>? textureResolver = null)
  {
    List<SpriteCommand> spritesToDraw;
    List<RectangleCommand> rectanglesToDraw;

    lock (_syncLock)
    {
      spritesToDraw = _activeSprites;
      rectanglesToDraw = _activeRectangles;
    }

    spriteBatch.Begin(samplerState: SamplerState.PointClamp);

    for (int i = 0; i < spritesToDraw.Count; i++)
    {
      var spriteCmd = spritesToDraw[i];
      Texture2D? texture = textureResolver?.Invoke(spriteCmd.TexturePath);
      if (texture == null)
      {
        continue;
      }

      var sourceRect = new Rectangle(spriteCmd.SrcX, spriteCmd.SrcY, spriteCmd.SrcWidth, spriteCmd.SrcHeight);
      var destRect = new Rectangle(spriteCmd.DstX, spriteCmd.DstY, spriteCmd.DstWidth, spriteCmd.DstHeight);
      spriteBatch.Draw(texture, destRect, sourceRect, Color.White);
    }

    for (int i = 0; i < rectanglesToDraw.Count; i++)
    {
      var rectCmd = rectanglesToDraw[i];
      var rect = new Rectangle(rectCmd.X, rectCmd.Y, rectCmd.Width, rectCmd.Height);
      var color = new Color(rectCmd.Color.R, rectCmd.Color.G, rectCmd.Color.B, rectCmd.Color.A);
      spriteBatch.Draw(pixelTexture, rect, color);
    }

    spriteBatch.End();
  }
}