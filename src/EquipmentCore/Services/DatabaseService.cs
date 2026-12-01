using EquipmentAccounting.Core.Models;
using Microsoft.Data.Sqlite;

namespace EquipmentAccounting.Core.Services;

/// <summary>Предоставляет CRUD-доступ к локальной базе SQLite.</summary>
public sealed class DatabaseService
{
    private readonly string _connectionString;

    /// <summary>Создаёт сервис для указанного файла базы данных.</summary>
    /// <param name="databasePath">Путь к файлу SQLite.</param>
    public DatabaseService(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString();
    }

    /// <summary>Создаёт таблицы и включает проверку внешних ключей.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Employees (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                DisplayName TEXT NOT NULL,
                Department TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS EquipmentItems (
                InventoryNumber TEXT PRIMARY KEY,
                Type TEXT NOT NULL,
                Model TEXT NOT NULL,
                SerialNumber TEXT NOT NULL,
                PurchaseDate TEXT NOT NULL,
                WarrantyMonths INTEGER NOT NULL CHECK (WarrantyMonths >= 0),
                Cost NUMERIC NOT NULL CHECK (Cost >= 0),
                Condition TEXT NOT NULL,
                AssignedEmployeeId INTEGER NULL REFERENCES Employees(Id) ON DELETE RESTRICT,
                Department TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS MovementHistory (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                InventoryNumber TEXT NOT NULL,
                FromEmployeeId INTEGER NULL,
                ToEmployeeId INTEGER NULL,
                FromDepartment TEXT NOT NULL,
                ToDepartment TEXT NOT NULL,
                MovedAtUtc TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Добавляет сотрудника.</summary>
    /// <param name="employee">Новый сотрудник.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Идентификатор добавленного сотрудника.</returns>
    public async Task<int> AddEmployeeAsync(Employee employee, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(employee);
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Employees (DisplayName, Department) VALUES ($name, $department); SELECT last_insert_rowid();";
        command.Parameters.AddWithValue("$name", employee.DisplayName);
        command.Parameters.AddWithValue("$department", employee.Department);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Возвращает всех сотрудников по отображаемому имени.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список сотрудников.</returns>
    public async Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken cancellationToken = default)
    {
        var employees = new List<Employee>();
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Id, DisplayName, Department FROM Employees ORDER BY DisplayName COLLATE NOCASE;";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            employees.Add(new Employee { Id = reader.GetInt32(0), DisplayName = reader.GetString(1), Department = reader.GetString(2) });
        }
        return employees;
    }

    /// <summary>Назначает технику сотруднику или снимает назначение и записывает перемещение в историю.</summary>
    /// <param name="inventoryNumber">Инвентарный номер техники.</param>
    /// <param name="employeeId">Идентификатор сотрудника либо null для снятия закрепления.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <exception cref="KeyNotFoundException">Если техника или сотрудник не найдены.</exception>
    public async Task SetEquipmentAssignmentAsync(string inventoryNumber, int? employeeId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inventoryNumber);
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteTransaction transaction = connection.BeginTransaction();
        await using SqliteCommand findEquipment = connection.CreateCommand();
        findEquipment.Transaction = (SqliteTransaction)transaction;
        findEquipment.CommandText = "SELECT AssignedEmployeeId, Department FROM EquipmentItems WHERE InventoryNumber=$inventory;";
        findEquipment.Parameters.AddWithValue("$inventory", inventoryNumber);
        await using SqliteDataReader itemReader = await findEquipment.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await itemReader.ReadAsync(cancellationToken).ConfigureAwait(false))
            throw new KeyNotFoundException($"Техника с инвентарным номером {inventoryNumber} не найдена.");
        int? fromEmployeeId = itemReader.IsDBNull(0) ? null : itemReader.GetInt32(0);
        string fromDepartment = itemReader.GetString(1);
        await itemReader.DisposeAsync().ConfigureAwait(false);
        if (fromEmployeeId == employeeId) return;

        string toDepartment = fromDepartment;
        if (employeeId is int targetId)
        {
            await using SqliteCommand findEmployee = connection.CreateCommand();
            findEmployee.Transaction = (SqliteTransaction)transaction;
            findEmployee.CommandText = "SELECT Department FROM Employees WHERE Id=$id;";
            findEmployee.Parameters.AddWithValue("$id", targetId);
            object? department = await findEmployee.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (department is null || department is DBNull)
                throw new KeyNotFoundException($"Сотрудник с идентификатором {targetId} не найден.");
            toDepartment = Convert.ToString(department, System.Globalization.CultureInfo.InvariantCulture) ?? fromDepartment;
        }

