using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Core.Services;
using Microsoft.Maui.Storage;

namespace EquipmentAccounting.Mobile.Services;

internal sealed class MobileDataService
{
    private readonly DatabaseService _database;

    internal MobileDataService()
    {
        string databasePath = Path.Combine(FileSystem.AppDataDirectory, "equipment.db");
        _database = new DatabaseService(databasePath);
    }

    internal async Task EnsureInitializedAsync()
    {
        await _database.InitializeAsync();
        IReadOnlyList<Employee> employees = await _database.GetEmployeesAsync();
        if (employees.Count == 0)
        {
            var seedEmployees = new[]
            {
                new Employee { DisplayName = "Сотрудник 01", Department = "ИТ" },
                new Employee { DisplayName = "Сотрудник 02", Department = "Бухгалтерия" },
                new Employee { DisplayName = "Сотрудник 03", Department = "Отдел продаж" },
                new Employee { DisplayName = "Сотрудник 04", Department = "ИТ" }
            };
            foreach (Employee employee in seedEmployees) await _database.AddEmployeeAsync(employee);
            employees = await _database.GetEmployeesAsync();
        }

        if ((await _database.GetAllEquipmentAsync()).Count > 0) return;
        DateTime today = DateTime.Today;
        var seedItems = new[]
        {
            new EquipmentItem { InventoryNumber = "EQ-0001", Type = "Ноутбук", Model = "Model A 14", SerialNumber = "DEMO-LAP-001", PurchaseDate = today.AddMonths(-8), WarrantyMonths = 24, Cost = 78000m, Condition = "Исправно", Department = "ИТ" },
            new EquipmentItem { InventoryNumber = "EQ-0002", Type = "Монитор", Model = "Model M 24", SerialNumber = "DEMO-MON-002", PurchaseDate = today.AddMonths(-30), WarrantyMonths = 24, Cost = 18500m, Condition = "Исправно", Department = "Бухгалтерия" },
            new EquipmentItem { InventoryNumber = "EQ-0003", Type = "Системный блок", Model = "Model S 500", SerialNumber = "DEMO-PC-003", PurchaseDate = today.AddMonths(-4), WarrantyMonths = 36, Cost = 92000m, Condition = "Исправно", Department = "Отдел продаж" },
            new EquipmentItem { InventoryNumber = "EQ-0004", Type = "Клавиатура", Model = "Model K 100", SerialNumber = "DEMO-KEY-004", PurchaseDate = today.AddMonths(-18), WarrantyMonths = 12, Cost = 4200m, Condition = "Требует осмотра", Department = "ИТ" }
        };
        foreach (EquipmentItem item in seedItems) await _database.AddEquipmentAsync(item);
        if (employees.Count > 0) await _database.SetEquipmentAssignmentAsync(seedItems[0].InventoryNumber, employees[0].Id);
        if (employees.Count > 1) await _database.SetEquipmentAssignmentAsync(seedItems[1].InventoryNumber, employees[1].Id);
    }

    internal Task<IReadOnlyList<Employee>> GetEmployeesAsync() => _database.GetEmployeesAsync();

    internal async Task<IReadOnlyList<EquipmentItem>> GetAssignedEquipmentAsync(int employeeId)
    {
        IReadOnlyList<EquipmentItem> equipment = await _database.GetAllEquipmentAsync();
        return equipment.Where(item => item.AssignedEmployeeId == employeeId).ToArray();
    }
}
