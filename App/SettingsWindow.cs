using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Pranata.Core;
using Forms = System.Windows.Forms;

namespace Pranata;

class SettingsWindow : Window
{
    static readonly (string Name, string Bg, string Header, string Text, string Border)[] Themes =
    {
        ("Midnight", "#171A2B", "#22FFFFFF", "#F4F5FA", "#40FFFFFF"),
        ("Obsidian", "#0D0F14", "#1AFFFFFF", "#E5E7EB", "#33FFFFFF"),
        ("Graphite", "#23262F", "#22FFFFFF", "#F3F4F6", "#44FFFFFF"),
        ("Ocean", "#0F2233", "#264DA3FF", "#EAF4FF", "#554DA3FF"),
        ("Aurora", "#10252B", "#3348E5C2", "#E9FFF9", "#8848E5C2"),
        ("Forest", "#14261C", "#2B34D399", "#ECFDF5", "#6634D399"),
        ("Amber", "#261B0D", "#2AF59E0B", "#FFFBEB", "#66F59E0B"),
        ("Sunset", "#2E161B", "#2DF97316", "#FFF7ED", "#66F97316"),
        ("Rose", "#3A1830", "#33FF7AB6", "#FFF0F7", "#66FF7AB6"),
        ("Lavender", "#211A33", "#2EA78BFA", "#F5F3FF", "#66A78BFA"),
        ("Frost", "#DCE6F2", "#66FFFFFF", "#172033", "#AAFFFFFF"),
        ("Paper", "#FAF9F6", "#11000000", "#222222", "#22000000"),
    };

    static readonly (string Title, string[] Props)[] Sections =
    {
        ("Colors", new[] { nameof(Look.Background), nameof(Look.HeaderColor), nameof(Look.TextColor), nameof(Look.BorderColor) }),
        ("Window & Layout", new[] { nameof(Look.Opacity), nameof(Look.BorderWidth), nameof(Look.CornerRadius), nameof(Look.HeaderHeight), nameof(Look.Shadow) }),
        ("Typography", new[] { nameof(Look.Font), nameof(Look.FontSize), nameof(Look.TitleAlignment) }),
        ("Icons & View", new[] { nameof(Look.IconSize), nameof(Look.Spacing), nameof(Look.ShowLabels), nameof(Look.ListView) }),
        ("Behavior & Hover", new[] { nameof(Look.SingleClickOpen), nameof(Look.HoverFade), nameof(Look.HoverOpacity), nameof(Look.HoverAutoUnroll) }),
    };

    readonly Look look;
    readonly Action apply;
    readonly Action save;
    readonly StackPanel navPanel = new() { Margin = new Thickness(10, 12, 10, 12) };
    readonly StackPanel contentPanel = new() { Margin = new Thickness(20, 18, 20, 20) };
    readonly Dictionary<string, Button> navButtons = new();
    string activeSection = "Themes";

