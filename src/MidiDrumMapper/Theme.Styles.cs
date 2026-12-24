using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace MidiDrumMapper;

/// <summary>
/// Control templates for the dark theme. There is no Application (one window per STA thread), so each window parses
/// its own dictionary: templates belong to the thread that creates them, the frozen brushes are shared.
/// Hover and pressed states live inside the templates (TargetName), so a Background or BorderBrush set in code still wins.
/// </summary>
static partial class Theme
{
    /// <summary>Call once per window: <c>Resources = Theme.CreateResources();</c></summary>
    public static ResourceDictionary CreateResources() => (ResourceDictionary)XamlReader.Parse(StylesXaml);

    /// <summary>Dark title bar (Windows 10 20H1+) and graphite caption (Windows 11). Older systems ignore both.</summary>
    public static void UseDarkTitleBar(Window w) => w.SourceInitialized += (_, _) =>
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        int dark = 1;
        DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
        var c = Surface1.Color;
        int caption = c.R | c.G << 8 | c.B << 16; // COLORREF 0x00BBGGRR
        DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
    };

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private static string C(SolidColorBrush b) => b.Color.ToString();

    /// <summary>Monitor column widths (time, ch, type, note, vel); result takes the rest. Shared by the header and the row template.</summary>
    public static readonly double[] MonitorColumns = [84, 40, 80, 84, 40];

    // A property, not a field: partial-class field initialisers across files have no guaranteed order.
    private static string StylesXaml => $$$"""
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

  <Style x:Key="FocusRing">
    <Setter Property="Control.Template">
      <Setter.Value>
        <ControlTemplate><Border Margin="-2" CornerRadius="5" BorderThickness="1" BorderBrush="{{{C(Accent)}}}" SnapsToDevicePixels="True"/></ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Buttons: secondary by default; Primary, Ghost, Danger by key. -->
  <Style TargetType="Button">
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="Background" Value="{{{C(Surface3)}}}"/>
    <Setter Property="BorderBrush" Value="Transparent"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="Height" Value="28"/>
    <Setter Property="Padding" Value="10,0"/>
    <Setter Property="FontSize" Value="13"/>
    <Setter Property="HorizontalContentAlignment" Value="Center"/>
    <Setter Property="VerticalContentAlignment" Value="Center"/>
    <Setter Property="SnapsToDevicePixels" Value="True"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Button">
          <Grid>
            <Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="4"/>
            <Border x:Name="Veil" CornerRadius="4" Background="#FFFFFF" Opacity="0"/>
            <ContentPresenter Margin="{TemplateBinding Padding}" RecognizesAccessKey="False"
                              HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}"/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Veil" Property="Opacity" Value="0.07"/></Trigger>
            <Trigger Property="IsPressed" Value="True"><Setter TargetName="Veil" Property="Opacity" Value="0.14"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key="Primary" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
    <Setter Property="Background" Value="{{{C(Accent)}}}"/>
    <Setter Property="Foreground" Value="#0A1A20"/>
    <Setter Property="FontWeight" Value="SemiBold"/>
  </Style>
  <Style x:Key="Ghost" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{{{C(Fg2)}}}"/>
    <Setter Property="Padding" Value="8,0"/>
    <Style.Triggers>
      <Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="{{{C(Fg)}}}"/></Trigger>
    </Style.Triggers>
  </Style>
  <Style x:Key="Danger" TargetType="Button" BasedOn="{StaticResource Ghost}">
    <Style.Triggers>
      <Trigger Property="IsMouseOver" Value="True">
        <Setter Property="Foreground" Value="{{{C(Bad)}}}"/>
        <Setter Property="Background" Value="{{{C(OutputOff)}}}"/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <!-- Contextual help: a 14 px "i" in a 20 px target (Help.Icon). -->
  <Style x:Key="Help" TargetType="Button">
    <Setter Property="Foreground" Value="{{{C(Muted)}}}"/>
    <Setter Property="Width" Value="20"/>
    <Setter Property="Height" Value="20"/>
    <Setter Property="Cursor" Value="Help"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Button">
          <Grid Background="Transparent">
            <Ellipse Width="14" Height="14" Stroke="{TemplateBinding Foreground}" StrokeThickness="1.2"/>
            <Path Width="14" Height="14" HorizontalAlignment="Center" VerticalAlignment="Center" Data="M7,6.2 L7,10.4 M7,3.6 L7,4.4" Stroke="{TemplateBinding Foreground}" StrokeThickness="1.5"/>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
    <Style.Triggers>
      <Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="{{{C(Fg)}}}"/></Trigger>
      <Trigger Property="IsKeyboardFocused" Value="True"><Setter Property="Foreground" Value="{{{C(Fg)}}}"/></Trigger>
    </Style.Triggers>
  </Style>

  <!-- Page tabs: text with a 2 px accent underline when checked. -->
  <Style x:Key="Tab" TargetType="RadioButton">
    <Setter Property="Foreground" Value="{{{C(Fg2)}}}"/>
    <Setter Property="FontSize" Value="13"/>
    <Setter Property="Height" Value="34"/>
    <Setter Property="Padding" Value="12,0"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="RadioButton">
          <Grid Background="Transparent">
            <ContentPresenter Margin="{TemplateBinding Padding}" VerticalAlignment="Center" RecognizesAccessKey="False"/>
            <Border x:Name="Underline" Height="2" VerticalAlignment="Bottom" Margin="8,0" Background="{{{C(Accent)}}}" Visibility="Hidden"/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsChecked" Value="True">
              <Setter TargetName="Underline" Property="Visibility" Value="Visible"/>
              <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
              <Setter Property="FontWeight" Value="SemiBold"/>
            </Trigger>
            <Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="{{{C(Fg)}}}"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Setup choices (MIDI input rows, mode cards, profiles): a Surface1 box with a radio ring; accent frame when chosen.
       Disabled: no ring, so nothing looks pickable; the text keeps its contrast. -->
  <Style x:Key="Choice" TargetType="RadioButton">
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="FontSize" Value="13"/>
    <Setter Property="Padding" Value="12,0,12,0"/>
    <Setter Property="VerticalContentAlignment" Value="Center"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="RadioButton">
          <Border x:Name="Box" Background="{{{C(Surface1)}}}" BorderBrush="Transparent" BorderThickness="1" CornerRadius="4" Padding="{TemplateBinding Padding}" SnapsToDevicePixels="True">
            <DockPanel>
              <Grid DockPanel.Dock="Left" Width="14" Height="14" Margin="0,0,10,0" VerticalAlignment="{TemplateBinding VerticalContentAlignment}">
                <Ellipse x:Name="Ring" Stroke="{{{C(DividerStrong)}}}" StrokeThickness="1.5"/>
                <Ellipse x:Name="Dot" Width="6" Height="6" Fill="{{{C(Accent)}}}" Visibility="Hidden"/>
              </Grid>
              <ContentPresenter VerticalAlignment="{TemplateBinding VerticalContentAlignment}" RecognizesAccessKey="False"/>
            </DockPanel>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Box" Property="Background" Value="{{{C(Surface2)}}}"/></Trigger>
            <Trigger Property="IsChecked" Value="True">
              <Setter TargetName="Box" Property="BorderBrush" Value="{{{C(Accent)}}}"/>
              <Setter TargetName="Ring" Property="Stroke" Value="{{{C(Accent)}}}"/>
              <Setter TargetName="Dot" Property="Visibility" Value="Visible"/>
            </Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Ring" Property="Visibility" Value="Hidden"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType="CheckBox">
    <Setter Property="Foreground" Value="{{{C(Fg2)}}}"/>
    <Setter Property="FontSize" Value="12"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="CheckBox">
          <StackPanel Orientation="Horizontal" Background="Transparent">
            <Border x:Name="Box" Width="14" Height="14" Margin="0,0,8,0" CornerRadius="3" BorderThickness="1" BorderBrush="{{{C(DividerStrong)}}}" VerticalAlignment="Center" SnapsToDevicePixels="True">
              <Path x:Name="Mark" Data="M2.5,6 L5,8.5 L9.5,3.5" Stroke="{{{C(Accent)}}}" StrokeThickness="1.5" Visibility="Hidden"/>
            </Border>
            <ContentPresenter VerticalAlignment="Center" RecognizesAccessKey="False"/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="{{{C(Fg)}}}"/></Trigger>
            <Trigger Property="IsChecked" Value="True">
              <Setter TargetName="Box" Property="BorderBrush" Value="{{{C(Accent)}}}"/>
              <Setter TargetName="Mark" Property="Visibility" Value="Visible"/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType="ProgressBar">
    <Setter Property="Height" Value="6"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ProgressBar">
          <Grid>
            <Border x:Name="PART_Track" CornerRadius="3" Background="{{{C(Surface3)}}}"/>
            <Border x:Name="PART_Indicator" CornerRadius="3" Background="{{{C(Muted)}}}" HorizontalAlignment="Left"/>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType="TextBox">
    <Setter Property="Background" Value="{{{C(Surface2)}}}"/>
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="BorderBrush" Value="{{{C(Divider)}}}"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="CaretBrush" Value="{{{C(Fg)}}}"/>
    <Setter Property="SelectionBrush" Value="{{{C(Accent)}}}"/>
    <Setter Property="FontSize" Value="13"/>
    <Setter Property="Height" Value="26"/>
    <Setter Property="Padding" Value="5,0"/>
    <Setter Property="VerticalContentAlignment" Value="Center"/>
    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="TextBox">
          <Border x:Name="Box" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="4" SnapsToDevicePixels="True">
            <ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" Focusable="False"
                          HorizontalScrollBarVisibility="Hidden" VerticalScrollBarVisibility="{TemplateBinding VerticalScrollBarVisibility}"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Box" Property="BorderBrush" Value="{{{C(DividerStrong)}}}"/></Trigger>
            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Box" Property="BorderBrush" Value="{{{C(Accent)}}}"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- ComboBox: flat field, graphite popup. -->
  <ControlTemplate x:Key="ComboToggle" TargetType="ToggleButton">
    <Border x:Name="Box" Background="{{{C(Surface2)}}}" BorderBrush="{{{C(Divider)}}}" BorderThickness="1" CornerRadius="4" SnapsToDevicePixels="True">
      <Path HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,0,10,0" Data="M0,0 L4,4 L8,0" Stroke="{{{C(Fg2)}}}" StrokeThickness="1.5"/>
    </Border>
    <ControlTemplate.Triggers>
      <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Box" Property="BorderBrush" Value="{{{C(DividerStrong)}}}"/></Trigger>
      <Trigger Property="IsChecked" Value="True"><Setter TargetName="Box" Property="BorderBrush" Value="{{{C(Accent)}}}"/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate>
  <Style TargetType="ComboBox">
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="FontSize" Value="13"/>
    <Setter Property="Height" Value="28"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ComboBox">
          <Grid>
            <ToggleButton Template="{StaticResource ComboToggle}" Focusable="False" ClickMode="Press"
                          IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"/>
            <ContentPresenter IsHitTestVisible="False" Margin="9,0,26,0" VerticalAlignment="Center" HorizontalAlignment="Left"
                              Content="{TemplateBinding SelectionBoxItem}" ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}"/>
            <Popup x:Name="PART_Popup" Placement="Bottom" VerticalOffset="2" IsOpen="{TemplateBinding IsDropDownOpen}" AllowsTransparency="True" Focusable="False" PopupAnimation="None">
              <Border Background="{{{C(Surface1)}}}" BorderBrush="{{{C(DividerStrong)}}}" BorderThickness="1" CornerRadius="4" Padding="3"
                      MinWidth="{TemplateBinding ActualWidth}" MaxHeight="{TemplateBinding MaxDropDownHeight}">
                <ScrollViewer SnapsToDevicePixels="True"><ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/></ScrollViewer>
              </Border>
            </Popup>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType="ComboBoxItem">
    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="Padding" Value="8,5"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ComboBoxItem">
          <Border x:Name="Row" Background="Transparent" CornerRadius="3" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsSelected" Value="True"><Setter Property="Foreground" Value="{{{C(Accent)}}}"/></Trigger>
            <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="Row" Property="Background" Value="{{{C(Surface3)}}}"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Slider: 4 px track, neutral fill, round thumb that turns accent on hover and drag. -->
  <Style x:Key="TrackSpace" TargetType="RepeatButton">
    <Setter Property="Focusable" Value="False"/>
    <Setter Property="IsTabStop" Value="False"/>
    <Setter Property="Template">
      <Setter.Value><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"/></ControlTemplate></Setter.Value>
    </Setter>
  </Style>
  <Style x:Key="TrackFill" TargetType="RepeatButton" BasedOn="{StaticResource TrackSpace}">
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="RepeatButton">
          <Grid Background="Transparent"><Border Height="4" CornerRadius="2" Background="{{{C(Muted)}}}" VerticalAlignment="Center"/></Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType="Slider">
    <Setter Property="Height" Value="20"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="FocusVisualStyle" Value="{StaticResource FocusRing}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Slider">
          <Grid Background="Transparent">
            <Border Height="4" CornerRadius="2" Background="{{{C(Surface3)}}}" VerticalAlignment="Center"/>
            <Track x:Name="PART_Track">
              <Track.DecreaseRepeatButton><RepeatButton Command="Slider.DecreaseLarge" Style="{StaticResource TrackFill}"/></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Command="Slider.IncreaseLarge" Style="{StaticResource TrackSpace}"/></Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb Width="12" Height="12">
                  <Thumb.Template>
                    <ControlTemplate TargetType="Thumb">
                      <Ellipse x:Name="Knob" Fill="{{{C(Fg)}}}"/>
                      <ControlTemplate.Triggers>
                        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Knob" Property="Fill" Value="{{{C(Accent)}}}"/></Trigger>
                        <Trigger Property="IsDragging" Value="True"><Setter TargetName="Knob" Property="Fill" Value="{{{C(Accent)}}}"/></Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Thin scroll bars, no arrows. -->
  <Style x:Key="ScrollThumb" TargetType="Thumb">
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="Thumb">
          <Border x:Name="Bar" CornerRadius="3" Background="{{{C(DividerStrong)}}}"/>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Bar" Property="Background" Value="{{{C(Muted)}}}"/></Trigger>
            <Trigger Property="IsDragging" Value="True"><Setter TargetName="Bar" Property="Background" Value="{{{C(Fg2)}}}"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType="ScrollBar">
    <Setter Property="Width" Value="10"/>
    <Setter Property="MinWidth" Value="10"/>
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ScrollBar">
          <Track x:Name="PART_Track" IsDirectionReversed="True">
            <Track.DecreaseRepeatButton><RepeatButton Command="ScrollBar.PageUpCommand" Style="{StaticResource TrackSpace}"/></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Command="ScrollBar.PageDownCommand" Style="{StaticResource TrackSpace}"/></Track.IncreaseRepeatButton>
            <Track.Thumb><Thumb Style="{StaticResource ScrollThumb}" Margin="2"/></Track.Thumb>
          </Track>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
    <Style.Triggers>
      <Trigger Property="Orientation" Value="Horizontal">
        <Setter Property="Width" Value="Auto"/>
        <Setter Property="MinWidth" Value="0"/>
        <Setter Property="Height" Value="10"/>
        <Setter Property="MinHeight" Value="10"/>
        <Setter Property="Template">
          <Setter.Value>
            <ControlTemplate TargetType="ScrollBar">
              <Track x:Name="PART_Track">
                <Track.DecreaseRepeatButton><RepeatButton Command="ScrollBar.PageLeftCommand" Style="{StaticResource TrackSpace}"/></Track.DecreaseRepeatButton>
                <Track.IncreaseRepeatButton><RepeatButton Command="ScrollBar.PageRightCommand" Style="{StaticResource TrackSpace}"/></Track.IncreaseRepeatButton>
                <Track.Thumb><Thumb Style="{StaticResource ScrollThumb}" Margin="2"/></Track.Thumb>
              </Track>
            </ControlTemplate>
          </Setter.Value>
        </Setter>
      </Trigger>
    </Style.Triggers>
  </Style>

  <!-- Keyboard focus on a list row (Home, End, arrows): drawn inside the row so it does not cover its neighbours. -->
  <Style x:Key="RowFocus">
    <Setter Property="Control.Template">
      <Setter.Value>
        <ControlTemplate><Border CornerRadius="2" BorderThickness="1" BorderBrush="{{{C(Accent)}}}" SnapsToDevicePixels="True"/></ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType="ListBoxItem">
    <Setter Property="FocusVisualStyle" Value="{StaticResource RowFocus}"/>
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="Padding" Value="6,1"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ListBoxItem">
          <Border x:Name="Row" Background="Transparent" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Row" Property="Background" Value="{{{C(Surface1)}}}"/></Trigger>
            <Trigger Property="IsSelected" Value="True"><Setter TargetName="Row" Property="Background" Value="{{{C(Surface3)}}}"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Context menu (profile menu): graphite popup like the ComboBox, rows highlight in Surface3. -->
  <Style TargetType="ContextMenu">
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="FontSize" Value="13"/>
    <Setter Property="HasDropShadow" Value="False"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="ContextMenu">
          <Border Background="{{{C(Surface1)}}}" BorderBrush="{{{C(DividerStrong)}}}" BorderThickness="1" CornerRadius="4" Padding="3">
            <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle"/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType="MenuItem">
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
    <Setter Property="Template">
      <Setter.Value>
        <ControlTemplate TargetType="MenuItem">
          <Border x:Name="Row" Background="Transparent" CornerRadius="3" Padding="10,5,24,5" MinWidth="150">
            <ContentPresenter ContentSource="Header" RecognizesAccessKey="False"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="Row" Property="Background" Value="{{{C(Surface3)}}}"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType="ToolTip">
    <Setter Property="Background" Value="{{{C(Surface1)}}}"/>
    <Setter Property="Foreground" Value="{{{C(Fg)}}}"/>
    <Setter Property="BorderBrush" Value="{{{C(DividerStrong)}}}"/>
    <Setter Property="FontSize" Value="12"/>
    <Setter Property="Padding" Value="8,4"/>
  </Style>

  <!-- Log row (the Monitor row is drawn by MonitorLine). The tooltip is the row object itself: its ToString() (the full text) is only built when the tooltip opens. -->
  <DataTemplate x:Key="LogRow">
    <Grid Height="18" Background="Transparent" ToolTip="{Binding}">
      <Grid.ColumnDefinitions><ColumnDefinition Width="72"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
      <TextBlock Text="{Binding Time, Mode=OneTime}" FontFamily="{{{Mono.Source}}}" Foreground="{{{C(Muted)}}}" VerticalAlignment="Center"/>
      <TextBlock Grid.Column="1" Text="{Binding Text, Mode=OneTime}" FontFamily="{{{Mono.Source}}}" Foreground="{Binding Brush, Mode=OneTime}" TextTrimming="CharacterEllipsis" VerticalAlignment="Center"/>
    </Grid>
  </DataTemplate>
</ResourceDictionary>
""";
}
