namespace MusicBeePlugin;

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Xml;

[DataContract]
public class Settings
{
  public const string DefaultSeparator = "./-_";
  public const string DefaultLargeImageText = "MusicBee";
  public const string DefaultSmallImageText = "[Volume]%";
  public const string DefaultPresenceState = "[TrackTitle]";
  public const string DefaultPresenceDetails = "[Artist] - [Album]";
  public const string DefaultPresenceTrackCnt = "[TrackCount]";
  public const string DefaultPresenceTrackNo = "[TrackNo]";
  public const string DefaultButtonLabel = "View Last.fm Info";
  public const string DefaultButtonUrl = "https://www.last.fm/music/[Artist]/_/[TrackTitle]";
  public const string DefaultDiscordAppId = "409394531948298250";

  string FilePath { get; set; }
  public bool IsDirty { get; private set; }

  public event EventHandler<SettingChangedEventArgs> SettingChanged;

  [DataMember] string _separator;
  [DataMember] string _largeImageText;
  [DataMember] string _smallImageText;
  [DataMember] string _presenceState;
  [DataMember] string _presenceDetails;
  [DataMember] string _presenceTrackCnt;
  [DataMember] string _presenceTrackNo;
  [DataMember] string _discordAppId;
  [DataMember] bool? _updatePresenceWhenStopped;
  [DataMember] bool? _showTime;
  [DataMember] bool? _showRemainingTime;
  [DataMember] bool? _textOnly;
  [DataMember] bool? _showPlayState;
  [DataMember] bool? _showOnlyNonPlayingState;
  [DataMember] bool? _albumArt;
  [DataMember] string _buttonLabel;
  [DataMember] string _buttonUrl;
  [DataMember] bool? _showButton;
  [DataMember] string _buttonLabel2;
  [DataMember] string _buttonUrl2;
  [DataMember] bool? _showButton2;
  [DataMember] bool? _showProgressBar;
  [DataMember] bool? _listeningActivity;

  public string Separator
  {
    get => _separator ?? DefaultSeparator;
    set => SetIfChanged(Separator, value, () => _separator = value);
  }

  public string LargeImageText
  {
    get => _largeImageText ?? DefaultLargeImageText;
    set => SetIfChanged(LargeImageText, value, () => _largeImageText = value);
  }

  public string SmallImageText
  {
    get => _smallImageText ?? DefaultSmallImageText;
    set => SetIfChanged(SmallImageText, value, () => _smallImageText = value);
  }

  public string PresenceState
  {
    get => _presenceState ?? DefaultPresenceState;
    set => SetIfChanged(PresenceState, value, () => _presenceState = value);
  }

  public string PresenceDetails
  {
    get => _presenceDetails ?? DefaultPresenceDetails;
    set => SetIfChanged(PresenceDetails, value, () => _presenceDetails = value);
  }

  public string PresenceTrackCnt
  {
    get => _presenceTrackCnt ?? DefaultPresenceTrackCnt;
    set => SetIfChanged(PresenceTrackCnt, value, () => _presenceTrackCnt = value);
  }

  public string PresenceTrackNo
  {
    get => _presenceTrackNo ?? DefaultPresenceTrackNo;
    set => SetIfChanged(PresenceTrackNo, value, () => _presenceTrackNo = value);
  }

  public string DiscordAppId
  {
    get => _discordAppId ?? DefaultDiscordAppId;
    set => SetDefaultableString(ref _discordAppId, DiscordAppId, string.IsNullOrWhiteSpace(value) ? null : value, DefaultDiscordAppId);
  }

  public bool UpdatePresenceWhenStopped
  {
    get => _updatePresenceWhenStopped != false;
    set => SetIfChanged(UpdatePresenceWhenStopped, value, () => _updatePresenceWhenStopped = value);
  }

  public bool ShowTime
  {
    get => _showTime == true;
    set => SetIfChanged(ShowTime, value, () => _showTime = value);
  }

  public bool ShowRemainingTime
  {
    get => _showRemainingTime == true;
    set => SetIfChanged(ShowRemainingTime, value, () => _showRemainingTime = value);
  }

  public bool ShowProgressBar
  {
    get => _showProgressBar == true;
    set => SetIfChanged(ShowProgressBar, value, () => _showProgressBar = value);
  }

  public bool ListeningActivity
  {
    get => _listeningActivity == true;
    set => SetIfChanged(ListeningActivity, value, () => _listeningActivity = value);
  }

  public bool TextOnly
  {
    get => _textOnly == true;
    set => SetIfChanged(TextOnly, value, () => _textOnly = value);
  }

  public bool ShowPlayState
  {
    get => _showPlayState == true;
    set => SetIfChanged(ShowPlayState, value, () => _showPlayState = value);
  }

  public bool ShowOnlyNonPlayingState
  {
    get => _showOnlyNonPlayingState == true;
    set => SetIfChanged(ShowOnlyNonPlayingState, value, () => _showOnlyNonPlayingState = value);
  }

