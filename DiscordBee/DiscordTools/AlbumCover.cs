namespace MusicBeePlugin.DiscordTools;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Http;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

public sealed class AlbumCover : IDisposable
{
  readonly HttpClient _http = CreateClient();
  readonly ConcurrentDictionary<string, CacheEntry> _cache = new ConcurrentDictionary<string, CacheEntry>();
  bool _disposed;

  public async Task<string> GetCoverUrl(string artist, string album, string track)
  {
    if (string.IsNullOrWhiteSpace(artist))
    {
      return null;
    }

    if (string.IsNullOrWhiteSpace(album) && string.IsNullOrWhiteSpace(track))
    {
      return null;
    }

    EvictExpired();

    string cacheKey = artist + "\n" + (album ?? "") + "\n" + (track ?? "");
    if (_cache.TryGetValue(cacheKey, out CacheEntry cached) && cached.Expires > DateTime.UtcNow)
    {
      return cached.Url;
    }

    string url = null;
    if (!string.IsNullOrWhiteSpace(album))
    {
      url = await DeezerAlbum(artist, album);
      if (string.IsNullOrEmpty(url))
      {
        url = await ItunesAlbum(artist, album);
      }
    }

    if (string.IsNullOrEmpty(url) && !string.IsNullOrWhiteSpace(track))
    {
      url = await DeezerTrack(artist, track);
      if (string.IsNullOrEmpty(url))
      {
        url = await ItunesTrack(artist, track);
      }
    }

    _cache[cacheKey] = new CacheEntry
    {
      Url = url,
      Expires = string.IsNullOrEmpty(url) ? DateTime.UtcNow.AddMinutes(1) : DateTime.UtcNow.AddHours(12)
    };
    return url;
  }

  async Task<string> DeezerAlbum(string artist, string album)
  {
    string body = await Get("https://api.deezer.com/search/album?limit=8&q=" + Query("album", artist, album));
    return body == null ? null : Best(body, "data", artist, album, "title", null);
  }

  async Task<string> DeezerTrack(string artist, string track)
  {
    string body = await Get("https://api.deezer.com/search?limit=8&q=" + Query("track", artist, track));
    return body == null ? null : Best(body, "data", artist, track, "title", "album");
  }

  async Task<string> ItunesAlbum(string artist, string album)
  {
    string body = await Get("https://itunes.apple.com/search?entity=album&limit=8&term=" + Uri.EscapeDataString(artist + " " + album));
    return body == null ? null : Best(body, "results", artist, album, "collectionName", null);
  }

  async Task<string> ItunesTrack(string artist, string track)
  {
    string body = await Get("https://itunes.apple.com/search?entity=song&limit=8&term=" + Uri.EscapeDataString(artist + " " + track));
    return body == null ? null : Best(body, "results", artist, track, "trackName", null);
  }

  static string Query(string field, string artist, string value)
  {
    string q = "artist:\"" + Strip(artist) + "\" " + field + ":\"" + Strip(value) + "\"";
    return Uri.EscapeDataString(q);
  }

  static string Strip(string value)
  {
    return value.Replace("\"", "");
  }

  async Task<string> Get(string url)
  {
    if (_disposed)
    {
      return null;
    }

    try
    {
      return await _http.GetStringAsync(url);
    }
    catch (HttpRequestException ex)
    {
      Debug.WriteLine("DiscordBee album art request failed: " + ex.Message);
      return null;
    }
    catch (TaskCanceledException ex)
    {
      Debug.WriteLine("DiscordBee album art request timed out: " + ex.Message);
      return null;
    }
    catch (ObjectDisposedException ex)
    {
      Debug.WriteLine("DiscordBee album art client was disposed: " + ex.Message);
      return null;
    }
  }

  public void Dispose()
  {
    if (_disposed)
    {
      return;
    }

    _disposed = true;
    _http.Dispose();
  }

