using RelixEngine;

namespace AshAndSilverGame.UI;

public sealed class MenuButton
{
  private readonly Action _onClick;

  public int X { get; set; }
  public int Y { get; set; }
  public int Width { get; set; }
  public int Height { get; set; }
  public string Label { get; }
  public bool IsHovered { get; private set; }

  public MenuButton(string label, int x, int y, int width, int height, Action onClick)
  {
    Label = label ?? string.Empty;
    X = x;
    Y = y;
    Width = width;
    Height = height;
    _onClick = onClick ?? throw new ArgumentNullException(nameof(onClick));
  }

  public bool Contains(int px, int py)
  {
    return px >= X && px < X + Width && py >= Y && py < Y + Height;
  }

  public void Update(IGameInput? input)
  {
    if (input == null)
    {
      IsHovered = false;
      return;
    }

    IsHovered = Contains(input.MouseX, input.MouseY);
    if (IsHovered && input.WasMouseButtonJustPressed(MouseButton.Left))
    {
      _onClick.Invoke();
    }
  }
}