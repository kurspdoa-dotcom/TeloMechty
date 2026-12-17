# Запуск приложения на другом компьютере

Пошаговая инструкция: что установить, как перенести проект и базу данных, как запустить приложение и как открыть БД, чтобы посмотреть таблицы и связи.

## 1. Что понадобится

- Windows 10/11 (x64). Приложение WPF работает только в Windows.
- **.NET 10 SDK** — https://dotnet.microsoft.com/download
- **SQL Server 2022** — Express (бесплатно), Developer или Evaluation.
- Для первого запуска — права на создание базы в SQL Server (обычно есть у локального администратора, установившего SQL Server).
- Доступ в интернет — при первом восстановлении пакетов NuGet.
- По желанию: **SQL Server Management Studio (SSMS)** — чтобы смотреть таблицы и связи.
- Проект целиком: `FitnessClub.sln`, `Start-Club.ps1`, `src\FitnessClub.Data`, `src\FitnessClub.Client`, `tests`.

## 2. Установка SQL Server

Если SQL Server уже установлен, пропустите этот шаг. Проверить службы можно в PowerShell:

```powershell
Get-Service | Where-Object { $_.Name -match 'SQL' }
```

Должна быть запущена служба `MSSQLSERVER` (экземпляр по умолчанию `.`) или `MSSQL$SQLEXPRESS` (именованный экземпляр `.\SQLEXPRESS`).

При установке SQL Server 2022 Express выберите проверку подлинности **Windows Authentication** и запомните имя экземпляра. Установка SSMS не обязательна для запуска программы, но удобна для просмотра БД.

## 3. Перенос проекта

Скопируйте папку проекта на новый компьютер (флешка, архив, сетевая папка). Папки `bin`, `obj`, `.vs` можно не копировать — они будут созданы заново при сборке.

## 4. Первый запуск

Откройте PowerShell в папке решения (там, где лежит `FitnessClub.sln`) и выполните:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Start-Club.ps1
```

Для именованного экземпляра SQL Server Express:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Start-Club.ps1 -Instance '.\SQLEXPRESS'
```

Что происходит при запуске:

1. Собирается приложение (при первом запуске скачиваются пакеты Dapper, Microsoft.Data.SqlClient и др.).
2. Приложение подключается к экземпляру SQL Server и базе `TeloMechty`.
3. Если базы нет — создаётся `TeloMechty`, затем применяется схема из [src/FitnessClub.Data/Database/schema.sql](src/FitnessClub.Data/Database/schema.sql).
4. Если в БД ещё нет администратора — откроется окно «Первый администратор». Введите почту и пароль длиной от 8 до 128 символов.
5. После этого можно войти в приложение.

