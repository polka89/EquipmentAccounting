using System.Text.Json;
using System.Text.RegularExpressions;
using EquipmentAccounting.Core.Models;
using Microsoft.Data.SqlClient;

namespace EquipmentAccounting.Core.Services;

/// <summary>Предоставляет CRUD-доступ к нормализованной базе Microsoft SQL Server.</summary>
public sealed class DatabaseService
{
    /// <summary>Строка подключения LocalDB по умолчанию.</summary>
    public const string DefaultConnectionString = "Server=(localdb)\\mssqllocaldb;Database=EquipmentAccountingDb;Trusted_Connection=True;TrustServerCertificate=True;";

    private const string DatabaseScriptResourceName = "EquipmentAccounting.Core.init_mssql_15_tables.sql";
    private readonly string _connectionString;
    private readonly string _databaseName;

    /// <summary>Возвращает имя базы данных из текущей строки подключения.</summary>
    public string DatabaseName => _databaseName;

    /// <summary>Создаёт сервис, используя строку подключения из аргумента, переменной среды или appsettings.json.</summary>
    /// <param name="connectionString">Необязательная строка подключения SQL Server.</param>
    public DatabaseService(string? connectionString = null)
    {
        string resolvedConnectionString = connectionString ?? ReadConfiguredConnectionString() ?? DefaultConnectionString;
        var builder = new SqlConnectionStringBuilder(resolvedConnectionString);
        if (string.IsNullOrWhiteSpace(builder.InitialCatalog))
            throw new ArgumentException("В строке подключения должно быть задано имя базы данных.", nameof(connectionString));
        if (!Regex.IsMatch(builder.InitialCatalog, "^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant))
            throw new ArgumentException("Имя базы данных может содержать только латинские буквы, цифры и знак подчёркивания.", nameof(connectionString));
        _databaseName = builder.InitialCatalog;
        _connectionString = builder.ConnectionString;
    }

    /// <summary>Создаёт базу, 15 таблиц и идемпотентно добавляет демонстрационные данные.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var masterBuilder = new SqlConnectionStringBuilder(_connectionString) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(masterBuilder.ConnectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using Stream scriptStream = typeof(DatabaseService).Assembly.GetManifestResourceStream(DatabaseScriptResourceName)
            ?? throw new InvalidOperationException("Не найден встроенный SQL-скрипт начальной схемы.");
        using var reader = new StreamReader(scriptStream);
        string script = (await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false))
            .Replace("EquipmentAccountingDb", _databaseName, StringComparison.Ordinal);

        foreach (string batch in Regex.Split(script, @"(?im)^\s*GO\s*(?:--.*)?\s*$"))
        {
            if (string.IsNullOrWhiteSpace(batch)) continue;
            await using SqlCommand command = connection.CreateCommand();
            command.CommandText = batch;
            command.CommandTimeout = 120;
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Возвращает названия подразделений для выбора в интерфейсе.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Отсортированный список подразделений.</returns>
    public async Task<IReadOnlyList<string>> GetDepartmentsAsync(CancellationToken cancellationToken = default)
    {
        var departments = new List<string>();
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Name FROM dbo.Departments ORDER BY Name;";
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) departments.Add(reader.GetString(0));
        return departments;
    }

    /// <summary>Возвращает названия должностей для выбора в интерфейсе.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Отсортированный список должностей.</returns>
    public async Task<IReadOnlyList<string>> GetPositionsAsync(CancellationToken cancellationToken = default)
    {
        var positions = new List<string>();
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT Name FROM dbo.Positions ORDER BY Name;";
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) positions.Add(reader.GetString(0));
        return positions;
    }