        await using SqliteCommand update = connection.CreateCommand();
        update.Transaction = (SqliteTransaction)transaction;
        update.CommandText = "UPDATE EquipmentItems SET AssignedEmployeeId=$employee, Department=$department WHERE InventoryNumber=$inventory;";
        update.Parameters.AddWithValue("$employee", employeeId is int assignedId ? assignedId : DBNull.Value);
        update.Parameters.AddWithValue("$department", toDepartment);
        update.Parameters.AddWithValue("$inventory", inventoryNumber);
        await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        await using SqliteCommand history = connection.CreateCommand();
        history.Transaction = (SqliteTransaction)transaction;
        history.CommandText = "INSERT INTO MovementHistory (InventoryNumber, FromEmployeeId, ToEmployeeId, FromDepartment, ToDepartment, MovedAtUtc) VALUES ($inventory, $fromEmployee, $toEmployee, $fromDepartment, $toDepartment, $movedAt);";
        history.Parameters.AddWithValue("$inventory", inventoryNumber);
        history.Parameters.AddWithValue("$fromEmployee", fromEmployeeId is int previousId ? previousId : DBNull.Value);
        history.Parameters.AddWithValue("$toEmployee", employeeId is int nextId ? nextId : DBNull.Value);
        history.Parameters.AddWithValue("$fromDepartment", fromDepartment);
        history.Parameters.AddWithValue("$toDepartment", toDepartment);
        history.Parameters.AddWithValue("$movedAt", DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        await history.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Возвращает историю перемещений техники от новых записей к старым.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список записей истории.</returns>
    public async Task<IReadOnlyList<MovementHistory>> GetMovementHistoryAsync(CancellationToken cancellationToken = default)
    {
        var history = new List<MovementHistory>();
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Id, InventoryNumber, FromEmployeeId, ToEmployeeId, FromDepartment, ToDepartment, MovedAtUtc FROM MovementHistory ORDER BY Id DESC;";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            history.Add(new MovementHistory
            {
                Id = reader.GetInt64(0), InventoryNumber = reader.GetString(1),
                FromEmployeeId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                ToEmployeeId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                FromDepartment = reader.GetString(4), ToDepartment = reader.GetString(5),
                MovedAtUtc = DateTime.Parse(reader.GetString(6), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind)
            });
        }
        return history;
    }

    /// <summary>Добавляет единицу техники.</summary>
    /// <param name="item">Новая техника.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task AddEquipmentAsync(EquipmentItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        new ValidationService().Validate(item);
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO EquipmentItems (InventoryNumber, Type, Model, SerialNumber, PurchaseDate, WarrantyMonths, Cost, Condition, AssignedEmployeeId, Department)
            VALUES ($inventory, $type, $model, $serial, $purchase, $warranty, $cost, $condition, $employee, $department);
            """;
        BindEquipment(command, item);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Ищет технику по инвентарному номеру.</summary>
    /// <param name="inventoryNumber">Инвентарный номер.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Найденная запись или null.</returns>
    public async Task<EquipmentItem?> GetEquipmentAsync(string inventoryNumber, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM EquipmentItems WHERE InventoryNumber = $inventory;";
        command.Parameters.AddWithValue("$inventory", inventoryNumber);
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? ReadEquipment(reader) : null;
    }

    /// <summary>Возвращает все записи техники в порядке инвентарного номера.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список техники.</returns>
    public async Task<IReadOnlyList<EquipmentItem>> GetAllEquipmentAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<EquipmentItem>();
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM EquipmentItems ORDER BY InventoryNumber COLLATE NOCASE;";
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) items.Add(ReadEquipment(reader));
        return items;
    }

    /// <summary>Обновляет существующую технику.</summary>
    /// <param name="item">Запись с обновлёнными полями.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>true, если запись существовала.</returns>
    public async Task<bool> UpdateEquipmentAsync(EquipmentItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        new ValidationService().Validate(item);
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            UPDATE EquipmentItems SET Type=$type, Model=$model, SerialNumber=$serial, PurchaseDate=$purchase, WarrantyMonths=$warranty,
            Cost=$cost, Condition=$condition, AssignedEmployeeId=$employee, Department=$department WHERE InventoryNumber=$inventory;
            """;
        BindEquipment(command, item);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
    }

    /// <summary>Удаляет технику, только если она не закреплена за сотрудником.</summary>
    /// <param name="inventoryNumber">Инвентарный номер.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>true, если запись удалена.</returns>
    /// <exception cref="InvalidOperationException">Если техника закреплена за сотрудником.</exception>
    public async Task<bool> DeleteEquipmentAsync(string inventoryNumber, CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM EquipmentItems WHERE InventoryNumber=$inventory AND AssignedEmployeeId IS NULL;";
        command.Parameters.AddWithValue("$inventory", inventoryNumber);
        int deleted = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (deleted > 0) return true;
        await using SqliteCommand check = connection.CreateCommand();
        check.CommandText = "SELECT AssignedEmployeeId FROM EquipmentItems WHERE InventoryNumber=$inventory;";
        check.Parameters.AddWithValue("$inventory", inventoryNumber);
        object? assigned = await check.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (assigned is not null && assigned is not DBNull)
            throw new InvalidOperationException("Нельзя удалить технику, закреплённую за сотрудником. Сначала снимите закрепление.");
        return false;
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON;";
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return connection;
    }

    private static void BindEquipment(SqliteCommand command, EquipmentItem item)
    {
        command.Parameters.AddWithValue("$inventory", item.InventoryNumber);
        command.Parameters.AddWithValue("$type", item.Type);
        command.Parameters.AddWithValue("$model", item.Model);
        command.Parameters.AddWithValue("$serial", item.SerialNumber);
        command.Parameters.AddWithValue("$purchase", item.PurchaseDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$warranty", item.WarrantyMonths);
        command.Parameters.AddWithValue("$cost", item.Cost);
        command.Parameters.AddWithValue("$condition", item.Condition);
        command.Parameters.AddWithValue("$employee", item.AssignedEmployeeId is int employeeId ? employeeId : DBNull.Value);
        command.Parameters.AddWithValue("$department", item.Department);
    }

    private static EquipmentItem ReadEquipment(SqliteDataReader reader) => new()
    {
        InventoryNumber = reader.GetString(0), Type = reader.GetString(1), Model = reader.GetString(2),
        SerialNumber = reader.GetString(3), PurchaseDate = DateTime.Parse(reader.GetString(4), System.Globalization.CultureInfo.InvariantCulture),
        WarrantyMonths = reader.GetInt32(5), Cost = Convert.ToDecimal(reader.GetValue(6), System.Globalization.CultureInfo.InvariantCulture),
        Condition = reader.GetString(7), AssignedEmployeeId = reader.IsDBNull(8) ? null : reader.GetInt32(8), Department = reader.GetString(9)
    };
}
