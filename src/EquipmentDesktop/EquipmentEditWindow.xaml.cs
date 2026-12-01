using System.Globalization;
using System.Windows;
using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Core.Services;

namespace EquipmentAccounting.Desktop;

/// <summary>Диалог ввода полей карточки компьютерной техники.</summary>
public partial class EquipmentEditWindow : Window
{
    private readonly int? _assignedEmployeeId;
    private readonly ValidationService _validationService = new();

    /// <summary>Создаёт диалог добавления или изменения карточки.</summary>
    /// <param name="item">Редактируемая запись либо null для новой.</param>
    public EquipmentEditWindow(EquipmentItem? item = null)
    {
        InitializeComponent();
        if (item is null)
        {
            PurchaseDatePicker.SelectedDate = DateTime.Today;
            WarrantyBox.Text = "12";
            CostBox.Text = "0.00";
            ConditionBox.Text = "Исправно";
            return;
        }

        Title = "Изменение карточки техники";
        InventoryBox.Text = item.InventoryNumber;
        InventoryBox.IsReadOnly = true;
        TypeBox.Text = item.Type;
        ModelBox.Text = item.Model;
        SerialBox.Text = item.SerialNumber;
        PurchaseDatePicker.SelectedDate = item.PurchaseDate;
        WarrantyBox.Text = item.WarrantyMonths.ToString(CultureInfo.InvariantCulture);
        CostBox.Text = item.Cost.ToString("0.00", CultureInfo.InvariantCulture);
        ConditionBox.Text = item.Condition;
        DepartmentBox.Text = item.Department;
        _assignedEmployeeId = item.AssignedEmployeeId;
    }

    /// <summary>Возвращает сформированную и проверенную карточку после нажатия «Сохранить».</summary>
    public EquipmentItem? Result { get; private set; }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (PurchaseDatePicker.SelectedDate is not DateTime purchaseDate)
                throw new ArgumentException("Укажите дату покупки.");
            if (!int.TryParse(WarrantyBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int warrantyMonths))
                throw new ArgumentException("Гарантийный срок должен быть целым числом месяцев.");

            Result = new EquipmentItem
            {
                InventoryNumber = InventoryBox.Text.Trim(),
                Type = TypeBox.Text.Trim(),
                Model = ModelBox.Text.Trim(),
                SerialNumber = _validationService.ValidateSerialNumber(SerialBox.Text),
                PurchaseDate = purchaseDate,
                WarrantyMonths = warrantyMonths,
                Cost = _validationService.ValidateCost(CostBox.Text),
                Condition = ConditionBox.Text.Trim(),
                AssignedEmployeeId = _assignedEmployeeId,
                Department = DepartmentBox.Text.Trim()
            };
            _validationService.Validate(Result);
            DialogResult = true;
        }
        catch (ArgumentException exception)
        {
            ValidationMessage.Text = exception.Message;
        }
    }
}
