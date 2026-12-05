using System.Collections.Concurrent;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RelixEngine;

internal sealed class RenderQueue
{
  private readonly ConcurrentQueue<RectangleCommand> _rectangleQueue = new();
  private readonly ConcurrentQueue<SpriteCommand> _spriteQueue = new();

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
    _rectangleQueue.Enqueue(new RectangleCommand(x, y, width, height, color));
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
    _spriteQueue.Enqueue(new SpriteCommand(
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

  public void DrawAll(
    SpriteBatch spriteBatch,
    Texture2D pixelTexture,
    Func<string, Texture2D?>? textureResolver = null)
  {
    spriteBatch.Begin(samplerState: SamplerState.PointClamp);

    while (_spriteQueue.TryDequeue(out var spriteCmd))
    {
      Texture2D? texture = textureResolver?.Invoke(spriteCmd.TexturePath);
      if (texture == null)
      {
        continue;
      }

      var sourceRect = new Rectangle(spriteCmd.SrcX, spriteCmd.SrcY, spriteCmd.SrcWidth, spriteCmd.SrcHeight);
      var destRect = new Rectangle(spriteCmd.DstX, spriteCmd.DstY, spriteCmd.DstWidth, spriteCmd.DstHeight);
      spriteBatch.Draw(texture, destRect, sourceRect, Color.White);
    }

    while (_rectangleQueue.TryDequeue(out var rectCmd))
    {
      var rect = new Rectangle(rectCmd.X, rectCmd.Y, rectCmd.Width, rectCmd.Height);
      var color = new Color(rectCmd.Color.R, rectCmd.Color.G, rectCmd.Color.B, rectCmd.Color.A);
      spriteBatch.Draw(pixelTexture, rect, color);
    }

    spriteBatch.End();
  }
}