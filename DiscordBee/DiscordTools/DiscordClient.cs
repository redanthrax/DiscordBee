namespace MusicBeePlugin.DiscordTools;

using DiscordRPC;
using DiscordRPC.Logging;
using DiscordRPC.Message;
using System;
using System.Diagnostics;
using System.Threading;

public class DiscordClient : IDisposable
{
  private DiscordRpcClient _discordClient;
  private RichPresence _discordPresence;
  private string _discordId;
  private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

  public string DiscordId
  {
    get => _discordId;
    set
    {
      if (!string.IsNullOrWhiteSpace(value) && value != _discordId)
      {
        _discordId = value;
        Init();
      }
    }
  }

  private bool _isConnected;

  public bool IsConnected
  {
    get => _isConnected;
    private set
    {
      if (value != _isConnected)
      {
        _isConnected = value;
        if (!value)
        {
          Debug.WriteLine("Closing client connection...", "DiscordBee");
          DisposeRpcClient();
        }
      }
    }
  }

  private void Init()
  {
    Debug.WriteLine("Initialising new DiscordClient instance...", "DiscordBee");
    InitDiscordClient();
  }

  private void InitDiscordClient()
  {
    DisposeRpcClient();
    _isConnected = false;
    _discordClient = new DiscordRpcClient(DiscordId, logger: new DebugLogger(LogLevel.Trace));
    _discordClient.OnError += ErrorCallback;
    _discordClient.OnClose += DisconnectedCallback;
    _discordClient.OnReady += ReadyCallback;
    _discordClient.OnConnectionFailed += ConnectionFailedCallback;
    _discordClient.ShutdownOnly = true;
    _discordClient.SkipIdenticalPresence = true;
    _discordClient.Initialize();
  }

  public void SetPresence(RichPresence desired)
  {
    _semaphore.Wait();
    try
    {
      _discordPresence = desired.Clone();
    }
    finally
    {
      _semaphore.Release();
    }

    if (IsConnected)
    {
      UpdatePresence();
    }
    else
    {
      EnsureInit();
    }
  }

  public void ClearPresence()
  {
    if (IsConnected)
    {
      _semaphore.Wait();
      try
      {
        _discordPresence = null;
      }
      finally
      {
        _semaphore.Release();
      }

      _discordClient?.ClearPresence();
    }
  }

  private void EnsureInit()
  {
    if (!IsConnected && DiscordId != null && (_discordClient?.IsDisposed ?? true))
    {
      Init();
    }
  }

  private void UpdatePresence()
  {
    EnsureInit();
    if (_discordClient == null)
    {
      return;
    }

    Debug.WriteLine("Sending Presence update ...", "DiscordBee");
    _discordClient.SetPresence(_discordPresence);
  }

  private void ConnectionFailedCallback(object sender, ConnectionFailedMessage args)
  {
    if (IsConnected)
    {
      IsConnected = false;
    }
  }

  private void ReadyCallback(object sender, ReadyMessage args)
  {
    Debug.WriteLine($"Ready. Connected to Discord Client with User: {args.User.Username}", "DiscordRpc");
    IsConnected = true;
    _semaphore.Wait();
    try
    {
      if (_discordPresence != null)
      {
        UpdatePresence();
      }
    }
    finally
    {
      _semaphore.Release();
    }
  }

  private void ErrorCallback(object sender, ErrorMessage e)
  {
    Debug.WriteLine($"DiscordRpc: ERROR ({e.Code}) {e.Message}");
    if (e.Code == ErrorCode.PipeException || e.Code == ErrorCode.UnknownError)
    {
      IsConnected = false;
    }
  }

  private void DisconnectedCallback(object sender, CloseMessage c)
  {
    Debug.WriteLine("DiscordRpc: Disconnected ({0}) - {1}", c.Code, c.Reason);
    IsConnected = false;
  }

  void DisposeRpcClient()
  {
    DiscordRpcClient client = _discordClient;
    _discordClient = null;
    if (client == null)
    {
      return;
    }

    try
    {
      if (!client.IsDisposed)
      {
        client.ClearPresence();
      }
    }
    catch (Exception ex)
    {
      Debug.WriteLine("DiscordBee Discord clear failed: " + ex);
    }

    try
    {
      client.Dispose();
    }
    catch (Exception ex)
    {
      Debug.WriteLine("DiscordBee Discord dispose failed: " + ex);
    }
  }

  public void Dispose()
  {
    _isConnected = false;
    DisposeRpcClient();
    _semaphore.Dispose();
  }
}

public class DebugLogger : ILogger
{
  public LogLevel Level { get; set; }

  public DebugLogger(LogLevel level)
  {
    Level = level;
  }

  public void Error(string message, params object[] args)
  {
    if (Level > LogLevel.Error)
    {
      return;
    }

    Log(message, args);
  }

  public void Info(string message, params object[] args)
  {
    if (Level > LogLevel.Info)
    {
      return;
    }

    Log(message, args);
  }

  public void Trace(string message, params object[] args)
  {
    if (Level > LogLevel.Trace)
    {
      return;
    }

    Log(message, args);
  }

  public void Warning(string message, params object[] args)
  {
    if (Level > LogLevel.Warning)
    {
      return;
    }

    Log(message, args);
  }

  private void Log(string msg, params object[] args)
  {
    Debug.WriteLine("" + Level.ToString() + ": " + msg, args);
  }
}
