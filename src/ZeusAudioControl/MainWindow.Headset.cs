using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace ZeusAudioControl;

public partial class MainWindow
{
    private const string DemoHeadsetCatalog = "https://raw.githubusercontent.com/luissimoes0106-lab/zeus-audio-control/feature/h510-dashboard-3d/docs/headset-colors.json";
    private HeadsetAppearanceFile _headsetAppearance = new();
    private (NAudio.CoreAudioApi.MMDevice Device, HeadsetEndpoint Endpoint)[] _headsetOutputs = [];
    private string HeadsetAppearancePath => Path.Combine(Path.GetDirectoryName(_settingsPath)!, "headsets.json");

    private sealed record AppearanceChoice(string Id, string Label);

    private HeadsetEndpoint[] HeadsetEndpoints() =>
        _headsetOutputs.Select(entry => entry.Endpoint).ToArray();

    private HeadsetEndpoint? DisplayedHeadset(IEnumerable<HeadsetEndpoint> endpoints) =>
        _headsetAppearance.ChooseDisplayEndpoint(endpoints,
            _headsetOutputs.FirstOrDefault(entry => ReferenceEquals(entry.Device, _output)).Endpoint?.Id);

    private void InitializeHeadsetVisual()
    {
        try
        {
            if (File.Exists(HeadsetAppearancePath))
                _headsetAppearance = HeadsetAppearanceFile.Load(HeadsetAppearancePath);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Footer.Text = L("Não foi possível ler a aparência do headset.", "Could not load the headset appearance.");
        }
        OverviewPanel.IsVisibleChanged += (_, _) => RefreshHeadsetVisual();
        StateChanged += (_, _) => RefreshHeadsetVisual();
        RefreshHeadsetVisual();
    }

    private void RefreshHeadsetVisual()
    {
        if (!OverviewPanel.IsVisible || WindowState == WindowState.Minimized) return;
        var endpoints = HeadsetEndpoints();
        var endpoint = DisplayedHeadset(endpoints);
        HeadsetCustomize.Content = L("Personalizar headset", "Customize headset");
        HeadsetCustomize.IsEnabled = endpoints.Length > 0;
        HeadsetOrbitHelp.Text = L("Arraste para girar · Home para centralizar", "Drag to rotate · Home to reset");
        HeadsetName.Text = endpoint is null
            ? L("Conecte um headset", "Connect a headset")
            : _headsetAppearance.Get(endpoint.Id).Name?.Trim() is { Length: > 0 } name ? name : endpoint.Label;
        var appearance = _headsetAppearance.Get(endpoint?.Id);
        var model = endpoint is null ? null : _headsetAppearance.DisplayModel(appearance, endpoint.Name);
        var looksLikeHeadset = endpoint is not null &&
            (appearance.Model != "auto" || model?.Variant == HeadsetCatalog.H510 ||
                new[] { "headset", "headphone", "fone" }.Any(word => endpoint.Name.Contains(word, StringComparison.OrdinalIgnoreCase)));
        HeadsetVisual.ShowModel(looksLikeHeadset ? model?.Variant : null,
            looksLikeHeadset ? _headsetAppearance.DisplayColor(appearance) : null);
        HeadsetVisual.Visibility = looksLikeHeadset ? Visibility.Visible : Visibility.Collapsed;
        HeadsetPlaceholder.Visibility = looksLikeHeadset ? Visibility.Collapsed : Visibility.Visible;
        HeadsetOrbitHelp.Visibility = looksLikeHeadset ? Visibility.Visible : Visibility.Collapsed;
        HeadsetModelStatus.Text = model?.Variant == HeadsetCatalog.H510
            ? L("Modelo H510-PRO Wireless", "H510-PRO Wireless model")
            : endpoint is not null && looksLikeHeadset
                ? L("Representação genérica", "Generic representation")
                : "";
    }

    private void SaveHeadsetAppearance(HeadsetAppearanceFile updated)
    {
        ProfileFile.Write(HeadsetAppearancePath, updated);
        _headsetAppearance = updated;
        RefreshHeadsetVisual();
    }

