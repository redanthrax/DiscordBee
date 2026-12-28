namespace MusicBeePlugin;

using DiscordRPC;
using MusicBeePlugin.DiscordTools;
using MusicBeePlugin.UI;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Threading;
using Button = DiscordRPC.Button;
using Timer = System.Timers.Timer;

public sealed class PresenceHost
{
  const string PluginName = "DiscordBee";
  const string Version = "4.1.0";

  private MusicBeeApiClient _mbApiInterface;
  private readonly DiscordClient _discordClient = new DiscordClient();
  private readonly AlbumCover _albumCover = new AlbumCover();
  private readonly object _presenceLock = new object();
  private int _presenceRequest;
  private LayoutHandler _layoutHandler;
  private Settings _settings;
  private SettingsWindow _settingsWindow;
  private readonly Timer _updateTimer = new Timer(300);
  private readonly object _snapshotLock = new object();
  private Dictionary<string, string> _lastSnapshot;
  private bool _closed;

  internal void Attach(PipeLink link)
  {
    _mbApiInterface = new MusicBeeApiClient(link);
  }

  internal string Dispatch(string method, string[] args)
  {
    switch (method)
    {
      case "Initialise":
        Start(args != null && args.Length > 0 ? args[0] : "");
        return "";
      case "Configure":
        if (args != null && args.Length > 0)
        {
          StoreSnapshot(args[0]);
        }

        RunOnUi(Configure);
        return "";
      case "SaveSettings":
        SaveSettings();
        return "";
      case "Close":
        Close((PluginCloseReason)int.Parse(args[0], CultureInfo.InvariantCulture));
        Application.Current.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown()));
        return "";
      case "Uninstall":
        Uninstall();
        Application.Current.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown()));
        return "";
      case "ReceiveNotification":
        if (args != null && args.Length > 1)
        {
          StoreSnapshot(args[1]);
        }

        lock (_presenceLock)
        {
          ReceiveNotification((NotificationType)int.Parse(args[0], CultureInfo.InvariantCulture));
        }
        return "";
      default:
        throw new InvalidOperationException("Unknown host call " + method);
    }
  }

  void RunOnUi(Action action)
  {
    Dispatcher dispatcher = Application.Current.Dispatcher;
    if (dispatcher.CheckAccess())
    {
      action();
    }
    else
    {
      dispatcher.Invoke(action);
    }
  }

  void Start(string storagePath)
  {
    string workingDir = Path.Combine(storagePath ?? "", PluginName);
    string settingsFilePath = Path.Combine(workingDir, PluginName + ".settings");

    _settings = Settings.GetInstance(settingsFilePath);
    _settings.SettingChanged += SettingChangedCallback;

    _discordClient.DiscordId = _settings.DiscordAppId;

    _layoutHandler = new LayoutHandler(new Regex("\\[([^[]+?)\\]"));

    _updateTimer.Elapsed += UpdateTimerElapsedCallback;
    _updateTimer.AutoReset = false;
    _updateTimer.Stop();

    Debug.WriteLine(PluginName + " loaded");
  }

  private void UpdateTimerElapsedCallback(object sender, ElapsedEventArgs e)
  {
    lock (_presenceLock)
    {
      if (_closed)
      {
        return;
      }

      PublishCachedPresence(false);
      _updateTimer.Stop();
    }
  }

  private void SettingChangedCallback(object sender, Settings.SettingChangedEventArgs e)
  {
    if (e.SettingProperty.Equals("DiscordAppId"))
    {
      string discordId = _settings.DiscordAppId;
      ThreadPool.QueueUserWorkItem(delegate
      {
        _discordClient.DiscordId = discordId;
      });
    }
  }

  public string GetVersionString()
  {
    return Version;
  }

  public void Configure()
  {
    if (_settingsWindow == null)
    {
      _settingsWindow = new SettingsWindow(this, _settings);
    }

    WindowActivation.BringToFront(_settingsWindow);
  }

  public void SaveSettings()
  {
    _settings.Save();
    RefreshPresence();
  }

  internal void RefreshPresence()
  {
    if (_settings == null || _mbApiInterface == null || _closed)
    {
      return;
    }

    ThreadPool.QueueUserWorkItem(delegate
    {
      lock (_presenceLock)
      {
        if (_closed)
        {
          return;
        }

        try
        {
          PublishCachedPresence(false);
        }
        catch (Exception ex)
        {
          Debug.WriteLine("DiscordBee presence refresh failed: " + ex);
        }
      }
    });
  }

  public void Close(PluginCloseReason _)
  {
    lock (_presenceLock)
    {
      if (_closed)
      {
        return;
      }

      _closed = true;
      _updateTimer.Stop();
      Interlocked.Increment(ref _presenceRequest);
    }

    _updateTimer.Elapsed -= UpdateTimerElapsedCallback;
    _updateTimer.Dispose();

    lock (_presenceLock)
    {
      _discordClient.Dispose();
      _albumCover.Dispose();
    }
  }

  public void Uninstall()
  {
    Close(PluginCloseReason.UserDisabled);
    _settings.Delete();
  }

  public void ReceiveNotification(NotificationType type)
  {
    if (_closed)
    {
      return;
    }

    Debug.WriteLine("DiscordBee: Received Notification {0}", type);
    Debug.WriteLine("    DiscordRpcClient IsConnected: {0}", _discordClient.IsConnected);

    switch (type)
    {
      case NotificationType.PluginStartup:
        PublishCachedPresence(true);
        break;
      case NotificationType.TrackChanged:
      case NotificationType.PlayStateChanged:
      case NotificationType.VolumeLevelChanged:
        if (!_updateTimer.Enabled)
        {
          _updateTimer.Start();
        }
        break;
    }
  }

  void StoreSnapshot(string payload)
  {
    if (string.IsNullOrEmpty(payload))
    {
      return;
    }

    try
    {
      Dictionary<string, string> snapshot = MetadataSnapshot.Decode(payload);
      if (snapshot.Count == 0)
      {
        return;
      }

      lock (_snapshotLock)
      {
        _lastSnapshot = snapshot;
      }
    }
    catch (Exception ex)
    {
      Debug.WriteLine("DiscordBee snapshot decode failed: " + ex);
    }
  }

  public Dictionary<string, string> GetCachedNowPlayingSnapshot()
  {
    lock (_snapshotLock)
    {
      if (_lastSnapshot == null)
      {
        return new Dictionary<string, string>();
      }

      return new Dictionary<string, string>(_lastSnapshot);
    }
  }

  void PublishCachedPresence(bool skipWhenStopped)
  {
    Dictionary<string, string> metadata = GetCachedNowPlayingSnapshot();
    if (metadata.Count == 0)
    {
      return;
    }

    PlayState playState = PlayState.Undefined;
    string playStateText;
    if (metadata.TryGetValue("PlayState", out playStateText))
    {
      Enum.TryParse(playStateText, out playState);
    }

    if (skipWhenStopped && !_settings.UpdatePresenceWhenStopped && (playState == PlayState.Paused || playState == PlayState.Stopped))
    {
      return;
    }

    UpdateDiscordPresence(playState, metadata);
  }

  void UpdateDiscordPresence(PlayState playState, Dictionary<string, string> metadata)
  {
    Debug.WriteLine("DiscordBee: Updating Presence with PlayState {0}...", playState);
    RichPresence presence = new RichPresence
    {
      Type = _settings.ListeningActivity ? ActivityType.Listening : ActivityType.Playing,
      Assets = new Assets(),
      Timestamps = new Timestamps()
    };

    ApplyButton(presence, metadata);
    presence.State = PadDiscordString(Render(_settings.PresenceState, metadata));
    presence.Details = PadDiscordString(Render(_settings.PresenceDetails, metadata));
    ApplyTimestamps(presence, metadata);
    if (playState == PlayState.Playing || playState == PlayState.Paused || playState == PlayState.Stopped)
    {
      ApplyImages(presence, metadata, playState);
    }

    if (playState == PlayState.Paused || playState == PlayState.Stopped)
    {
      presence.Timestamps.Start = null;
      presence.Timestamps.End = null;
    }

    ApplyParty(presence, metadata);

    if (!_settings.UpdatePresenceWhenStopped && (playState == PlayState.Paused || playState == PlayState.Stopped))
    {
      _discordClient.ClearPresence();
      return;
    }

    PublishPresence(presence, metadata);
  }

  void ApplyButton(RichPresence presence, Dictionary<string, string> metadata)
  {
    List<Button> buttons = new List<Button>();
    if (_settings.ShowButton)
    {
      TryAddButton(buttons, _settings.ButtonLabel, _settings.ButtonUrl, metadata);
    }

    if (_settings.ShowButton2)
    {
      TryAddButton(buttons, _settings.ButtonLabel2, _settings.ButtonUrl2, metadata);
    }

    if (buttons.Count > 0)
    {
      presence.Buttons = buttons.ToArray();
    }
  }

  void TryAddButton(List<Button> buttons, string label, string url, Dictionary<string, string> metadata)
  {
    if (buttons.Count >= 2 || string.IsNullOrWhiteSpace(label))
    {
      return;
    }

    string uri = _layoutHandler.RenderUrl(url, metadata, '\\');
    if (!ValidationHelpers.ValidateUri(uri))
    {
      return;
    }

    string padded = PadDiscordString(label.Trim());
    if (padded.Length > 32)
    {
      padded = padded.Substring(0, 32);
    }

    buttons.Add(new Button
    {
      Label = padded,
      Url = uri
    });
  }

  void ApplyImages(RichPresence presence, Dictionary<string, string> metadata, PlayState playState)
  {
    if (_settings.TextOnly)
    {
      presence.Assets.LargeImageKey = null;
      presence.Assets.LargeImageText = null;
      presence.Assets.SmallImageKey = null;
      presence.Assets.SmallImageText = null;
      return;
    }

    presence.Assets.LargeImageKey = "logo";
    presence.Assets.LargeImageText = PadDiscordString(Render(_settings.LargeImageText, metadata));

    string badge = playState switch
    {
      PlayState.Playing when !_settings.ShowOnlyNonPlayingState => "play",
      PlayState.Paused => "pause",
      PlayState.Stopped => "stop",
      _ => null
    };

    if (_settings.ShowPlayState && badge != null)
    {
      presence.Assets.SmallImageKey = PadDiscordString(badge);
      presence.Assets.SmallImageText = PadDiscordString(Render(_settings.SmallImageText, metadata));
    }
  }

  void ApplyTimestamps(RichPresence presence, Dictionary<string, string> metadata)
  {
    if (!_settings.ShowTime)
    {
      return;
    }

    if (!int.TryParse(metadata.TryGetValue("Duration", out string durationText) ? durationText : "", NumberStyles.Integer, CultureInfo.InvariantCulture, out int duration)
      || !int.TryParse(metadata.TryGetValue("Position", out string positionText) ? positionText : "", NumberStyles.Integer, CultureInfo.InvariantCulture, out int position))
    {
      return;
    }

    if (duration < 0)
    {
      duration = 0;
    }

    if (position < 0)
    {
      position = 0;
    }

    if (position > duration)
    {
      position = duration;
    }

    double now = Math.Round(DateTime.UtcNow.Subtract(DateTime.UnixEpoch).TotalSeconds);
    if (_settings.ShowProgressBar)
    {
      if (duration <= 0)
      {
        return;
      }

      double start = now - Math.Round(position / 1000.0);
      if (start < 0)
      {
        start = 0;
      }

      presence.Timestamps.StartUnixMilliseconds = ToUnixMilliseconds(start);
      presence.Timestamps.EndUnixMilliseconds = ToUnixMilliseconds(start + Math.Round(duration / 1000.0));
      return;
    }

    if (_settings.ShowRemainingTime)
    {
      double end = now + Math.Round((duration - position) / 1000.0);
      if (end < 0)
      {
        return;
      }

      presence.Timestamps.EndUnixMilliseconds = ToUnixMilliseconds(end);
    }
    else
    {
      double start = now - Math.Round(position / 1000.0);
      if (start < 0)
      {
        start = 0;
      }

      presence.Timestamps.StartUnixMilliseconds = ToUnixMilliseconds(start);
    }
  }

  static ulong ToUnixMilliseconds(double unixSeconds)
  {
    return (ulong)Math.Round(unixSeconds * 1000.0);
  }

  void ApplyParty(RichPresence presence, Dictionary<string, string> metadata)
  {
    if (!int.TryParse(Render(_settings.PresenceTrackCnt, metadata), NumberStyles.Integer, CultureInfo.InvariantCulture, out int trackCount)
      || !int.TryParse(Render(_settings.PresenceTrackNo, metadata), NumberStyles.Integer, CultureInfo.InvariantCulture, out int trackNo)
      || trackCount < trackNo || trackCount <= 0 || trackNo <= 0)
    {
      presence.Party = null;
      return;
    }

    presence.Party = new Party
    {
      ID = "aaaa",
      Max = trackCount,
      Size = trackNo
    };
  }

  void PublishPresence(RichPresence presence, Dictionary<string, string> metadata)
  {
    metadata.TryGetValue("AlbumArtist", out string albumArtist);
    metadata.TryGetValue("Artist", out string artist);
    metadata.TryGetValue("Album", out string album);
    metadata.TryGetValue("TrackTitle", out string track);
    string lookupArtist = string.IsNullOrWhiteSpace(albumArtist) ? artist : albumArtist;
    bool textOnly = _settings.TextOnly;
    bool useAlbumArt = _settings.AlbumArt;
    int request = Interlocked.Increment(ref _presenceRequest);

    Task.Run(async () =>
    {
      try
      {
        if (!textOnly && useAlbumArt)
        {
          string cover = await _albumCover.GetCoverUrl(lookupArtist, album, track);
          if (!string.IsNullOrEmpty(cover) && presence.Assets != null)
          {
            presence.Assets.LargeImageKey = cover;
          }
        }

        lock (_presenceLock)
        {
          if (_closed || request != _presenceRequest)
          {
            return;
          }

          _discordClient.SetPresence(presence);
        }
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee presence publish failed: " + ex);
      }
    });
  }

  string Render(string template, Dictionary<string, string> metadata)
  {
    return _layoutHandler.Render(template, metadata, _settings.Separator);
  }

  static string PadDiscordString(string input)
  {
    if (string.IsNullOrEmpty(input))
    {
      return input;
    }

    if (input.Length < 2)
    {
      return input + "\u180E";
    }

    if (Encoding.UTF8.GetByteCount(input) <= 128)
    {
      return input;
    }

    byte[] buffer = new byte[128];
    Encoding.UTF8.GetEncoder().Convert(input.ToCharArray(), 0, input.Length, buffer, 0, buffer.Length, false, out _, out int bytesUsed, out _);
    return Encoding.UTF8.GetString(buffer, 0, bytesUsed);
  }
}
