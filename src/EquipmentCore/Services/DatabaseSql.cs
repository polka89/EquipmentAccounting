namespace EquipmentAccounting.Core.Services;

/// <summary>Содержит повторно используемые SQL-запросы слоя SQLite.</summary>
internal static class DatabaseSql
{
    /// <summary>Запрос карточки техники по первичному ключу.</summary>
    internal const string SelectEquipmentByInventoryNumber = "SELECT * FROM EquipmentItems WHERE InventoryNumber = $inventory;";

    /// <summary>Запрос полного перечня техники с сортировкой по инвентарному номеру.</summary>
    internal const string SelectAllEquipment = "SELECT * FROM EquipmentItems ORDER BY InventoryNumber COLLATE NOCASE;";

    /// <summary>Удаляет только незакреплённую карточку техники.</summary>
    internal const string DeleteUnassignedEquipment = "DELETE FROM EquipmentItems WHERE InventoryNumber=$inventory AND AssignedEmployeeId IS NULL;";

    /// <summary>Проверяет наличие закрепления у карточки.</summary>
    internal const string SelectAssignedEmployee = "SELECT AssignedEmployeeId FROM EquipmentItems WHERE InventoryNumber=$inventory;";

    /// <summary>Читает текущее закрепление и подразделение карточки.</summary>
    internal const string SelectAssignmentAndDepartment = "SELECT AssignedEmployeeId, Department FROM EquipmentItems WHERE InventoryNumber=$inventory;";
}
