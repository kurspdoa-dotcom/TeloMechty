-- Только для восстановления в отсутствие базы. Не запускайте 01_Create.sql перед восстановлением.
USE master;
GO
DECLARE @file nvarchar(4000)=N'C:\Transfer\TeloMechty.bak'; -- Замените на путь на сервере.
IF DB_ID(N'TeloMechty') IS NOT NULL THROW 50000, N'База уже существует. Замена запрещена.', 1;
DECLARE @data nvarchar(4000)=CONVERT(nvarchar(3800),SERVERPROPERTY('InstanceDefaultDataPath'))+N'TeloMechty.mdf';
DECLARE @log nvarchar(4000)=CONVERT(nvarchar(3800),SERVERPROPERTY('InstanceDefaultLogPath'))+N'TeloMechty_log.ldf';
RESTORE VERIFYONLY FROM DISK=@file WITH CHECKSUM;
RESTORE DATABASE [TeloMechty] FROM DISK=@file WITH CHECKSUM,
    MOVE N'TeloMechty' TO @data, MOVE N'TeloMechty_log' TO @log, RECOVERY;
