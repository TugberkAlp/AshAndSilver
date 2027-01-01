using System.Collections.Concurrent;
using Microsoft.Xna.Framework.Input;

namespace RelixEngine;

public class MonoGameInput : IGameInput
{
  private readonly ConcurrentQueue<char> _typedChars = new();
  private KeyboardState _currentKeyboardState;
  private MouseState _currentMouseState;
  private MouseState _previousMouseState;

  public int MouseX => _currentMouseState.X;
  public int MouseY => _currentMouseState.Y;
  public void EnqueueTextInput(char ch)
  {
    _typedChars.Enqueue(ch);
  }
  public bool TryDequeueTextInput(out char ch)
  {
    return _typedChars.TryDequeue(out ch);
  }

  public void ClearTextInput()
  {
    while (_typedChars.TryDequeue(out _)) { }
  }
  public void Update()
  {
    _currentKeyboardState = Keyboard.GetState();

    _previousMouseState = _currentMouseState;
    _currentMouseState = Mouse.GetState();
  }

  public bool IsKeyDown(EngineKey key)
  {
    return key switch
    {
      EngineKey.W => _currentKeyboardState.IsKeyDown(Keys.W),
      EngineKey.S => _currentKeyboardState.IsKeyDown(Keys.S),
      EngineKey.A => _currentKeyboardState.IsKeyDown(Keys.A),
      EngineKey.D => _currentKeyboardState.IsKeyDown(Keys.D),
      EngineKey.Space => _currentKeyboardState.IsKeyDown(Keys.Space),
      EngineKey.Escape => _currentKeyboardState.IsKeyDown(Keys.Escape),
      EngineKey.Backspace => _currentKeyboardState.IsKeyDown(Keys.Back),
      EngineKey.Enter => _currentKeyboardState.IsKeyDown(Keys.Enter),
      _ => false
    };
  }

  public bool IsMouseButtonDown(MouseButton button)
  {
    return GetButtonState(_currentMouseState, button) == ButtonState.Pressed;
  }

  public bool WasMouseButtonJustPressed(MouseButton button)
  {
    return GetButtonState(_currentMouseState, button) == ButtonState.Pressed &&
           GetButtonState(_previousMouseState, button) == ButtonState.Released;
  }

  public bool WasMouseButtonJustReleased(MouseButton button)
  {
    return GetButtonState(_currentMouseState, button) == ButtonState.Released &&
           GetButtonState(_previousMouseState, button) == ButtonState.Pressed;
  }

  private static ButtonState GetButtonState(MouseState state, MouseButton button)
  {
    return button switch
    {
      MouseButton.Left => state.LeftButton,
      MouseButton.Right => state.RightButton,
      _ => ButtonState.Released
    };
  }
}