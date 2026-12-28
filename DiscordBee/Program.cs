namespace MusicBeePlugin;

using MusicBeePlugin.UI;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;

internal static class Program
{
  static Process _musicBee;

  [STAThread]
  static void Main(string[] args)
  {
    if (args.Length < 1)
    {
      return;
    }

    Application app = new Application
    {
      ShutdownMode = ShutdownMode.OnExplicitShutdown
    };
    SystemTheme.EnsureApplied();

    PipeLink link = PipeLink.Connect(args[0]);
    PresenceHost host = new PresenceHost();
    host.Attach(link);
    link.OnRequest = host.Dispatch;

    int musicBeePid = 0;
    if (args.Length > 1)
    {
      int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out musicBeePid);
    }

    if (musicBeePid != 0)
    {
      HostOwner.Write(Process.GetCurrentProcess().Id, musicBeePid);
    }

    int shutdown = 0;
    Action stop = () =>
    {
      if (Interlocked.Exchange(ref shutdown, 1) != 0)
      {
        return;
      }

      try
      {
        host.Close(PluginCloseReason.MusicBeeClosing);
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee host close failed: " + ex);
      }

      HostOwner.Delete(Process.GetCurrentProcess().Id);
      app.Dispatcher.BeginInvoke(() => app.Shutdown());
    };

    link.Closed += stop;
    WatchMusicBee(args, stop);
    link.StartReading();
    link.Send("Ready");
    app.Run();
  }

  static void WatchMusicBee(string[] args, Action stop)
  {
    if (args.Length < 2)
    {
      return;
    }

    int processId;
    if (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out processId))
    {
      return;
    }

    try
    {
      _musicBee = Process.GetProcessById(processId);
      _musicBee.EnableRaisingEvents = true;
      _musicBee.Exited += (_, _) => stop();
      if (_musicBee.HasExited)
      {
        stop();
      }
    }
    catch (ArgumentException)
    {
      stop();
    }
  }
}
