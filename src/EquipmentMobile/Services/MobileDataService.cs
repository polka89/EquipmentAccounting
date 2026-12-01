using System.Text.Json;
using EquipmentAccounting.Core.Models;
using Microsoft.Maui.Storage;

namespace EquipmentAccounting.Mobile.Services;

/// <summary>Предоставляет автономный набор данных и локальный JSON-кэш для Android.</summary>
internal sealed class MobileDataService
{
    private readonly string _cachePath = Path.Combine(FileSystem.AppDataDirectory, "equipment-demo-cache.json");
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private List<Employee> _employees = [];
    private List<EquipmentItem> _equipment = [];
    private bool _initialized;

    internal async Task EnsureInitializedAsync()
    {
        if (_initialized) return;
        await _initializationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_initialized) return;
            MobileSnapshot? snapshot = null;
            try
            {
                if (File.Exists(_cachePath))
                {
                    await using FileStream input = File.OpenRead(_cachePath);
                    snapshot = await JsonSerializer.DeserializeAsync<MobileSnapshot>(input).ConfigureAwait(false);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
            {
                snapshot = null;
            }

            if (snapshot is { Employees.Count: > 0, Equipment.Count: > 0 })
            {
                _employees = snapshot.Employees;
                _equipment = snapshot.Equipment;
            }
            else
            {
                (_employees, _equipment) = CreateDemoData();
                await SaveCacheSafelyAsync().ConfigureAwait(false);
            }
            _initialized = true;
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    internal async Task<IReadOnlyList<Employee>> GetEmployeesAsync()
    {
        await EnsureInitializedAsync().ConfigureAwait(false);
        return _employees.ToArray();
    }

    internal async Task<IReadOnlyList<EquipmentItem>> GetAssignedEquipmentAsync(int employeeId)
    {
        await EnsureInitializedAsync().ConfigureAwait(false);
        return _equipment.Where(item => item.AssignedEmployeeId == employeeId).ToArray();
    }

    private async Task SaveCacheSafelyAsync()
    {
        try
        {
            string? directory = Path.GetDirectoryName(_cachePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            await using FileStream output = File.Create(_cachePath);
            var snapshot = new MobileSnapshot { Employees = _employees, Equipment = _equipment };
            await JsonSerializer.SerializeAsync(output, snapshot).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Демо-данные остаются доступными в памяти, даже если локальный кэш недоступен.
        }
    }

    private static (List<Employee> Employees, List<EquipmentItem> Equipment) CreateDemoData()
    {
        var employees = new List<Employee>
        {
            new() { Id = 1, DisplayName = "Сотрудник 01", Department = "ИТ", Position = "Системный администратор" },
            new() { Id = 2, DisplayName = "Сотрудник 02", Department = "Бухгалтерия", Position = "Бухгалтер" },
            new() { Id = 3, DisplayName = "Сотрудник 03", Department = "Отдел продаж", Position = "Менеджер" },
            new() { Id = 4, DisplayName = "Сотрудник 04", Department = "ИТ", Position = "Инженер поддержки" }
        };
        DateTime today = DateTime.Today;
        var equipment = new List<EquipmentItem>
        {
            new() { InventoryNumber = "EQ-0001", Type = "Ноутбук", Model = "Demo Laptop 14", SerialNumber = "DEMO-SN-0001", PurchaseDate = today.AddMonths(-8), WarrantyMonths = 24, Cost = 78000m, Condition = "Исправно", AssignedEmployeeId = 1, Department = "ИТ" },
            new() { InventoryNumber = "EQ-0002", Type = "Монитор", Model = "Demo Monitor 24", SerialNumber = "DEMO-SN-0002", PurchaseDate = today.AddMonths(-30), WarrantyMonths = 24, Cost = 18500m, Condition = "Исправно", AssignedEmployeeId = 2, Department = "Бухгалтерия" },
            new() { InventoryNumber = "EQ-0003", Type = "Системный блок", Model = "Demo Desktop 500", SerialNumber = "DEMO-SN-0003", PurchaseDate = today.AddMonths(-4), WarrantyMonths = 36, Cost = 92000m, Condition = "Исправно", AssignedEmployeeId = 3, Department = "Отдел продаж" },
            new() { InventoryNumber = "EQ-0004", Type = "Клавиатура", Model = "Demo Keyboard 100", SerialNumber = "DEMO-SN-0004", PurchaseDate = today.AddMonths(-18), WarrantyMonths = 12, Cost = 4200m, Condition = "Требует осмотра", AssignedEmployeeId = 4, Department = "ИТ" }
        };
        return (employees, equipment);
    }

    private sealed class MobileSnapshot
    {
        public List<Employee> Employees { get; set; } = [];
        public List<EquipmentItem> Equipment { get; set; } = [];
    }
}
