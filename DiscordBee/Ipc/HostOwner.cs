namespace MusicBeePlugin;

using System.Diagnostics;
using System.Globalization;
using System.IO;

static class HostOwner
{
  public static void Write(int hostPid, int musicBeePid)
  {
    File.WriteAllText(FilePath(hostPid), musicBeePid.ToString(CultureInfo.InvariantCulture));
  }

  public static bool TryRead(int hostPid, out int musicBeePid)
  {
    musicBeePid = 0;
    string path = FilePath(hostPid);
    if (!File.Exists(path))
    {
      return false;
    }

    try
    {
      return int.TryParse(File.ReadAllText(path), NumberStyles.Integer, CultureInfo.InvariantCulture, out musicBeePid);
    }
    catch (IOException ex)
    {
      Debug.WriteLine("DiscordBee owner file read failed: " + ex);
      return false;
    }
  }

  public static void Delete(int hostPid)
  {
    try
    {
      string path = FilePath(hostPid);
      if (File.Exists(path))
      {
        File.Delete(path);
      }
    }
    catch (IOException ex)
    {
      Debug.WriteLine("DiscordBee owner file delete failed: " + ex);
    }
  }

  static string FilePath(int hostPid)
  {
    return Path.Combine(Path.GetTempPath(), "DiscordBee-host-" + hostPid.ToString(CultureInfo.InvariantCulture) + ".owner");
  }
}
