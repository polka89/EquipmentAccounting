namespace EquipmentAccounting.Core.Models;

/// <summary>Описывает единицу компьютерной техники организации.</summary>
public sealed class EquipmentItem
{
    /// <summary>Уникальный инвентарный номер.</summary>
    public string InventoryNumber { get; set; } = string.Empty;

    /// <summary>Категория техники, например «ноутбук».</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Модель устройства.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>Серийный номер производителя.</summary>
    public string SerialNumber { get; set; } = string.Empty;

    /// <summary>Дата приобретения.</summary>
    public DateTime PurchaseDate { get; set; }

    /// <summary>Продолжительность гарантии в месяцах.</summary>
    public int WarrantyMonths { get; set; }

    /// <summary>Стоимость при приобретении.</summary>
    public decimal Cost { get; set; }

    /// <summary>Текущее состояние техники.</summary>
    public string Condition { get; set; } = string.Empty;

    /// <summary>Идентификатор закреплённого сотрудника, либо null, если техника свободна.</summary>
    public int? AssignedEmployeeId { get; set; }

    /// <summary>Подразделение, в котором находится техника.</summary>
    public string Department { get; set; } = string.Empty;
}
