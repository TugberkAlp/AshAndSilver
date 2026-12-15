namespace RelixEngine;

public enum MouseButton
{
  Left,
  Right
}
public interface IGameInput
{
  int MouseX { get; }
  int MouseY { get; }
  bool IsKeyDown(EngineKey key);
  bool IsMouseButtonDown(MouseButton button);
  bool WasMouseButtonJustPressed(MouseButton button);
  bool WasMouseButtonJustReleased(MouseButton button);
}
