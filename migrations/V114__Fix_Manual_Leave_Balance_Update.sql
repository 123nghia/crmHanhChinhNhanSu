PRINT 'Applying migration V114: fix manual used leave days update...';
GO

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[sp_Employee_UpdateLeaveBalance]') AND type IN (N'P', N'PC'))
    DROP PROCEDURE [dbo].[sp_Employee_UpdateLeaveBalance];
GO

CREATE PROCEDURE [dbo].[sp_Employee_UpdateLeaveBalance]
(
    @EmployeeId int,
    @AllowedLeaveDays decimal(18,2) = NULL,
    @CarryOverLeaveDays decimal(18,2) = NULL,
    @UsedLeaveDays decimal(18,2) = NULL,
    @ExpiredLeaveDays decimal(18,2) = NULL,
    @UpdatedBy int = NULL
)
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE Employees
    SET
        AllowedLeaveDays = COALESCE(@AllowedLeaveDays, AllowedLeaveDays),
        CarryOverLeaveDays = COALESCE(@CarryOverLeaveDays, CarryOverLeaveDays),
        UsedLeaveDays = COALESCE(@UsedLeaveDays, UsedLeaveDays),
        ExpiredLeaveDays = COALESCE(@ExpiredLeaveDays, ExpiredLeaveDays),
        UpdateAt = GETDATE(),
        UpdatedBy = @UpdatedBy
    WHERE Id = @EmployeeId;

    SELECT @@ROWCOUNT AS AffectedRows;
END
GO

PRINT 'Migration V114 completed successfully.';
GO
