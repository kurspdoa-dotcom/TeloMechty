-- Новая копия в стандартном каталоге сервера. Исходная БД сохраняется.
USE master;
GO
IF DB_ID(N'TeloMechty') IS NULL THROW 50000, N'База не найдена.', 1;
DECLARE @folder nvarchar(3000)=CONVERT(nvarchar(3000),SERVERPROPERTY('InstanceDefaultBackupPath'));
IF @folder IS NULL THROW 50000, N'Проверьте каталог копий SQL Server.', 1;
IF RIGHT(@folder,1)<>N'\' SET @folder+=N'\';
DECLARE @file nvarchar(4000)=@folder+N'TeloMechty_'+CONVERT(nvarchar(8),GETDATE(),112)+N'_'+CONVERT(nvarchar(36),NEWID())+N'.bak';
BACKUP DATABASE [TeloMechty] TO DISK=@file WITH COPY_ONLY,CHECKSUM;
RESTORE VERIFYONLY FROM DISK=@file WITH CHECKSUM;
SELECT @file AS [Путь к файлу на сервере];
