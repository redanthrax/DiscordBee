namespace MusicBeePlugin.UI;

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

static class WindowActivation
{
  const int SwRestore = 9;

  public static void BringToFront(Window window)
  {
    if (window.WindowState == WindowState.Minimized)
    {
      window.WindowState = WindowState.Normal;
    }

    window.Show();
    window.Topmost = true;
    window.Activate();

    IntPtr hwnd = new WindowInteropHelper(window).Handle;
    if (hwnd != IntPtr.Zero)
    {
      ShowWindow(hwnd, SwRestore);
      BringWindowToTop(hwnd);
      SetForegroundWindow(hwnd);
    }

    window.Topmost = false;
    window.Focus();
  }

  [DllImport("user32.dll")]
  static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

  [DllImport("user32.dll")]
  static extern bool BringWindowToTop(IntPtr hWnd);

  [DllImport("user32.dll")]
  static extern bool SetForegroundWindow(IntPtr hWnd);
}
