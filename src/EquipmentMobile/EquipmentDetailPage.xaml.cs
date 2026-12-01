using System.Globalization;
using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Core.Services;
using Microsoft.Maui.Controls;

namespace EquipmentAccounting.Mobile;

/// <summary>Показывает подробные сведения о выбранном устройстве.</summary>
public partial class EquipmentDetailPage : ContentPage
{
    /// <summary>Создаёт карточку устройства и рассчитывает CRC32.</summary>
    /// <param name="item">Выбранная единица техники.</param>
    public EquipmentDetailPage(EquipmentItem item)
    {
        InitializeComponent();
        BindingContext = item;
        uint crc32 = new NativeCrcService().CalculateInventoryNumberCrc32(item.InventoryNumber);
        CrcLabel.Text = crc32.ToString("X8", CultureInfo.InvariantCulture);
    }
}