  static string Best(string body, string listName, string artist, string wantTitle, string titleProperty, string coverParent)
  {
    try
    {
      using (JsonDocument document = JsonDocument.Parse(body))
      {
        if (!document.RootElement.TryGetProperty(listName, out JsonElement list) || list.ValueKind != JsonValueKind.Array)
        {
          return null;
        }

        string bestUrl = null;
        int bestScore = int.MaxValue;
        foreach (JsonElement item in list.EnumerateArray())
        {
          int score = MatchScore(artist, ArtistOf(item), wantTitle, ReadString(item, titleProperty));
          if (score < 0 || score >= bestScore)
          {
            continue;
          }

          JsonElement coverItem = item;
          if (coverParent != null)
          {
            if (!item.TryGetProperty(coverParent, out coverItem))
            {
              continue;
            }
          }

          string cover = Accept(ArtworkOf(coverItem));
          if (cover == null)
          {
            continue;
          }

          bestUrl = cover;
          bestScore = score;
        }

        return bestUrl;
      }
    }
    catch (JsonException ex)
    {
      Debug.WriteLine("DiscordBee album art response was invalid: " + ex.Message);
      return null;
    }
  }

  static string ArtistOf(JsonElement item)
  {
    if (item.TryGetProperty("artist", out JsonElement artist))
    {
      if (artist.ValueKind == JsonValueKind.Object)
      {
        return ReadString(artist, "name");
      }

      if (artist.ValueKind == JsonValueKind.String)
      {
        return artist.GetString();
      }
    }

    return ReadString(item, "artistName");
  }

  static string ArtworkOf(JsonElement item)
  {
    string deezer = ReadString(item, "cover_xl");
    if (!string.IsNullOrEmpty(deezer))
    {
      return deezer;
    }

    deezer = ReadString(item, "cover_big");
    if (!string.IsNullOrEmpty(deezer))
    {
      return deezer;
    }

    string itunes = ReadString(item, "artworkUrl100");
    if (string.IsNullOrEmpty(itunes))
    {
      return null;
    }

    return itunes.Replace("/100x100bb.", "/600x600bb.");
  }

  static string ReadString(JsonElement item, string name)
  {
    if (!item.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
    {
      return null;
    }

    return value.GetString();
  }

  static int MatchScore(string wantArtist, string gotArtist, string wantTitle, string gotTitle)
  {
    if (!NamesMatch(wantArtist, gotArtist))
    {
      return -1;
    }

    string want = Normalize(wantTitle);
    string got = Normalize(gotTitle);
    if (want.Length == 0 || got.Length == 0)
    {
      return -1;
    }

    if (want == got)
    {
      return 0;
    }

    if (want.Length >= 4 && got.Contains(want))
    {
      return 1 + (got.Length - want.Length);
    }

    if (got.Length >= 4 && want.Contains(got))
    {
      return 1 + (want.Length - got.Length);
    }

    return -1;
  }

  static bool NamesMatch(string left, string right)
  {
    string a = Normalize(left);
    string b = Normalize(right);
    if (a.Length == 0 || b.Length == 0)
    {
      return false;
    }

    if (a == b)
    {
      return true;
    }

    return a.Length >= 4 && b.Length >= 4 && (a.Contains(b) || b.Contains(a));
  }

  static string Normalize(string value)
  {
    if (string.IsNullOrEmpty(value))
    {
      return "";
    }

    StringBuilder builder = new StringBuilder(value.Length);
    foreach (char c in value)
    {
      if (char.IsLetterOrDigit(c))
      {
        builder.Append(char.ToLowerInvariant(c));
      }
    }

    return builder.ToString();
  }

  static string Accept(string url)
  {
    if (string.IsNullOrWhiteSpace(url))
    {
      return null;
    }

    if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
    {
      url = "https://" + url.Substring("http://".Length);
    }

    if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || Encoding.UTF8.GetByteCount(url) > 256)
    {
      return null;
    }

    return url;
  }

  void EvictExpired()
  {
    DateTime now = DateTime.UtcNow;
    foreach (KeyValuePair<string, CacheEntry> entry in _cache)
    {
      if (entry.Value.Expires <= now)
      {
        CacheEntry removed;
        _cache.TryRemove(entry.Key, out removed);
      }
    }
  }

  static HttpClient CreateClient()
  {
    HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
    http.DefaultRequestHeaders.UserAgent.ParseAdd("DiscordBee");
    return http;
  }

  sealed class CacheEntry
  {
    public string Url;
    public DateTime Expires;
  }
}
