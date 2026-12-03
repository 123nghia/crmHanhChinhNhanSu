CREATE OR ALTER PROCEDURE [dbo].[sp_Attendance_Upsert]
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

    -- Device/Access/SQL sync supplies punches, not evaluated work or payroll.
    -- Keep the last successful evaluation until recalculation succeeds.
    DECLARE @PunchOnly bit = CASE
        WHEN @WorkDay IS NULL AND @WorkHours IS NULL AND @TotalHours IS NULL
            AND (@CheckIn IS NOT NULL OR @CheckOut IS NOT NULL) THEN 1
        ELSE 0 END;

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

        -- A punch can arrive after the evaluator took its missing-row snapshot.
        -- Never replace that real punch with an automatically generated absence.
        IF @SourceFile = N'AUTO-EVALUATION'
           AND EXISTS (SELECT 1 FROM dbo.AttendanceRecords WITH (UPDLOCK, HOLDLOCK)
                       WHERE FingerprintCode = @FingerprintCode AND WorkDate = @WorkDate
                         AND (CheckIn IS NOT NULL OR CheckOut IS NOT NULL))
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
                EmployeeName = COALESCE(NULLIF(@EmployeeName, N''), EmployeeName),
                DepartmentName = COALESCE(NULLIF(@DepartmentName, N''), DepartmentName),
                PositionName = COALESCE(NULLIF(@PositionName, N''), PositionName),
                DayName = @DayName,
                -- Raw feeds can contain only a subset of the day's punches.
                -- Keep the earliest entry and latest exit across sync batches.
                CheckIn = CASE WHEN @PunchOnly = 1 AND CheckIn IS NOT NULL
                    THEN CASE WHEN @CheckIn IS NULL OR CheckIn <= @CheckIn THEN CheckIn ELSE @CheckIn END
                    ELSE @CheckIn END,
                CheckOut = CASE WHEN @PunchOnly = 1 AND CheckOut IS NOT NULL
                    THEN CASE WHEN @CheckOut IS NULL OR CheckOut >= @CheckOut THEN CheckOut ELSE @CheckOut END
                    ELSE @CheckOut END,
                WorkDay = CASE WHEN @PunchOnly = 1 THEN WorkDay ELSE @WorkDay END,
                WorkHours = CASE WHEN @PunchOnly = 1 THEN WorkHours ELSE @WorkHours END,
                WorkDayPlus = CASE WHEN @PunchOnly = 1 THEN WorkDayPlus ELSE @WorkDayPlus END,
                WorkHoursPlus = CASE WHEN @PunchOnly = 1 THEN WorkHoursPlus ELSE @WorkHoursPlus END,
                LateMinutes = CASE WHEN @PunchOnly = 1 THEN LateMinutes ELSE @LateMinutes END,
                EarlyMinutes = CASE WHEN @PunchOnly = 1 THEN EarlyMinutes ELSE @EarlyMinutes END,
                Shift1 = CASE WHEN @PunchOnly = 1 THEN Shift1 ELSE @Shift1 END,
                Shift2 = CASE WHEN @PunchOnly = 1 THEN Shift2 ELSE @Shift2 END,
                Shift3 = CASE WHEN @PunchOnly = 1 THEN Shift3 ELSE @Shift3 END,
                ShiftName = CASE WHEN @PunchOnly = 1 THEN ShiftName ELSE @ShiftName END,
                Symbol = CASE WHEN @PunchOnly = 1 THEN Symbol ELSE @Symbol END,
                SymbolPlus = CASE WHEN @PunchOnly = 1 THEN SymbolPlus ELSE @SymbolPlus END,
                TotalHours = CASE WHEN @PunchOnly = 1 THEN TotalHours ELSE @TotalHours END,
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
GO
