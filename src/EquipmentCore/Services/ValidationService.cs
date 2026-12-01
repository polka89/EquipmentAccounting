using System.Globalization;
using System.Text.RegularExpressions;
using EquipmentAccounting.Core.Models;

namespace EquipmentAccounting.Core.Services;

/// <summary>Проверяет корректность данных техники перед сохранением.</summary>
public sealed partial class ValidationService
{
    /// <summary>Проверяет обязательные поля, номера, даты, гарантию и стоимость.</summary>
    /// <param name="item">Проверяемая техника.</param>
    /// <exception cref="ArgumentNullException">Если передан null.</exception>
    /// <exception cref="ArgumentException">Если одно или несколько полей некорректны.</exception>
    public void Validate(EquipmentItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!InventoryNumberPattern().IsMatch(item.InventoryNumber))
            throw new ArgumentException("Инвентарный номер должен содержать от 2 до 32 латинских букв, цифр, дефисов или подчёркиваний.", nameof(item));
        if (string.IsNullOrWhiteSpace(item.SerialNumber) || item.SerialNumber.Length > 100)
            throw new ArgumentException("Серийный номер обязателен и не должен превышать 100 символов.", nameof(item));
        if (string.IsNullOrWhiteSpace(item.Type) || string.IsNullOrWhiteSpace(item.Model) || string.IsNullOrWhiteSpace(item.Condition))
            throw new ArgumentException("Тип, модель и состояние техники обязательны.", nameof(item));
        if (item.PurchaseDate == default || item.PurchaseDate.Date > DateTime.UtcNow.Date)
            throw new ArgumentException("Дата покупки должна быть задана и не может быть в будущем.", nameof(item));
        if (item.WarrantyMonths < 0 || item.WarrantyMonths > 1200)
            throw new ArgumentException("Гарантийный срок должен быть от 0 до 1200 месяцев.", nameof(item));
        if (item.Cost < 0m || item.Cost > 999_999_999_999m || decimal.Round(item.Cost, 2) != item.Cost)
            throw new ArgumentException("Стоимость должна быть неотрицательной и содержать не более двух знаков после запятой.", nameof(item));
        if (string.IsNullOrWhiteSpace(item.Department))
            throw new ArgumentException("Подразделение обязательно.", nameof(item));
    }

    /// <summary>Проверяет корректность серийного номера и возвращает его без пробелов по краям.</summary>
    /// <param name="serialNumber">Проверяемый номер.</param>
    /// <returns>Нормализованный серийный номер.</returns>
    public string ValidateSerialNumber(string serialNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serialNumber);
        string normalized = serialNumber.Trim();
        if (normalized.Length > 100 || normalized.Any(char.IsControl))
            throw new ArgumentException("Серийный номер слишком длинный или содержит управляющие символы.", nameof(serialNumber));
        return normalized;
    }

    /// <summary>Проверяет дату покупки из текстового ввода в формате ISO 8601.</summary>
    /// <param name="value">Текст даты в формате yyyy-MM-dd.</param>
    /// <returns>Распознанная дата.</returns>
    public DateTime ValidatePurchaseDate(string value)
    {
        if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date) || date.Date > DateTime.UtcNow.Date)
            throw new ArgumentException("Введите дату покупки в формате ГГГГ-ММ-ДД, не позднее сегодняшнего дня.", nameof(value));
        return date;
    }

    /// <summary>Проверяет стоимость из текстового ввода.</summary>
    /// <param name="value">Число с точкой или запятой в качестве десятичного разделителя.</param>
    /// <returns>Проверенная стоимость.</returns>
    public decimal ValidateCost(string value)
    {
        if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal cost) &&
            !decimal.TryParse(value, NumberStyles.Number, CultureInfo.GetCultureInfo("ru-RU"), out cost))
            throw new ArgumentException("Введите стоимость числом.", nameof(value));
        if (cost < 0m || cost > 999_999_999_999m || decimal.Round(cost, 2) != cost)
            throw new ArgumentOutOfRangeException(nameof(value), "Стоимость должна быть неотрицательной и содержать не более двух знаков после запятой.");
        return cost;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{2,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex InventoryNumberPattern();
}
