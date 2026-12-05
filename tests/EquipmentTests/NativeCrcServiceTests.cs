using EquipmentAccounting.Core.Services;
using NUnit.Framework;

namespace EquipmentAccounting.Tests;

/// <summary>Проверяет CRC32 на эталонных значениях и граничном вводе.</summary>
public sealed class NativeCrcServiceTests
{
    private readonly NativeCrcService _crcService = new();

    /// <summary>Считает CRC32 согласно стандартному эталонному вектору IEEE.</summary>
    /// <param name="value">Строка UTF-8 для проверки.</param>
    /// <param name="expected">Ожидаемая CRC32.</param>
    [TestCase("123456789", 0xCBF43926U)]
    [TestCase("ABC", 0xA3830348U)]
    [TestCase("1234567890", 0x261DAEE5U)]
    public void CalculateInventoryNumberCrc32_MatchesReferenceVectors(string value, uint expected)
    {
        uint actual = _crcService.CalculateInventoryNumberCrc32(value);

        Assert.That(actual, Is.EqualTo(expected));
    }

    /// <summary>Возвращает одинаковый CRC32 для одинакового номера и разные суммы для разных номеров.</summary>
    [Test]
    public void CalculateInventoryNumberCrc32_IsStableForInput()
    {
        uint first = _crcService.CalculateInventoryNumberCrc32("EQ-0001");
        uint repeated = _crcService.CalculateInventoryNumberCrc32("EQ-0001");
        uint other = _crcService.CalculateInventoryNumberCrc32("EQ-0002");

        Assert.That(repeated, Is.EqualTo(first));
        Assert.That(other, Is.Not.EqualTo(first));
    }

    /// <summary>Отклоняет пустое значение до вызова нативного кода.</summary>
    [TestCase("")]
    [TestCase("   ")]
    public void CalculateInventoryNumberCrc32_RejectsEmptyInput(string value)
    {
        Assert.Throws<ArgumentException>(() => _crcService.CalculateInventoryNumberCrc32(value));
    }
}