  public bool AlbumArt
  {
    get => _albumArt != false;
    set => SetIfChanged(AlbumArt, value, () => _albumArt = value);
  }

  public string ButtonLabel
  {
    get => string.IsNullOrEmpty(_buttonLabel) ? DefaultButtonLabel : _buttonLabel;
    set => SetDefaultableString(ref _buttonLabel, ButtonLabel, value, DefaultButtonLabel);
  }

  public string ButtonUrl
  {
    get => string.IsNullOrEmpty(_buttonUrl) ? DefaultButtonUrl : _buttonUrl;
    set => SetDefaultableString(ref _buttonUrl, ButtonUrl, value, DefaultButtonUrl);
  }

  public bool ShowButton
  {
    get => _showButton == true;
    set => SetIfChanged(ShowButton, value, () => _showButton = value);
  }

  public string ButtonLabel2
  {
    get => _buttonLabel2 ?? "";
    set => SetIfChanged(ButtonLabel2, value ?? "", () => _buttonLabel2 = string.IsNullOrEmpty(value) ? null : value);
  }

  public string ButtonUrl2
  {
    get => _buttonUrl2 ?? "";
    set => SetIfChanged(ButtonUrl2, value ?? "", () => _buttonUrl2 = string.IsNullOrEmpty(value) ? null : value);
  }

  public bool ShowButton2
  {
    get => _showButton2 == true;
    set => SetIfChanged(ShowButton2, value, () => _showButton2 = value);
  }

  public static Settings GetInstance(string filePath)
  {
    Settings settings;
    try
    {
      settings = Load(filePath);
    }
    catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException)
    {
      settings = new Settings();
    }
    catch (Exception e) when (e is IOException || e is XmlException || e is InvalidOperationException)
    {
      Debug.WriteLine("DiscordBee settings load failed: " + e);
      settings = new Settings();
    }

    settings.FilePath = filePath;
    return settings;
  }

  void SetDefaultableString(ref string field, string current, string value, string defaultValue, [CallerMemberName] string propertyName = null)
  {
    if (string.IsNullOrEmpty(value) || value.Equals(defaultValue))
    {
      if (field == null)
      {
        return;
      }

      field = null;
      MarkChanged(propertyName, current, defaultValue);
      return;
    }

    if (current.Equals(value))
    {
      return;
    }

    field = value;
    MarkChanged(propertyName, current, value);
  }

  void SetIfChanged(object current, object value, Action assign, [CallerMemberName] string propertyName = null)
  {
    if (current.Equals(value))
    {
      return;
    }

    assign();
    MarkChanged(propertyName, current, value);
  }

  void MarkChanged(string propertyName, object oldValue, object newValue)
  {
    IsDirty = true;
    SettingChanged?.Invoke(this, new SettingChangedEventArgs
    {
      SettingProperty = propertyName,
      OldValue = oldValue,
      NewValue = newValue
    });
  }

  public void Save()
  {
    if (!IsDirty)
    {
      return;
    }

    string directory = Path.GetDirectoryName(FilePath);
    if (!string.IsNullOrEmpty(directory))
    {
      Directory.CreateDirectory(directory);
    }

    using XmlWriter writer = XmlWriter.Create(FilePath);
    new DataContractSerializer(typeof(Settings)).WriteObject(writer, this);
    writer.Flush();
    IsDirty = false;
  }

  static Settings Load(string filePath)
  {
    using FileStream stream = File.OpenRead(filePath);
    return new DataContractSerializer(typeof(Settings)).ReadObject(stream) as Settings ?? new Settings();
  }

  public void Delete()
  {
    if (File.Exists(FilePath))
    {
      File.Delete(FilePath);
    }

    string directory = Path.GetDirectoryName(FilePath);
    if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
    {
      Directory.Delete(directory, true);
    }

    Clear();
  }

  public void Clear()
  {
    _separator = null;
    _largeImageText = null;
    _smallImageText = null;
    _presenceState = null;
    _presenceDetails = null;
    _presenceTrackCnt = null;
    _presenceTrackNo = null;
    _discordAppId = null;
    _updatePresenceWhenStopped = null;
    _showTime = null;
    _showRemainingTime = null;
    _showProgressBar = null;
    _listeningActivity = null;
    _textOnly = null;
    _showPlayState = null;
    _showOnlyNonPlayingState = null;
    _albumArt = null;
    _buttonLabel = null;
    _buttonUrl = null;
    _showButton = null;
    _buttonLabel2 = null;
    _buttonUrl2 = null;
    _showButton2 = null;
    IsDirty = false;
  }

  public class SettingChangedEventArgs : EventArgs
  {
    public string SettingProperty { get; set; }
    public object OldValue { get; set; }
    public object NewValue { get; set; }
  }
}
