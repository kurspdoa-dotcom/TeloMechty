-- Запустите в SSMS целиком. Создаются только отсутствующие объекты схемы проекта.
USE [master];
GO
IF DB_ID(N'TeloMechty') IS NULL
    EXEC(N'CREATE DATABASE [TeloMechty]');
GO
USE [TeloMechty];
GO
IF DB_NAME() <> N'TeloMechty' THROW 50000, N'База не выбрана.', 1;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID('dbo.clients') IS NULL
BEGIN
    CREATE TABLE dbo.clients (
        client_id int IDENTITY PRIMARY KEY,
        last_name nvarchar(50) NOT NULL, first_name nvarchar(50) NOT NULL,
        middle_name nvarchar(50), phone varchar(20) NOT NULL,
        email nvarchar(254), birth_date date
    );
    CREATE INDEX ix_clients_phone ON dbo.clients(phone);
    CREATE TABLE dbo.users (
        user_id int IDENTITY PRIMARY KEY,
        client_id int REFERENCES dbo.clients(client_id) ON DELETE CASCADE,
        login_email nvarchar(254) NOT NULL UNIQUE,
        password_hash nvarchar(256) NOT NULL,
        role varchar(16) NOT NULL,
        CHECK ((role='admin' AND client_id IS NULL) OR (role='client' AND client_id IS NOT NULL))
    );
    CREATE UNIQUE INDEX ux_user_client ON dbo.users(client_id) WHERE client_id IS NOT NULL;
    CREATE TABLE dbo.subscriptions (
        subscription_id int IDENTITY PRIMARY KEY, client_id int NOT NULL REFERENCES dbo.clients,
        start_date date NOT NULL, end_date date NOT NULL, price decimal(12,2) NOT NULL,
        CHECK (start_date <= end_date AND price >= 0),
        UNIQUE (client_id, subscription_id)
    );
    CREATE TABLE dbo.visits (
        visit_id int IDENTITY PRIMARY KEY, client_id int NOT NULL REFERENCES dbo.clients,
        subscription_id int, visited_at datetime2(0) NOT NULL, single_price decimal(12,2),
        FOREIGN KEY (client_id,subscription_id) REFERENCES dbo.subscriptions(client_id,subscription_id),
        CHECK ((subscription_id IS NULL AND single_price IS NOT NULL AND single_price>=0)
               OR (subscription_id IS NOT NULL AND single_price IS NULL))
    );
    CREATE INDEX ix_visits_period ON dbo.visits(visited_at) INCLUDE(client_id,subscription_id);
END;
IF OBJECT_ID('dbo.link_codes') IS NULL
BEGIN
    CREATE TABLE dbo.link_codes (
        code_id    int IDENTITY PRIMARY KEY,
        client_id  int NOT NULL REFERENCES dbo.clients(client_id) ON DELETE CASCADE,
        code       char(6) NOT NULL,
        created_at datetime2(0) NOT NULL DEFAULT GETDATE(),
        expires_at datetime2(0) NOT NULL,
        used       bit NOT NULL DEFAULT 0
    );
    CREATE UNIQUE INDEX ux_link_active
        ON dbo.link_codes(client_id) WHERE used = 0;
END;
COMMIT;
