using System.Runtime.InteropServices;

namespace EquipmentAccounting.Core.Services;

/// <summary>Вычисляет CRC32 через нативную библиотеку EquipmentNative.</summary>
public sealed class NativeCrcService
{
    /// <summary>Возвращает CRC32 UTF-8 представления инвентарного номера.</summary>
    /// <param name="inventoryNumber">Инвентарный номер.</param>
    /// <returns>32-битная контрольная сумма.</returns>
    /// <exception cref="ArgumentException">Если номер пуст.</exception>
    /// <exception cref="DllNotFoundException">Если рядом с приложением нет EquipmentNative.dll.</exception>
    public uint CalculateInventoryNumberCrc32(string inventoryNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inventoryNumber);
        return CalculateCRC32(inventoryNumber);
    }

    [DllImport("EquipmentNative.dll", EntryPoint = "CalculateCRC32", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl, BestFitMapping = false)]
    private static extern uint CalculateCRC32([MarshalAs(UnmanagedType.LPUTF8Str)] string data);
}