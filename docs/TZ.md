# Техническое задание: «Учёт компьютерной техники организации»

## Назначение

Система предназначена для учёта техники, сотрудников, подразделений, гарантий, мест хранения, перемещений, обслуживания и лицензий.

## Архитектура

- `EquipmentCore` — модели, валидация, CRC32 с нативной реализацией Windows и резервной реализацией C#, доступ к SQL Server через `Microsoft.Data.SqlClient`.
- `EquipmentNative` — C++ DLL с экспортом `CalculateCRC32`; для WPF она необязательна, поскольку Core использует managed fallback.
- `EquipmentDesktop` — WPF-клиент .NET 8. Списки техники, сотрудников, истории и отчётов строятся только на `ListView`/`GridView`.
- `EquipmentMobile` — .NET MAUI Android-клиент с автономными демонстрационными данными и локальным JSON-кэшем; прямого подключения к Windows LocalDB нет.
- `EquipmentTests` — NUnit-тесты Core и SQL CRUD, использующие отдельные LocalDB базы для сценариев.

## Хранилище

Настольная конфигурация по умолчанию использует Windows Authentication и строку:

`Server=(localdb)\mssqllocaldb;Database=EquipmentAccountingDb;Trusted_Connection=True;TrustServerCertificate=True;`

Строку можно переопределить аргументом `DatabaseService`, переменной окружения `EQUIPMENTACCOUNTING_SQL_CONNECTION` или `appsettings.json`. При первом вызове `InitializeAsync` создаётся база, 15 связанных таблиц и идемпотентно добавляются демонстрационные записи. Полная схема и сиды доступны в `database/init_mssql_15_tables.sql`.

Состав схемы: `Equipment`, `EquipmentTypes`, `Manufacturers`, `Models`, `EquipmentStatuses`, `Employees`, `Departments`, `Positions`, `Locations`, `Suppliers`, `Warranties`, `Movements`, `MaintenanceLogs`, `SoftwareLicenses`, `EquipmentLicenses`.

## Функциональные требования

1. Выполнять CRUD техники и сотрудников; выбор отдела и должности выполняется из справочников.
2. Запрещать удаление техники, закреплённой за сотрудником, и сотрудника, за которым числится техника.
3. Сохранять закрепление и снятие закрепления в `Movements`.
4. Фильтровать технику по типу, состоянию и подразделению; сортировать по инвентарному номеру и дате покупки.
5. Поддерживать отчёт по всей технике, по подразделению и по истёкшей гарантии, а также экспорт CSV с UTF-8 BOM.
6. Мобильное приложение показывает выбранному сотруднику закреплённую технику, карточку устройства и CRC32; ошибки выводятся через `DisplayAlert`.
7. Не использовать реальные персональные данные в демонстрационных данных.

## Ограничения и приёмка

- .NET 8, nullable reference types и `TreatWarningsAsErrors`.
- Публичные классы и методы документируются XML-комментариями.
- LocalDB работает на Windows; Android использует локальный JSON-кэш и демо-данные.
- При недоступной `EquipmentNative.dll` CRC32 вычисляется реализацией C#.
- SQL-интеграционные тесты требуют установленного SQL Server LocalDB.
