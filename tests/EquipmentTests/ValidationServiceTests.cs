using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Core.Services;
using NUnit.Framework;

namespace EquipmentAccounting.Tests;

/// <summary>Проверяет корректные и ошибочные данные для ValidationService.</summary>
public sealed class ValidationServiceTests
{
    private readonly ValidationService _validationService = new();

    /// <summary>Принимает полностью заполненную корректную карточку техники.</summary>
    [Test]
    public void Validate_AcceptsValidEquipment()
    {
        EquipmentItem item = CreateValidItem();

        _validationService.Validate(item);
    }

    /// <summary>Отклоняет пустой инвентарный номер с понятной ошибкой.</summary>
    [Test]
    public void Validate_RejectsEmptyInventoryNumber()
    {
        EquipmentItem item = CreateValidItem();
        item.InventoryNumber = string.Empty;

        ArgumentException exception = Assert.Throws<ArgumentException>(() => _validationService.Validate(item))!;

        Assert.That(exception.Message, Does.Contain("Инвентарный номер").IgnoreCase);
    }

    /// <summary>Отклоняет отрицательную стоимость.</summary>
    [Test]
    public void Validate_RejectsNegativeCost()
    {
        EquipmentItem item = CreateValidItem();
        item.Cost = -0.01m;

        ArgumentException exception = Assert.Throws<ArgumentException>(() => _validationService.Validate(item))!;

        Assert.That(exception.Message, Does.Contain("Стоимость").IgnoreCase);
    }

    /// <summary>Отклоняет дату, которая не соответствует формату ГГГГ-ММ-ДД.</summary>
    [TestCase("31.12.2025")]
    [TestCase("2025-02-30")]
    public void ValidatePurchaseDate_RejectsInvalidDate(string value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => _validationService.ValidatePurchaseDate(value))!;

        Assert.That(exception.Message, Does.Contain("формате").IgnoreCase);
    }

    private static EquipmentItem CreateValidItem() => new()
    {
        InventoryNumber = "EQ-TEST-01",
        Type = "Ноутбук",
        Model = "Test Model A",
        SerialNumber = "DEMO-SERIAL-01",
        PurchaseDate = DateTime.UtcNow.Date.AddDays(-1),
        WarrantyMonths = 24,
        Cost = 12500.50m,
        Condition = "Исправно",
        Department = "ИТ"
    };
}
