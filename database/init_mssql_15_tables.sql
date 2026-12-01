/*
  EquipmentAccountingDb: 15 normalized tables.
  DatabaseService substitutes the configured database name for the default
  EquipmentAccountingDb name before executing these batches.
*/
IF DB_ID(N'EquipmentAccountingDb') IS NULL
BEGIN
    DECLARE @createDatabase nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(N'EquipmentAccountingDb');
    EXEC (@createDatabase);
END
GO
USE [EquipmentAccountingDb]
GO

IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Departments
    (
        DepartmentId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Departments PRIMARY KEY,
        Name nvarchar(100) NOT NULL CONSTRAINT UQ_Departments_Name UNIQUE,
        Description nvarchar(300) NOT NULL CONSTRAINT DF_Departments_Description DEFAULT (N'')
    );
END
GO
IF OBJECT_ID(N'dbo.Positions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Positions
    (
        PositionId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Positions PRIMARY KEY,
        Name nvarchar(100) NOT NULL CONSTRAINT UQ_Positions_Name UNIQUE,
        Description nvarchar(300) NOT NULL CONSTRAINT DF_Positions_Description DEFAULT (N'')
    );
END
GO
IF OBJECT_ID(N'dbo.Locations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Locations
    (
        LocationId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Locations PRIMARY KEY,
        Name nvarchar(120) NOT NULL,
        Address nvarchar(250) NOT NULL,
        DepartmentId int NOT NULL,
        CONSTRAINT UQ_Locations_Name_Department UNIQUE (Name, DepartmentId),
        CONSTRAINT FK_Locations_Departments FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments(DepartmentId)
    );
END
GO
IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Suppliers
    (
        SupplierId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Suppliers PRIMARY KEY,
        Name nvarchar(160) NOT NULL CONSTRAINT UQ_Suppliers_Name UNIQUE,
        ContactEmail nvarchar(180) NOT NULL,
        Phone nvarchar(40) NOT NULL
    );
END
GO
IF OBJECT_ID(N'dbo.Manufacturers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Manufacturers
    (
        ManufacturerId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Manufacturers PRIMARY KEY,
        Name nvarchar(160) NOT NULL CONSTRAINT UQ_Manufacturers_Name UNIQUE,
        Website nvarchar(200) NOT NULL CONSTRAINT DF_Manufacturers_Website DEFAULT (N'')
    );
END
GO
IF OBJECT_ID(N'dbo.EquipmentTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EquipmentTypes
    (
        EquipmentTypeId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_EquipmentTypes PRIMARY KEY,
        Name nvarchar(100) NOT NULL CONSTRAINT UQ_EquipmentTypes_Name UNIQUE,
        Description nvarchar(300) NOT NULL CONSTRAINT DF_EquipmentTypes_Description DEFAULT (N'')
    );
END
GO
IF OBJECT_ID(N'dbo.EquipmentStatuses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EquipmentStatuses
    (
        EquipmentStatusId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_EquipmentStatuses PRIMARY KEY,
        Name nvarchar(100) NOT NULL CONSTRAINT UQ_EquipmentStatuses_Name UNIQUE,
        IsAvailable bit NOT NULL CONSTRAINT DF_EquipmentStatuses_IsAvailable DEFAULT (1)
    );
END
GO
IF OBJECT_ID(N'dbo.Models', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Models
    (
        ModelId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Models PRIMARY KEY,
        Name nvarchar(160) NOT NULL,
        EquipmentTypeId int NOT NULL,
        ManufacturerId int NOT NULL,
        CONSTRAINT UQ_Models_Type_Name UNIQUE (EquipmentTypeId, Name),
        CONSTRAINT FK_Models_EquipmentTypes FOREIGN KEY (EquipmentTypeId) REFERENCES dbo.EquipmentTypes(EquipmentTypeId),
        CONSTRAINT FK_Models_Manufacturers FOREIGN KEY (ManufacturerId) REFERENCES dbo.Manufacturers(ManufacturerId)
    );
END
GO
IF OBJECT_ID(N'dbo.Employees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Employees
    (
        EmployeeId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Employees PRIMARY KEY,
        DisplayName nvarchar(160) NOT NULL,
        DepartmentId int NOT NULL,
        PositionId int NOT NULL,
        Email nvarchar(180) NOT NULL CONSTRAINT DF_Employees_Email DEFAULT (N''),
        CONSTRAINT FK_Employees_Departments FOREIGN KEY (DepartmentId) REFERENCES dbo.Departments(DepartmentId),
        CONSTRAINT FK_Employees_Positions FOREIGN KEY (PositionId) REFERENCES dbo.Positions(PositionId)
    );
END
GO
IF OBJECT_ID(N'dbo.Warranties', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Warranties
    (
        WarrantyId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Warranties PRIMARY KEY,
        DurationMonths int NOT NULL CONSTRAINT CK_Warranties_Duration CHECK (DurationMonths BETWEEN 0 AND 1200),
        StartDate date NOT NULL,
        SupplierId int NOT NULL,
        CONSTRAINT FK_Warranties_Suppliers FOREIGN KEY (SupplierId) REFERENCES dbo.Suppliers(SupplierId)
    );
END
GO
IF OBJECT_ID(N'dbo.SoftwareLicenses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SoftwareLicenses
    (
        SoftwareLicenseId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_SoftwareLicenses PRIMARY KEY,
        Name nvarchar(160) NOT NULL,
        LicenseKey nvarchar(120) NOT NULL CONSTRAINT UQ_SoftwareLicenses_LicenseKey UNIQUE,
        SeatCount int NOT NULL CONSTRAINT CK_SoftwareLicenses_SeatCount CHECK (SeatCount > 0),
        ExpirationDate date NULL,
        ManufacturerId int NOT NULL,
        CONSTRAINT FK_SoftwareLicenses_Manufacturers FOREIGN KEY (ManufacturerId) REFERENCES dbo.Manufacturers(ManufacturerId)
    );
END
GO
IF OBJECT_ID(N'dbo.Equipment', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Equipment
    (
        EquipmentId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Equipment PRIMARY KEY,
        InventoryNumber nvarchar(32) NOT NULL CONSTRAINT UQ_Equipment_InventoryNumber UNIQUE,
        ModelId int NOT NULL,
        SerialNumber nvarchar(100) NOT NULL,
        PurchaseDate date NOT NULL,
        Cost decimal(14,2) NOT NULL CONSTRAINT CK_Equipment_Cost CHECK (Cost >= 0),
        EquipmentStatusId int NOT NULL,
        WarrantyId int NULL,
        AssignedEmployeeId int NULL,
        LocationId int NULL,
        CONSTRAINT FK_Equipment_Models FOREIGN KEY (ModelId) REFERENCES dbo.Models(ModelId),
        CONSTRAINT FK_Equipment_EquipmentStatuses FOREIGN KEY (EquipmentStatusId) REFERENCES dbo.EquipmentStatuses(EquipmentStatusId),
        CONSTRAINT FK_Equipment_Warranties FOREIGN KEY (WarrantyId) REFERENCES dbo.Warranties(WarrantyId) ON DELETE SET NULL,
        CONSTRAINT FK_Equipment_Employees FOREIGN KEY (AssignedEmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE SET NULL,
        CONSTRAINT FK_Equipment_Locations FOREIGN KEY (LocationId) REFERENCES dbo.Locations(LocationId) ON DELETE SET NULL
    );
END
GO
IF OBJECT_ID(N'dbo.Movements', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Movements
    (
        MovementId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Movements PRIMARY KEY,
        EquipmentId int NOT NULL,
        FromEmployeeId int NULL,
        ToEmployeeId int NULL,
        FromLocationId int NULL,
        ToLocationId int NULL,
        MovedAtUtc datetime2(0) NOT NULL,
        Notes nvarchar(300) NOT NULL CONSTRAINT DF_Movements_Notes DEFAULT (N''),
        CONSTRAINT FK_Movements_Equipment FOREIGN KEY (EquipmentId) REFERENCES dbo.Equipment(EquipmentId) ON DELETE CASCADE,
        CONSTRAINT FK_Movements_FromEmployee FOREIGN KEY (FromEmployeeId) REFERENCES dbo.Employees(EmployeeId),
        CONSTRAINT FK_Movements_ToEmployee FOREIGN KEY (ToEmployeeId) REFERENCES dbo.Employees(EmployeeId),
        CONSTRAINT FK_Movements_FromLocation FOREIGN KEY (FromLocationId) REFERENCES dbo.Locations(LocationId),
        CONSTRAINT FK_Movements_ToLocation FOREIGN KEY (ToLocationId) REFERENCES dbo.Locations(LocationId)
    );
END
GO
IF OBJECT_ID(N'dbo.MaintenanceLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MaintenanceLogs
    (
        MaintenanceLogId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_MaintenanceLogs PRIMARY KEY,
        EquipmentId int NOT NULL,
        EmployeeId int NULL,
        ServiceDate date NOT NULL,
        Description nvarchar(500) NOT NULL,
        Cost decimal(12,2) NOT NULL CONSTRAINT CK_MaintenanceLogs_Cost CHECK (Cost >= 0),
        CONSTRAINT FK_MaintenanceLogs_Equipment FOREIGN KEY (EquipmentId) REFERENCES dbo.Equipment(EquipmentId) ON DELETE CASCADE,
        CONSTRAINT FK_MaintenanceLogs_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees(EmployeeId)
    );
END
GO
IF OBJECT_ID(N'dbo.EquipmentLicenses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.EquipmentLicenses
    (
        EquipmentId int NOT NULL,
        SoftwareLicenseId int NOT NULL,
        AssignedAt date NOT NULL,
        CONSTRAINT PK_EquipmentLicenses PRIMARY KEY (EquipmentId, SoftwareLicenseId),
        CONSTRAINT FK_EquipmentLicenses_Equipment FOREIGN KEY (EquipmentId) REFERENCES dbo.Equipment(EquipmentId) ON DELETE CASCADE,
        CONSTRAINT FK_EquipmentLicenses_SoftwareLicenses FOREIGN KEY (SoftwareLicenseId) REFERENCES dbo.SoftwareLicenses(SoftwareLicenseId) ON DELETE CASCADE
    );
END
GO

SET IDENTITY_INSERT dbo.Departments ON;
INSERT dbo.Departments (DepartmentId, Name, Description)
SELECT v.DepartmentId, v.Name, v.Description
FROM (VALUES
 (1,N'ИТ',N'Техническая поддержка и инфраструктура'),(2,N'Бухгалтерия',N'Финансовый учёт'),
 (3,N'Отдел продаж',N'Работа с клиентами'),(4,N'Кадры',N'Кадровое администрирование'),
 (5,N'Юридический отдел',N'Правовое сопровождение'),(6,N'Логистика',N'Склад и доставка'),
 (7,N'Маркетинг',N'Продвижение продуктов'),(8,N'Закупки',N'Закупка оборудования'),
 (9,N'Служба безопасности',N'Внутренняя безопасность'),(10,N'Администрация',N'Общее управление')
) AS v(DepartmentId,Name,Description)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Departments d WHERE d.DepartmentId=v.DepartmentId);
SET IDENTITY_INSERT dbo.Departments OFF;
GO
SET IDENTITY_INSERT dbo.Positions ON;
INSERT dbo.Positions (PositionId, Name, Description)
SELECT v.PositionId, v.Name, v.Description
FROM (VALUES
 (1,N'Системный администратор',N'Поддержка ИТ-систем'),(2,N'Бухгалтер',N'Финансовые операции'),
 (3,N'Менеджер',N'Работа с заказами'),(4,N'Специалист по кадрам',N'Кадровые процессы'),
 (5,N'Юрисконсульт',N'Правовые вопросы'),(6,N'Логист',N'Планирование поставок'),
 (7,N'Маркетолог',N'Маркетинговые задачи'),(8,N'Специалист по закупкам',N'Закупочная деятельность'),
 (9,N'Специалист безопасности',N'Контроль доступа'),(10,N'Администратор',N'Административная поддержка')
) AS v(PositionId,Name,Description)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Positions p WHERE p.PositionId=v.PositionId);
SET IDENTITY_INSERT dbo.Positions OFF;
GO
SET IDENTITY_INSERT dbo.Locations ON;
INSERT dbo.Locations (LocationId, Name, Address, DepartmentId)
SELECT v.LocationId, v.Name, v.Address, v.DepartmentId
FROM (VALUES
 (1,N'Офис ИТ',N'Учебный адрес 1',1),(2,N'Офис бухгалтерии',N'Учебный адрес 2',2),
 (3,N'Офис продаж',N'Учебный адрес 3',3),(4,N'Кадровый офис',N'Учебный адрес 4',4),
 (5,N'Юридический офис',N'Учебный адрес 5',5),(6,N'Склад логистики',N'Учебный адрес 6',6),
 (7,N'Маркетинговый офис',N'Учебный адрес 7',7),(8,N'Отдел закупок',N'Учебный адрес 8',8),
 (9,N'Пост безопасности',N'Учебный адрес 9',9),(10,N'Административный офис',N'Учебный адрес 10',10)
) AS v(LocationId,Name,Address,DepartmentId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Locations l WHERE l.LocationId=v.LocationId);
SET IDENTITY_INSERT dbo.Locations OFF;
GO
SET IDENTITY_INSERT dbo.Suppliers ON;
INSERT dbo.Suppliers (SupplierId, Name, ContactEmail, Phone)
SELECT v.SupplierId, v.Name, v.Email, v.Phone
FROM (VALUES
 (1,N'Учебный поставщик 01',N'supplier01@example.invalid',N'+7-000-000-00-01'),
 (2,N'Учебный поставщик 02',N'supplier02@example.invalid',N'+7-000-000-00-02'),
 (3,N'Учебный поставщик 03',N'supplier03@example.invalid',N'+7-000-000-00-03'),
 (4,N'Учебный поставщик 04',N'supplier04@example.invalid',N'+7-000-000-00-04'),
 (5,N'Учебный поставщик 05',N'supplier05@example.invalid',N'+7-000-000-00-05'),
 (6,N'Учебный поставщик 06',N'supplier06@example.invalid',N'+7-000-000-00-06'),
 (7,N'Учебный поставщик 07',N'supplier07@example.invalid',N'+7-000-000-00-07'),
 (8,N'Учебный поставщик 08',N'supplier08@example.invalid',N'+7-000-000-00-08'),
 (9,N'Учебный поставщик 09',N'supplier09@example.invalid',N'+7-000-000-00-09'),
 (10,N'Учебный поставщик 10',N'supplier10@example.invalid',N'+7-000-000-00-10')
) AS v(SupplierId,Name,Email,Phone)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Suppliers s WHERE s.SupplierId=v.SupplierId);
SET IDENTITY_INSERT dbo.Suppliers OFF;
GO
SET IDENTITY_INSERT dbo.Manufacturers ON;
INSERT dbo.Manufacturers (ManufacturerId, Name, Website)
SELECT v.ManufacturerId, v.Name, N'https://example.invalid'
FROM (VALUES
 (1,N'Demo Systems 01'),(2,N'Demo Systems 02'),(3,N'Demo Systems 03'),(4,N'Demo Systems 04'),
 (5,N'Demo Systems 05'),(6,N'Demo Systems 06'),(7,N'Demo Systems 07'),(8,N'Demo Systems 08'),
 (9,N'Demo Systems 09'),(10,N'Demo Systems 10')
) AS v(ManufacturerId,Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Manufacturers m WHERE m.ManufacturerId=v.ManufacturerId);
SET IDENTITY_INSERT dbo.Manufacturers OFF;
GO
SET IDENTITY_INSERT dbo.EquipmentTypes ON;
INSERT dbo.EquipmentTypes (EquipmentTypeId, Name, Description)
SELECT v.EquipmentTypeId, v.Name, N'Демонстрационная категория'
FROM (VALUES
 (1,N'Ноутбук'),(2,N'Монитор'),(3,N'Системный блок'),(4,N'Клавиатура'),(5,N'Мышь'),
 (6,N'Принтер'),(7,N'Сканер'),(8,N'Сервер'),(9,N'Маршрутизатор'),(10,N'Док-станция')
) AS v(EquipmentTypeId,Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.EquipmentTypes t WHERE t.EquipmentTypeId=v.EquipmentTypeId);
SET IDENTITY_INSERT dbo.EquipmentTypes OFF;
GO
SET IDENTITY_INSERT dbo.EquipmentStatuses ON;
INSERT dbo.EquipmentStatuses (EquipmentStatusId, Name, IsAvailable)
SELECT v.EquipmentStatusId, v.Name, v.IsAvailable
FROM (VALUES
 (1,N'Исправно',1),(2,N'Требует осмотра',1),(3,N'В ремонте',0),(4,N'Списано',0),(5,N'На складе',1),
 (6,N'Зарезервировано',0),(7,N'Ожидает диагностики',0),(8,N'Выдано',0),(9,N'Утеряно',0),(10,N'Ожидает списания',0)
) AS v(EquipmentStatusId,Name,IsAvailable)
WHERE NOT EXISTS (SELECT 1 FROM dbo.EquipmentStatuses s WHERE s.EquipmentStatusId=v.EquipmentStatusId);
SET IDENTITY_INSERT dbo.EquipmentStatuses OFF;
GO
SET IDENTITY_INSERT dbo.Models ON;
INSERT dbo.Models (ModelId, Name, EquipmentTypeId, ManufacturerId)
SELECT v.ModelId, v.Name, v.EquipmentTypeId, v.ManufacturerId
FROM (VALUES
 (1,N'Demo Laptop 14',1,1),(2,N'Demo Monitor 24',2,2),(3,N'Demo Desktop 500',3,3),
 (4,N'Demo Keyboard 100',4,4),(5,N'Demo Mouse 2',5,5),(6,N'Demo Printer P1',6,6),
 (7,N'Demo Scanner S1',7,7),(8,N'Demo Server R1',8,8),(9,N'Demo Router X1',9,9),(10,N'Demo Dock D1',10,10)
) AS v(ModelId,Name,EquipmentTypeId,ManufacturerId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Models m WHERE m.ModelId=v.ModelId);
SET IDENTITY_INSERT dbo.Models OFF;
GO
SET IDENTITY_INSERT dbo.Employees ON;
INSERT dbo.Employees (EmployeeId, DisplayName, DepartmentId, PositionId, Email)
SELECT v.EmployeeId, v.DisplayName, v.DepartmentId, v.PositionId, v.Email
FROM (VALUES
 (1,N'Сотрудник 01',1,1,N'employee01@example.invalid'),(2,N'Сотрудник 02',2,2,N'employee02@example.invalid'),
 (3,N'Сотрудник 03',3,3,N'employee03@example.invalid'),(4,N'Сотрудник 04',4,4,N'employee04@example.invalid'),
 (5,N'Сотрудник 05',5,5,N'employee05@example.invalid'),(6,N'Сотрудник 06',6,6,N'employee06@example.invalid'),
 (7,N'Сотрудник 07',7,7,N'employee07@example.invalid'),(8,N'Сотрудник 08',8,8,N'employee08@example.invalid'),
 (9,N'Сотрудник 09',9,9,N'employee09@example.invalid'),(10,N'Сотрудник 10',10,10,N'employee10@example.invalid')
) AS v(EmployeeId,DisplayName,DepartmentId,PositionId,Email)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employees e WHERE e.EmployeeId=v.EmployeeId);
SET IDENTITY_INSERT dbo.Employees OFF;
GO
SET IDENTITY_INSERT dbo.Warranties ON;
INSERT dbo.Warranties (WarrantyId, DurationMonths, StartDate, SupplierId)
SELECT v.WarrantyId, v.DurationMonths, v.StartDate, v.SupplierId
FROM (VALUES
 (1,24,CONVERT(date,'2024-01-15'),1),(2,24,CONVERT(date,'2024-02-15'),2),
 (3,36,CONVERT(date,'2024-03-15'),3),(4,12,CONVERT(date,'2024-04-15'),4),
 (5,24,CONVERT(date,'2024-05-15'),5),(6,36,CONVERT(date,'2024-06-15'),6),
 (7,12,CONVERT(date,'2024-07-15'),7),(8,36,CONVERT(date,'2024-08-15'),8),
 (9,24,CONVERT(date,'2024-09-15'),9),(10,60,CONVERT(date,'2024-10-15'),10)
) AS v(WarrantyId,DurationMonths,StartDate,SupplierId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Warranties w WHERE w.WarrantyId=v.WarrantyId);
SET IDENTITY_INSERT dbo.Warranties OFF;
GO
SET IDENTITY_INSERT dbo.SoftwareLicenses ON;
INSERT dbo.SoftwareLicenses (SoftwareLicenseId, Name, LicenseKey, SeatCount, ExpirationDate, ManufacturerId)
SELECT v.SoftwareLicenseId, v.Name, v.LicenseKey, v.SeatCount, v.ExpirationDate, v.ManufacturerId
FROM (VALUES
 (1,N'Demo Office 01',N'DEMO-LIC-0001',5,CONVERT(date,'2027-01-01'),1),
 (2,N'Demo Security 02',N'DEMO-LIC-0002',10,CONVERT(date,'2027-02-01'),2),
 (3,N'Demo Design 03',N'DEMO-LIC-0003',3,CONVERT(date,'2027-03-01'),3),
 (4,N'Demo Utility 04',N'DEMO-LIC-0004',5,CONVERT(date,'2027-04-01'),4),
 (5,N'Demo Office 05',N'DEMO-LIC-0005',8,CONVERT(date,'2027-05-01'),5),
 (6,N'Demo Security 06',N'DEMO-LIC-0006',12,CONVERT(date,'2027-06-01'),6),
 (7,N'Demo Design 07',N'DEMO-LIC-0007',2,CONVERT(date,'2027-07-01'),7),
 (8,N'Demo Utility 08',N'DEMO-LIC-0008',6,CONVERT(date,'2027-08-01'),8),
 (9,N'Demo Office 09',N'DEMO-LIC-0009',7,CONVERT(date,'2027-09-01'),9),
 (10,N'Demo Security 10',N'DEMO-LIC-0010',4,CONVERT(date,'2027-10-01'),10)
) AS v(SoftwareLicenseId,Name,LicenseKey,SeatCount,ExpirationDate,ManufacturerId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.SoftwareLicenses l WHERE l.SoftwareLicenseId=v.SoftwareLicenseId);
SET IDENTITY_INSERT dbo.SoftwareLicenses OFF;
GO
SET IDENTITY_INSERT dbo.Equipment ON;
INSERT dbo.Equipment (EquipmentId, InventoryNumber, ModelId, SerialNumber, PurchaseDate, Cost, EquipmentStatusId, WarrantyId, AssignedEmployeeId, LocationId)
SELECT v.EquipmentId, v.InventoryNumber, v.ModelId, v.SerialNumber, v.PurchaseDate, v.Cost, v.EquipmentStatusId, v.WarrantyId, v.AssignedEmployeeId, v.LocationId
FROM (VALUES
 (1,N'EQ-0001',1,N'DEMO-SN-0001',CONVERT(date,'2024-01-15'),78000.00,1,1,1,1),
 (2,N'EQ-0002',2,N'DEMO-SN-0002',CONVERT(date,'2024-02-15'),18500.00,1,2,2,2),
 (3,N'EQ-0003',3,N'DEMO-SN-0003',CONVERT(date,'2024-03-15'),92000.00,2,3,3,3),
 (4,N'EQ-0004',4,N'DEMO-SN-0004',CONVERT(date,'2024-04-15'),4200.00,5,4,4,4),
 (5,N'EQ-0005',5,N'DEMO-SN-0005',CONVERT(date,'2024-05-15'),1800.00,1,5,5,5),
 (6,N'EQ-0006',6,N'DEMO-SN-0006',CONVERT(date,'2024-06-15'),36000.00,3,6,6,6),
 (7,N'EQ-0007',7,N'DEMO-SN-0007',CONVERT(date,'2024-07-15'),24000.00,7,7,7,7),
 (8,N'EQ-0008',8,N'DEMO-SN-0008',CONVERT(date,'2024-08-15'),280000.00,1,8,8,8),
 (9,N'EQ-0009',9,N'DEMO-SN-0009',CONVERT(date,'2024-09-15'),12500.00,8,9,9,9),
 (10,N'EQ-0010',10,N'DEMO-SN-0010',CONVERT(date,'2024-10-15'),9800.00,1,10,10,10)
) AS v(EquipmentId,InventoryNumber,ModelId,SerialNumber,PurchaseDate,Cost,EquipmentStatusId,WarrantyId,AssignedEmployeeId,LocationId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Equipment e WHERE e.EquipmentId=v.EquipmentId);
SET IDENTITY_INSERT dbo.Equipment OFF;
GO
SET IDENTITY_INSERT dbo.Movements ON;
INSERT dbo.Movements (MovementId, EquipmentId, FromEmployeeId, ToEmployeeId, FromLocationId, ToLocationId, MovedAtUtc, Notes)
SELECT v.MovementId, v.EquipmentId, v.FromEmployeeId, v.ToEmployeeId, v.FromLocationId, v.ToLocationId, v.MovedAtUtc, N'Демонстрационная запись перемещения'
FROM (VALUES
 (1,1,NULL,1,NULL,1,CONVERT(datetime2,'2024-02-01T10:00:00')),(2,2,NULL,2,NULL,2,CONVERT(datetime2,'2024-03-01T10:00:00')),
 (3,3,NULL,3,NULL,3,CONVERT(datetime2,'2024-04-01T10:00:00')),(4,4,NULL,4,NULL,4,CONVERT(datetime2,'2024-05-01T10:00:00')),
 (5,5,NULL,5,NULL,5,CONVERT(datetime2,'2024-06-01T10:00:00')),(6,6,NULL,6,NULL,6,CONVERT(datetime2,'2024-07-01T10:00:00')),
 (7,7,NULL,7,NULL,7,CONVERT(datetime2,'2024-08-01T10:00:00')),(8,8,NULL,8,NULL,8,CONVERT(datetime2,'2024-09-01T10:00:00')),
 (9,9,NULL,9,NULL,9,CONVERT(datetime2,'2024-10-01T10:00:00')),(10,10,NULL,10,NULL,10,CONVERT(datetime2,'2024-11-01T10:00:00'))
) AS v(MovementId,EquipmentId,FromEmployeeId,ToEmployeeId,FromLocationId,ToLocationId,MovedAtUtc)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Movements m WHERE m.MovementId=v.MovementId);
SET IDENTITY_INSERT dbo.Movements OFF;
GO
SET IDENTITY_INSERT dbo.MaintenanceLogs ON;
INSERT dbo.MaintenanceLogs (MaintenanceLogId, EquipmentId, EmployeeId, ServiceDate, Description, Cost)
SELECT v.MaintenanceLogId, v.EquipmentId, v.EmployeeId, v.ServiceDate, v.Description, v.Cost
FROM (VALUES
 (1,1,1,CONVERT(date,'2024-02-10'),N'Плановая диагностика',0.00),(2,2,2,CONVERT(date,'2024-03-10'),N'Проверка видеовходов',500.00),
 (3,3,3,CONVERT(date,'2024-04-10'),N'Очистка системы охлаждения',1200.00),(4,4,4,CONVERT(date,'2024-05-10'),N'Проверка клавиш',0.00),
 (5,5,5,CONVERT(date,'2024-06-10'),N'Проверка сенсора',0.00),(6,6,6,CONVERT(date,'2024-07-10'),N'Замена расходных материалов',1800.00),
 (7,7,7,CONVERT(date,'2024-08-10'),N'Калибровка сканера',900.00),(8,8,8,CONVERT(date,'2024-09-10'),N'Проверка резервного питания',2500.00),
 (9,9,9,CONVERT(date,'2024-10-10'),N'Обновление конфигурации',700.00),(10,10,10,CONVERT(date,'2024-11-10'),N'Проверка подключения',0.00)
) AS v(MaintenanceLogId,EquipmentId,EmployeeId,ServiceDate,Description,Cost)
WHERE NOT EXISTS (SELECT 1 FROM dbo.MaintenanceLogs m WHERE m.MaintenanceLogId=v.MaintenanceLogId);
SET IDENTITY_INSERT dbo.MaintenanceLogs OFF;
GO
INSERT dbo.EquipmentLicenses (EquipmentId, SoftwareLicenseId, AssignedAt)
SELECT v.EquipmentId, v.SoftwareLicenseId, CONVERT(date,'2024-12-01')
FROM (VALUES (1,1),(2,2),(3,3),(4,4),(5,5),(6,6),(7,7),(8,8),(9,9),(10,10)) AS v(EquipmentId,SoftwareLicenseId)
WHERE NOT EXISTS
(
    SELECT 1 FROM dbo.EquipmentLicenses el
    WHERE el.EquipmentId=v.EquipmentId AND el.SoftwareLicenseId=v.SoftwareLicenseId
);
GO
