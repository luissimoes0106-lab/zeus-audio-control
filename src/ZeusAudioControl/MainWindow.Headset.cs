using System.Windows;
using NAudio.CoreAudioApi;

namespace ZeusAudioControl;

// Cartão do fone no Dashboard: reconhece o dispositivo de saída
// selecionado (qualquer marca/tipo), mostra o modelo 3D genérico com a
// cor da marca, o transporte e a bateria quando o Windows a expõe
// (Bluetooth clássico via propriedade PnP/HFP ou BLE via GATT).
public partial class MainWindow
{
    private HeadsetIdentity? _headset;
    private string? _headsetEndpointId;
    private int? _headsetBattery;
    private bool _headsetBatteryBusy;
    private DateTime _headsetBatteryAt = DateTime.MinValue;

    // Chamado após RefreshDevices/seleção de saída: conectar ou
    // desconectar um fone atualiza nome, modelo 3D e bateria sozinho.
    private void UpdateHeadsetCard()
    {
        var device = _output;
        var identity = device is null
            ? null
            : HeadsetInfo.Parse(device.FriendlyName, Transport(device.ID));
        var changed = device?.ID != _headsetEndpointId;
        _headset = identity;
        _headsetEndpointId = device?.ID;
        if (changed)
        {
            _headsetBattery = null;
            _headsetBatteryAt = DateTime.MinValue;
        }

        HeadsetView.ShowModel(identity);
        HeadsetName.Text = identity?.DisplayName ??
            L("Nenhum fone conectado", "No headset connected");
        HeadsetMeta.Text = identity is null
            ? L("Conecte um fone e ele aparece aqui em 3D.", "Connect a headset and it shows up here in 3D.")
            : string.Join(" · ", new[]
              {
                  identity.Brand,
                  TransportLabel(identity.Transport),
                  FormLabel(identity.Form)
              }.Where(part => !string.IsNullOrEmpty(part)));
        UpdateHeadsetBatteryText();
        DeviceStatus.Text = identity is null
            ? L("Modo universal: selecione qualquer dispositivo de áudio ativo.",
                "Universal mode: select any active audio device.")
            : L($"{identity.DisplayName} detectado.", $"{identity.DisplayName} detected.");
        _ = RefreshHeadsetBattery(force: changed);
    }

    private string TransportLabel(HeadsetLink transport) => transport switch
    {
        HeadsetLink.Bluetooth => "Bluetooth",
        HeadsetLink.Usb => L("USB / dongle", "USB / dongle"),
        HeadsetLink.Wired => L("Cabo", "Wired"),
        HeadsetLink.Virtual => L("Virtual", "Virtual"),
        _ => ""
    };

    private string FormLabel(HeadsetForm form) => form switch
    {
        HeadsetForm.Earbuds => "Earbuds",
        HeadsetForm.Speaker => L("Alto-falante", "Speaker"),
        _ => "Over-ear"
    };

    private void UpdateHeadsetBatteryText()
    {
        var text = HeadsetBatteryText();
        HeadsetBattery.Text = text;
        DashboardBattery.Text = text;
    }

    private string HeadsetBatteryText()
    {
        if (_headset is null)
            return L("Bateria indisponível", "Battery unavailable");
        if (_headsetBattery is { } percent)
            return L($"{_headset.DisplayName} · bateria {percent}%",
                $"{_headset.DisplayName} · battery {percent}%");
        if (!_headset.BatteryMayBeAvailable)
            return _headset.IsH510
                ? L("Bateria do H510-PRO não é exposta pelo dongle ao Windows.",
                    "H510-PRO battery is not exposed to Windows by the dongle.")
                : L("Bateria não exposta pelo Windows neste dispositivo.",
                    "Battery is not exposed by Windows for this device.");
        return L("Bateria Bluetooth: lendo…", "Bluetooth battery: reading…");
    }

    // Leitura automática da bateria do fone selecionado. Ordem: PnP/HFP
    // (Bluetooth clássico, ex. JBL) e depois GATT (BLE pareado com o
    // mesmo nome). Sem número inventado: se nada responder, fica o
    // estado honesto de indisponível.
    private async Task RefreshHeadsetBattery(bool force = false)
    {
        if (_closing || _headsetBatteryBusy || _headset is null ||
            !_headset.BatteryMayBeAvailable)
            return;
        if (!force && DateTime.UtcNow - _headsetBatteryAt < TimeSpan.FromSeconds(45))
            return;
        _headsetBatteryBusy = true;
        var endpointId = _headsetEndpointId;
        var name = _headset.DisplayName;
        try
        {
            var percent = await Task.Run(() => BluetoothBatteryReader.ReadBluetoothBattery(name));
            if (percent is null && !_closing)
                percent = await ReadBleBatteryByName(name);
            if (_closing || endpointId != _headsetEndpointId) return;
            _headsetBattery = percent;
            _headsetBatteryAt = DateTime.UtcNow;
            if (percent is null)
                HeadsetBattery.Text = DashboardBattery.Text = L(
                    $"{name} · bateria não exposta pelo Windows.",
                    $"{name} · battery not exposed by Windows.");
            else
                UpdateHeadsetBatteryText();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Bateria é leitura opcional: nunca derruba o Dashboard.
        }
        finally { _headsetBatteryBusy = false; }
    }

    private async Task<int?> ReadBleBatteryByName(string headsetName)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_premiumLifetime.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        var paired = await PairedBatteryDevices(timeout.Token);
        var match = paired.FirstOrDefault(device =>
            HeadsetInfo.NamesMatch(headsetName, device.Name));
        return match is null
            ? null
            : await ReadBleBatteryPercent(match.Id, timeout.Token);
    }
}
