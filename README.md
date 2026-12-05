# Учёт компьютерной техники организации

Решение на C#/.NET с настольным клиентом Windows и автономным Android-клиентом для учёта техники, сотрудников, перемещений и лицензий.

## Архитектура

| Компонент | Назначение |
|---|---|
| `EquipmentNative` | Нативная C++17 библиотека CRC32. Для настольного клиента необязательна: `EquipmentCore` использует managed fallback, если DLL не загружена. |
| `EquipmentCore` | Общие модели, валидация, CRC32 и доступ через `Microsoft.Data.SqlClient` к схеме Microsoft SQL Server из 15 таблиц. |
| `EquipmentDesktop` | WPF-клиент с картотекой, отчётами, закреплениями и историей. Все списки отображаются через `ListView`/`GridView`. Есть CRUD техники и сотрудников. |
| `EquipmentMobile` | .NET MAUI-клиент Android. Работает автономно с JSON-кэшем в папке приложения и демонстрационными данными; LocalDB на Android не используется. |

`EquipmentTests` — NUnit-тесты валидации, эталонных CRC32 и SQL CRUD. База каждого SQL-теста создаётся под уникальным временным именем LocalDB.

### Схема SQL Server

База по умолчанию — `EquipmentAccountingDb`, экземпляр — `(localdb)\mssqllocaldb`, аутентификация Windows. Схема содержит ровно 15 связанных таблиц:

`Equipment`, `EquipmentTypes`, `Manufacturers`, `Models`, `EquipmentStatuses`, `Employees`, `Departments`, `Positions`, `Locations`, `Suppliers`, `Warranties`, `Movements`, `MaintenanceLogs`, `SoftwareLicenses`, `EquipmentLicenses`.

При запуске WPF вызывается `DatabaseService.InitializeAsync`: он создаёт базу при необходимости, применяет встроенный SQL-скрипт и идемпотентно добавляет по 10 демонстрационных строк в каждую таблицу. Сам скрипт также находится в [database/init_mssql_15_tables.sql](database/init_mssql_15_tables.sql).

Настроить подключение можно в `src/EquipmentDesktop/appsettings.json` (`ConnectionStrings:EquipmentAccountingDb`) или переменной среды `EQUIPMENTACCOUNTING_SQL_CONNECTION`. Переменная среды имеет приоритет.

## Требования

- Windows 10/11 и Visual Studio 2022.
- .NET 8 SDK для Core/WPF/тестов и .NET 10 SDK с MAUI workload для Android-клиента.
- SQL Server LocalDB (`(localdb)\mssqllocaldb`) и Windows Authentication.
- Для Android: workload .NET MAUI, Android SDK/JDK и созданный эмулятор.
- CMake 3.20+ и C++ build tools позволяют собрать нативный модуль; их отсутствие не блокирует WPF-сборку, поскольку вызовы CMake продолжаются с предупреждением, а CRC32 имеет резервную реализацию C#.

В Visual Studio Installer установите workload «Разработка классических приложений .NET», «Разработка приложений .NET MAUI» и Android SDK. LocalDB устанавливается компонентами SQL Server Express LocalDB.

## Сборка

Откройте `EquipmentAccounting.sln`, восстановите NuGet-пакеты и выберите **Сборка → Собрать решение**. Командная сборка:

```powershell
dotnet restore EquipmentAccounting.sln
dotnet build EquipmentAccounting.sln --configuration Release
```

Сборка WPF пытается собрать нативный DLL для x64 и скопировать его в выходную папку, если доступны CMake и C++ build tools. Если они не установлены, сборка WPF продолжается, а CRC32 вычисляется резервной реализацией C#. Для самостоятельной сборки откройте x64 Native Tools Command Prompt for VS 2022:

```powershell
cmake -S native\EquipmentNative -B native\EquipmentNative\build -A x64
cmake --build native\EquipmentNative\build --config Release
```

При отсутствии `EquipmentNative.dll` CRC32 вычисляется на C#.

## Запуск настольного приложения

1. В Visual Studio выберите `EquipmentDesktop` запускаемым проектом.
2. Запустите приложение (`F5`). При первом старте LocalDB создаст `EquipmentAccountingDb`, 15 таблиц и тестовые данные.
3. На вкладке «Картотека техники» можно добавить, изменить или удалить устройство, искать, фильтровать и сортировать список.
4. На вкладке «Сотрудники» добавляйте и изменяйте сотрудников. Подразделение и должность выбираются из справочников; удалить сотрудника с закреплённой техникой нельзя.
5. Во вкладке закреплений назначайте технику и просматривайте историю. Отчёт можно сохранить в CSV с UTF-8 BOM.

Пример: выберите `EQ-0001`, назначьте его сотруднику `Сотрудник 01`, затем откройте историю — в ней появится событие назначения. Попытка удалить это устройство будет отклонена; после снятия закрепления удаление станет доступно.

## Запуск Android-приложения

1. Выберите `EquipmentMobile` как запускаемый проект.
2. Выберите Android-эмулятор в панели запуска Visual Studio и нажмите `F5`.
3. Приложение создаст автономный демонстрационный набор в памяти и сохранит JSON-кэш в закрытой папке приложения. Если файл кэша повреждён или недоступен, используются демонстрационные данные в памяти.
4. Выберите сотрудника, откройте его список устройств и нажмите на устройство, чтобы посмотреть CRC32 и подробности.

Android не пытается соединяться с Windows LocalDB. В этой версии сетевой синхронизации с настольной базой нет.

## Тесты

Запуск NUnit-тестов в Visual Studio Test Explorer или командой:

```powershell
dotnet test tests\EquipmentTests\EquipmentTests.csproj --configuration Release
```

Для SQL-интеграционных тестов LocalDB должен быть установлен и запущен. Тесты создают отдельные базы `EquipmentTests_<guid>` и удаляют их после сценария.

Примеры проверок:

- `123456789` даёт CRC32 `CBF43926`.
- Отрицательная стоимость и ошибочная дата отклоняются с понятным исключением.
- Удаление закреплённой техники блокируется, а после снятия назначения проходит.
- Удаление сотрудника с техникой блокируется; справочники отдела и должности сохраняются.

## Документы

- [Техническое задание](docs/TZ.md)
- [Алгоритмы](docs/ALGORITHMS.md)
- [Сравнение CRC32](docs/LOW_LEVEL_COMPARISON.md)
- [Отчёт тестирования](docs/TEST_REPORT.md)
