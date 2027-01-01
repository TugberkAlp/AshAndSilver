using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RelixEngine;

internal sealed class RenderQueue
{
  private enum CommandKind
  {
    Rectangle,
    Sprite,
    Text
  }

  private readonly object _syncLock = new();
  private List<DrawCommand> _pendingCommands = new();
  private List<DrawCommand> _activeCommands = new();

  private readonly struct DrawCommand
  {
    public CommandKind Kind { get; }
    public RectangleCommand Rectangle { get; }
    public SpriteCommand Sprite { get; }
    public TextCommand Text { get; }

    private DrawCommand(CommandKind kind, RectangleCommand rect, SpriteCommand sprite, TextCommand text)
    {
      Kind = kind;
      Rectangle = rect;
      Sprite = sprite;
      Text = text;
    }

    public static DrawCommand FromRectangle(RectangleCommand rect) =>
      new(CommandKind.Rectangle, rect, default, default);

    public static DrawCommand FromSprite(SpriteCommand sprite) =>
      new(CommandKind.Sprite, default, sprite, default);

    public static DrawCommand FromText(TextCommand text) =>
      new(CommandKind.Text, default, default, text);
  }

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
    public EngineColor Tint { get; }

    public SpriteCommand(
      string texturePath,
      int srcX,
      int srcY,
      int srcWidth,
      int srcHeight,
      int dstX,
      int dstY,
      int dstWidth,
      int dstHeight,
      EngineColor tint)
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
      Tint = tint;
    }
  }

  private readonly struct TextCommand
  {
    public string Text { get; }
    public int X { get; }
    public int Y { get; }
    public EngineColor Color { get; }
    public int Scale { get; }

    public TextCommand(string text, int x, int y, EngineColor color, int scale)
    {
      Text = text;
      X = x;
      Y = y;
      Color = color;
      Scale = scale;
    }
  }

  public void EnqueueRectangle(int x, int y, int width, int height, EngineColor color)
  {
    lock (_syncLock)
    {
      _pendingCommands.Add(DrawCommand.FromRectangle(new RectangleCommand(x, y, width, height, color)));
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
    int dstHeight,
    EngineColor tint)
  {
    lock (_syncLock)
    {
      _pendingCommands.Add(DrawCommand.FromSprite(new SpriteCommand(
        texturePath,
        srcX,
        srcY,
        srcWidth,
        srcHeight,
        dstX,
        dstY,
        dstWidth,
        dstHeight,
        tint)));
    }
  }

  public void EnqueueText(string text, int x, int y, EngineColor color, int scale = 2)
  {
    if (string.IsNullOrEmpty(text))
    {
      return;
    }

    int safeScale = Math.Max(1, scale);
    lock (_syncLock)
    {
      _pendingCommands.Add(DrawCommand.FromText(new TextCommand(text, x, y, color, safeScale)));
    }
  }

  public void Present()
  {
    lock (_syncLock)
    {
      (_activeCommands, _pendingCommands) = (_pendingCommands, _activeCommands);
      _pendingCommands.Clear();
    }
  }

  public void DrawAll(
    SpriteBatch spriteBatch,
    Texture2D pixelTexture,
    Func<string, Texture2D?>? textureResolver = null)
  {
    DrawCommand[] commandsSnapshot;

    lock (_syncLock)
    {
      commandsSnapshot = _activeCommands.ToArray();
    }

    spriteBatch.Begin(samplerState: SamplerState.PointClamp);

    for (int i = 0; i < commandsSnapshot.Length; i++)
    {
      DrawCommand cmd = commandsSnapshot[i];
      switch (cmd.Kind)
      {
        case CommandKind.Rectangle:
          {
            RectangleCommand rectCmd = cmd.Rectangle;
            var rect = new Rectangle(rectCmd.X, rectCmd.Y, rectCmd.Width, rectCmd.Height);
            var color = new Color(rectCmd.Color.R, rectCmd.Color.G, rectCmd.Color.B, rectCmd.Color.A);
            spriteBatch.Draw(pixelTexture, rect, color);
            break;
          }

        case CommandKind.Sprite:
          {
            SpriteCommand spriteCmd = cmd.Sprite;
            Texture2D? texture = textureResolver?.Invoke(spriteCmd.TexturePath);
            if (texture == null)
            {
              break;
            }

            var sourceRect = new Rectangle(spriteCmd.SrcX, spriteCmd.SrcY, spriteCmd.SrcWidth, spriteCmd.SrcHeight);
            var destRect = new Rectangle(spriteCmd.DstX, spriteCmd.DstY, spriteCmd.DstWidth, spriteCmd.DstHeight);
            var tintColor = new Color(spriteCmd.Tint.R, spriteCmd.Tint.G, spriteCmd.Tint.B, spriteCmd.Tint.A);
            spriteBatch.Draw(texture, destRect, sourceRect, tintColor);
            break;
          }

        case CommandKind.Text:
          {
            TextCommand textCmd = cmd.Text;
            var color = new Color(textCmd.Color.R, textCmd.Color.G, textCmd.Color.B, textCmd.Color.A);
            PixelFont5x9.DrawString(spriteBatch, pixelTexture, textCmd.Text, textCmd.X, textCmd.Y, color, textCmd.Scale);
            break;
          }
      }
    }

    spriteBatch.End();
  }

  private static class PixelFont5x9
  {
    private const int GlyphWidth = 5;
    private const int GlyphHeight = 9;
    private const int LetterSpacing = 1;
    private const int LineSpacing = 7;

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
      ['A'] = ["01110", "10001", "10001", "11111", "10001", "10001", "10001", "00000", "00000"],
      ['B'] = ["11110", "10001", "10001", "11110", "10001", "10001", "11110", "00000", "00000"],
      ['C'] = ["01110", "10001", "10000", "10000", "10000", "10001", "01110", "00000", "00000"],
      ['Ç'] = ["01110", "10001", "10000", "10000", "10001", "01110", "00100", "01000", "00000"],
      ['D'] = ["11100", "10010", "10001", "10001", "10001", "10010", "11100", "00000", "00000"],
      ['E'] = ["11111", "10000", "10000", "11110", "10000", "10000", "11111", "00000", "00000"],
      ['F'] = ["11111", "10000", "10000", "11110", "10000", "10000", "10000", "00000", "00000"],
      ['G'] = ["01110", "10001", "10000", "10111", "10001", "10001", "01110", "00000", "00000"],
      ['Ğ'] = ["01110", "10001", "00000", "01110", "10001", "10001", "01110", "00000", "00000"],
      ['H'] = ["10001", "10001", "10001", "11111", "10001", "10001", "10001", "00000", "00000"],
      ['I'] = ["01110", "00100", "00100", "00100", "00100", "00100", "01110", "00000", "00000"],
      ['İ'] = ["01010", "00000", "01110", "00100", "00100", "00100", "01110", "00000", "00000"],
      ['J'] = ["00111", "00010", "00010", "00010", "10010", "10010", "01100", "00000", "00000"],
      ['K'] = ["10001", "10010", "10100", "11000", "10100", "10010", "10001", "00000", "00000"],
      ['L'] = ["10000", "10000", "10000", "10000", "10000", "10000", "11111", "00000", "00000"],
      ['M'] = ["10001", "11011", "10101", "10101", "10001", "10001", "10001", "00000", "00000"],
      ['N'] = ["10001", "11001", "10101", "10011", "10001", "10001", "10001", "00000", "00000"],
      ['O'] = ["01110", "10001", "10001", "10001", "10001", "10001", "01110", "00000", "00000"],
      ['Ö'] = ["01010", "01110", "10001", "10001", "10001", "10001", "01110", "00000", "00000"],
      ['P'] = ["11110", "10001", "10001", "11110", "10000", "10000", "10000", "00000", "00000"],
      ['R'] = ["11110", "10001", "10001", "11110", "10100", "10010", "10001", "00000", "00000"],
      ['S'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110", "00000", "00000"],
      ['Ş'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110", "00100", "01000"],
      ['T'] = ["11111", "00100", "00100", "00100", "00100", "00100", "00100", "00000", "00000"],
      ['U'] = ["10001", "10001", "10001", "10001", "10001", "10001", "01110", "00000", "00000"],
      ['Ü'] = ["01010", "10001", "10001", "10001", "10001", "10001", "01110", "00000", "00000"],
      ['V'] = ["10001", "10001", "10001", "10001", "10001", "01010", "00100", "00000", "00000"],
      ['W'] = ["10001", "10001", "10001", "10101", "10101", "11011", "10001", "00000", "00000"],
      ['Y'] = ["10001", "10001", "01010", "00100", "00100", "00100", "00100", "00000", "00000"],
      ['Z'] = ["11111", "00001", "00010", "00100", "01000", "10000", "11111", "00000", "00000"],
      ['a'] = ["00000", "00000", "01110", "00001", "01111", "10001", "01111", "00000", "00000"],
      ['b'] = ["10000", "10000", "11110", "10001", "10001", "10001", "11110", "00000", "00000"],
      ['c'] = ["00000", "00000", "01111", "10000", "10000", "10000", "01111", "00000", "00000"],
      ['ç'] = ["00000", "00000", "01111", "10000", "10000", "10000", "01111", "00100", "01000"],
      ['d'] = ["00001", "00001", "01111", "10001", "10001", "10001", "01111", "00000", "00000"],
      ['e'] = ["00000", "00000", "01110", "10001", "11111", "10000", "01110", "00000", "00000"],
      ['f'] = ["00110", "01001", "01000", "11100", "01000", "01000", "01000", "00000", "00000"],
      ['g'] = ["00000", "00000", "01111", "10001", "10001", "10001", "01111", "00001", "01110"],
      ['ğ'] = ["01110", "00000", "01111", "10001", "10001", "10001", "01111", "00001", "01110"],
      ['h'] = ["10000", "10000", "11110", "10001", "10001", "10001", "10001", "00000", "00000"],
      ['ı'] = ["00000", "00000", "01100", "00100", "00100", "00100", "01110", "00000", "00000"],
      ['i'] = ["01000", "00000", "01100", "00100", "00100", "00100", "01110", "00000", "00000"],
      ['j'] = ["00100", "00000", "00110", "00010", "00010", "00010", "00010", "10010", "01100"],
      ['k'] = ["10000", "10000", "10010", "10100", "11000", "10100", "10010", "00000", "00000"],
      ['l'] = ["01100", "00100", "00100", "00100", "00100", "00100", "01110", "00000", "00000"],
      ['m'] = ["00000", "00000", "11010", "10101", "10101", "10101", "10101", "00000", "00000"],
      ['n'] = ["00000", "00000", "11110", "10001", "10001", "10001", "10001", "00000", "00000"],
      ['o'] = ["00000", "00000", "01110", "10001", "10001", "10001", "01110", "00000", "00000"],
      ['ö'] = ["01010", "00000", "01110", "10001", "10001", "10001", "01110", "00000", "00000"],
      ['p'] = ["00000", "00000", "11110", "10001", "10001", "10001", "11110", "10000", "10000"],
      ['r'] = ["00000", "00000", "10110", "11001", "10000", "10000", "10000", "00000", "00000"],
      ['s'] = ["00000", "00000", "01111", "10000", "01110", "00001", "11110", "00000", "00000"],
      ['ş'] = ["00000", "00000", "01111", "10000", "01110", "00001", "11110", "00100", "01000"],
      ['t'] = ["01000", "01000", "11100", "01000", "01000", "01001", "00110", "00000", "00000"],
      ['u'] = ["00000", "00000", "10001", "10001", "10001", "10011", "01101", "00000", "00000"],
      ['ü'] = ["01010", "00000", "10001", "10001", "10001", "10011", "01101", "00000", "00000"],
      ['v'] = ["00000", "00000", "10001", "10001", "10001", "01010", "00100", "00000", "00000"],
      ['w'] = ["00000", "00000", "10001", "10001", "10101", "10101", "01010", "00000", "00000"],
      ['y'] = ["00000", "00000", "10001", "10001", "10001", "10001", "01111", "00001", "01110"],
      ['z'] = ["00000", "00000", "11111", "00010", "00100", "01000", "11111", "00000", "00000"],
      ['0'] = ["01110", "10011", "10101", "10101", "11001", "10001", "01110", "00000", "00000"],
      ['1'] = ["00100", "01100", "00100", "00100", "00100", "00100", "01110", "00000", "00000"],
      ['2'] = ["01110", "10001", "00001", "00110", "01000", "10000", "11111", "00000", "00000"],
      ['3'] = ["11110", "00001", "00001", "01110", "00001", "00001", "11110", "00000", "00000"],
      ['4'] = ["00010", "00110", "01010", "10010", "11111", "00010", "00010", "00000", "00000"],
      ['5'] = ["11111", "10000", "11110", "00001", "00001", "10001", "01110", "00000", "00000"],
      ['6'] = ["00110", "01000", "10000", "11110", "10001", "10001", "01110", "00000", "00000"],
      ['7'] = ["11111", "00001", "00010", "00100", "01000", "01000", "01000", "00000", "00000"],
      ['8'] = ["01110", "10001", "10001", "01110", "10001", "10001", "01110", "00000", "00000"],
      ['9'] = ["01110", "10001", "10001", "01111", "00001", "00010", "01100", "00000", "00000"],
      [' '] = ["00000", "00000", "00000", "00000", "00000", "00000", "00000", "00000", "00000"],
      ['.'] = ["00000", "00000", "00000", "00000", "00000", "01100", "01100", "00000", "00000"],
      [','] = ["00000", "00000", "00000", "00000", "00000", "01100", "01100", "00100", "01000"],
      ['!'] = ["00100", "00100", "00100", "00100", "00100", "00000", "00100", "00000", "00000"],
      ['?'] = ["01110", "10001", "00010", "00100", "00100", "00000", "00100", "00000", "00000"],
      [':'] = ["00000", "01100", "01100", "00000", "01100", "01100", "00000", "00000", "00000"],
      [';'] = ["00000", "01100", "01100", "00000", "01100", "01100", "00100", "01000", "00000"],
      ['\''] = ["00100", "00100", "01000", "00000", "00000", "00000", "00000", "00000", "00000"],
      ['"'] = ["01010", "01010", "00000", "00000", "00000", "00000", "00000", "00000", "00000"],
      ['-'] = ["00000", "00000", "00000", "11111", "00000", "00000", "00000", "00000", "00000"],
      ['+'] = ["00000", "00100", "00100", "11111", "00100", "00100", "00000", "00000", "00000"],
      ['/'] = ["00001", "00010", "00010", "00100", "01000", "01000", "10000", "00000", "00000"],
      ['('] = ["00010", "00100", "01000", "01000", "01000", "00100", "00010", "00000", "00000"],
      [')'] = ["01000", "00100", "00010", "00010", "00010", "00100", "01000", "00000", "00000"],
      ['_'] = ["00000", "00000", "00000", "00000", "00000", "00000", "00000", "11111", "00000"],
      ['|'] = ["00100", "00100", "00100", "00100", "00100", "00100", "00100", "00100", "00000"],
      ['='] = ["00000", "00000", "11111", "00000", "11111", "00000", "00000", "00000", "00000"],
      ['<'] = ["00010", "00100", "01000", "10000", "01000", "00100", "00010", "00000", "00000"],
      ['>'] = ["01000", "00100", "00010", "00001", "00010", "00100", "01000", "00000", "00000"],
      ['['] = ["01110", "01000", "01000", "01000", "01000", "01000", "01110", "00000", "00000"],
      [']'] = ["01110", "00010", "00010", "00010", "00010", "00010", "01110", "00000", "00000"],
      ['{'] = ["00110", "00100", "00100", "01000", "00100", "00100", "00110", "00000", "00000"],
      ['}'] = ["01100", "00100", "00100", "00010", "00100", "00100", "01100", "00000", "00000"]
    };

    private static readonly string[] FallbackGlyph = ["11111", "10001", "10101", "10001", "10101", "10001", "11111", "00000",
      "00000"];

    public static void DrawString(
      SpriteBatch spriteBatch,
      Texture2D pixelTexture,
      string text,
      int x,
      int y,
      Color color,
      int scale)
    {
      int stepX = (GlyphWidth + LetterSpacing) * scale;
      int stepY = (GlyphHeight + LineSpacing) * scale;

      int cursorX = x;
      int cursorY = y;

      for (int i = 0; i < text.Length; i++)
      {
        char ch = text[i];
        if (ch == '\r')
        {
          continue;
        }

        if (ch == '\n')
        {
          cursorX = x;
          cursorY += stepY;
          continue;
        }

        string[] pattern = ResolveGlyph(ch);
        int rowCount = Math.Min(GlyphHeight, pattern.Length);
        for (int row = 0; row < rowCount; row++)
        {
          string rowBits = pattern[row];
          int colCount = Math.Min(GlyphWidth, rowBits.Length);
          for (int col = 0; col < colCount; col++)
          {
            if (rowBits[col] == '1')
            {
              var pxRect = new Rectangle(
                cursorX + (col * scale),
                cursorY + (row * scale),
                scale,
                scale);
              spriteBatch.Draw(pixelTexture, pxRect, color);
            }
          }
        }
        cursorX += stepX;
      }
    }

    private static string[] ResolveGlyph(char ch)
    {
      if (Glyphs.TryGetValue(ch, out string[]? exact))
      {
        return exact;
      }

      char upper = char.ToUpperInvariant(ch);
      if (Glyphs.TryGetValue(upper, out string[]? upperGlyph))
      {
        return upperGlyph;
      }

      return FallbackGlyph;
    }
  }
}