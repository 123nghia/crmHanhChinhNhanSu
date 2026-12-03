-- Keep actual attendance separate from approved paid/unpaid time off.
IF COL_LENGTH('dbo.AttendanceHolidays', 'IsPaid') IS NULL
    ALTER TABLE dbo.AttendanceHolidays ADD IsPaid bit NOT NULL
        CONSTRAINT DF_AttendanceHolidays_IsPaid DEFAULT (1) WITH VALUES;
IF COL_LENGTH('dbo.AttendanceRecords', 'PaidLeaveDays') IS NULL
    ALTER TABLE dbo.AttendanceRecords ADD PaidLeaveDays decimal(6,2) NOT NULL
        CONSTRAINT DF_AttendanceRecords_PaidLeaveDays DEFAULT (0) WITH VALUES;
IF COL_LENGTH('dbo.AttendanceRecords', 'UnpaidLeaveDays') IS NULL
    ALTER TABLE dbo.AttendanceRecords ADD UnpaidLeaveDays decimal(6,2) NOT NULL
        CONSTRAINT DF_AttendanceRecords_UnpaidLeaveDays DEFAULT (0) WITH VALUES;

IF OBJECT_ID('dbo.AttendanceLeaveTypeRules', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AttendanceLeaveTypeRules
    (
        LeaveTypeCode varchar(50) NOT NULL PRIMARY KEY,
        IsPaid bit NOT NULL,
        UpdatedBy int NULL,
        UpdateAt datetime NOT NULL CONSTRAINT DF_AttendanceLeaveTypeRules_UpdateAt DEFAULT GETDATE()
    );
END;

-- Names of admin-defined holidays can exceed the legacy 20-character limit.
ALTER TABLE dbo.AttendanceRecords ALTER COLUMN Symbol nvarchar(200) NULL;
GO

DECLARE @definition nvarchar(max) = OBJECT_DEFINITION(OBJECT_ID('dbo.sp_Attendance_Upsert'));
IF @definition IS NOT NULL
BEGIN
    SET @definition = REPLACE(@definition, 'CREATE PROCEDURE', 'ALTER PROCEDURE');
    SET @definition = REPLACE(@definition, '@Symbol nvarchar(20)', '@Symbol nvarchar(200)');
    EXEC sys.sp_executesql @definition;
END;
