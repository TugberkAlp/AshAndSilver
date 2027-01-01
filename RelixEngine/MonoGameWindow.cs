using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace RelixEngine;

public class MonoGameWindow : IGameWindow
{
  private const double TargetFps = 60.0;

  public int Width { get; }
  public int Height { get; }
  public string Title { get; }
  public EngineColor BackgroundColor { get; set; } = EngineColor.Black;
  public bool IsOpen => _isOpen;
  public bool IsFullscreen => _host?.IsFullscreen ?? _requestedFullscreen;

  private bool _isOpen;
  private bool _requestedFullscreen;
  private InternalMonoGameHost? _host;
  private readonly RenderQueue _renderQueue = new();
  internal readonly MonoGameInput _input = new();
  private readonly ActionInputMapper _actions;

  public IGameInput Input => _input;
  public IActionInput Actions => _actions;

  public MonoGameWindow(string title = "Ash and Silver", int width = 1280, int height = 720)
  {
    Title = title;
    Width = width;
    Height = height;
    _isOpen = false;
    _actions = new ActionInputMapper(_input);
  }

  public void SetFullscreen(bool enabled)
  {
    _requestedFullscreen = enabled;
    _host?.RequestFullscreen(enabled);
  }

  public void Open()
  {
    _isOpen = true;
    _host = new InternalMonoGameHost(this, TargetFps, _requestedFullscreen);
    _host.StartHost();
  }

  public void Close()
  {
    _isOpen = false;
    _host?.Exit();
  }

  public void Tick()
  {
    if (!_isOpen || _host == null)
    {
      return;
    }

    _input.Update();
  }

  public void Present()
  {
    if (!_isOpen || _host == null)
    {
      return;
    }

    _renderQueue.Present();
  }

  public void QueueRectangle(int x, int y, int width, int height, EngineColor color)
  {
    _renderQueue.EnqueueRectangle(x, y, width, height, color);
  }

  public void QueueSprite(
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
    _renderQueue.EnqueueSprite(
      texturePath,
      srcX,
      srcY,
      srcWidth,
      srcHeight,
      dstX,
      dstY,
      dstWidth,
      dstHeight,
      tint);
  }

  public void QueueText(string text, int x, int y, EngineColor color, int scale = 2)
  {
    _renderQueue.EnqueueText(text, x, y, color, scale);
  }

  private sealed class InternalMonoGameHost : Game
  {
    private readonly GraphicsDeviceManager _graphics;
    private readonly MonoGameWindow _owner;
    private readonly Dictionary<string, Texture2D> _textureCache = new();
    private SpriteBatch? _spriteBatch;
    private Texture2D? _pixelTexture;
    private volatile bool _desiredFullscreen;

    public bool IsFullscreen => _graphics.IsFullScreen;

    public InternalMonoGameHost(MonoGameWindow owner, double targetFps, bool initialFullscreen)
    {
      _owner = owner;
      _desiredFullscreen = initialFullscreen;
      _graphics = new GraphicsDeviceManager(this);
      Window.Title = _owner.Title;
      _graphics.PreferredBackBufferWidth = _owner.Width;
      _graphics.PreferredBackBufferHeight = _owner.Height;
      _graphics.IsFullScreen = initialFullscreen;

      // 60 FPS sabit zaman adımı ve VSync senkronu
      IsFixedTimeStep = true;
      TargetElapsedTime = TimeSpan.FromSeconds(1.0 / targetFps);
      _graphics.SynchronizeWithVerticalRetrace = true;
      IsMouseVisible = true;
      Window.TextInput += (_, args) =>
      {
        char ch = args.Character;
        if (char.IsControl(ch))
        {
          return;
        }

        _owner._input.EnqueueTextInput(ch);
      };

      Exiting += (_, _) => _owner.Close();
    }

    public void RequestFullscreen(bool enabled)
    {
      _desiredFullscreen = enabled;
    }

    protected override void LoadContent()
    {
      _spriteBatch = new SpriteBatch(GraphicsDevice);
      _pixelTexture = new Texture2D(GraphicsDevice, 1, 1);
      _pixelTexture.SetData(new[] { Color.White });
      base.LoadContent();
    }

    private string? ResolveTexturePath(string path)
    {
      if (string.IsNullOrWhiteSpace(path))
      {
        return null;
      }

      if (Path.IsPathRooted(path) && File.Exists(path))
      {
        return path;
      }

      string baseCandidate = Path.Combine(AppContext.BaseDirectory, path);
      if (File.Exists(baseCandidate))
      {
        return baseCandidate;
      }

      string normalized = path.Replace("../", string.Empty).Replace("..\\", string.Empty);
      string normalizedCandidate = Path.Combine(AppContext.BaseDirectory, normalized);
      if (File.Exists(normalizedCandidate))
      {
        return normalizedCandidate;
      }

      if (File.Exists(path))
      {
        return path;
      }

      return null;
    }

    private Texture2D? GetOrLoadTexture(string path)
    {
      if (string.IsNullOrWhiteSpace(path))
      {
        return null;
      }

      if (_textureCache.TryGetValue(path, out var cached))
      {
        return cached;
      }

      string? fullPath = ResolveTexturePath(path);
      if (fullPath == null)
      {
        return null;
      }

      using var stream = File.OpenRead(fullPath);
      var texture = Texture2D.FromStream(GraphicsDevice, stream);
      _textureCache[path] = texture;
      return texture;
    }

    public void StartHost()
    {
      Thread thread = new Thread(Run);
      thread.IsBackground = true;
      thread.Start();
    }

    protected override void Draw(GameTime gameTime)
    {
      if (_graphics.IsFullScreen != _desiredFullscreen)
      {
        _graphics.IsFullScreen = _desiredFullscreen;
        _graphics.ApplyChanges();
      }

      var bg = _owner.BackgroundColor;
      GraphicsDevice.Clear(new Color(bg.R, bg.G, bg.B, bg.A));

      if (_spriteBatch != null && _pixelTexture != null)
      {
        _owner._renderQueue.DrawAll(_spriteBatch, _pixelTexture, GetOrLoadTexture);
      }

      base.Draw(gameTime);
    }
  }
}