namespace MusicBeePlugin.UI;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

public partial class PlaceholderTableWindow : Window
{
  public PlaceholderTableWindow()
  {
    SystemTheme.EnsureApplied();
    InitializeComponent();
  }

  protected override void OnSourceInitialized(EventArgs e)
  {
    base.OnSourceInitialized(e);
    SystemTheme.ApplyChrome(this);
  }

  public void UpdateTable(Dictionary<string, string> newData)
  {
    PlaceholderGrid.ItemsSource = newData.ToList();
  }
}
