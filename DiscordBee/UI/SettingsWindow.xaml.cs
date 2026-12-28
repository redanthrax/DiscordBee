namespace MusicBeePlugin.UI;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

public partial class SettingsWindow : Window
{
  private readonly PresenceHost _parent;
  private readonly Settings _settings;
  private bool _defaultsRestored;
  private bool _updating;

  public SettingsWindow(PresenceHost parent, Settings settings)
  {
    SystemTheme.EnsureApplied();
    _parent = parent;
    _settings = settings;
    InitializeComponent();
    UpdateValues(_settings);
    Title += " (v" + parent.GetVersionString() + ")";
    Closing += OnClosing;
    IsVisibleChanged += OnIsVisibleChanged;
  }

  protected override void OnSourceInitialized(EventArgs e)
  {
    base.OnSourceInitialized(e);
    SystemTheme.ApplyChrome(this);
  }

  private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
  {
    if (IsVisible)
    {
      UpdateValues(_settings);
    }
  }

  private void OnClosing(object sender, CancelEventArgs e)
  {
    if (Application.Current == null || Application.Current.Dispatcher.HasShutdownStarted)
    {
      return;
    }

    e.Cancel = true;
    Dispatcher.BeginInvoke(new Action(Hide));
  }

  private void UpdateValues(Settings settings)
  {
    _updating = true;
    TrackNoText.Text = settings.PresenceTrackNo;
    TrackCntText.Text = settings.PresenceTrackCnt;
    DetailsText.Text = settings.PresenceDetails;
    StateText.Text = settings.PresenceState;
    LargeImageText.Text = settings.LargeImageText;
    SmallImageText.Text = settings.SmallImageText;
    SeparatorText.Text = settings.Separator;
    DiscordAppIdText.Text = settings.DiscordAppId.Equals(Settings.DefaultDiscordAppId) ? "" : settings.DiscordAppId;
    UpdatePresenceWhenStoppedCheck.IsChecked = settings.UpdatePresenceWhenStopped;
    ShowTimeCheck.IsChecked = settings.ShowTime;
    ShowRemainingTimeCheck.IsChecked = settings.ShowRemainingTime;
    TextOnlyCheck.IsChecked = settings.TextOnly;
    ShowPlayStateCheck.IsChecked = settings.ShowPlayState;
    ShowOnlyNonPlayingStateCheck.IsChecked = settings.ShowOnlyNonPlayingState;
    AlbumArtCheck.IsChecked = settings.AlbumArt;
    ButtonLabelText.Text = settings.ButtonLabel;
    ButtonUrlText.Text = settings.ButtonUrl;
    ShowButtonCheck.IsChecked = settings.ShowButton;
    _updating = false;
    ValidateInputs();
  }

  private void Placeholders_Click(object sender, RoutedEventArgs e)
  {
    PlaceholderTableWindow placeholderTableWindow = new PlaceholderTableWindow();
    placeholderTableWindow.Owner = this;
    placeholderTableWindow.UpdateTable(_parent.GetCachedNowPlayingSnapshot());
    WindowActivation.BringToFront(placeholderTableWindow);
  }

  private void RestoreDefaults_Click(object sender, RoutedEventArgs e)
  {
    _settings.Clear();
    UpdateValues(_settings);
    _defaultsRestored = true;
  }

  private void SaveClose_Click(object sender, RoutedEventArgs e)
  {
    if (!ValidateInputs())
    {
      return;
    }

    _settings.PresenceTrackNo = TrackNoText.Text;
    _settings.PresenceTrackCnt = TrackCntText.Text;
    _settings.PresenceDetails = DetailsText.Text;
    _settings.PresenceState = StateText.Text;
    _settings.LargeImageText = LargeImageText.Text;
    _settings.SmallImageText = SmallImageText.Text;
    _settings.Separator = SeparatorText.Text;
    _settings.DiscordAppId = string.IsNullOrWhiteSpace(DiscordAppIdText.Text) ? null : DiscordAppIdText.Text;
    _settings.UpdatePresenceWhenStopped = UpdatePresenceWhenStoppedCheck.IsChecked == true;
    _settings.ShowTime = ShowTimeCheck.IsChecked == true;
    _settings.ShowRemainingTime = ShowRemainingTimeCheck.IsChecked == true;
    _settings.TextOnly = TextOnlyCheck.IsChecked == true;
    _settings.ShowPlayState = ShowPlayStateCheck.IsChecked == true;
    _settings.ShowOnlyNonPlayingState = ShowOnlyNonPlayingStateCheck.IsChecked == true;
    _settings.AlbumArt = AlbumArtCheck.IsChecked == true;
    _settings.ButtonUrl = ButtonUrlText.Text;
    _settings.ButtonLabel = ButtonLabelText.Text;
    _settings.ShowButton = ShowButtonCheck.IsChecked == true;

    if (_defaultsRestored && !_settings.IsDirty)
    {
      _settings.Delete();
      _defaultsRestored = false;
    }

    _settings.Save();
    Hide();
    _parent.RefreshPresence();
  }

  private bool ValidateInputs()
  {
    bool ContainsDigitsOnly(string s)
    {
      foreach (char c in s)
      {
        if (c < '0' || c > '9')
        {
          return false;
        }
      }

      return true;
    }

    bool validateDiscordId()
    {
      if (DiscordAppIdText.Text.Length < 18 || DiscordAppIdText.Text.Length > 19
        || DiscordAppIdText.Text.Equals(Settings.DefaultDiscordAppId)
        || !ContainsDigitsOnly(DiscordAppIdText.Text))
      {
        MarkInvalid(DiscordAppIdText);
        return false;
      }

      ClearMark(DiscordAppIdText);
      return true;
    }

    if (DiscordAppIdText.Text.Length == 0)
    {
      ClearMark(DiscordAppIdText);
    }
    else if (!validateDiscordId())
    {
      return false;
    }

    bool validateUri()
    {
      if (!ValidationHelpers.ValidateUri(ButtonUrlText.Text))
      {
        MarkInvalid(ButtonUrlText);
        return false;
      }

      ClearMark(ButtonUrlText);
      return true;
    }

    if (!validateUri())
    {
      return false;
    }

    ResetErrorIndications();
    return true;
  }

  private static void MarkInvalid(Control control)
  {
    control.SetResourceReference(Control.BorderBrushProperty, "Brush.Error");
    control.SetResourceReference(Control.BackgroundProperty, "Brush.ErrorBackground");
  }

  private static void ClearMark(Control control)
  {
    control.ClearValue(Control.BorderBrushProperty);
    control.ClearValue(Control.BackgroundProperty);
  }

  private void ResetErrorIndications()
  {
    ClearMark(DiscordAppIdText);
    ClearMark(ButtonUrlText);
  }

  private void DiscordAppIdText_TextChanged(object sender, TextChangedEventArgs e)
  {
    if (_updating)
    {
      return;
    }

    ValidateInputs();
  }

  private void ButtonUrlText_TextChanged(object sender, TextChangedEventArgs e)
  {
    if (_updating)
    {
      return;
    }

    ValidateInputs();
  }

}
