namespace EquipmentAccounting.Core.Models;

/// <summary>Представляет сотрудника, которому может быть закреплена техника.</summary>
public sealed class Employee
{
    /// <summary>Идентификатор сотрудника в локальной базе данных.</summary>
    public int Id { get; set; }

    /// <summary>Условное имя сотрудника; реальные персональные данные не требуются.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Подразделение сотрудника.</summary>
    public string Department { get; set; } = string.Empty;

    /// <summary>Должность сотрудника.</summary>
    public string Position { get; set; } = string.Empty;
}
