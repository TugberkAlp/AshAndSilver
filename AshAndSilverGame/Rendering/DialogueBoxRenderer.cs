using AshAndSilverGame.Sessions;
using RelixEngine;

namespace AshAndSilverGame.Rendering;

public sealed class DialogueBoxRenderer
{
  private const float BoxWidthRatio = 0.78f;
  private const float BoxHeightRatio = 0.24f;
  private const float BottomMarginRatio = 0.05f;
  private const int MinBoxWidth = 240;
  private const int MinBoxHeight = 84;
  private const int BorderThickness = 2;
  private const int InnerInset = 5;
  private const int NameplateMinWidth = 110;
  private const int NameplatePaddingX = 20;
  private const int NameplateHeight = 28;
  private const int NameplateOffsetX = 16;
  private const int NameplateOverlapY = 14;
  private const int TextScale = 2;
  private const int GlyphBaseWidth = 6;
  private const int TextPaddingX = 24;
  private const int TextPaddingTopWithNameplate = 30;
  private const int TextPaddingTopWithoutNameplate = 18;
  private const int ArrowPixelSize = 2;
  private const int ArrowMarginRight = 18;
  private const int ArrowMarginBottom = 16;

  private static readonly EngineColor OuterSilverBorder = new(148, 158, 176, 255);
  private static readonly EngineColor PanelBackground = new(20, 24, 33, 245);
  private static readonly EngineColor InnerSubtleTrim = new(56, 65, 82, 255);
  private static readonly EngineColor NameplateBackground = new(32, 38, 52, 255);
  private static readonly EngineColor SpeakerTextColor = new(238, 243, 252, 255);
  private static readonly EngineColor DialogueTextColor = new(216, 224, 238, 255);
  private static readonly EngineColor IndicatorAccent = new(205, 216, 236, 255);

  public void Draw(IGameWindow window, DialogueSession session)
  {
    if (!session.IsActive)
    {
      return;
    }

    int boxWidth = Math.Max(MinBoxWidth, (int)(window.Width * BoxWidthRatio));
    int boxHeight = Math.Max(MinBoxHeight, (int)(window.Height * BoxHeightRatio));
    int boxX = (window.Width - boxWidth) / 2;
    int bottomMargin = Math.Max(12, (int)(window.Height * BottomMarginRatio));
    int boxY = window.Height - boxHeight - bottomMargin;

    DrawBorderedPanel(
      window,
      boxX,
      boxY,
      boxWidth,
      boxHeight,
      OuterSilverBorder,
      PanelBackground,
      InnerSubtleTrim);

    string speakerName = session.SpeakerName.Trim();
    bool hasSpeaker = !string.IsNullOrEmpty(speakerName);

    if (hasSpeaker)
    {
      int speakerWidth = speakerName.Length * GlyphBaseWidth * TextScale;
      int nameWidth = Math.Max(NameplateMinWidth, speakerWidth + (NameplatePaddingX * 2));
      int nameX = boxX + NameplateOffsetX;
      int nameY = boxY - NameplateOverlapY;

      DrawBorderedPanel(
        window,
        nameX,
        nameY,
        nameWidth,
        NameplateHeight,
        OuterSilverBorder,
        NameplateBackground,
        InnerSubtleTrim);

      int speakerTextX = nameX + Math.Max(10, (nameWidth - speakerWidth) / 2);
      int speakerTextY = nameY + Math.Max(5, (NameplateHeight - (7 * TextScale)) / 2);
      window.QueueText(speakerName, speakerTextX, speakerTextY, SpeakerTextColor, TextScale);
    }

    int arrowAreaReserve = (ArrowPixelSize * 5) + ArrowMarginRight;
    int textAreaX = boxX + TextPaddingX;
    int textAreaY = boxY + (hasSpeaker ? TextPaddingTopWithNameplate : TextPaddingTopWithoutNameplate);
    int textMaxWidth = Math.Max(32, boxWidth - (TextPaddingX * 2) - arrowAreaReserve);
    string wrappedText = WrapText(session.VisibleText, textMaxWidth, TextScale);
    window.QueueText(wrappedText, textAreaX, textAreaY, DialogueTextColor, TextScale);

    if (session.IsCurrentLineComplete)
    {
      int arrowX = boxX + boxWidth - ArrowMarginRight - (ArrowPixelSize * 3);
      int arrowY = boxY + boxHeight - ArrowMarginBottom - (ArrowPixelSize * 5);
      DrawContinueArrow(window, arrowX, arrowY, ArrowPixelSize, IndicatorAccent);
    }
  }

  private static void DrawContinueArrow(IGameWindow window, int x, int y, int px, EngineColor color)
  {
    // Küçük ve okunaklı sağa bakan piksel ok (>)
    window.QueueRectangle(x, y, px, px, color);
    window.QueueRectangle(x + px, y + px, px, px, color);
    window.QueueRectangle(x + (px * 2), y + (px * 2), px, px, color);
    window.QueueRectangle(x + px, y + (px * 3), px, px, color);
    window.QueueRectangle(x, y + (px * 4), px, px, color);
  }

  private static string WrapText(string text, int maxWidthPx, int scale)
  {
    if (string.IsNullOrEmpty(text))
    {
      return string.Empty;
    }

    int charWidthPx = GlyphBaseWidth * scale;
    int maxCharsPerLine = Math.Max(1, maxWidthPx / Math.Max(1, charWidthPx));

    string[] words = text.Split(' ');
    var lines = new List<string>();
    string currentLine = string.Empty;

    foreach (string word in words)
    {
      if (string.IsNullOrEmpty(currentLine))
      {
        currentLine = word;
        continue;
      }

      string candidate = $"{currentLine} {word}";
      if (candidate.Length <= maxCharsPerLine)
      {
        currentLine = candidate;
      }
      else
      {
        lines.Add(currentLine);
        currentLine = word;
      }
    }

    if (!string.IsNullOrEmpty(currentLine))
    {
      lines.Add(currentLine);
    }

    return string.Join("\n", lines);
  }

  private static void DrawBorderedPanel(
    IGameWindow window,
    int x,
    int y,
    int width,
    int height,
    EngineColor borderColor,
    EngineColor fillColor,
    EngineColor innerBorderColor)
  {
    window.QueueRectangle(x, y, width, height, borderColor);

    int innerX = x + BorderThickness;
    int innerY = y + BorderThickness;
    int innerW = Math.Max(1, width - (BorderThickness * 2));
    int innerH = Math.Max(1, height - (BorderThickness * 2));
    window.QueueRectangle(innerX, innerY, innerW, innerH, fillColor);

    int trimX = x + InnerInset;
    int trimY = y + InnerInset;
    int trimW = width - (InnerInset * 2);
    int trimH = height - (InnerInset * 2);
    if (trimW > 4 && trimH > 4)
    {
      window.QueueRectangle(trimX, trimY, trimW, 1, innerBorderColor);
      window.QueueRectangle(trimX, trimY + trimH - 1, trimW, 1, innerBorderColor);
    }
  }
}