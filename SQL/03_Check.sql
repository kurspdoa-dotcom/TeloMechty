-- Проверка структуры и количества записей без изменения данных.
USE [TeloMechty];
GO
IF DB_NAME() <> N'TeloMechty' THROW 50000, N'База не выбрана.', 1;
SELECT @@SERVERNAME AS [Сервер], DB_NAME() AS [База];
SELECT 'clients' AS [Таблица], COUNT_BIG(*) AS [Строк] FROM dbo.clients
UNION ALL SELECT 'users', COUNT_BIG(*) FROM dbo.users
UNION ALL SELECT 'subscriptions', COUNT_BIG(*) FROM dbo.subscriptions
UNION ALL SELECT 'visits', COUNT_BIG(*) FROM dbo.visits
UNION ALL SELECT 'link_codes', COUNT_BIG(*) FROM dbo.link_codes;

SELECT role AS [Роль], COUNT_BIG(*) AS [Учетных записей] FROM dbo.users GROUP BY role;

SELECT OBJECT_NAME(f.parent_object_id) AS [Таблица],
       COL_NAME(c.parent_object_id,c.parent_column_id) AS [Поле],
       OBJECT_NAME(f.referenced_object_id) AS [Связанная таблица],
       COL_NAME(c.referenced_object_id,c.referenced_column_id) AS [Ключ],
       f.delete_referential_action_desc AS [При удалении],
       f.is_disabled AS [Отключен]
FROM sys.foreign_keys AS f
JOIN sys.foreign_key_columns AS c ON c.constraint_object_id=f.object_id
ORDER BY f.object_id, c.constraint_column_id;

SELECT COUNT(*) AS [Всего визитов], COUNT(DISTINCT client_id) AS [Уникальных клиентов],
       COUNT(subscription_id) AS [По абонементу], COUNT(single_price) AS [Разовых]
FROM dbo.visits;
DBCC CHECKCONSTRAINTS WITH ALL_CONSTRAINTS;
