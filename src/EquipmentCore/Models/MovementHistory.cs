namespace EquipmentAccounting.Core.Models;

/// <summary>Фиксирует передачу техники между сотрудниками или подразделениями.</summary>
public sealed class MovementHistory
{
    /// <summary>Идентификатор записи истории.</summary>
    public long Id { get; set; }

    /// <summary>Инвентарный номер перемещённой техники.</summary>
    public string InventoryNumber { get; set; } = string.Empty;

    /// <summary>Прежний сотрудник, если был назначен.</summary>
    public int? FromEmployeeId { get; set; }

    /// <summary>Новый сотрудник, если назначен.</summary>
    public int? ToEmployeeId { get; set; }

    /// <summary>Прежнее подразделение.</summary>
    public string FromDepartment { get; set; } = string.Empty;

    /// <summary>Новое подразделение.</summary>
    public string ToDepartment { get; set; } = string.Empty;

    /// <summary>Дата и время передачи в UTC.</summary>
    public DateTime MovedAtUtc { get; set; }
}