Повторные запуски:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Start-Club.ps1
```

или без скрипта:

```powershell
dotnet run --project src/FitnessClub.Client
```

или запустить собранный файл:

```powershell
.\src\FitnessClub.Client\bin\Debug\net10.0-windows\FitnessClub.Client.exe
```

Скрипт `Start-Club.ps1` всегда запускает приложение с ключом `--setup` — это безопасно для существующей БД: схема только дополняется при отсутствии таблиц, данные сохраняются.

## 5. Учётные записи

- На **новом компьютере с новой базой** администратора создаёте вы сами в окне «Первый администратор».
- При восстановлении существующей базы (см. раздел 6) используйте прежние учётные записи. Данные для входа передавайте отдельно от исходного кода.

Клиентов можно регистрировать в самом приложении кнопкой «Я впервые в клубе» либо создавать администратором в разделе «Клиенты».

## 6. Перенос существующей базы данных

Если на новом компьютере нужны те же клиенты, абонементы и визиты, перенесите базу через резервную копию.

### 6.1. Сделать резервную копию на старом компьютере

```powershell
sqlcmd -S . -E -C -I -Q "BACKUP DATABASE [TeloMechty] TO DISK=N'C:\Temp\TeloMechty.bak' WITH INIT, FORMAT"
```

Папка `C:\Temp` должна существовать. Для именованного экземпляра замените `-S .` на `-S '.\SQLEXPRESS'`. Скопируйте файл `TeloMechty.bak` на новый компьютер.

### 6.2. Восстановить базу на новом компьютере

Сначала посмотрите логические имена файлов внутри копии:

```powershell
sqlcmd -S . -E -C -Q "RESTORE FILELISTONLY FROM DISK=N'C:\Temp\TeloMechty.bak'"
```

В результате будут строки с `LogicalName` — обычно `TeloMechty` (данные, .mdf) и `TeloMechty_log` (журнал, .ldf). Затем восстановите базу (путь к папке данных при необходимости замените, папка должна существовать):

```powershell
sqlcmd -S . -E -C -Q "RESTORE DATABASE [TeloMechty] FROM DISK=N'C:\Temp\TeloMechty.bak' WITH MOVE N'TeloMechty' TO N'C:\SQLData\TeloMechty.mdf', MOVE N'TeloMechty_log' TO N'C:\SQLData\TeloMechty_log.ldf', RECOVERY"
```

### 6.3. Дать доступ своей учётной записи Windows

Если вы локальный администратор и SQL Server установлен вами, доступ обычно уже есть. Если при открытии таблиц возникает ошибка прав, выполните (имя учётной записи замените на своё, например `DESKTOP-ABC\Пользователь`):

```powershell
sqlcmd -S . -E -C -d master -Q "CREATE LOGIN [ИМЯ_ПК\Пользователь] FROM WINDOWS;"
sqlcmd -S . -E -C -d TeloMechty -Q "CREATE USER [ИМЯ_ПК\Пользователь] FOR LOGIN [ИМЯ_ПК\Пользователь]; ALTER ROLE [db_owner] ADD MEMBER [ИМЯ_ПК\Пользователь];"
```

После восстановления пароли из базы сохраняются, повторно создавать администратора не нужно. Запустите приложение как обычно — оно подключится к восстановленной базе `TeloMechty`.

## 7. Как открыть базу и посмотреть таблицы и связи

### Вариант 1. SQL Server Management Studio (SSMS)

1. Установите SSMS (https://learn.microsoft.com/sql/ssms/download-sql-server-management-studio-ssms).
2. Запустите SSMS. В поле **Server name** укажите `.` (экземпляр по умолчанию) или `.\SQLEXPRESS`.
3. **Authentication** — `Windows Authentication`, нажмите **Connect**.
4. В левой панели **Object Explorer** раскройте **Databases → TeloMechty → Tables**. Здесь видны пять таблиц:
   - `dbo.clients` — карточки клиентов;
   - `dbo.users` — учётные записи (администратор и клиенты);
   - `dbo.subscriptions` — абонементы;
   - `dbo.visits` — посещения;
   - `dbo.link_codes` — одноразовые коды привязки карточки к учётной записи.
5. Чтобы посмотреть данные: правый клик по таблице → **Select Top 1000 Rows** (или **Edit Top 200 Rows**).
6. Чтобы увидеть связи: в Object Explorer правый клик по узлу **Database Diagrams** → **New Database Diagram** → отметьте все пять таблиц → **Add**. При первом создании SSMS предложит создать служебные объекты — согласитесь (**Yes**). На диаграмме будут линии связей между таблицами.
7. Связи также видны в каждой таблице в узле **Keys** (первичные и внешние ключи).

### Вариант 2. Команды `sqlcmd`

Открыть список таблиц и количество строк:

```powershell
sqlcmd -S . -E -C -d TeloMechty -W -Q "SELECT t.name AS [Таблица], SUM(p.rows) AS [Строк] FROM sys.tables t JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0,1) GROUP BY t.name ORDER BY t.name"
```

Посмотреть все связи (внешние ключи):

```powershell
sqlcmd -S . -E -C -d TeloMechty -W -Q "SELECT fk.name AS [Связь], OBJECT_NAME(fk.parent_object_id) AS [Дочерняя таблица], COL_NAME(fkc.parent_object_id, fkc.parent_column_id) AS [Поле], OBJECT_NAME(fk.referenced_object_id) AS [Родительская таблица], COL_NAME(fkc.referenced_object_id, fkc.referenced_column_id) AS [Поле], fk.delete_referential_action_desc AS [При удалении] FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id ORDER BY fk.name"
```

Посмотреть данные, например клиентов:

```powershell
sqlcmd -S . -E -C -d TeloMechty -W -Q "SELECT TOP 20 * FROM dbo.clients"
```

### Схема связей

```
clients 1 ────< users          (client_id; при удалении карточки учётная запись удаляется)
clients 1 ────< subscriptions  (client_id)
clients 1 ────< visits         (client_id)
subscriptions 1 ────< visits   (client_id, subscription_id)
clients 1 ────< link_codes     (client_id; при удалении карточки коды удаляются)
```

Точное описание ограничений и индексов находится в [src/FitnessClub.Data/Database/schema.sql](src/FitnessClub.Data/Database/schema.sql).

## 8. Подключение к другому экземпляру SQL Server

Без скрипта строку подключения можно задать переменной среды `ConnectionStrings__Club`:

```powershell
$env:ConnectionStrings__Club = 'Server=.\SQLEXPRESS;Database=TeloMechty;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
dotnet run --project src/FitnessClub.Client
```

`ConnectionStrings__Club` действует только в текущем окне PowerShell. Для сетевого сервера укажите имя узла, доменную учётную запись и при необходимости сертификат:

```powershell
$env:ConnectionStrings__Club = 'Server=club-db;Database=TeloMechty;Integrated Security=True;Encrypt=True;TrustServerCertificate=False'
```

Для локального экземпляра с самоподписанным сертификатом используется `TrustServerCertificate=True`. Для SQL Server Express проще передать `-Instance '.\SQLEXPRESS'` в `Start-Club.ps1`.

## 9. Если что-то не работает

- **`dotnet` не распознан** — не установлен .NET 10 SDK; установите и перезапустите PowerShell.
- **Ошибка «Проверьте электронную почту и пароль»** — неверные логин/пароль или выбрана не та база. Проверьте экземпляр и наличие пользователя: `sqlcmd -S . -E -C -d TeloMechty -W -Q "SELECT login_email, role FROM dbo.users"`.
- **Ошибка подключения / таймаут** — не запущена служба SQL Server, неверное имя экземпляра, нет прав Windows или (для сети) закрыт порт/недоступен сервер.
- **Ошибка сертификата** — добавьте `TrustServerCertificate=True` в строку подключения (для локального сервера).
- **Не удаётся создать базу** — у учётной записи Windows нет прав на создание БД; запустите SQL Server Management Studio под администратором или попросите администратора SQL Server создать `TeloMechty`.
- **«Укажите имя базы данных»** — в строке подключения пропущено `Database=TeloMechty`.

Проверить решение перед запуском можно командами из [README.md](README.md) (раздел «Проверка»).
