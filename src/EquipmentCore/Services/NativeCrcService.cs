using System.Runtime.InteropServices;
using System.Text;

namespace EquipmentAccounting.Core.Services;

/// <summary>Вычисляет CRC32 с нативной библиотекой Windows и управляемым резервным алгоритмом.</summary>
public sealed class NativeCrcService
{
    /// <summary>Возвращает CRC32 UTF-8 представления инвентарного номера.</summary>
    /// <param name="inventoryNumber">Инвентарный номер.</param>
    /// <returns>32-битная контрольная сумма.</returns>
    /// <exception cref="ArgumentException">Если номер пуст.</exception>
    public uint CalculateInventoryNumberCrc32(string inventoryNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inventoryNumber);
        if (!OperatingSystem.IsWindows()) return CalculateManagedCrc32(inventoryNumber);

        try
        {
            return CalculateCRC32(inventoryNumber);
        }
        catch (DllNotFoundException)
        {
            return CalculateManagedCrc32(inventoryNumber);
        }
        catch (EntryPointNotFoundException)
        {
            return CalculateManagedCrc32(inventoryNumber);
        }
        catch (BadImageFormatException)
        {
            return CalculateManagedCrc32(inventoryNumber);
        }
    }

    private static uint CalculateManagedCrc32(string value)
    {
        uint crc = 0xFFFFFFFFU;
        foreach (byte currentByte in Encoding.UTF8.GetBytes(value))
        {
            crc ^= currentByte;
            for (int bit = 0; bit < 8; bit++)
            {
                uint mask = 0U - (crc & 1U);
                crc = (crc >> (int)1U) ^ (0xEDB88320U & mask);
            }
        }
        return crc ^ 0xFFFFFFFFU;
    }

    [DllImport("EquipmentNative.dll", EntryPoint = "CalculateCRC32", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl, BestFitMapping = false)]
    private static extern uint CalculateCRC32([MarshalAs(UnmanagedType.LPUTF8Str)] string data);
}
