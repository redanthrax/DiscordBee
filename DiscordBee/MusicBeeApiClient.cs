namespace MusicBeePlugin;

using System.Collections.Generic;
using System.Globalization;

public sealed class MusicBeeApiClient
{
  readonly PipeLink _link;

  public MusicBeeApiClient(PipeLink link)
  {
    _link = link;
  }

  public PlayState Player_GetPlayState()
  {
    return (PlayState)int.Parse(_link.Call("Player_GetPlayState"), CultureInfo.InvariantCulture);
  }

  public Dictionary<string, string> GetNowPlayingSnapshot()
  {
    return MetadataSnapshot.Decode(_link.Call("GetNowPlayingSnapshot"));
  }
}
