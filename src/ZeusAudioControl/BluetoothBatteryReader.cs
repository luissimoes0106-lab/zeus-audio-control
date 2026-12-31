using System.Runtime.InteropServices;
using System.Text;

namespace ZeusAudioControl;

// Leitura da bateria que o próprio Windows já conhece: para Bluetooth
// clássico (JBL, Sony etc.) o nível lido via HFP fica numa propriedade
// PnP do nó "Hands-Free AG" — a mesma que Configurações > Bluetooth
// mostra. Dongle 2.4 GHz/USB/cabo não publica essa propriedade, então
// retorna null (estado honesto, sem inventar número).
internal static class BluetoothBatteryReader
{
    // DEVPKEY_Bluetooth_BatteryLevel (não documentada, usada pelo Windows).
    private static readonly DevPropKey BatteryLevelKey =
        new(new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), 2);
    private static readonly DevPropKey FriendlyNameKey =
        new(new Guid("a45c254e-df1c-4e67-8020-67d146a850e0"), 14);
    private static readonly DevPropKey DeviceDescriptionKey =
        new(new Guid("a45c254e-df1c-4e67-8020-67d146a850e0"), 2);

    [StructLayout(LayoutKind.Sequential)]
    private struct DevPropKey
    {
        public Guid FormatId;
        public uint PropertyId;
        public DevPropKey(Guid formatId, uint propertyId)
        {
            FormatId = formatId;
            PropertyId = propertyId;
        }
    }

    /// <summary>
    /// Procura na árvore PnP um nó Bluetooth cujo nome case com o fone e
    /// que exponha o nível de bateria. Retorna o percentual ou null.
    /// Deve rodar fora da thread de UI (varredura da árvore de dispositivos).
    /// </summary>
    public static int? ReadBluetoothBattery(string headsetName)
    {
        try
        {
            if (CM_Locate_DevNode(out var root, null, 0) != 0) return null;
            var visited = 0;
            return Scan(root, headsetName, ref visited, depth: 0);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static int? Scan(uint node, string headsetName, ref int visited, int depth)
    {
        if (depth > 16 || visited > 6000) return null;
        visited++;

        var id = DeviceId(node);
        if (id is not null &&
            (id.StartsWith("BTHENUM", StringComparison.OrdinalIgnoreCase) ||
             id.StartsWith("BTHLE", StringComparison.OrdinalIgnoreCase)))
        {
            var name = StringProperty(node, FriendlyNameKey) ??
                       StringProperty(node, DeviceDescriptionKey);
            if (name is not null && HeadsetInfo.NamesMatch(headsetName, name) &&
                BatteryProperty(node) is { } percent)
                return percent;
        }

        if (CM_Get_Child(out var child, node, 0) == 0)
        {
            var current = child;
            while (true)
            {
                if (Scan(current, headsetName, ref visited, depth + 1) is { } found)
                    return found;
                if (CM_Get_Sibling(out current, current, 0) != 0) break;
            }
        }
        return null;
    }

    private static string? DeviceId(uint node)
    {
        var buffer = new StringBuilder(512);
        return CM_Get_Device_ID(node, buffer, buffer.Capacity, 0) == 0
            ? buffer.ToString()
            : null;
    }

    private static string? StringProperty(uint node, DevPropKey key)
    {
        var size = 512;
        var buffer = new byte[size];
        // DEVPROP_TYPE_STRING = 0x12
        if (CM_Get_DevNode_Property(node, ref key, out var type, buffer, ref size, 0) != 0 ||
            type != 0x12 || size < 2)
            return null;
        var value = Encoding.Unicode.GetString(buffer, 0, size).TrimEnd('\0').Trim();
        return value.Length > 0 ? value : null;
    }

    private static int? BatteryProperty(uint node)
    {
        var size = 8;
        var buffer = new byte[size];
        var key = BatteryLevelKey;
        if (CM_Get_DevNode_Property(node, ref key, out var type, buffer, ref size, 0) != 0)
            return null;
        // DEVPROP_TYPE_BYTE = 0x03; alguns drivers publicam UINT32 (0x07).
        var value = type switch
        {
            0x03 when size >= 1 => buffer[0],
            0x07 when size >= 4 => (int)BitConverter.ToUInt32(buffer, 0),
            _ => -1
        };
        return IntelligenceRules.BatteryPercent(value);
    }

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNode(out uint node, string? id, uint flags);
    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Child(out uint child, uint node, uint flags);
    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Sibling(out uint sibling, uint node, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_IDW", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_ID(uint node, StringBuilder id, int size, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW")]
    private static extern int CM_Get_DevNode_Property(
        uint node, ref DevPropKey key, out uint type, byte[] buffer, ref int size, uint flags);
}
