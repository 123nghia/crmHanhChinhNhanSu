
CREATE PROCEDURE [dbo].[sp_Attendance_Upsert]
(
    @EmployeeId int = NULL,
    @FingerprintCode varchar(50),
    @EmployeeName nvarchar(255) = NULL,
    @DepartmentName nvarchar(255) = NULL,
    @PositionName nvarchar(255) = NULL,
    @WorkDate date,
    @DayName nvarchar(20) = NULL,
    @CheckIn time(0) = NULL,
    @CheckOut time(0) = NULL,
    @WorkDay decimal(6,2) = NULL,
    @WorkHours decimal(6,2) = NULL,
    @WorkDayPlus decimal(6,2) = NULL,
    @WorkHoursPlus decimal(6,2) = NULL,
    @LateMinutes int = NULL,
    @EarlyMinutes int = NULL,
    @Shift1 decimal(6,2) = NULL,
    @Shift2 decimal(6,2) = NULL,
    @Shift3 decimal(6,2) = NULL,
    @ShiftName nvarchar(100) = NULL,
    @Symbol nvarchar(200) = NULL,
    @SymbolPlus nvarchar(20) = NULL,
    @TotalHours decimal(6,2) = NULL,
    @SourceFile nvarchar(255) = NULL,
    @RowIndex int = NULL,
    @UserId int = NULL
)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF EXISTS
        (
            SELECT 1
            FROM dbo.AttendanceLocks WITH (UPDLOCK, HOLDLOCK)
            WHERE IsLocked = 1
              AND ISNULL(Deleted, 0) = 0
              AND @WorkDate >= RangeFrom
              AND @WorkDate <= RangeTo
        )
        BEGIN
            COMMIT TRANSACTION;
            RETURN;
        END

        IF EXISTS
        (
            SELECT 1
            FROM dbo.AttendanceRecords WITH (UPDLOCK, HOLDLOCK)
            WHERE FingerprintCode = @FingerprintCode
              AND WorkDate = @WorkDate
              AND ISNULL(IsLocked, 0) = 1
        )
        BEGIN
            COMMIT TRANSACTION;
            RETURN;
        END

        IF EXISTS
        (
            SELECT 1
            FROM dbo.AttendanceRecords WITH (UPDLOCK, HOLDLOCK)
            WHERE FingerprintCode = @FingerprintCode
              AND WorkDate = @WorkDate
        )
        BEGIN
            UPDATE dbo.AttendanceRecords
            SET
                EmployeeId = COALESCE(@EmployeeId, EmployeeId),
                EmployeeName = @EmployeeName,
                DepartmentName = @DepartmentName,
                PositionName = @PositionName,
                DayName = @DayName,
                CheckIn = @CheckIn,
                CheckOut = @CheckOut,
                WorkDay = @WorkDay,
                WorkHours = @WorkHours,
                WorkDayPlus = @WorkDayPlus,
                WorkHoursPlus = @WorkHoursPlus,
                LateMinutes = @LateMinutes,
                EarlyMinutes = @EarlyMinutes,
                Shift1 = @Shift1,
                Shift2 = @Shift2,
                Shift3 = @Shift3,
                ShiftName = @ShiftName,
                Symbol = @Symbol,
                SymbolPlus = @SymbolPlus,
                TotalHours = @TotalHours,
                SourceFile = @SourceFile,
                RowIndex = @RowIndex,
                UpdatedBy = @UserId,
                UpdateAt = GETDATE()
            WHERE FingerprintCode = @FingerprintCode
              AND WorkDate = @WorkDate
              AND ISNULL(IsLocked, 0) = 0;
        END
        ELSE
        BEGIN
            INSERT INTO dbo.AttendanceRecords
            (
                EmployeeId, FingerprintCode, EmployeeName, DepartmentName, PositionName,
                WorkDate, DayName, CheckIn, CheckOut,
                WorkDay, WorkHours, WorkDayPlus, WorkHoursPlus,
                LateMinutes, EarlyMinutes,
                Shift1, Shift2, Shift3, ShiftName,
                Symbol, SymbolPlus, TotalHours,
                SourceFile, RowIndex,
                CreatedBy, CreateAt, UpdatedBy, UpdateAt, IsLocked
            )
            VALUES
            (
                @EmployeeId, @FingerprintCode, @EmployeeName, @DepartmentName, @PositionName,
                @WorkDate, @DayName, @CheckIn, @CheckOut,
                @WorkDay, @WorkHours, @WorkDayPlus, @WorkHoursPlus,
                @LateMinutes, @EarlyMinutes, @Shift1, @Shift2, @Shift3, @ShiftName,
                @Symbol, @SymbolPlus, @TotalHours,
                @SourceFile, @RowIndex,
                @UserId, GETDATE(), @UserId, GETDATE(), 0
            );
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
        BEGIN
            ROLLBACK TRANSACTION;
        END

        ;THROW;
    END CATCH
END
