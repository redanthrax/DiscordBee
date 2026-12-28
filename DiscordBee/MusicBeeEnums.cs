namespace MusicBeePlugin;

public enum NotificationType
{
  PluginStartup = 0,
  TrackChanged = 1,
  PlayStateChanged = 2,
  VolumeLevelChanged = 6
}

public enum PluginCloseReason
{
  MusicBeeClosing = 1,
  UserDisabled = 2,
  StopNoUnload = 3
}

public enum PlayState
{
  Undefined = 0,
  Loading = 1,
  Playing = 3,
  Paused = 6,
  Stopped = 7
}