    /// <summary>Добавляет сотрудника с подразделением и должностью из справочников.</summary>
    /// <param name="employee">Новый сотрудник.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Идентификатор созданной записи.</returns>
    public async Task<int> AddEmployeeAsync(Employee employee, CancellationToken cancellationToken = default)
    {
        ValidateEmployee(employee);
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        using SqlTransaction transaction = connection.BeginTransaction();
        int departmentId = await GetOrCreateDepartmentIdAsync(connection, transaction, employee.Department, cancellationToken).ConfigureAwait(false);
        int positionId = await GetOrCreatePositionIdAsync(connection, transaction, employee.Position, cancellationToken).ConfigureAwait(false);
        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO dbo.Employees (DisplayName, DepartmentId, PositionId) OUTPUT INSERTED.EmployeeId VALUES (@name, @departmentId, @positionId);";
        command.Parameters.AddWithValue("@name", employee.DisplayName.Trim());
        command.Parameters.AddWithValue("@departmentId", departmentId);
        command.Parameters.AddWithValue("@positionId", positionId);
        int id = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <summary>Обновляет имя, подразделение и должность сотрудника.</summary>
    /// <param name="employee">Сотрудник с идентификатором и новыми данными.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>true, если запись существует.</returns>
    public async Task<bool> UpdateEmployeeAsync(Employee employee, CancellationToken cancellationToken = default)
    {
        ValidateEmployee(employee);
        if (employee.Id <= 0) throw new ArgumentOutOfRangeException(nameof(employee), "Для изменения требуется идентификатор сотрудника.");
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        using SqlTransaction transaction = connection.BeginTransaction();
        int departmentId = await GetOrCreateDepartmentIdAsync(connection, transaction, employee.Department, cancellationToken).ConfigureAwait(false);
        int positionId = await GetOrCreatePositionIdAsync(connection, transaction, employee.Position, cancellationToken).ConfigureAwait(false);
        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE dbo.Employees SET DisplayName=@name, DepartmentId=@departmentId, PositionId=@positionId WHERE EmployeeId=@id;";
        command.Parameters.AddWithValue("@name", employee.DisplayName.Trim());
        command.Parameters.AddWithValue("@departmentId", departmentId);
        command.Parameters.AddWithValue("@positionId", positionId);
        command.Parameters.AddWithValue("@id", employee.Id);
        bool updated = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return updated;
    }

    /// <summary>Удаляет сотрудника, если за ним не числится техника.</summary>
    /// <param name="employeeId">Идентификатор сотрудника.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>true, если запись удалена.</returns>
    /// <exception cref="InvalidOperationException">Если у сотрудника есть закреплённая техника.</exception>
    public async Task<bool> DeleteEmployeeAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        using SqlTransaction transaction = connection.BeginTransaction();
        await using SqlCommand check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = "SELECT COUNT_BIG(1) FROM dbo.Equipment WHERE AssignedEmployeeId=@id;";
        check.Parameters.AddWithValue("@id", employeeId);
        long assignedCount = Convert.ToInt64(await check.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);
        if (assignedCount > 0)
            throw new InvalidOperationException("Нельзя удалить сотрудника: за ним числится техника. Сначала снимите закрепление.");

        await using (SqlCommand clearHistory = connection.CreateCommand())
        {
            clearHistory.Transaction = transaction;
            clearHistory.CommandText = "UPDATE dbo.Movements SET FromEmployeeId=NULL WHERE FromEmployeeId=@id; UPDATE dbo.Movements SET ToEmployeeId=NULL WHERE ToEmployeeId=@id; UPDATE dbo.MaintenanceLogs SET EmployeeId=NULL WHERE EmployeeId=@id;";
            clearHistory.Parameters.AddWithValue("@id", employeeId);
            await clearHistory.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        await using SqlCommand delete = connection.CreateCommand();
        delete.Transaction = transaction;
        delete.CommandText = "DELETE FROM dbo.Employees WHERE EmployeeId=@id;";
        delete.Parameters.AddWithValue("@id", employeeId);
        bool deleted = await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return deleted;
    }

    /// <summary>Возвращает всех сотрудников с названиями подразделения и должности.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список сотрудников.</returns>
    public async Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken cancellationToken = default)
    {
        var employees = new List<Employee>();
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT e.EmployeeId, e.DisplayName, d.Name, p.Name FROM dbo.Employees e INNER JOIN dbo.Departments d ON d.DepartmentId=e.DepartmentId INNER JOIN dbo.Positions p ON p.PositionId=e.PositionId ORDER BY e.DisplayName;";
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            employees.Add(new Employee { Id = reader.GetInt32(0), DisplayName = reader.GetString(1), Department = reader.GetString(2), Position = reader.GetString(3) });
        }
        return employees;
    }

    /// <summary>Добавляет карточку техники и связывает её со справочниками.</summary>
    /// <param name="item">Новая техника.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task AddEquipmentAsync(EquipmentItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        new ValidationService().Validate(item);
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        using SqlTransaction transaction = connection.BeginTransaction();
        await SaveEquipmentAsync(connection, transaction, item, false, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Ищет технику по инвентарному номеру.</summary>
    /// <param name="inventoryNumber">Инвентарный номер.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Карточка либо null.</returns>
    public async Task<EquipmentItem?> GetEquipmentAsync(string inventoryNumber, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = EquipmentSelect + " WHERE e.InventoryNumber=@inventory;";
        command.Parameters.AddWithValue("@inventory", inventoryNumber);
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? ReadEquipment(reader) : null;
    }

    /// <summary>Возвращает весь перечень техники, отсортированный по инвентарному номеру.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список техники.</returns>
    public async Task<IReadOnlyList<EquipmentItem>> GetAllEquipmentAsync(CancellationToken cancellationToken = default)
    {
        var items = new List<EquipmentItem>();
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = EquipmentSelect + " ORDER BY e.InventoryNumber;";
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) items.Add(ReadEquipment(reader));
        return items;
    }

    /// <summary>Обновляет существующую карточку техники.</summary>
    /// <param name="item">Карточка с актуальными данными.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>true, если запись существует.</returns>
    public async Task<bool> UpdateEquipmentAsync(EquipmentItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        new ValidationService().Validate(item);
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        using SqlTransaction transaction = connection.BeginTransaction();
        bool updated = await SaveEquipmentAsync(connection, transaction, item, true, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return updated;
    }

    /// <summary>Удаляет технику, если она не закреплена за сотрудником.</summary>
    /// <param name="inventoryNumber">Инвентарный номер.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>true, если запись удалена.</returns>
    /// <exception cref="InvalidOperationException">Если техника закреплена за сотрудником.</exception>
    public async Task<bool> DeleteEquipmentAsync(string inventoryNumber, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        using SqlTransaction transaction = connection.BeginTransaction();
        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM dbo.Equipment WHERE InventoryNumber=@inventory AND AssignedEmployeeId IS NULL;";
        command.Parameters.AddWithValue("@inventory", inventoryNumber);
        int deleted = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        if (deleted > 0)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }

        await using SqlCommand check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = "SELECT AssignedEmployeeId FROM dbo.Equipment WHERE InventoryNumber=@inventory;";
        check.Parameters.AddWithValue("@inventory", inventoryNumber);
        object? assignedEmployeeId = await check.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (assignedEmployeeId is not null and not DBNull)
            throw new InvalidOperationException("Нельзя удалить технику, закреплённую за сотрудником. Сначала снимите закрепление.");
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return false;
    }

    /// <summary>Назначает технику сотруднику или снимает назначение и сохраняет запись в истории.</summary>
    /// <param name="inventoryNumber">Инвентарный номер техники.</param>
    /// <param name="employeeId">Идентификатор сотрудника либо null.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <exception cref="KeyNotFoundException">Если техника или сотрудник не найдены.</exception>
    public async Task SetEquipmentAssignmentAsync(string inventoryNumber, int? employeeId, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        using SqlTransaction transaction = connection.BeginTransaction();
        int equipmentId;
        int? fromEmployeeId;
        int? fromLocationId;
        await using (SqlCommand findEquipment = connection.CreateCommand())
        {
            findEquipment.Transaction = transaction;
            findEquipment.CommandText = "SELECT EquipmentId, AssignedEmployeeId, LocationId FROM dbo.Equipment WITH (UPDLOCK, ROWLOCK) WHERE InventoryNumber=@inventory;";
            findEquipment.Parameters.AddWithValue("@inventory", inventoryNumber);
            await using SqlDataReader reader = await findEquipment.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                throw new KeyNotFoundException($"Техника с инвентарным номером {inventoryNumber} не найдена.");
            equipmentId = reader.GetInt32(0);
            fromEmployeeId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
            fromLocationId = reader.IsDBNull(2) ? null : reader.GetInt32(2);
        }
        if (fromEmployeeId == employeeId) return;

        int? toLocationId = fromLocationId;
        if (employeeId is int targetEmployeeId)
        {
            int departmentId;
            await using SqlCommand employeeCommand = connection.CreateCommand();
            employeeCommand.Transaction = transaction;
            employeeCommand.CommandText = "SELECT DepartmentId FROM dbo.Employees WHERE EmployeeId=@id;";
            employeeCommand.Parameters.AddWithValue("@id", targetEmployeeId);
            object? departmentValue = await employeeCommand.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (departmentValue is null or DBNull) throw new KeyNotFoundException($"Сотрудник с идентификатором {targetEmployeeId} не найден.");
            departmentId = Convert.ToInt32(departmentValue, System.Globalization.CultureInfo.InvariantCulture);
            toLocationId = await GetOrCreateLocationIdAsync(connection, transaction, departmentId, cancellationToken).ConfigureAwait(false);
        }

        await using (SqlCommand update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = "UPDATE dbo.Equipment SET AssignedEmployeeId=@employeeId, LocationId=@locationId WHERE EquipmentId=@equipmentId;";
            update.Parameters.AddWithValue("@employeeId", employeeId is int assignedId ? assignedId : DBNull.Value);
            update.Parameters.AddWithValue("@locationId", toLocationId is int locationId ? locationId : DBNull.Value);
            update.Parameters.AddWithValue("@equipmentId", equipmentId);
            await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        await using (SqlCommand history = connection.CreateCommand())
        {
            history.Transaction = transaction;
            history.CommandText = "INSERT INTO dbo.Movements (EquipmentId, FromEmployeeId, ToEmployeeId, FromLocationId, ToLocationId, MovedAtUtc, Notes) VALUES (@equipmentId, @fromEmployee, @toEmployee, @fromLocation, @toLocation, SYSUTCDATETIME(), N'Изменение закрепления');";
            history.Parameters.AddWithValue("@equipmentId", equipmentId);
            history.Parameters.AddWithValue("@fromEmployee", fromEmployeeId is int oldEmployeeId ? oldEmployeeId : DBNull.Value);
            history.Parameters.AddWithValue("@toEmployee", employeeId is int newEmployeeId ? newEmployeeId : DBNull.Value);
            history.Parameters.AddWithValue("@fromLocation", fromLocationId is int oldLocationId ? oldLocationId : DBNull.Value);
            history.Parameters.AddWithValue("@toLocation", toLocationId is int newLocationId ? newLocationId : DBNull.Value);
            await history.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Возвращает историю перемещений от новых записей к старым.</summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список перемещений с названиями подразделений.</returns>
    public async Task<IReadOnlyList<MovementHistory>> GetMovementHistoryAsync(CancellationToken cancellationToken = default)
    {
        var movements = new List<MovementHistory>();
        await using SqlConnection connection = await OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT m.MovementId, e.InventoryNumber, m.FromEmployeeId, m.ToEmployeeId, COALESCE(fd.Name,N''), COALESCE(td.Name,N''), m.MovedAtUtc FROM dbo.Movements m INNER JOIN dbo.Equipment e ON e.EquipmentId=m.EquipmentId LEFT JOIN dbo.Locations fl ON fl.LocationId=m.FromLocationId LEFT JOIN dbo.Departments fd ON fd.DepartmentId=fl.DepartmentId LEFT JOIN dbo.Locations tl ON tl.LocationId=m.ToLocationId LEFT JOIN dbo.Departments td ON td.DepartmentId=tl.DepartmentId ORDER BY m.MovedAtUtc DESC, m.MovementId DESC;";
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            movements.Add(new MovementHistory
            {
                Id = reader.GetInt32(0), InventoryNumber = reader.GetString(1),
                FromEmployeeId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                ToEmployeeId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                FromDepartment = reader.GetString(4), ToDepartment = reader.GetString(5),
                MovedAtUtc = DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc)
            });
        }
        return movements;
    }

    private const string EquipmentSelect = "SELECT e.InventoryNumber, et.Name, model.Name, e.SerialNumber, e.PurchaseDate, COALESCE(w.DurationMonths,0), e.Cost, s.Name, e.AssignedEmployeeId, COALESCE(assignedDepartment.Name, locationDepartment.Name, N'Без подразделения') FROM dbo.Equipment e INNER JOIN dbo.Models model ON model.ModelId=e.ModelId INNER JOIN dbo.EquipmentTypes et ON et.EquipmentTypeId=model.EquipmentTypeId INNER JOIN dbo.EquipmentStatuses s ON s.EquipmentStatusId=e.EquipmentStatusId LEFT JOIN dbo.Warranties w ON w.WarrantyId=e.WarrantyId LEFT JOIN dbo.Employees assignedEmployee ON assignedEmployee.EmployeeId=e.AssignedEmployeeId LEFT JOIN dbo.Departments assignedDepartment ON assignedDepartment.DepartmentId=assignedEmployee.DepartmentId LEFT JOIN dbo.Locations location ON location.LocationId=e.LocationId LEFT JOIN dbo.Departments locationDepartment ON locationDepartment.DepartmentId=location.DepartmentId";

    private async Task<bool> SaveEquipmentAsync(SqlConnection connection, SqlTransaction transaction, EquipmentItem item, bool update, CancellationToken cancellationToken)
    {
        int typeId = await GetOrCreateEquipmentTypeIdAsync(connection, transaction, item.Type, cancellationToken).ConfigureAwait(false);
        int manufacturerId = await GetOrCreateManufacturerIdAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        int modelId = await GetOrCreateModelIdAsync(connection, transaction, item.Model, typeId, manufacturerId, cancellationToken).ConfigureAwait(false);
        int statusId = await GetOrCreateStatusIdAsync(connection, transaction, item.Condition, cancellationToken).ConfigureAwait(false);
        int warrantyId = await GetOrCreateWarrantyIdAsync(connection, transaction, item.WarrantyMonths, item.PurchaseDate, cancellationToken).ConfigureAwait(false);
        int? departmentId = item.AssignedEmployeeId is int assignedId
            ? await GetEmployeeDepartmentIdAsync(connection, transaction, assignedId, cancellationToken).ConfigureAwait(false)
            : await GetOrCreateDepartmentIdAsync(connection, transaction, item.Department, cancellationToken).ConfigureAwait(false);
        int? locationId = departmentId is int currentDepartmentId
            ? await GetOrCreateLocationIdAsync(connection, transaction, currentDepartmentId, cancellationToken).ConfigureAwait(false)
            : null;

        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = update
            ? "UPDATE dbo.Equipment SET ModelId=@modelId, SerialNumber=@serial, PurchaseDate=@purchaseDate, Cost=@cost, EquipmentStatusId=@statusId, WarrantyId=@warrantyId, AssignedEmployeeId=@employeeId, LocationId=@locationId WHERE InventoryNumber=@inventory;"
            : "INSERT INTO dbo.Equipment (InventoryNumber, ModelId, SerialNumber, PurchaseDate, Cost, EquipmentStatusId, WarrantyId, AssignedEmployeeId, LocationId) VALUES (@inventory, @modelId, @serial, @purchaseDate, @cost, @statusId, @warrantyId, @employeeId, @locationId);";
        command.Parameters.AddWithValue("@inventory", item.InventoryNumber);
        command.Parameters.AddWithValue("@modelId", modelId);
        command.Parameters.AddWithValue("@serial", item.SerialNumber);
        command.Parameters.AddWithValue("@purchaseDate", item.PurchaseDate.Date);
        command.Parameters.AddWithValue("@cost", item.Cost);
        command.Parameters.AddWithValue("@statusId", statusId);
        command.Parameters.AddWithValue("@warrantyId", warrantyId);
        command.Parameters.AddWithValue("@employeeId", item.AssignedEmployeeId is int employeeId ? employeeId : DBNull.Value);
        command.Parameters.AddWithValue("@locationId", locationId is int itemLocationId ? itemLocationId : DBNull.Value);
        int affected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return !update || affected > 0;
    }

    private static async Task<int> GetOrCreateEquipmentTypeIdAsync(SqlConnection connection, SqlTransaction transaction, string name, CancellationToken cancellationToken)
    {
        const string sql = "DECLARE @id int; SELECT @id=EquipmentTypeId FROM dbo.EquipmentTypes WHERE Name=@name; IF @id IS NULL BEGIN INSERT dbo.EquipmentTypes(Name) VALUES(@name); SET @id=CONVERT(int,SCOPE_IDENTITY()); END; SELECT @id;";
        return await ExecuteLookupAsync(connection, transaction, sql, "@name", name.Trim(), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> GetOrCreateManufacturerIdAsync(SqlConnection connection, SqlTransaction transaction, CancellationToken cancellationToken)
    {
        const string sql = "DECLARE @id int; SELECT @id=ManufacturerId FROM dbo.Manufacturers WHERE Name=@name; IF @id IS NULL BEGIN INSERT dbo.Manufacturers(Name) VALUES(@name); SET @id=CONVERT(int,SCOPE_IDENTITY()); END; SELECT @id;";
        return await ExecuteLookupAsync(connection, transaction, sql, "@name", "Производитель не указан", cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> GetOrCreateModelIdAsync(SqlConnection connection, SqlTransaction transaction, string name, int typeId, int manufacturerId, CancellationToken cancellationToken)
    {
        const string sql = "DECLARE @id int; SELECT @id=ModelId FROM dbo.Models WHERE Name=@name AND EquipmentTypeId=@typeId; IF @id IS NULL BEGIN INSERT dbo.Models(Name,EquipmentTypeId,ManufacturerId) VALUES(@name,@typeId,@manufacturerId); SET @id=CONVERT(int,SCOPE_IDENTITY()); END; SELECT @id;";
        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue("@name", name.Trim());
        command.Parameters.AddWithValue("@typeId", typeId);
        command.Parameters.AddWithValue("@manufacturerId", manufacturerId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<int> GetOrCreateStatusIdAsync(SqlConnection connection, SqlTransaction transaction, string name, CancellationToken cancellationToken)
    {
        const string sql = "DECLARE @id int; SELECT @id=EquipmentStatusId FROM dbo.EquipmentStatuses WHERE Name=@name; IF @id IS NULL BEGIN INSERT dbo.EquipmentStatuses(Name) VALUES(@name); SET @id=CONVERT(int,SCOPE_IDENTITY()); END; SELECT @id;";
        return await ExecuteLookupAsync(connection, transaction, sql, "@name", name.Trim(), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> GetOrCreateWarrantyIdAsync(SqlConnection connection, SqlTransaction transaction, int months, DateTime purchaseDate, CancellationToken cancellationToken)
    {
        const string sql = "DECLARE @id int; SELECT @id=WarrantyId FROM dbo.Warranties WHERE DurationMonths=@months AND StartDate=@startDate AND SupplierId=1; IF @id IS NULL BEGIN INSERT dbo.Warranties(DurationMonths,StartDate,SupplierId) VALUES(@months,@startDate,1); SET @id=CONVERT(int,SCOPE_IDENTITY()); END; SELECT @id;";
        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue("@months", months);
        command.Parameters.AddWithValue("@startDate", purchaseDate.Date);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<int> GetOrCreateDepartmentIdAsync(SqlConnection connection, SqlTransaction transaction, string name, CancellationToken cancellationToken)
    {
        const string sql = "DECLARE @id int; SELECT @id=DepartmentId FROM dbo.Departments WHERE Name=@name; IF @id IS NULL BEGIN INSERT dbo.Departments(Name) VALUES(@name); SET @id=CONVERT(int,SCOPE_IDENTITY()); END; SELECT @id;";
        return await ExecuteLookupAsync(connection, transaction, sql, "@name", name.Trim(), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> GetOrCreatePositionIdAsync(SqlConnection connection, SqlTransaction transaction, string name, CancellationToken cancellationToken)
    {
        const string sql = "DECLARE @id int; SELECT @id=PositionId FROM dbo.Positions WHERE Name=@name; IF @id IS NULL BEGIN INSERT dbo.Positions(Name) VALUES(@name); SET @id=CONVERT(int,SCOPE_IDENTITY()); END; SELECT @id;";
        return await ExecuteLookupAsync(connection, transaction, sql, "@name", name.Trim(), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> GetOrCreateLocationIdAsync(SqlConnection connection, SqlTransaction transaction, int departmentId, CancellationToken cancellationToken)
    {
        const string sql = "DECLARE @id int; DECLARE @name nvarchar(120)=(SELECT Name + N' офис' FROM dbo.Departments WHERE DepartmentId=@departmentId); SELECT @id=LocationId FROM dbo.Locations WHERE DepartmentId=@departmentId AND Name=@name; IF @id IS NULL BEGIN INSERT dbo.Locations(Name,Address,DepartmentId) VALUES(@name,N'Не указан',@departmentId); SET @id=CONVERT(int,SCOPE_IDENTITY()); END; SELECT @id;";
        return await ExecuteLookupAsync(connection, transaction, sql, "@departmentId", departmentId, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> GetEmployeeDepartmentIdAsync(SqlConnection connection, SqlTransaction transaction, int employeeId, CancellationToken cancellationToken)
    {
        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT DepartmentId FROM dbo.Employees WHERE EmployeeId=@id;";
        command.Parameters.AddWithValue("@id", employeeId);
        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (result is null or DBNull) throw new KeyNotFoundException($"Сотрудник с идентификатором {employeeId} не найден.");
        return Convert.ToInt32(result, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<int> ExecuteLookupAsync(SqlConnection connection, SqlTransaction transaction, string sql, string parameterName, object value, CancellationToken cancellationToken)
    {
        await using SqlCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.AddWithValue(parameterName, value);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        return connection;
    }

    private static void ValidateEmployee(Employee employee)
    {
        ArgumentNullException.ThrowIfNull(employee);
        ArgumentException.ThrowIfNullOrWhiteSpace(employee.DisplayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(employee.Department);
        ArgumentException.ThrowIfNullOrWhiteSpace(employee.Position);
    }

    private static EquipmentItem ReadEquipment(SqlDataReader reader) => new()
    {
        InventoryNumber = reader.GetString(0), Type = reader.GetString(1), Model = reader.GetString(2),
        SerialNumber = reader.GetString(3), PurchaseDate = reader.GetDateTime(4), WarrantyMonths = reader.GetInt32(5),
        Cost = reader.GetDecimal(6), Condition = reader.GetString(7),
        AssignedEmployeeId = reader.IsDBNull(8) ? null : reader.GetInt32(8), Department = reader.GetString(9)
    };

    private static string? ReadConfiguredConnectionString()
    {
        string? environmentConnectionString = Environment.GetEnvironmentVariable("EQUIPMENTACCOUNTING_SQL_CONNECTION");
        if (!string.IsNullOrWhiteSpace(environmentConnectionString)) return environmentConnectionString;

        string settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(settingsPath)) return null;
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(settingsPath));
        return document.RootElement.TryGetProperty("ConnectionStrings", out JsonElement connections) &&
               connections.TryGetProperty("EquipmentAccountingDb", out JsonElement configured) &&
               configured.ValueKind == JsonValueKind.String
            ? configured.GetString()
            : null;
    }
}
