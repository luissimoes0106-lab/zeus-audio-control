using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace ZeusAudioControl;

public partial class MainWindow
{
    private sealed record MixerEntry(string Id, string Name, string? Path, float Level, bool Mute, float Peak, bool System);

    private void Mixer_Click(object sender, RoutedEventArgs e)
    {
        var (window, body) = BrandWindow("ZEUS Audio Mixer");
        if (sender is FrameworkElement control && Window.GetWindow(control) is { } owner) window.Owner = owner;
        body.Children.Add(BuildMixerPanel());
        window.ShowDialog();
    }

    private StackPanel BuildMixerPanel(bool compact = false)
    {
        var body = new StackPanel();
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        Panel rows = compact ? new StackPanel() : new WrapPanel();
        var channels = new Dictionary<string, (Slider Level, CheckBox Mute, ProgressBar Meter, Func<bool> Pending)>();
        body.Children.Add(status);
        body.Children.Add(new ScrollViewer { Content = rows, MaxHeight = compact ? 179 : 452, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        if (!compact)
        {
            body.Children.Add(new TextBlock { Text = L("Volume geral da saída", "Master output volume"), Margin = new Thickness(0, 12, 0, 0) });
            var master = new Slider { Maximum = 100 };
            System.Windows.Automation.AutomationProperties.SetName(master, L("Volume geral da saída", "Master output volume"));
            master.SetBinding(Slider.ValueProperty, new System.Windows.Data.Binding(nameof(Slider.Value)) { Source = VolumeSlider, Mode = System.Windows.Data.BindingMode.TwoWay });
            body.Children.Add(master);
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(compact ? 1800 : 850) };
        var seen = new HashSet<string>();
        string? displayed = null;
        bool busy = false;
        async Task Refresh()
        {
            if (busy || !body.IsVisible || Window.GetWindow(body)?.WindowState == WindowState.Minimized) return;
            if (_output?.ID is not { } outputId)
            {
                rows.Children.Clear();
                channels.Clear();
                displayed = null;
                status.Text = L("Selecione uma saída do Windows.", "Select a Windows output.");
                return;
            }
            busy = true;
            try
            {
                var preferences = new Dictionary<string, float>(_intelligence.Sessions, StringComparer.OrdinalIgnoreCase);
                var previous = seen.ToHashSet();
                var snapshot = await Task.Run(() => ReadSessions(outputId, preferences, previous));
                if (!body.IsVisible || !string.Equals(_output?.ID, outputId, StringComparison.OrdinalIgnoreCase)) return;
                seen.UnionWith(snapshot.Select(session => outputId + session.Id));
                if (seen.Count > 512)
                {
                    seen.Clear();
                    seen.UnionWith(snapshot.Select(session => outputId + session.Id));
                }
                status.Text = snapshot.Length == 0
                    ? L("Nenhum aplicativo com sessão ativa nesta saída.", "No apps have an active session on this output.")
                    : L($"{snapshot.Length} sessões ativas", $"{snapshot.Length} active sessions");
                var current = compact ? snapshot.Take(4).ToArray() : snapshot.OrderBy(MixerCategory).ToArray();
                var signature = outputId + string.Join("\n", current.Select(session => session.Id + MixerCategory(session)));
                if (signature != displayed && !rows.IsMouseCaptureWithin && !channels.Values.Any(channel => channel.Pending()))
                {
                    displayed = signature;
                    rows.Children.Clear();
                    channels.Clear();
                    foreach (var session in current)
                    {
                        var channel = MixerRow(session, outputId, compact);
                        rows.Children.Add(channel.Card);
                        channels.Add(session.Id, (channel.Level, channel.Mute, channel.Meter, channel.Pending));
                    }
                }
                foreach (var session in current)
                {
                    if (!channels.TryGetValue(session.Id, out var channel)) continue;
                    channel.Meter.Value = session.Peak * 100;
                    if (channel.Pending()) continue;
                    if (!channel.Level.IsKeyboardFocusWithin && !channel.Level.IsMouseCaptureWithin)
                        channel.Level.SetCurrentValue(Slider.ValueProperty, (double)session.Level * 100);
                    channel.Mute.IsChecked = session.Mute;
                }
            }
            catch (Exception error) { if (body.IsVisible) status.Text = error.Message; }
            finally { busy = false; }
        }
        timer.Tick += async (_, _) => await Refresh();
        body.IsVisibleChanged += async (_, _) =>
        {
            if (!body.IsVisible) { timer.Stop(); return; }
            timer.Start();
            await Refresh();
        };
        body.Unloaded += (_, _) => timer.Stop();
        return body;
    }

    private string MixerCategory(MixerEntry entry)
    {
        if (entry.System) return L("Sistema", "System");
        if (entry.Path is not { } path) return L("Outros apps", "Other apps");
        if (_intelligence.Games.Any(rule => string.Equals(rule.Executable, path, StringComparison.OrdinalIgnoreCase)))
            return L("Jogos", "Games");
        if (string.Equals(path, _intelligence.CommunicationsApp, StringComparison.OrdinalIgnoreCase) ||
            _intelligence.VoiceAssociations.Any(rule => string.Equals(rule.Executable, path, StringComparison.OrdinalIgnoreCase)))
            return L("Comunicação", "Communications");
        return entry.Name.ToLowerInvariant() is "spotify" or "vlc" or "wmplayer" or "music.ui" or "mpv"
            ? L("Mídia", "Media") : L("Outros apps", "Other apps");
    }

    private (FrameworkElement Card, Slider Level, CheckBox Mute, ProgressBar Meter, Func<bool> Pending) MixerRow(MixerEntry entry, string endpoint, bool compact)
    {
        var row = new StackPanel();
        var header = new DockPanel();
        if (entry.Path is { } executable)
        {
            try
            {
                using var icon = System.Drawing.Icon.ExtractAssociatedIcon(executable);
                if (icon is not null)
                    header.Children.Add(new Image
                    {
                        Source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(20, 20)),
                        Width = 20, Height = 20, Margin = new Thickness(0, 0, 7, 0), Stretch = Stretch.Uniform
                    });
            }
            catch (Exception error) when (error is IOException or ArgumentException or System.ComponentModel.Win32Exception) { }
        }
        header.Children.Add(new TextBlock { Text = entry.Name, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, ToolTip = entry.Name });
        row.Children.Add(header);
        var level = new Slider { Minimum = 0, Maximum = 100, Value = entry.Level * 100, Height = compact ? 17 : 104,
            Orientation = compact ? Orientation.Horizontal : Orientation.Vertical };
        System.Windows.Automation.AutomationProperties.SetName(level, entry.Name);
        var mute = new CheckBox { Content = L("Silenciar", "Mute"), IsChecked = entry.Mute, FontSize = 12 };
        System.Windows.Automation.AutomationProperties.SetName(mute, $"{L("Silenciar", "Mute")} {entry.Name}");
        var meter = new ProgressBar { Maximum = 100, Value = entry.Peak * 100, Foreground = (Brush)FindResource("Signal"),
            Background = (Brush)FindResource("Surface"), Width = compact ? double.NaN : 6, Height = compact ? 3 : 92,
            Orientation = compact ? Orientation.Horizontal : Orientation.Vertical };
        var value = new TextBlock { FontSize = 12 };
        value.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Slider.Value)) { Source = level, StringFormat = "{0:0}%" });
        if (compact)
        {
            var line = new DockPanel();
            DockPanel.SetDock(value, Dock.Right);
            line.Children.Add(value);
            line.Children.Add(level);
            row.Children.Add(line);
            row.Children.Add(meter);
        }
        else
        {
            row.Children.Add(new TextBlock { Text = MixerCategory(entry), FontSize = 11, Foreground = (Brush)FindResource("Secondary") });
            row.Children.Add(value);
            row.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { meter, level } });
        }
        row.Children.Add(mute);
        var card = new Border { Style = (Style)FindResource("Card"), Child = row, Width = compact ? double.NaN : 131,
            Padding = new Thickness(compact ? 6 : 11), Margin = new Thickness(0, 0, compact ? 0 : 8, 6) };
        var debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        float? requested = null;
        bool writingVolume = false, writingMute = false;
        async Task ApplyVolume()
        {
            debounce.Stop();
            if (writingVolume || requested is not { } volume) return;
            requested = null;
            writingVolume = true;
            try
            {
                await Task.Run(() => ChangeSession(endpoint, entry.Id, volume, null));
                if (entry.Path is { } file && (_intelligence.Sessions.ContainsKey(file) || _intelligence.Sessions.Count < 80))
                {
                    _intelligence.Sessions[file] = volume;
                    _intelligenceDirty = true;
                }
            }
            catch (Exception error) { Footer.Text = error.Message; }
            finally
            {
                writingVolume = false;
                if (requested is not null) debounce.Start();
            }
        }
        debounce.Tick += async (_, _) => await ApplyVolume();
        level.ValueChanged += (_, _) =>
        {
            if (!level.IsKeyboardFocusWithin && !level.IsMouseCaptureWithin) return;
            requested = (float)(level.Value / 100);
            debounce.Stop();
            debounce.Start();
        };
        row.Unloaded += async (_, _) => await ApplyVolume();
        mute.Click += async (_, _) =>
        {
            writingMute = true;
            mute.IsEnabled = false;
            var isMuted = mute.IsChecked == true;
            try { await Task.Run(() => ChangeSession(endpoint, entry.Id, null, isMuted)); }
            catch (Exception error) { Footer.Text = error.Message; }
            finally { writingMute = false; mute.IsEnabled = true; }
        };
        return (card, level, mute, meter, () => requested is not null || writingVolume || writingMute);
    }

    private static MixerEntry[] ReadSessions(string endpoint, Dictionary<string, float> preferences, HashSet<string> seen)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDevice(endpoint);
        var sessions = device.AudioSessionManager.Sessions;
        var result = new List<MixerEntry>();
        for (var i = 0; i < sessions.Count; i++)
        {
            using var session = sessions[i];
            try
            {
                if (session.State != AudioSessionState.AudioSessionStateActive) continue;
                string? path = null;
                var name = session.DisplayName;
                if (session.IsSystemSoundsSession) name = "Windows";
                else
                {
                    try
                    {
                        using var process = Process.GetProcessById((int)session.GetProcessID);
                        name = process.ProcessName;
                        path = process.MainModule?.FileName;
                    }
                    catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
                var id = session.GetSessionInstanceIdentifier;
                var audio = session.SimpleAudioVolume;
                if (path is not null && !seen.Contains(endpoint + id) && preferences.TryGetValue(path, out var saved) && float.IsFinite(saved))
                    audio.Volume = Math.Clamp(saved, 0, 1);
                result.Add(new MixerEntry(id, string.IsNullOrWhiteSpace(name) ? $"PID {session.GetProcessID}" : name, path, audio.Volume, audio.Mute, session.AudioMeterInformation.MasterPeakValue, session.IsSystemSoundsSession));
            }
            catch (System.Runtime.InteropServices.COMException) { }
        }
        return result.OrderBy(session => session.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private static void ChangeSession(string endpoint, string id, float? volume, bool? mute)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDevice(endpoint);
        var sessions = device.AudioSessionManager.Sessions;
        for (var i = 0; i < sessions.Count; i++)
        {
            using var session = sessions[i];
            if (session.GetSessionInstanceIdentifier != id) continue;
            if (volume is { } level) session.SimpleAudioVolume.Volume = Math.Clamp(level, 0, 1);
            if (mute is { } muted) session.SimpleAudioVolume.Mute = muted;
            return;
        }
        throw new InvalidOperationException("Audio session has ended.");
    }
}
