namespace MusicBeePlugin.UI;

using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

public static class SystemTheme
{
  private const int DarkModeAttribute = 20;
  private const int DarkModeAttributeLegacy = 19;
  private const int BackdropAttribute = 38;
  private const int MicaBackdrop = 2;

  private static bool _started;
  private static bool _dark;
  private static bool _highContrast;

  public static void EnsureApplied()
  {
    if (Application.Current == null)
    {
      return;
    }

    if (!_started)
    {
      _started = true;
      string assemblyName = typeof(SystemTheme).Assembly.GetName().Name;
      Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
      {
        Source = new Uri($"pack://application:,,,/{assemblyName};component/UI/Theme.xaml", UriKind.Absolute)
      });
      SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
      SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
      Application.Current.Exit += (_, _) =>
      {
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
      };
    }

    Refresh();
  }

  public static void ApplyChrome(Window window)
  {
    IntPtr hwnd = new WindowInteropHelper(window).Handle;
    if (hwnd == IntPtr.Zero)
    {
      return;
    }

    if (_highContrast)
    {
      window.SetResourceReference(Window.BackgroundProperty, "Brush.Background");
      return;
    }

    int dark = _dark ? 1 : 0;
    if (DwmSetWindowAttribute(hwnd, DarkModeAttribute, ref dark, sizeof(int)) != 0)
    {
      DwmSetWindowAttribute(hwnd, DarkModeAttributeLegacy, ref dark, sizeof(int));
    }

    int backdrop = MicaBackdrop;
    if (DwmSetWindowAttribute(hwnd, BackdropAttribute, ref backdrop, sizeof(int)) == 0)
    {
      window.Background = Brushes.Transparent;
    }
    else
    {
      window.SetResourceReference(Window.BackgroundProperty, "Brush.Background");
    }
  }

  private static void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
  {
    if (e.Category != UserPreferenceCategory.General
      && e.Category != UserPreferenceCategory.Color
      && e.Category != UserPreferenceCategory.VisualStyle)
    {
      return;
    }

    DispatchRefresh();
  }

  private static void OnSystemParametersChanged(object sender, PropertyChangedEventArgs e)
  {
    if (e.PropertyName == nameof(SystemParameters.HighContrast))
    {
      DispatchRefresh();
    }
  }

  private static void DispatchRefresh()
  {
    Application app = Application.Current;
    if (app == null)
    {
      return;
    }

    app.Dispatcher.BeginInvoke(new Action(Refresh));
  }

  private static void Refresh()
  {
    if (Application.Current == null)
    {
      return;
    }

    Palette palette = ReadPalette();
    _dark = palette.Dark;
    _highContrast = palette.HighContrast;
    SetBrush("Brush.Background", palette.Background);
    SetBrush("Brush.Surface", palette.Surface);
    SetBrush("Brush.Control", palette.Control);
    SetBrush("Brush.ControlHover", palette.ControlHover);
    SetBrush("Brush.Stroke", palette.Stroke);
    SetBrush("Brush.Foreground", palette.Foreground);
    SetBrush("Brush.ForegroundSecondary", palette.ForegroundSecondary);
    SetBrush("Brush.Accent", palette.Accent);
    SetBrush("Brush.AccentHover", palette.AccentHover);
    SetBrush("Brush.AccentForeground", palette.AccentForeground);
    SetBrush("Brush.AccentSubtle", palette.AccentSubtle);
    SetBrush("Brush.Error", palette.Error);
    SetBrush("Brush.ErrorBackground", palette.ErrorBackground);

    foreach (Window window in Application.Current.Windows)
    {
      ApplyChrome(window);
    }
  }

  private static void SetBrush(string key, Color color)
  {
    SolidColorBrush brush = new SolidColorBrush(color);
    brush.Freeze();
    Application.Current.Resources[key] = brush;
  }

  private static Palette ReadPalette()
  {
    if (SystemParameters.HighContrast)
    {
      Color accent = SystemColors.HighlightColor;
      return new Palette
      {
        HighContrast = true,
        Dark = Luminance(SystemColors.WindowColor) < 0.5,
        Background = SystemColors.WindowColor,
        Surface = SystemColors.ControlColor,
        Control = SystemColors.ControlColor,
        ControlHover = SystemColors.ControlLightColor,
        Stroke = SystemColors.ControlDarkColor,
        Foreground = SystemColors.WindowTextColor,
        ForegroundSecondary = SystemColors.GrayTextColor,
        Accent = accent,
        AccentHover = accent,
        AccentForeground = SystemColors.HighlightTextColor,
        AccentSubtle = accent,
        Error = SystemColors.WindowTextColor,
        ErrorBackground = SystemColors.WindowColor
      };
    }

    bool dark = !ReadLightTheme();
    Color systemAccent = ReadAccent();
    if (dark)
    {
      Color surface = Color.FromRgb(44, 44, 44);
      Color accent = EnsureContrast(systemAccent, surface, true);
      return new Palette
      {
        Dark = true,
        Background = Color.FromRgb(32, 32, 32),
        Surface = surface,
        Control = Color.FromRgb(51, 51, 51),
        ControlHover = Color.FromRgb(63, 63, 63),
        Stroke = Color.FromRgb(69, 69, 69),
        Foreground = Colors.White,
        ForegroundSecondary = Color.FromRgb(180, 180, 180),
        Accent = accent,
        AccentHover = Mix(accent, Colors.White, 0.14),
        AccentForeground = Luminance(accent) > 0.45 ? Colors.Black : Colors.White,
        AccentSubtle = Color.FromArgb(56, accent.R, accent.G, accent.B),
        Error = Color.FromRgb(255, 153, 164),
        ErrorBackground = Color.FromRgb(59, 30, 34)
      };
    }

    Color lightSurface = Colors.White;
    Color lightAccent = EnsureContrast(systemAccent, lightSurface, false);
    return new Palette
    {
      Background = Color.FromRgb(243, 243, 243),
      Surface = lightSurface,
      Control = Colors.White,
      ControlHover = Color.FromRgb(240, 240, 240),
      Stroke = Color.FromRgb(224, 224, 224),
      Foreground = Color.FromRgb(26, 26, 26),
      ForegroundSecondary = Color.FromRgb(92, 92, 92),
      Accent = lightAccent,
      AccentHover = Mix(lightAccent, Colors.Black, 0.1),
      AccentForeground = Luminance(lightAccent) > 0.45 ? Colors.Black : Colors.White,
      AccentSubtle = Color.FromArgb(40, lightAccent.R, lightAccent.G, lightAccent.B),
      Error = Color.FromRgb(196, 43, 28),
      ErrorBackground = Color.FromRgb(253, 231, 233)
    };
  }

  private static Color EnsureContrast(Color color, Color against, bool lighten)
  {
    Color target = lighten ? Colors.White : Colors.Black;
    Color current = color;
    for (int step = 0; step <= 8 && Contrast(current, against) < 3; step++)
    {
      current = Mix(color, target, step / 8d);
    }

    return current;
  }

  private static double Contrast(Color a, Color b)
  {
    double first = Luminance(a) + 0.05;
    double second = Luminance(b) + 0.05;
    return Math.Max(first, second) / Math.Min(first, second);
  }

  private static bool ReadLightTheme()
  {
    try
    {
      using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
      {
        if (TryGetDword(key, "AppsUseLightTheme", out int light))
        {
          return light != 0;
        }
      }
    }
    catch (Exception ex)
    {
      Debug.WriteLine("DiscordBee theme registry read failed: " + ex);
    }

    return true;
  }

  private static Color ReadAccent()
  {
    try
    {
      using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
      {
        if (TryGetDword(key, "AccentColor", out int value))
        {
          return Color.FromRgb((byte)value, (byte)(value >> 8), (byte)(value >> 16));
        }
      }
    }
    catch (Exception ex)
    {
      Debug.WriteLine("DiscordBee accent registry read failed: " + ex);
    }

    return Color.FromRgb(0, 120, 212);
  }

  private static bool TryGetDword(RegistryKey key, string name, out int value)
  {
    value = 0;
    object raw = key?.GetValue(name);
    if (raw is int number)
    {
      value = number;
      return true;
    }

    if (raw is long wide)
    {
      value = unchecked((int)wide);
      return true;
    }

    return false;
  }

  private static Color Mix(Color from, Color to, double amount)
  {
    byte Channel(byte start, byte end)
    {
      return (byte)Math.Round(start + (end - start) * amount);
    }

    return Color.FromRgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
  }

  private static double Luminance(Color color)
  {
    double Channel(byte value)
    {
      double channel = value / 255d;
      return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }

    return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
  }

  [DllImport("dwmapi.dll")]
  private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

  private struct Palette
  {
    public bool Dark;
    public bool HighContrast;
    public Color Background;
    public Color Surface;
    public Color Control;
    public Color ControlHover;
    public Color Stroke;
    public Color Foreground;
    public Color ForegroundSecondary;
    public Color Accent;
    public Color AccentHover;
    public Color AccentForeground;
    public Color AccentSubtle;
    public Color Error;
    public Color ErrorBackground;
  }
}
