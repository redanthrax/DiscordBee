namespace MusicBeePlugin
{
  using System;
  using System.Diagnostics;
  using System.Globalization;
  using System.IO;
  using System.IO.Pipes;
  using System.Runtime.ExceptionServices;
  using System.Threading;
  using System.Windows.Forms;

  public partial class Plugin
  {
    MusicBeeApiInterface _api;
    PipeLink _link;
    Process _host;
    Control _apiMarshal;
    SynchronizationContext _musicBeeContext;
    volatile bool _closing;
    readonly PluginInfo _about = new PluginInfo();

    public PluginInfo Initialise(IntPtr apiInterfacePtr)
    {
      _closing = false;
      CaptureMusicBeeThread();
      _api.Initialise(apiInterfacePtr);
      _about.PluginInfoVersion = PluginInfoVersion;
      _about.Name = "DiscordBee";
      _about.Description = "Update your Discord Profile with the currently playing track";
      _about.Author = "Stefan Lengauer";
      _about.TargetApplication = "";
      _about.Type = PluginType.General;
      _about.VersionMajor = 4;
      _about.VersionMinor = 0;
      _about.Revision = 0;
      _about.MinInterfaceVersion = MinInterfaceVersion;
      _about.MinApiRevision = MinApiRevision;
      _about.ReceiveNotifications = ReceiveNotificationFlags.PlayerEvents;
      _about.ConfigurationPanelHeight = 0;

      KillOrphanHosts();

      string pipeName = "DiscordBee." + Process.GetCurrentProcess().Id + "." + Guid.NewGuid().ToString("N");
      string hostDirectory = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "DiscordBee");
      string hostExe = Path.Combine(hostDirectory, "DiscordBee.Host.exe");
      if (!File.Exists(hostExe))
      {
        throw new FileNotFoundException("DiscordBee host was not found. Copy the DiscordBee folder next to mb_DiscordBee.dll.", hostExe);
      }

      NamedPipeServerStream server = PipeLink.BeginServer(pipeName);
      IAsyncResult pending = server.BeginWaitForConnection(null, null);
      try
      {
        _host = new Process();
        _host.StartInfo.FileName = hostExe;
        _host.StartInfo.Arguments = pipeName + " " + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);
        _host.StartInfo.WorkingDirectory = hostDirectory;
        _host.StartInfo.UseShellExecute = false;
        _host.Start();

        if (!pending.AsyncWaitHandle.WaitOne(15000))
        {
          throw new TimeoutException("The DiscordBee host did not connect. Confirm DiscordBee.Host.exe is in the DiscordBee folder next to mb_DiscordBee.dll.");
        }

        server.EndWaitForConnection(pending);
        _link = PipeLink.Open(server);
        server = null;
        _link.OnRequest = HandleApiCall;
        _link.StartReading();
        _link.Call("Initialise", _api.Setting_GetPersistentStoragePath() ?? "");
      }
      catch
      {
        StopHost();
        if (server != null)
        {
          server.Dispose();
        }

        throw;
      }

      return _about;
    }

    public string GetVersionString()
    {
      return _about.VersionMajor + "." + _about.VersionMinor + "." + _about.Revision;
    }

    public bool Configure(IntPtr _)
    {
      string snapshot = CaptureSnapshot();
      if (_host != null && !_host.HasExited)
      {
        AllowSetForegroundWindow(_host.Id);
      }

      SendHost("Configure", snapshot);
      return true;
    }

    public void SaveSettings()
    {
      CallHost("SaveSettings");
    }

    public void Close(PluginCloseReason reason)
    {
      _closing = true;
      try
      {
        if (_link != null)
        {
          _link.Call("Close", ((int)reason).ToString(CultureInfo.InvariantCulture));
        }
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee host close failed: " + ex);
      }

      StopHost();
    }

    public void Uninstall()
    {
      _closing = true;
      try
      {
        if (_link != null)
        {
          _link.Call("Uninstall");
        }
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee host uninstall failed: " + ex);
      }

      StopHost();
    }

    public void ReceiveNotification(string _, NotificationType type)
    {
      SendHost("ReceiveNotification", ((int)type).ToString(CultureInfo.InvariantCulture), CaptureSnapshot());
    }

    string CaptureSnapshot()
    {
      try
      {
        return MetadataSnapshot.Encode(BuildSnapshot());
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee snapshot capture failed: " + ex);
        return "";
      }
    }

    string HandleApiCall(string method, string[] args)
    {
      if (method == "Ready")
      {
        return "";
      }

      return InvokeOnMusicBeeThread(delegate { return HandleApiCallCore(method, args); });
    }

    void CaptureMusicBeeThread()
    {
      _musicBeeContext = SynchronizationContext.Current;
      try
      {
        _apiMarshal = new Control();
        IntPtr unused = _apiMarshal.Handle;
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee could not create a MusicBee marshal control: " + ex);
        _apiMarshal = null;
      }
    }

    string InvokeOnMusicBeeThread(Func<string> call)
    {
      if (_closing)
      {
        throw new InvalidOperationException("MusicBee is closing.");
      }

      if (IsOnMusicBeeThread())
      {
        return call();
      }

      string result = null;
      Exception error = null;
      using (ManualResetEventSlim done = new ManualResetEventSlim(false))
      {
        SendOrPostCallback invoke = delegate
        {
          try
          {
            result = call();
          }
          catch (Exception ex)
          {
            error = ex;
          }
          finally
          {
            done.Set();
          }
        };

        try
        {
          if (_apiMarshal != null && _apiMarshal.IsHandleCreated)
          {
            _apiMarshal.BeginInvoke(new MethodInvoker(delegate { invoke(null); }));
          }
          else
          {
            _musicBeeContext.Post(invoke, null);
          }
        }
        catch (Exception ex)
        {
          throw new InvalidOperationException("Could not marshal a MusicBee API call onto the MusicBee thread.", ex);
        }

        while (!done.Wait(50))
        {
          if (_closing)
          {
            throw new InvalidOperationException("MusicBee is closing.");
          }
        }
      }

      if (error != null)
      {
        ExceptionDispatchInfo.Capture(error).Throw();
      }

      return result ?? "";
    }

    bool IsOnMusicBeeThread()
    {
      if (_apiMarshal != null && _apiMarshal.IsHandleCreated)
      {
        return !_apiMarshal.InvokeRequired;
      }

      return _musicBeeContext != null && SynchronizationContext.Current == _musicBeeContext;
    }

    string HandleApiCallCore(string method, string[] args)
    {
      switch (method)
      {
        case "Player_GetPlayState":
          return ((int)_api.Player_GetPlayState()).ToString(CultureInfo.InvariantCulture);
        case "GetNowPlayingSnapshot":
          return MetadataSnapshot.Encode(BuildSnapshot());
        default:
          throw new InvalidOperationException("Unknown MusicBee call " + method);
      }
    }

    System.Collections.Generic.Dictionary<string, string> BuildSnapshot()
    {
      System.Collections.Generic.Dictionary<string, string> values = new System.Collections.Generic.Dictionary<string, string>();
      MetaDataType[] tags = (MetaDataType[])Enum.GetValues(typeof(MetaDataType));
      string[] tagValues = null;
      bool bulk = false;
      try
      {
        if (_api.NowPlaying_GetFileTags != null)
        {
          bulk = _api.NowPlaying_GetFileTags(tags, out tagValues);
        }
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee bulk tag snapshot failed: " + ex);
        bulk = false;
        tagValues = null;
      }

      for (int i = 0; i < tags.Length; i++)
      {
        string value = "";
        try
        {
          if (bulk && tagValues != null && i < tagValues.Length)
          {
            value = tagValues[i] ?? "";
          }
          else
          {
            value = _api.NowPlaying_GetFileTag(tags[i]) ?? "";
          }
        }
        catch (Exception ex)
        {
          Debug.WriteLine("DiscordBee tag snapshot failed for " + tags[i] + ": " + ex);
        }

        values[tags[i].ToString()] = value;
      }

      foreach (FilePropertyType field in Enum.GetValues(typeof(FilePropertyType)))
      {
        string value = "";
        try
        {
          value = _api.NowPlaying_GetFileProperty(field) ?? "";
        }
        catch (Exception ex)
        {
          Debug.WriteLine("DiscordBee property snapshot failed for " + field + ": " + ex);
        }

        values[field.ToString()] = value;
      }

      string url = "";
      try
      {
        url = _api.NowPlaying_GetFileUrl() ?? "";
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee file url snapshot failed: " + ex);
      }

      values["Extension"] = Path.GetExtension(url).TrimStart('.').ToUpper();
      values["PlayState"] = ReadSnapshotValue(delegate { return _api.Player_GetPlayState().ToString(); });
      values["Volume"] = ReadSnapshotValue(delegate { return Convert.ToInt32(_api.Player_GetVolume() * 100.0f).ToString(CultureInfo.InvariantCulture); });
      values["Duration"] = ReadSnapshotValue(delegate { return _api.NowPlaying_GetDuration().ToString(CultureInfo.InvariantCulture); });
      values["Position"] = ReadSnapshotValue(delegate { return _api.Player_GetPosition().ToString(CultureInfo.InvariantCulture); });
      return values;
    }

    static string ReadSnapshotValue(Func<string> read)
    {
      try
      {
        return read() ?? "";
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee snapshot value failed: " + ex);
        return "";
      }
    }

    void SendHost(string method, params string[] args)
    {
      if (_link == null)
      {
        return;
      }

      try
      {
        _link.Send(method, args);
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee host send failed: " + ex);
      }
    }

    void CallHost(string method, params string[] args)
    {
      if (_link == null)
      {
        return;
      }

      _link.Call(method, args);
    }

    void KillOrphanHosts()
    {
      int currentPid = Process.GetCurrentProcess().Id;
      foreach (Process process in Process.GetProcessesByName("DiscordBee.Host"))
      {
        try
        {
          if (!HostOwner.TryRead(process.Id, out int musicBeePid))
          {
            continue;
          }

          if (musicBeePid != currentPid && IsProcessRunning(musicBeePid))
          {
            continue;
          }

          process.Kill();
          HostOwner.Delete(process.Id);
        }
        catch (Exception ex)
        {
          Debug.WriteLine("DiscordBee orphan host cleanup failed: " + ex);
        }
        finally
        {
          process.Dispose();
        }
      }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);

    static bool IsProcessRunning(int processId)
    {
      try
      {
        using (Process process = Process.GetProcessById(processId))
        {
          return !process.HasExited;
        }
      }
      catch (ArgumentException)
      {
        return false;
      }
    }

    void StopHost()
    {
      try
      {
        if (_host != null && !_host.HasExited && !_host.WaitForExit(3000))
        {
          _host.Kill();
        }
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee host stop failed: " + ex);
      }

      if (_host != null)
      {
        _host.Dispose();
        _host = null;
      }

      if (_link != null)
      {
        _link.Dispose();
        _link = null;
      }

      if (_apiMarshal != null)
      {
        _apiMarshal.Dispose();
        _apiMarshal = null;
      }
    }
  }
}
