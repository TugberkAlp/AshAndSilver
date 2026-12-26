namespace RelixEngine;

public interface IGameWindow
{
  bool IsOpen { get; }
  EngineColor BackgroundColor { get; set; }
  int Width { get; }
  int Height { get; }
  bool IsFullscreen { get; }
  void SetFullscreen(bool enabled);
  void Open();
  void Close();
  void Tick();
  void Present();
  void QueueRectangle(int x, int y, int width, int height, EngineColor color);
  void QueueSprite(
    string texturePath,
    int srcX,
    int srcY,
    int srcWidth,
    int srcHeight,
    int dstX,
    int dstY,
    int dstWidth,
    int dstHeight,
    EngineColor tint);
  void QueueText(string text, int x, int y, EngineColor color, int scale = 2);
  IGameInput Input { get; }
  IActionInput Actions { get; }
}