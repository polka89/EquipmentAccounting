using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using EquipmentAccounting.Core.Models;
using EquipmentAccounting.Core.Services;
using Microsoft.Win32;

namespace EquipmentAccounting.Desktop;

/// <summary>Главное окно картотеки, закреплений и отчётов.</summary>
public partial class MainWindow : Window
{
    private readonly DatabaseService _database;
    private readonly ValidationService _validation = new();
    private readonly NativeCrcService _crcService = new();
    private readonly ObservableCollection<EquipmentGridRow> _equipmentRows = [];
    private readonly ObservableCollection<EquipmentGridRow> _reportRows = [];
    private ICollectionView? _equipmentView;
    private IReadOnlyList<EquipmentItem> _equipment = [];
    private IReadOnlyList<Employee> _employees = [];
    private IReadOnlyList<EquipmentGridRow> _lastReport = [];
    private bool _reportGenerated;

    /// <summary>Создаёт главное окно и выбирает локальный файл базы данных.</summary>
    public MainWindow()
    {
        InitializeComponent();
        string dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EquipmentAccounting");
        Directory.CreateDirectory(dataDirectory);
        _database = new DatabaseService(Path.Combine(dataDirectory, "equipment.db"));
        EquipmentGrid.Columns.Add(TextColumn("Инвентарный номер", nameof(EquipmentGridRow.InventoryNumber), 130));
        EquipmentGrid.Columns.Add(TextColumn("CRC32", nameof(EquipmentGridRow.Crc32), 100));
        EquipmentGrid.Columns.Add(TextColumn("Тип", nameof(EquipmentGridRow.Type), 105));
        EquipmentGrid.Columns.Add(TextColumn("Модель", nameof(EquipmentGridRow.Model), 130));
        EquipmentGrid.Columns.Add(TextColumn("Serial number", nameof(EquipmentGridRow.SerialNumber), 130));
        EquipmentGrid.Columns.Add(TextColumn("Дата покупки", nameof(EquipmentGridRow.PurchaseDate), 110));
        EquipmentGrid.Columns.Add(TextColumn("Гарантия, мес.", nameof(EquipmentGridRow.WarrantyMonths), 100));
        EquipmentGrid.Columns.Add(TextColumn("Стоимость", nameof(EquipmentGridRow.Cost), 100));
        EquipmentGrid.Columns.Add(TextColumn("Состояние", nameof(EquipmentGridRow.Condition), 100));
        EquipmentGrid.Columns.Add(TextColumn("Сотрудник", nameof(EquipmentGridRow.AssignedEmployee), 130));
        EquipmentGrid.Columns.Add(TextColumn("Подразделение", nameof(EquipmentGridRow.Department), 130));
        ReportGrid.Columns.Add(TextColumn("Инвентарный номер", nameof(EquipmentGridRow.InventoryNumber), 140));
        ReportGrid.Columns.Add(TextColumn("Тип", nameof(EquipmentGridRow.Type), 110));
        ReportGrid.Columns.Add(TextColumn("Модель", nameof(EquipmentGridRow.Model), 150));
        ReportGrid.Columns.Add(TextColumn("Serial number", nameof(EquipmentGridRow.SerialNumber), 150));
        ReportGrid.Columns.Add(TextColumn("CRC32", nameof(EquipmentGridRow.Crc32), 100));
        ReportGrid.Columns.Add(TextColumn("Дата покупки", nameof(EquipmentGridRow.PurchaseDate), 120));
        ReportGrid.Columns.Add(TextColumn("Гарантия, мес.", nameof(EquipmentGridRow.WarrantyMonths), 100));
        ReportGrid.Columns.Add(TextColumn("Стоимость", nameof(EquipmentGridRow.Cost), 100));
        ReportGrid.Columns.Add(TextColumn("Состояние", nameof(EquipmentGridRow.Condition), 100));
        ReportGrid.Columns.Add(TextColumn("Сотрудник", nameof(EquipmentGridRow.AssignedEmployee), 140));
        ReportGrid.Columns.Add(TextColumn("Подразделение", nameof(EquipmentGridRow.Department), 140));
        _equipmentView = CollectionViewSource.GetDefaultView(_equipmentRows);
        _equipmentView.Filter = MatchesEquipmentFilters;
        EquipmentGrid.ItemsSource = _equipmentView;
        ReportGrid.ItemsSource = _reportRows;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _database.InitializeAsync();
            await SeedDatabaseIfEmptyAsync();
            await RefreshDataAsync();
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, $"Не удалось загрузить базу данных или CRC32-библиотеку.\n{exception.Message}", "Ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task SeedDatabaseIfEmptyAsync()
    {
        if ((await _database.GetAllEquipmentAsync()).Count > 0) return;

        var seedEmployees = new[]
        {
            new Employee { DisplayName = "Сотрудник 01", Department = "ИТ" },
            new Employee { DisplayName = "Сотрудник 02", Department = "Бухгалтерия" },
            new Employee { DisplayName = "Сотрудник 03", Department = "Отдел продаж" },
            new Employee { DisplayName = "Сотрудник 04", Department = "ИТ" }
        };
        var employeeIds = new List<int>();
        foreach (Employee employee in seedEmployees) employeeIds.Add(await _database.AddEmployeeAsync(employee));

        DateTime today = DateTime.Today;
        var seedItems = new[]
        {
            new EquipmentItem { InventoryNumber = "EQ-0001", Type = "Ноутбук", Model = "Model A 14", SerialNumber = "DEMO-LAP-001", PurchaseDate = today.AddMonths(-8), WarrantyMonths = 24, Cost = 78000m, Condition = "Исправно", Department = "ИТ" },
            new EquipmentItem { InventoryNumber = "EQ-0002", Type = "Монитор", Model = "Model M 24", SerialNumber = "DEMO-MON-002", PurchaseDate = today.AddMonths(-30), WarrantyMonths = 24, Cost = 18500m, Condition = "Исправно", Department = "Бухгалтерия" },
            new EquipmentItem { InventoryNumber = "EQ-0003", Type = "Системный блок", Model = "Model S 500", SerialNumber = "DEMO-PC-003", PurchaseDate = today.AddMonths(-4), WarrantyMonths = 36, Cost = 92000m, Condition = "Исправно", Department = "Отдел продаж" },
            new EquipmentItem { InventoryNumber = "EQ-0004", Type = "Клавиатура", Model = "Model K 100", SerialNumber = "DEMO-KEY-004", PurchaseDate = today.AddMonths(-18), WarrantyMonths = 12, Cost = 4200m, Condition = "Требует осмотра", Department = "ИТ" }
        };
        foreach (EquipmentItem item in seedItems) await _database.AddEquipmentAsync(item);
        await _database.SetEquipmentAssignmentAsync(seedItems[0].InventoryNumber, employeeIds[0]);
        await _database.SetEquipmentAssignmentAsync(seedItems[1].InventoryNumber, employeeIds[1]);
    }

    private async Task RefreshDataAsync()
    {
        _equipment = await _database.GetAllEquipmentAsync();
        _employees = await _database.GetEmployeesAsync();
        var employeeNames = _employees.ToDictionary(employee => employee.Id, employee => employee.DisplayName);
        _equipmentRows.Clear();
        foreach (EquipmentItem item in _equipment)
        {
            string crc = _crcService.CalculateInventoryNumberCrc32(item.InventoryNumber).ToString("X8", CultureInfo.InvariantCulture);
            string assignedName = item.AssignedEmployeeId is int employeeId && employeeNames.TryGetValue(employeeId, out string? name) ? name : "Не закреплена";
            _equipmentRows.Add(new EquipmentGridRow(item, crc, assignedName));
        }

        AssignmentEquipmentBox.ItemsSource = _equipment;
        if (AssignmentEquipmentBox.SelectedIndex < 0 && _equipment.Count > 0) AssignmentEquipmentBox.SelectedIndex = 0;
        EmployeeBox.ItemsSource = _employees;
        ReportDepartmentBox.ItemsSource = _equipment.Select(item => item.Department).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(value => value).ToArray();
        if (ReportDepartmentBox.SelectedIndex < 0 && ReportDepartmentBox.Items.Count > 0) ReportDepartmentBox.SelectedIndex = 0;
        ApplyFilters();
        StatusText.Text = $"Записей: {_equipment.Count}. База: локальное хранилище приложения.";
        await RefreshHistoryAsync();
    }

    private async Task RefreshHistoryAsync()
    {
        IReadOnlyList<MovementHistory> movements = await _database.GetMovementHistoryAsync();
        var names = _employees.ToDictionary(employee => employee.Id, employee => employee.DisplayName);
        HistoryGrid.ItemsSource = movements.Select(movement => new MovementGridRow(
            movement.Id, movement.InventoryNumber,
            FormatEmployee(movement.FromEmployeeId, names), FormatEmployee(movement.ToEmployeeId, names),
            movement.FromDepartment, movement.ToDepartment, movement.MovedAtUtc)).ToArray();
    }

    private static string FormatEmployee(int? id, IReadOnlyDictionary<int, string> names)
    {
        if (id is not int employeeId) return "—";
        return names.TryGetValue(employeeId, out string? name) ? name : $"ID {employeeId}";
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new EquipmentEditWindow { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is not EquipmentItem item) return;
        try
        {
            _validation.Validate(item);
            await _database.AddEquipmentAsync(item);
            await RefreshDataAsync();
        }
        catch (Exception exception) when (exception is ArgumentException or Microsoft.Data.Sqlite.SqliteException)
        {
            MessageBox.Show(this, exception.Message, "Не удалось добавить запись", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (EquipmentGrid.SelectedItem is not EquipmentGridRow row)
        {
            MessageBox.Show(this, "Выберите запись для изменения.", "Картотека", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dialog = new EquipmentEditWindow(row.Item) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is not EquipmentItem item) return;
        try
        {
            _validation.Validate(item);
            await _database.UpdateEquipmentAsync(item);
            await RefreshDataAsync();
        }
        catch (Exception exception) when (exception is ArgumentException or Microsoft.Data.Sqlite.SqliteException)
        {
            MessageBox.Show(this, exception.Message, "Не удалось изменить запись", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (EquipmentGrid.SelectedItem is not EquipmentGridRow row)
        {
            MessageBox.Show(this, "Выберите запись для удаления.", "Картотека", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            bool deleted = await _database.DeleteEquipmentAsync(row.InventoryNumber);
            if (!deleted) MessageBox.Show(this, "Запись не найдена.", "Картотека", MessageBoxButton.OK, MessageBoxImage.Information);
            await RefreshDataAsync();
        }
        catch (InvalidOperationException exception)
        {
            MessageBox.Show(this, exception.Message, "Удаление запрещено", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        try { await RefreshDataAsync(); }
        catch (Exception exception) { ShowOperationError(exception); }
    }

    private void Filter_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilters();

    private void SortBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_equipmentView is null || SortBox.SelectedItem is not ComboBoxItem selected) return;
        _equipmentView.SortDescriptions.Clear();
        string property = selected.Tag?.ToString() == "purchase" ? nameof(EquipmentGridRow.PurchaseDate) : nameof(EquipmentGridRow.InventoryNumber);
        ListSortDirection direction = selected.Tag?.ToString() == "purchase" ? ListSortDirection.Descending : ListSortDirection.Ascending;
        _equipmentView.SortDescriptions.Add(new SortDescription(property, direction));
    }

    private bool MatchesEquipmentFilters(object value)
    {
        if (value is not EquipmentGridRow row) return false;
        return Contains(row.Type, TypeFilterBox.Text) && Contains(row.Condition, ConditionFilterBox.Text) &&
               Contains(row.Department, DepartmentFilterBox.Text) &&
               (Contains(row.InventoryNumber, SearchBox.Text) || Contains(row.Model, SearchBox.Text) || Contains(row.SerialNumber, SearchBox.Text));
    }

    private static bool Contains(string value, string filter) => string.IsNullOrWhiteSpace(filter) || value.Contains(filter.Trim(), StringComparison.CurrentCultureIgnoreCase);

    private void ApplyFilters() => _equipmentView?.Refresh();

    private async void Assign_Click(object sender, RoutedEventArgs e)
    {
        if (AssignmentEquipmentBox.SelectedItem is not EquipmentItem item || EmployeeBox.SelectedItem is not Employee employee)
        {
            MessageBox.Show(this, "Выберите технику и сотрудника.", "Закрепление", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            await _database.SetEquipmentAssignmentAsync(item.InventoryNumber, employee.Id);
            await RefreshDataAsync();
            MessageBox.Show(this, $"Техника {item.InventoryNumber} закреплена: {employee.DisplayName}.", "Закрепление", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception) { ShowOperationError(exception); }
    }

    private async void Unassign_Click(object sender, RoutedEventArgs e)
    {
        if (AssignmentEquipmentBox.SelectedItem is not EquipmentItem item)
        {
            MessageBox.Show(this, "Выберите технику.", "Снятие закрепления", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            await _database.SetEquipmentAssignmentAsync(item.InventoryNumber, null);
            await RefreshDataAsync();
            MessageBox.Show(this, $"Закрепление техники {item.InventoryNumber} снято. Запись добавлена в историю.", "Снятие закрепления", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception) { ShowOperationError(exception); }
    }

    private async void RefreshHistory_Click(object sender, RoutedEventArgs e)
    {
        try { await RefreshHistoryAsync(); }
        catch (Exception exception) { ShowOperationError(exception); }
    }

    private async void ReportsTab_Selected(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        try { await RefreshDataAsync(); }
        catch (Exception exception) { ShowOperationError(exception); }
    }

    private void ReportTypeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReportDepartmentBox is not null)
            ReportDepartmentBox.IsEnabled = (ReportTypeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() == "department";
    }

    private void GenerateReport_Click(object sender, RoutedEventArgs e)
    {
        string reportType = (ReportTypeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
        IEnumerable<EquipmentItem> selected = _equipment;
        if (reportType == "department" && ReportDepartmentBox.SelectedItem is string department)
            selected = selected.Where(item => string.Equals(item.Department, department, StringComparison.CurrentCultureIgnoreCase));
        else if (reportType == "expired")
            selected = selected.Where(item => item.PurchaseDate.Date.AddMonths(item.WarrantyMonths) < DateTime.Today);

        var names = _employees.ToDictionary(employee => employee.Id, employee => employee.DisplayName);
        _lastReport = selected.OrderBy(item => item.InventoryNumber, StringComparer.CurrentCultureIgnoreCase)
            .Select(item => new EquipmentGridRow(item,
                _crcService.CalculateInventoryNumberCrc32(item.InventoryNumber).ToString("X8", CultureInfo.InvariantCulture),
                item.AssignedEmployeeId is int id ? FormatEmployee(id, names) : "Не закреплена")).ToArray();
        _reportRows.Clear();
        foreach (EquipmentGridRow row in _lastReport) _reportRows.Add(row);
        _reportGenerated = true;
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (!_reportGenerated)
        {
            MessageBox.Show(this, "Сначала сформируйте отчёт. Текущий результат пуст.", "Экспорт отчёта", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", DefaultExt = ".csv", AddExtension = true, FileName = "equipment-report.csv" };
        if (dialog.ShowDialog(this) != true) return;
        var csv = new StringBuilder();
        csv.AppendLine("Инвентарный номер;CRC32;Тип;Модель;Serial number;Дата покупки;Гарантия, месяцев;Стоимость;Состояние;Сотрудник;Подразделение");
        foreach (EquipmentGridRow row in _lastReport)
        {
            string[] values = [row.InventoryNumber, row.Crc32, row.Type, row.Model, row.SerialNumber,
                row.Item.PurchaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                row.WarrantyMonths.ToString(CultureInfo.InvariantCulture), row.Cost.ToString("0.00", CultureInfo.InvariantCulture),
                row.Condition, row.AssignedEmployee, row.Department];
            csv.AppendLine(string.Join(";", values.Select(EscapeCsv)));
        }
        try
        {
            File.WriteAllText(dialog.FileName, csv.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            MessageBox.Show(this, "Отчёт сохранён в CSV с кодировкой UTF-8 BOM.", "Экспорт отчёта", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (IOException exception)
        {
            MessageBox.Show(this, $"Не удалось сохранить файл. {exception.Message}", "Ошибка экспорта", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string EscapeCsv(string value) => $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static DataGridTextColumn TextColumn(string header, string binding, double width) => new()
    {
        Header = header,
        Binding = new Binding(binding),
        Width = new DataGridLength(width)
    };

    private void ShowOperationError(Exception exception) =>
        MessageBox.Show(this, exception.Message, "Операция не выполнена", MessageBoxButton.OK, MessageBoxImage.Warning);
}

internal sealed class EquipmentGridRow
{
    public EquipmentGridRow(EquipmentItem item, string crc32, string assignedEmployee)
    {
        Item = item;
        InventoryNumber = item.InventoryNumber;
        Crc32 = crc32;
        Type = item.Type;
        Model = item.Model;
        SerialNumber = item.SerialNumber;
        PurchaseDate = item.PurchaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        WarrantyMonths = item.WarrantyMonths;
        Cost = item.Cost.ToString("0.00", CultureInfo.InvariantCulture);
        Condition = item.Condition;
        AssignedEmployee = assignedEmployee;
        Department = item.Department;
    }

    public EquipmentItem Item { get; }
    public string InventoryNumber { get; }
    public string Crc32 { get; }
    public string Type { get; }
    public string Model { get; }
    public string SerialNumber { get; }
    public string PurchaseDate { get; }
    public int WarrantyMonths { get; }
    public string Cost { get; }
    public string Condition { get; }
    public string AssignedEmployee { get; }
    public string Department { get; }
}

internal sealed record MovementGridRow(long Id, string InventoryNumber, string FromEmployee,
    string ToEmployee, string FromDepartment, string ToDepartment, DateTime MovedAtUtc);
