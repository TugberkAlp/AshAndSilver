using System.Diagnostics;
using System.Threading;

namespace RelixEngine;

public abstract class GameEngine
{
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

    Stopwatch stopwatch = Stopwatch.StartNew();
    double previousElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds;

    while (_engineIsRunning)
    {
      _gameWindow?.Tick();
      if (_gameWindow != null && !_gameWindow.IsOpen)
      {
        _engineIsRunning = false;
        break;
      }
      double currentElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
      double rawDeltaMilliseconds = currentElapsedMilliseconds - previousElapsedMilliseconds;
      previousElapsedMilliseconds = currentElapsedMilliseconds;

      float deltaTime = (float)(rawDeltaMilliseconds * SecondsPerMillisecond);
      deltaTime = Math.Min(deltaTime, MaxDeltaTimeSeconds);

      Update(deltaTime);
      Render();
      _gameWindow?.Present();

      Thread.Sleep(15);
    }
    _gameWindow?.Close();
  }

  protected virtual void Initialize()
  {
    // Oyun açıldığında bir kez çalışacak başlangıç mantığı buraya yazılır.
  }

  protected virtual void Update(float deltaTime)
  {
    // Oyun her frame çalıştığında çalışacak mantık buraya yazılır.
  }

  protected virtual void Render()
  {
    // Oyun her frame çalıştığında ekrana çizim yapılır.
  }

  public void Stop()
  {
    _engineIsRunning = false;
  }

}