    public SettingsWindow(Look target, Action changed, Action save)
    {
        look = target;
        apply = changed;
        this.save = save;
        Title = "Pranata Settings";
        Icon = AppIcons.WindowIcon;
        Width = 620;
        Height = 560;
        MinWidth = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        FontFamily = new FontFamily("Segoe UI");

        ApplyStyles();

        var titleText = new TextBlock
        {
            Text = "Pranata Settings",
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = FenceWindow.Paint("#E2E8F0"),
            VerticalAlignment = VerticalAlignment.Center
        };
        var closeBtn = new Button
        {
            Content = "\u2715",
            Width = 30,
            Height = 26,
            FontSize = 12,
            Background = Brushes.Transparent,
            Foreground = FenceWindow.Paint("#94A3B8"),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = "Close"
        };
        closeBtn.Click += (_, _) => Close();
        var titleDock = new DockPanel();
        DockPanel.SetDock(closeBtn, Dock.Right);
        titleDock.Children.Add(closeBtn);
        titleDock.Children.Add(titleText);
        var titleBar = new Border
        {
            Background = FenceWindow.Paint("#171C2E"),
            BorderBrush = FenceWindow.Paint("#26FFFFFF"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(14, 14, 0, 0),
            Padding = new Thickness(18, 10, 12, 10),
            Child = titleDock
        };
        titleBar.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };

        var confirmBar = new Border
        {
            Background = FenceWindow.Paint("#171C2E"),
            BorderBrush = FenceWindow.Paint("#26FFFFFF"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            CornerRadius = new CornerRadius(0, 0, 14, 14),
            Padding = new Thickness(18, 11, 18, 11)
        };
        var ok = new Button
        {
            Content = "Save & Close",
            IsDefault = true,
            Padding = new Thickness(20, 7, 20, 7),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = FenceWindow.Paint("#4F46E5"),
            Foreground = Brushes.White,
            BorderBrush = FenceWindow.Paint("#55FFFFFF"),
            BorderThickness = new Thickness(1)
        };
        ok.Click += (_, _) => { this.save(); Close(); };
        confirmBar.Child = ok;

        var sidebar = new Border
        {
            Width = 156,
            Background = FenceWindow.Paint("#131726"),
            BorderBrush = FenceWindow.Paint("#20FFFFFF"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = navPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(sidebar, 0);
        var scroller = new ScrollViewer { Content = contentPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(scroller, 1);
        body.Children.Add(sidebar);
        body.Children.Add(scroller);

        var layout = new DockPanel();
        DockPanel.SetDock(titleBar, Dock.Top);
        DockPanel.SetDock(confirmBar, Dock.Bottom);
        layout.Children.Add(titleBar);
        layout.Children.Add(confirmBar);
        layout.Children.Add(body);

        Content = new Border
        {
            Background = FenceWindow.Paint("#0F121D"),
            BorderBrush = FenceWindow.Paint("#33FFFFFF"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(10),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.5 },
            Child = layout
        };

        Closed += (_, _) => this.save();
        BuildNav();
        ShowSection(activeSection);
    }

    void ApplyStyles()
    {
        const string xaml = """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style TargetType="Button">
                <Setter Property="Background" Value="#1E2438"/>
                <Setter Property="Foreground" Value="#E2E8F0"/>
                <Setter Property="BorderBrush" Value="#33FFFFFF"/>
                <Setter Property="BorderThickness" Value="1"/>
                <Setter Property="Cursor" Value="Hand"/>
                <Setter Property="Padding" Value="12,6"/>
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="Button">
                      <Border x:Name="Bd"
                              Background="{TemplateBinding Background}"
                              BorderBrush="{TemplateBinding BorderBrush}"
                              BorderThickness="{TemplateBinding BorderThickness}"
                              CornerRadius="8"
                              Padding="{TemplateBinding Padding}">
                        <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"
                                          VerticalAlignment="{TemplateBinding VerticalContentAlignment}"/>
                      </Border>
                      <ControlTemplate.Triggers>
                        <Trigger Property="IsMouseOver" Value="True">
                          <Setter TargetName="Bd" Property="Opacity" Value="0.9"/>
                          <Setter TargetName="Bd" Property="BorderBrush" Value="#6648E5C2"/>
                        </Trigger>
                        <Trigger Property="IsPressed" Value="True">
                          <Setter TargetName="Bd" Property="Opacity" Value="0.75"/>
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>

              <Style TargetType="ScrollBar">
                <Setter Property="Width" Value="6"/>
                <Setter Property="MinWidth" Value="6"/>
                <Setter Property="Background" Value="Transparent"/>
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="ScrollBar">
                      <Grid Background="Transparent">
                        <Track x:Name="PART_Track" IsDirectionReversed="True">
                          <Track.DecreaseRepeatButton>
                            <RepeatButton Height="0" Opacity="0" IsHitTestVisible="False"/>
                          </Track.DecreaseRepeatButton>
                          <Track.Thumb>
                            <Thumb>
                              <Thumb.Template>
                                <ControlTemplate TargetType="Thumb">
                                  <Border CornerRadius="3" Background="#4048E5C2" Margin="0,2"/>
                                </ControlTemplate>
                              </Thumb.Template>
                            </Thumb>
                          </Track.Thumb>
                          <Track.IncreaseRepeatButton>
                            <RepeatButton Height="0" Opacity="0" IsHitTestVisible="False"/>
                          </Track.IncreaseRepeatButton>
                        </Track>
                      </Grid>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>

              <Style TargetType="CheckBox">
                <Setter Property="Cursor" Value="Hand"/>
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="CheckBox">
                      <StackPanel Orientation="Horizontal" Background="Transparent">
                        <Border x:Name="Track" Width="34" Height="18" CornerRadius="9"
                                Background="#2A3148" BorderBrush="#33FFFFFF" BorderThickness="1"
                                VerticalAlignment="Center">
                          <Ellipse x:Name="Knob" Width="12" Height="12" Fill="White"
                                   HorizontalAlignment="Left" VerticalAlignment="Center" Margin="2,0"/>
                        </Border>
                        <ContentPresenter Margin="10,0,0,0" VerticalAlignment="Center"/>
                      </StackPanel>
                      <ControlTemplate.Triggers>
                        <Trigger Property="IsChecked" Value="True">
                          <Setter TargetName="Track" Property="Background" Value="#48E5C2"/>
                          <Setter TargetName="Knob" Property="HorizontalAlignment" Value="Right"/>
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>

              <Style TargetType="Slider">
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="Slider">
                      <Grid Height="18" VerticalAlignment="Center">
                        <Border Height="4" CornerRadius="2" Background="#2A3148" VerticalAlignment="Center"/>
                        <Track x:Name="PART_Track">
                          <Track.DecreaseRepeatButton>
                            <RepeatButton Height="4" Opacity="0" Command="{x:Static Slider.DecreaseLarge}"/>
                          </Track.DecreaseRepeatButton>
                          <Track.Thumb>
                            <Thumb Cursor="Hand">
                              <Thumb.Template>
                                <ControlTemplate TargetType="Thumb">
                                  <Ellipse Width="12" Height="12" Fill="#48E5C2"/>
                                </ControlTemplate>
                              </Thumb.Template>
                            </Thumb>
                          </Track.Thumb>
                          <Track.IncreaseRepeatButton>
                            <RepeatButton Height="4" Opacity="0" Command="{x:Static Slider.IncreaseLarge}"/>
                          </Track.IncreaseRepeatButton>
                        </Track>
                      </Grid>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>
            </ResourceDictionary>
            """;
        Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Parse(xaml));
    }

    void BuildNav()
    {
        navPanel.Children.Clear();
        navButtons.Clear();
        var items = new List<string> { "Themes" };
        items.AddRange(Sections.Select(s => s.Title));

        foreach (var name in items)
        {
            var btn = new Button
            {
                Content = name,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 4),
                FontSize = 12.5,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = FenceWindow.Paint("#94A3B8")
            };
            btn.Click += (_, _) => ShowSection(name);
            navButtons[name] = btn;
            navPanel.Children.Add(btn);
        }
    }

    void ShowSection(string section)
    {
        activeSection = section;
        foreach (var (name, btn) in navButtons)
        {
            var selected = name == section;
            btn.Background = selected ? FenceWindow.Paint("#232B45") : Brushes.Transparent;
            btn.Foreground = selected ? FenceWindow.Paint("#48E5C2") : FenceWindow.Paint("#94A3B8");
            btn.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }

        contentPanel.Children.Clear();
        contentPanel.Children.Add(new TextBlock
        {
            Text = section,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            Margin = new Thickness(2, 0, 0, 14)
        });

        var body = new StackPanel();
        if (section == "Themes")
        {
            var wrap = new WrapPanel();
            foreach (var t in Themes)
            {
                var b = new Button
                {
                    Content = t.Name,
                    Width = 104,
                    Padding = new Thickness(10, 9, 10, 9),
                    Margin = new Thickness(0, 0, 8, 8),
                    Background = FenceWindow.Paint(t.Bg),
                    Foreground = FenceWindow.Paint(t.Text),
                    BorderBrush = FenceWindow.Paint(t.Border),
                    BorderThickness = new Thickness(1)
                };
                b.Click += (_, _) =>
                {
                    (look.Background, look.HeaderColor, look.TextColor, look.BorderColor) = (t.Bg, t.Header, t.Text, t.Border);
                    apply();
                };
                wrap.Children.Add(b);
            }
            body.Children.Add(wrap);
        }
        else
        {
            var props = Sections.First(s => s.Title == section).Props.Select(n => typeof(Look).GetProperty(n)!);
            foreach (var p in props) AddControl(body, p);
        }

        contentPanel.Children.Add(new Border
        {
            Background = FenceWindow.Paint("#171C2E"),
            BorderBrush = FenceWindow.Paint("#26FFFFFF"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 14, 16, 12),
            Child = body
        });
    }

    void AddControl(StackPanel host, PropertyInfo p)
    {
        var label = Regex.Replace(p.Name, "(?<=[a-z])([A-Z])", m => " " + m.Value.ToLower());
        var value = p.GetValue(look);
        void Set(object v) { p.SetValue(look, v); apply(); }

        if (value is bool on)
        {
            var c = new CheckBox
            {
                Content = label,
                IsChecked = on,
                Foreground = FenceWindow.Paint("#E2E8F0"),
                FontSize = 12.5,
                Margin = new Thickness(0, 4, 0, 10)
            };
            c.Click += (_, _) => Set(c.IsChecked == true);
            host.Children.Add(c);
            return;
        }

        var row = new Grid { Margin = new Thickness(0, 2, 0, 12) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var caption = new TextBlock
        {
            Text = label,
            FontSize = 12.5,
            Foreground = FenceWindow.Paint("#E2E8F0"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        };
        Grid.SetColumn(caption, 0);
        row.Children.Add(caption);

        if (value is double number)
        {
            var range = p.GetCustomAttribute<SliderAttribute>()!;
            var sliderDock = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            var readout = new TextBlock
            {
                Text = number.ToString("0.##"),
                Width = 38,
                TextAlignment = TextAlignment.Right,
                FontSize = 11.5,
                Foreground = FenceWindow.Paint("#94A3B8"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            var s = new Slider
            {
                Minimum = range.Min,
                Maximum = range.Max,
                Value = number,
                VerticalAlignment = VerticalAlignment.Center
            };
            s.ValueChanged += (_, _) =>
            {
                var v = Math.Round(s.Value, 2);
                readout.Text = v.ToString("0.##");
                Set(v);
            };
            DockPanel.SetDock(readout, Dock.Right);
            sliderDock.Children.Add(readout);
            sliderDock.Children.Add(s);
            Grid.SetColumn(sliderDock, 1);
            row.Children.Add(sliderDock);
        }
        else if (p.PropertyType.IsEnum || p.Name == nameof(Look.Font))
        {
            var c = new ComboBox
            {
                ItemsSource = p.PropertyType.IsEnum
                    ? Enum.GetValues(p.PropertyType)
                    : Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(f => f).ToArray(),
                SelectedItem = value,
                Padding = new Thickness(6, 4, 6, 4)
            };
            c.SelectionChanged += (_, _) => { if (c.SelectedItem is { } v) Set(v); };
            Grid.SetColumn(c, 1);
            row.Children.Add(c);
        }
        else
        {
            var colorDock = new DockPanel();
            var box = new TextBox
            {
                Text = (string)value!,
                Padding = new Thickness(8, 4, 8, 4),
                Background = FenceWindow.Paint("#0F121D"),
                Foreground = Brushes.White,
                BorderBrush = FenceWindow.Paint("#33FFFFFF"),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            var pick = new Button
            {
                Width = 36,
                Padding = new Thickness(0),
                Margin = new Thickness(8, 0, 0, 0),
                Background = FenceWindow.Paint(box.Text),
                BorderBrush = FenceWindow.Paint("#55FFFFFF"),
                BorderThickness = new Thickness(1),
                ToolTip = "Pick a color"
            };
            box.TextChanged += (_, _) =>
            {
                // Ignore half-typed values so they are never saved.
                if (!Regex.IsMatch(box.Text, "^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")) return;
                pick.Background = FenceWindow.Paint(box.Text);
                Set(box.Text);
            };
            pick.Click += (_, _) =>
            {
                using var d = new Forms.ColorDialog { FullOpen = true };
                if (d.ShowDialog() != Forms.DialogResult.OK) return;
                var alpha = box.Text.Length == 9 ? box.Text.Substring(1, 2) : "";
                box.Text = $"#{alpha}{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}";
            };
            DockPanel.SetDock(pick, Dock.Right);
            colorDock.Children.Add(pick);
            colorDock.Children.Add(box);
            Grid.SetColumn(colorDock, 1);
            row.Children.Add(colorDock);
        }

        host.Children.Add(row);
    }
}
