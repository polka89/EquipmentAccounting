using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Core.Services;
using NUnit.Framework;

namespace EquipmentAccounting.Tests;

/// <summary>Проверяет добавление техники, закрепление и правила её удаления в SQLite.</summary>
public sealed class DatabaseServiceTests
{
    /// <summary>Сохраняет новую карточку и загружает её по инвентарному номеру.</summary>
    [Test]
    public async Task AddEquipmentAsync_PersistsEquipment()
    {
        await using var database = await TestDatabase.CreateAsync();
        EquipmentItem item = CreateValidItem("EQ-DB-01");

        await database.Service.AddEquipmentAsync(item);
        EquipmentItem? stored = await database.Service.GetEquipmentAsync(item.InventoryNumber);

        Assert.That(stored, Is.Not.Null);
        Assert.That(stored!.InventoryNumber, Is.EqualTo(item.InventoryNumber));
        Assert.That(stored.Model, Is.EqualTo(item.Model));
        Assert.That(stored.Cost, Is.EqualTo(item.Cost));
    }

    /// <summary>Закрепляет технику и проверяет назначение и запись в истории.</summary>
    [Test]
    public async Task SetEquipmentAssignmentAsync_StoresAssignmentAndHistory()
    {
        await using var database = await TestDatabase.CreateAsync();
        int employeeId = await database.Service.AddEmployeeAsync(new Employee { DisplayName = "Сотрудник тест 01", Department = "ИТ" });
        EquipmentItem item = CreateValidItem("EQ-DB-02");
        await database.Service.AddEquipmentAsync(item);

        await database.Service.SetEquipmentAssignmentAsync(item.InventoryNumber, employeeId);
        EquipmentItem? stored = await database.Service.GetEquipmentAsync(item.InventoryNumber);
        IReadOnlyList<MovementHistory> history = await database.Service.GetMovementHistoryAsync();

        Assert.That(stored, Is.Not.Null);
        Assert.That(stored!.AssignedEmployeeId, Is.EqualTo(employeeId));
        Assert.That(stored.Department, Is.EqualTo("ИТ"));
        Assert.That(history, Has.Count.EqualTo(1));
        MovementHistory movement = history.Single();
        Assert.That(movement.InventoryNumber, Is.EqualTo(item.InventoryNumber));
        Assert.That(movement.ToEmployeeId, Is.EqualTo(employeeId));
    }

    /// <summary>Блокирует удаление закреплённой техники, а после снятия закрепления удаляет запись.</summary>
    [Test]
    public async Task DeleteEquipmentAsync_RejectsAssignedItemAndDeletesAfterUnassignment()
    {
        await using var database = await TestDatabase.CreateAsync();
        int employeeId = await database.Service.AddEmployeeAsync(new Employee { DisplayName = "Сотрудник тест 02", Department = "ИТ" });
        EquipmentItem item = CreateValidItem("EQ-DB-03");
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

    private static EquipmentItem CreateValidItem(string inventoryNumber) => new()
    {
        InventoryNumber = inventoryNumber,
        Type = "Ноутбук",
        Model = "Test Model B",
        SerialNumber = $"DEMO-{inventoryNumber}",
        PurchaseDate = DateTime.UtcNow.Date.AddDays(-1),
        WarrantyMonths = 24,
        Cost = 53000m,
        Condition = "Исправно",
        Department = "ИТ"
    };

    private sealed class TestDatabase : IAsyncDisposable
    {
        private TestDatabase(string path, DatabaseService service)
        {
            Path = path;
            Service = service;
        }

        internal string Path { get; }
        internal DatabaseService Service { get; }

        internal static async Task<TestDatabase> CreateAsync()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"equipment-tests-{Guid.NewGuid():N}.db");
            var service = new DatabaseService(path);
            await service.InitializeAsync();
            return new TestDatabase(path, service);
        }

        /// <summary>Удаляет временный файл базы данных после сценария.</summary>
        public ValueTask DisposeAsync()
        {
            if (File.Exists(Path)) File.Delete(Path);
            return ValueTask.CompletedTask;
        }
    }
}
