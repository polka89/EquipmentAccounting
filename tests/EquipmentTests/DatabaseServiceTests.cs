using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Core.Services;
using Microsoft.Data.SqlClient;
using NUnit.Framework;

namespace EquipmentAccounting.Tests;

/// <summary>Проверяет CRUD-сценарии и правила закрепления в SQL Server LocalDB.</summary>
public sealed class DatabaseServiceTests
{
    /// <summary>Добавляет карточку техники и читает её из нормализованной схемы.</summary>
    [Test]
    public async Task AddEquipmentAsync_PersistsEquipment()
    {
        await using var database = await TestDatabase.CreateAsync();
        EquipmentItem item = CreateValidItem("EQ-TEST-DB-01");

        await database.Service.AddEquipmentAsync(item);
        EquipmentItem? stored = await database.Service.GetEquipmentAsync(item.InventoryNumber);

        Assert.That(stored, Is.Not.Null);
        Assert.That(stored!.InventoryNumber, Is.EqualTo(item.InventoryNumber));
        Assert.That(stored.Model, Is.EqualTo(item.Model));
        Assert.That(stored.Cost, Is.EqualTo(item.Cost));
    }

    /// <summary>Сохраняет закрепление сотрудника и запись истории перемещения.</summary>
    [Test]
    public async Task SetEquipmentAssignmentAsync_StoresAssignmentAndHistory()
    {
        await using var database = await TestDatabase.CreateAsync();
        int employeeId = await database.Service.AddEmployeeAsync(CreateEmployee("Сотрудник тест 01"));
        EquipmentItem item = CreateValidItem("EQ-TEST-DB-02");
        await database.Service.AddEquipmentAsync(item);

        await database.Service.SetEquipmentAssignmentAsync(item.InventoryNumber, employeeId);
        EquipmentItem? stored = await database.Service.GetEquipmentAsync(item.InventoryNumber);
        IReadOnlyList<MovementHistory> history = await database.Service.GetMovementHistoryAsync();
        MovementHistory? movement = history.SingleOrDefault(record => record.InventoryNumber == item.InventoryNumber);

        Assert.That(stored, Is.Not.Null);
        Assert.That(stored!.AssignedEmployeeId, Is.EqualTo(employeeId));
        Assert.That(stored.Department, Is.EqualTo("ИТ тест"));
        Assert.That(movement, Is.Not.Null);
        Assert.That(movement!.ToEmployeeId, Is.EqualTo(employeeId));
    }

    /// <summary>Запрещает удаление закреплённой техники и разрешает его после снятия назначения.</summary>
    [Test]
    public async Task DeleteEquipmentAsync_RejectsAssignedItemAndDeletesAfterUnassignment()
    {
        await using var database = await TestDatabase.CreateAsync();
        int employeeId = await database.Service.AddEmployeeAsync(CreateEmployee("Сотрудник тест 02"));
        EquipmentItem item = CreateValidItem("EQ-TEST-DB-03");
        await database.Service.AddEquipmentAsync(item);
        await database.Service.SetEquipmentAssignmentAsync(item.InventoryNumber, employeeId);

        InvalidOperationException exception = Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await database.Service.DeleteEquipmentAsync(item.InventoryNumber);
        })!;
        Assert.That(exception.Message, Does.Contain("закреплённую").IgnoreCase);

        await database.Service.SetEquipmentAssignmentAsync(item.InventoryNumber, null);
        bool deleted = await database.Service.DeleteEquipmentAsync(item.InventoryNumber);

        Assert.That(deleted, Is.True);
        Assert.That(await database.Service.GetEquipmentAsync(item.InventoryNumber), Is.Null);
    }

    /// <summary>Обновляет сотрудника и запрещает его удаление, пока за ним закреплена техника.</summary>
    [Test]
    public async Task EmployeeCrud_UpdatesAndProtectsAssignedEmployee()
    {
        await using var database = await TestDatabase.CreateAsync();
        var employee = CreateEmployee("Сотрудник тест 03");
        employee.Id = await database.Service.AddEmployeeAsync(employee);
        employee.DisplayName = "Сотрудник тест 03 обновлён";
        employee.Position = "Инженер тестирования";
        Assert.That(await database.Service.UpdateEmployeeAsync(employee), Is.True);

        Employee? updatedEmployee = (await database.Service.GetEmployeesAsync()).SingleOrDefault(item => item.Id == employee.Id);
        Assert.That(updatedEmployee, Is.Not.Null);
        Assert.That(updatedEmployee!.DisplayName, Is.EqualTo(employee.DisplayName));
        Assert.That(updatedEmployee.Position, Is.EqualTo(employee.Position));

        EquipmentItem item = CreateValidItem("EQ-TEST-DB-04");
        item.AssignedEmployeeId = employee.Id;
        await database.Service.AddEquipmentAsync(item);
        InvalidOperationException exception = Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await database.Service.DeleteEmployeeAsync(employee.Id);
        })!;
        Assert.That(exception.Message, Does.Contain("числится техника").IgnoreCase);

        await database.Service.SetEquipmentAssignmentAsync(item.InventoryNumber, null);
        Assert.That(await database.Service.DeleteEmployeeAsync(employee.Id), Is.True);
    }

    private static EquipmentItem CreateValidItem(string inventoryNumber) => new()
    {
        InventoryNumber = inventoryNumber,
        Type = "Ноутбук тестовый",
        Model = "Test Model B",
        SerialNumber = $"DEMO-{inventoryNumber}",
        PurchaseDate = DateTime.UtcNow.Date.AddDays(-1),
        WarrantyMonths = 24,
        Cost = 53000m,
        Condition = "Исправно",
        Department = "ИТ тест"
    };

    private static Employee CreateEmployee(string displayName) => new()
    {
        DisplayName = displayName,
        Department = "ИТ тест",
        Position = "Специалист тестирования"
    };

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string _databaseName;

        private TestDatabase(string databaseName, DatabaseService service)
        {
            _databaseName = databaseName;
            Service = service;
        }

        internal DatabaseService Service { get; }

        internal static async Task<TestDatabase> CreateAsync()
        {
            string databaseName = $"EquipmentTests_{Guid.NewGuid():N}";
            string connectionString = new SqlConnectionStringBuilder(DatabaseService.DefaultConnectionString)
            {
                InitialCatalog = databaseName
            }.ConnectionString;
            var database = new TestDatabase(databaseName, new DatabaseService(connectionString));
            try
            {
                await database.Service.InitializeAsync();
                return database;
            }
            catch
            {
                await database.DisposeAsync();
                throw;
            }
        }

        /// <summary>Удаляет из LocalDB только уникальную временную базу этого теста.</summary>
        public async ValueTask DisposeAsync()
        {
            var builder = new SqlConnectionStringBuilder(DatabaseService.DefaultConnectionString) { InitialCatalog = "master" };
            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync();
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = $"IF DB_ID(N'{_databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}]; END;";
            await command.ExecuteNonQueryAsync();
        }
    }
}
