using System.Diagnostics;
using System.Threading;

namespace RelixEngine;

public abstract class GameEngine
{
  private const double TargetFramesPerSecond = 60.0;
  private const double MillisecondsPerSecond = 1000.0;
  private const double SecondsPerMillisecond = 0.001;
  private const float MaxDeltaTimeSeconds = 0.05f;

  private bool _engineIsRunning;
  private readonly IGameWindow? _gameWindow;

  public GameEngine(IGameWindow? gameWindow = null)
  {
    _gameWindow = gameWindow;
  }

  public void Run()
  {
    _engineIsRunning = true;
    _gameWindow?.Open();
    Initialize();

    double targetFrameMs = MillisecondsPerSecond / TargetFramesPerSecond;
    Stopwatch stopwatch = Stopwatch.StartNew();
    double previousFrameStartMs = stopwatch.Elapsed.TotalMilliseconds;

    while (_engineIsRunning)
    {
      double frameStartMs = stopwatch.Elapsed.TotalMilliseconds;
      double rawDeltaMs = frameStartMs - previousFrameStartMs;
      previousFrameStartMs = frameStartMs;

      _gameWindow?.Tick();
      if (_gameWindow != null && !_gameWindow.IsOpen)
      {
        _engineIsRunning = false;
        break;
      }

      float deltaTime = (float)(rawDeltaMs * SecondsPerMillisecond);
      deltaTime = Math.Min(deltaTime, MaxDeltaTimeSeconds);

      Update(deltaTime);
      Render();
      _gameWindow?.Present();

      double elapsedInFrameMs = stopwatch.Elapsed.TotalMilliseconds - frameStartMs;
      double remainingMs = targetFrameMs - elapsedInFrameMs;

      if (remainingMs > 1.0)
      {
        Thread.Sleep((int)(remainingMs - 0.5));
      }

      // Kalan küsurlu milisaniyeleri spin ile tamamlayarak 60 FPS ritmini koru
      while (stopwatch.Elapsed.TotalMilliseconds - frameStartMs < targetFrameMs)
      {
        Thread.Yield();
      }
    }

    _gameWindow?.Close();
  }

  protected virtual void Initialize()
  {
  }

  protected virtual void Update(float deltaTime)
  {
  }

  protected virtual void Render()
  {
  }

  public void Stop()
  {
    _engineIsRunning = false;
  }
}