    private void HeadsetCustomize_Click(object sender, RoutedEventArgs e)
    {
        var endpoints = HeadsetEndpoints();
        if (DisplayedHeadset(endpoints) is not { } current) return;
        var (window, body) = BrandWindow(L("Aparência do headset", "Headset appearance"));
        window.Width = 700;
        window.Content = new ScrollViewer { Content = body, MaxHeight = 670, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        body.Children.Clear();

        var device = new ComboBox { ItemsSource = endpoints, DisplayMemberPath = nameof(HeadsetEndpoint.Label), SelectedItem = current };
        var model = new ComboBox { DisplayMemberPath = nameof(AppearanceChoice.Label) };
        var physical = new ComboBox { DisplayMemberPath = nameof(AppearanceChoice.Label) };
        var preview = new ComboBox { DisplayMemberPath = nameof(AppearanceChoice.Label) };
        var name = new TextBox { MaxLength = 56 };
        var shell = new TextBox { MaxLength = 7 };
        var accent = new TextBox { MaxLength = 7 };
        var physicalShell = new TextBox { MaxLength = 7 };
        var physicalAccent = new TextBox { MaxLength = 7 };
        var previewModel = new HeadsetView3D { Height = 210, Margin = new Thickness(0, 0, 0, 10) };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("Secondary") };
        var settings = new StackPanel();
        var columns = new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        var previewCard = new Border { Style = (Style)FindResource("Card"), VerticalAlignment = VerticalAlignment.Top, Child = previewModel, Margin = new Thickness(0, 0, 12, 5), Padding = new Thickness(4) };
        columns.Children.Add(previewCard);
        Grid.SetColumn(settings, 1);
        columns.Children.Add(settings);
        body.Children.Add(columns);

        Field(settings, L("Dispositivo", "Device"), device);
        Field(settings, L("Nome no painel (opcional)", "Dashboard name (optional)"), name);
        Field(settings, L("Modelo 3D", "3D model"), model);
        Field(settings, L("Cor do seu headset", "Your headset color"), physical);
        var customPhysical = ColorRow(physicalShell, physicalAccent);
        settings.Children.Add(customPhysical);
        Field(settings, L("Cor da visualização", "Preview color"), preview);
        var custom = ColorRow(shell, accent);
        settings.Children.Add(custom);

        var actions = new WrapPanel { Margin = new Thickness(0, 7, 0, 8) };
        body.Children.Add(actions);
        PageAction(actions, L("Salvar aparência", "Save appearance"), (_, _) =>
        {
            if (device.SelectedItem is not HeadsetEndpoint selected) return;
            var appearance = CurrentChoice();
            if (!HeadsetCatalog.Hex(appearance.Shell) || !HeadsetCatalog.Hex(appearance.Accent) ||
                !HeadsetCatalog.Hex(appearance.PhysicalShell) || !HeadsetCatalog.Hex(appearance.PhysicalAccent))
            {
                status.Text = L("Use o formato #RRGGBB nas duas cores personalizadas.", "Use #RRGGBB for both custom colors.");
                return;
            }
            try
            {
                SaveHeadsetAppearance(_headsetAppearance.WithDevice(selected.Id, appearance));
                status.Text = L("Aparência salva.", "Appearance saved.");
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { status.Text = error.Message; }
        });
        PageAction(actions, L("Recentrar 3D", "Reset 3D"), (_, _) => previewModel.ResetView());

        var catalogPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        var url = new TextBox { Text = DemoHeadsetCatalog, MaxLength = 512 };
        Field(catalogPanel, L("Link HTTPS de um catálogo JSON", "HTTPS link to a JSON catalog"), url);
        catalogPanel.Children.Add(new TextBlock
        {
            Text = L("Os catálogos ficam salvos para uso offline. As cores afetam somente a visualização.", "Catalogs are saved offline. Colors only affect the preview."),
            Foreground = (Brush)FindResource("Secondary"), TextWrapping = TextWrapping.Wrap
        });
        var imports = new WrapPanel();
        catalogPanel.Children.Add(imports);
        body.Children.Add(new Border { Style = (Style)FindResource("Card"), Child = catalogPanel });
        body.Children.Add(status);
        var lifetime = new CancellationTokenSource();
        window.Closed += (_, _) => lifetime.Cancel();
        PageAction(imports, L("Importar JSON", "Import JSON"), (_, _) =>
        {
            var dialog = new OpenFileDialog { Filter = "ZEUS headset catalog (*.json)|*.json" };
            if (dialog.ShowDialog(window) != true) return;
            try
            {
                using var source = File.OpenRead(dialog.FileName);
                Import(HeadsetCatalog.Read(source));
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { status.Text = error.Message; }
        });
        PageAction(imports, L("Buscar opções no site", "Fetch options from website"), async (_, _) =>
        {
            if (!Uri.TryCreate(url.Text.Trim(), UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps ||
                address.IsLoopback || address.UserInfo.Length != 0)
            {
                status.Text = L("Informe um link HTTPS direto para o JSON do catálogo.", "Enter a direct HTTPS link to the catalog JSON.");
                return;
            }
            imports.IsEnabled = false;
            status.Text = L("Buscando catálogo…", "Fetching catalog…");
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(12));
                using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
                using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > HeadsetCatalog.MaximumBytes)
                    throw new InvalidDataException("O catálogo excede o limite de 16 KiB.");
                await using var source = await response.Content.ReadAsStreamAsync(timeout.Token);
                var catalog = await HeadsetCatalog.ReadAsync(source, timeout.Token);
                if (!lifetime.IsCancellationRequested) Import(catalog);
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                if (!lifetime.IsCancellationRequested)
                    status.Text = error is InvalidDataException ? error.Message :
                        L("Não foi possível baixar o catálogo. Confira o link ou importe um arquivo JSON.", "Could not download the catalog. Check the link or import a JSON file.");
            }
            finally { imports.IsEnabled = !lifetime.IsCancellationRequested; }
        });

        device.SelectionChanged += (_, _) => LoadSelection();
        foreach (var box in new[] { model, physical, preview }) box.SelectionChanged += (_, _) => Repaint();
        foreach (var field in new[] { shell, accent, physicalShell, physicalAccent }) field.TextChanged += (_, _) => Repaint();
        LoadSelection();
        window.ShowDialog();

        void Field(Panel parent, string label, Control control)
        {
            parent.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 3) });
            control.Margin = new Thickness(0, 0, 0, 7);
            AutomationProperties.SetName(control, label);
            parent.Children.Add(control);
        }

        UniformGrid ColorRow(TextBox shellBox, TextBox accentBox)
        {
            var row = new UniformGrid { Columns = 2 };
            var first = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            var second = new StackPanel();
            Field(first, L("Cor principal (#RRGGBB)", "Shell color (#RRGGBB)"), shellBox);
            Field(second, L("Cor do detalhe (#RRGGBB)", "Accent color (#RRGGBB)"), accentBox);
            row.Children.Add(first);
            row.Children.Add(second);
            return row;
        }

        static string SelectedId(ComboBox box, string fallback) => (box.SelectedItem as AppearanceChoice)?.Id ?? fallback;

        void Choices(ComboBox box, IEnumerable<AppearanceChoice> values, string selected)
        {
            var list = values.ToArray();
            box.ItemsSource = list;
            box.SelectedItem = list.FirstOrDefault(item => item.Id == selected) ?? list[0];
        }

        HeadsetAppearance CurrentChoice() => new(SelectedId(model, "auto"), SelectedId(physical, "factory"),
            SelectedId(preview, "physical"), ReadHex(shell, "#24252B", preview), ReadHex(accent, "#ED173C", preview), name.Text.Trim(),
            ReadHex(physicalShell, "#24252B", physical), ReadHex(physicalAccent, "#ED173C", physical));

        static string ReadHex(TextBox box, string fallback, ComboBox choice) =>
            SelectedId(choice, "") != "custom" && !HeadsetCatalog.Hex(box.Text) ? fallback : box.Text.Trim().ToUpperInvariant();

        void RefreshChoices(HeadsetAppearance appearance)
        {
            Choices(model, _headsetAppearance.Models.Select(item => new AppearanceChoice(item.Id, item.Name))
                .Prepend(new("auto", L("Detectar automaticamente", "Detect automatically"))), appearance.Model);
            var colors = _headsetAppearance.Colors.Select(item => new AppearanceChoice(item.Id, item.Name)).ToArray();
            Choices(physical, colors.Append(new("custom", L("Cor personalizada", "Custom color"))), appearance.Physical);
            Choices(preview, colors.Prepend(new("physical", L("Usar a cor do meu headset", "Use my headset color")))
                .Append(new("custom", L("Cor personalizada", "Custom color"))), appearance.Preview);
        }

        void LoadSelection()
        {
            if (device.SelectedItem is not HeadsetEndpoint selected) return;
            var appearance = _headsetAppearance.Get(selected.Id);
            name.Text = appearance.Name;
            shell.Text = appearance.Shell;
            accent.Text = appearance.Accent;
            physicalShell.Text = appearance.PhysicalShell;
            physicalAccent.Text = appearance.PhysicalAccent;
            RefreshChoices(appearance);
            previewModel.ResetView();
            Repaint();
        }

        void Repaint()
        {
            if (device.SelectedItem is not HeadsetEndpoint selected) return;
            var appearance = CurrentChoice();
            customPhysical.Visibility = appearance.Physical == "custom" ? Visibility.Visible : Visibility.Collapsed;
            custom.Visibility = appearance.Preview == "custom" ? Visibility.Visible : Visibility.Collapsed;
            var chosen = _headsetAppearance.DisplayModel(appearance, selected.Name);
            previewModel.ShowModel(chosen.Variant, _headsetAppearance.DisplayColor(appearance));
        }

        void Import(HeadsetCatalog catalog)
        {
            var pending = CurrentChoice();
            var previous = _headsetAppearance;
            var merged = previous.WithCatalog(catalog);
            SaveHeadsetAppearance(merged);
            RefreshChoices(pending);
            var count = merged.Colors.Count() + merged.Models.Count() - previous.Colors.Count() - previous.Models.Count();
            status.Text = count == 0
                ? L("O catálogo local já tem essas opções.", "These options are already in the local catalog.")
                : L($"Novas opções salvas para uso offline: {count}.", $"New options saved for offline use: {count}.");
        }
    }
}
