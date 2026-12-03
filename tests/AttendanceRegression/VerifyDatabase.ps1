param([string]$ConfigurationPath = 'crmHuman/appsettings.json')
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$settings = Get-Content -Raw (Join-Path $repoRoot $ConfigurationPath) | ConvertFrom-Json
$connection = New-Object System.Data.SqlClient.SqlConnection($settings.ConnectionStrings.stringConnect7)
$transaction = $null
try {
    $connection.Open()
    $transaction = $connection.BeginTransaction()
    function Invoke-AttendanceSql([string]$sql, [hashtable]$parameters = @{}) {
        $command = $connection.CreateCommand()
        $command.Transaction = $transaction
        $command.CommandTimeout = 30
        $command.CommandText = $sql
        foreach ($key in $parameters.Keys) { [void]$command.Parameters.AddWithValue($key, $parameters[$key]) }
        $adapter = New-Object System.Data.SqlClient.SqlDataAdapter($command)
        $data = New-Object System.Data.DataSet
        [void]$adapter.Fill($data)
        return ,$data
    }
    # Validate repeatability and SQL compilation without persisting schema/data changes.
    $paymentSchema = Invoke-AttendanceSql "SELECT CASE WHEN COL_LENGTH('dbo.AttendanceRecords','PaidLeaveDays') IS NOT NULL AND COL_LENGTH('dbo.AttendanceRecords','UnpaidLeaveDays') IS NOT NULL AND COL_LENGTH('dbo.AttendanceHolidays','IsPaid') IS NOT NULL AND OBJECT_ID('dbo.AttendanceLeaveTypeRules','U') IS NOT NULL THEN 1 ELSE 0 END AS Ready"
    $migrationNames = @('V116__Preserve_Attendance_Evaluation_During_Sync.sql', 'V117__Merge_Partial_Attendance_Punches.sql')
    if ($paymentSchema.Tables[0].Rows[0].Ready -ne 1) { $migrationNames = @('V115__Attendance_Paid_And_Unpaid_Days.sql') + $migrationNames }
    foreach ($migrationName in $migrationNames) {
        foreach ($attempt in 1..2) {
            $migration = Get-Content -Raw (Join-Path $repoRoot ('migrations/' + $migrationName))
            foreach ($batch in [regex]::Split($migration, '(?im)^\s*GO\s*$')) {
                if (-not [string]::IsNullOrWhiteSpace($batch)) { [void](Invoke-AttendanceSql $batch) }
            }
        }
    }
    $fixture = Invoke-AttendanceSql @'
SELECT TOP 1 a.Id, a.EmployeeId, a.FingerprintCode, a.WorkDate
FROM AttendanceRecords a JOIN Employees e ON e.Id = a.EmployeeId
WHERE ISNULL(e.Deleted,0) = 0 AND e.ResignationDate IS NULL
  AND (e.Onboard IS NULL OR a.WorkDate >= CAST(e.Onboard AS date))
  AND ISNULL(a.IsLocked, 0) = 0
  AND NOT EXISTS (SELECT 1 FROM AttendanceLocks l WHERE l.IsLocked = 1 AND ISNULL(l.Deleted, 0) = 0 AND a.WorkDate BETWEEN l.RangeFrom AND l.RangeTo)
ORDER BY a.WorkDate DESC, a.Id DESC;
'@
    if ($fixture.Tables[0].Rows.Count -eq 0) { throw 'A linked attendance record is required for the SQL regression check.' }
    $record = $fixture.Tables[0].Rows[0]
    $from = [datetime]$record.WorkDate
    $parameters = @{
        '@FromDate' = $from; '@ToDate' = $from; '@Today' = $from.AddDays(1)
        '@EmployeeId' = [int]$record.EmployeeId; '@FingerprintCode' = ''; '@Token' = ''
        '@Offset' = 0; '@Limit' = 1000; '@UserId' = [DBNull]::Value
    }
    [void](Invoke-AttendanceSql "UPDATE AttendanceRecords SET CheckIn='08:00', CheckOut='12:00', WorkDay = .5, PaidLeaveDays = .5, UnpaidLeaveDays = 0, WorkHours = 4, TotalHours = 4 WHERE Id = @Id" @{ '@Id' = [int]$record.Id })
    $source = Get-Content -Raw (Join-Path $repoRoot 'VS.Human.Rep/AttendanceRep.cs')
    foreach ($method in @('GetSummary', 'GetDetails', 'GetDepartmentRulesAsync', 'GetHolidaysAsync', 'GetLeaveTypeRulesAsync', 'GetHolidaysForEvaluationAsync', 'GetRecordsForEvaluationAsync', 'GetEmployeesForEvaluationAsync', 'GetApprovedLeavesForEvaluationAsync')) {
        $start = $source.IndexOf(" $method(")
        if ($start -lt 0) { throw "Method missing: $method" }
        $match = [regex]::Match($source.Substring($start), 'const string sql = @"(?<sql>.*?)";', [Text.RegularExpressions.RegexOptions]::Singleline)
        if (-not $match.Success) { throw "Query missing: $method" }
        $data = Invoke-AttendanceSql $match.Groups['sql'].Value $parameters
        if ($method -eq 'GetSummary') {
            $summary = $data.Tables[0].Rows[0]
            if ($summary.TotalWorkDays -ne .5 -or $summary.TotalPaidLeaveDays -ne .5 -or $summary.TotalPayableDays -ne 1) { throw 'Summary did not preserve actual/paid/payable days.' }
        }
        if ($method -eq 'GetDetails') {
            $detail = $data.Tables[0].Rows[0]
            if ($detail.WorkDay -ne .5 -or $detail.PaidLeaveDays -ne .5) { throw 'Detail did not match the summary.' }
        }
        Write-Output "PASS SQL: $method"
    }
    $updateStart = $source.IndexOf(' UpdateEvaluationAsync(')
    $updateQuery = [regex]::Match($source.Substring($updateStart), 'const string sql = @"(?<sql>.*?)";', [Text.RegularExpressions.RegexOptions]::Singleline).Groups['sql'].Value
    $updateParameters = @{
        '@Id' = [int]$record.Id; '@WorkDay' = .5; '@PaidLeaveDays' = 0; '@UnpaidLeaveDays' = .5
        '@WorkHours' = 4; '@TotalHours' = 4; '@LateMinutes' = 0; '@EarlyMinutes' = 0
        '@Symbol' = 'Regression check'; '@SymbolPlus' = 'NKL'; '@ShiftName' = [DBNull]::Value; '@UserId' = [DBNull]::Value
    }
    [void](Invoke-AttendanceSql $updateQuery $updateParameters)
    $saved = (Invoke-AttendanceSql 'SELECT PaidLeaveDays, UnpaidLeaveDays, SymbolPlus FROM AttendanceRecords WHERE Id = @Id' @{ '@Id' = [int]$record.Id }).Tables[0].Rows[0]
    if ($saved.PaidLeaveDays -ne 0 -or $saved.UnpaidLeaveDays -ne .5 -or $saved.SymbolPlus -ne 'NKL') { throw 'Evaluation did not replace previous payment/status values.' }
    $punchParameters = @{ '@FingerprintCode' = [string]$record.FingerprintCode; '@WorkDate' = $from }
    foreach ($sync in 1..2) {
        [void](Invoke-AttendanceSql @'
EXEC dbo.sp_Attendance_Upsert @FingerprintCode = @FingerprintCode, @WorkDate = @WorkDate,
    @CheckIn = '08:00', @CheckOut = '12:00', @SourceFile = N'ATTENDANCE-REGRESSION';
'@ $punchParameters)
        $afterSync = (Invoke-AttendanceSql 'SELECT WorkDay, WorkHours, PaidLeaveDays, UnpaidLeaveDays, SymbolPlus FROM AttendanceRecords WHERE Id = @Id' @{ '@Id' = [int]$record.Id }).Tables[0].Rows[0]
        if ($afterSync.WorkDay -ne .5 -or $afterSync.WorkHours -ne 4 -or $afterSync.UnpaidLeaveDays -ne .5 -or $afterSync.SymbolPlus -ne 'NKL') { throw 'Raw punch sync erased the last successful attendance calculation.' }
    }
    Write-Output 'PASS SQL: calculate -> raw sync -> repeated raw sync preserves calculated work and leave'
    [void](Invoke-AttendanceSql @'
EXEC dbo.sp_Attendance_Upsert @FingerprintCode = @FingerprintCode, @WorkDate = @WorkDate,
    @CheckIn = NULL, @CheckOut = '11:00', @SourceFile = N'ATTENDANCE-REGRESSION';
'@ $punchParameters)
    $partial = (Invoke-AttendanceSql 'SELECT CheckIn, CheckOut, WorkDay FROM AttendanceRecords WHERE Id = @Id' @{ '@Id' = [int]$record.Id }).Tables[0].Rows[0]
    if ($partial.CheckIn -ne [timespan]'08:00' -or $partial.CheckOut -ne [timespan]'12:00' -or $partial.WorkDay -ne .5) { throw 'A partial raw feed deleted valid punches or calculations.' }
    [void](Invoke-AttendanceSql @'
EXEC dbo.sp_Attendance_Upsert @FingerprintCode = @FingerprintCode, @WorkDate = @WorkDate,
    @CheckIn = '07:55', @CheckOut = '17:05', @SourceFile = N'ATTENDANCE-REGRESSION';
'@ $punchParameters)
    Write-Output 'PASS SQL: partial feeds retain valid punches; new punches extend the daily attendance range'
    [void](Invoke-AttendanceSql @'
EXEC dbo.sp_Attendance_Upsert @FingerprintCode = @FingerprintCode, @WorkDate = @WorkDate,
    @WorkDay = 0, @WorkHours = 0, @TotalHours = 0, @SourceFile = N'AUTO-EVALUATION';
'@ $punchParameters)
    $afterSynthetic = (Invoke-AttendanceSql 'SELECT CheckIn, CheckOut, WorkDay FROM AttendanceRecords WHERE Id = @Id' @{ '@Id' = [int]$record.Id }).Tables[0].Rows[0]
    if ($afterSynthetic.CheckIn -ne [timespan]'07:55' -or $afterSynthetic.CheckOut -ne [timespan]'17:05' -or $afterSynthetic.WorkDay -ne .5) { throw 'Synthetic absence overwrote a real punch.' }
    Write-Output 'PASS SQL: synthetic absence cannot overwrite a real punch during recalculation'
    $updateParameters['@WorkDay'] = 1
    $updateParameters['@WorkHours'] = 8
    $updateParameters['@TotalHours'] = 8
    $updateParameters['@UnpaidLeaveDays'] = 0
    [void](Invoke-AttendanceSql $updateQuery $updateParameters)
    $recalculated = (Invoke-AttendanceSql 'SELECT WorkDay, WorkHours, UnpaidLeaveDays FROM AttendanceRecords WHERE Id = @Id' @{ '@Id' = [int]$record.Id }).Tables[0].Rows[0]
    if ($recalculated.WorkDay -ne 1 -or $recalculated.WorkHours -ne 8 -or $recalculated.UnpaidLeaveDays -ne 0) { throw 'Preserving raw sync blocked a later explicit recalculation.' }
    Write-Output 'PASS SQL: explicit recalculation can still replace the preserved result'
    [void](Invoke-AttendanceSql 'UPDATE AttendanceRecords SET IsLocked = 1 WHERE Id = @Id' @{ '@Id' = [int]$record.Id })
    $updateParameters['@PaidLeaveDays'] = .75
    [void](Invoke-AttendanceSql $updateQuery $updateParameters)
    $locked = (Invoke-AttendanceSql 'SELECT PaidLeaveDays FROM AttendanceRecords WHERE Id = @Id' @{ '@Id' = [int]$record.Id }).Tables[0].Rows[0]
    if ($locked.PaidLeaveDays -ne 0) { throw 'Evaluation changed a locked attendance record.' }
    Write-Output 'PASS SQL: evaluation replaces payment/status values and respects record locks'
    Write-Output 'PASS: migration repeatability and summary/detail agreement. All database changes are rolled back.'
}
finally {
    if ($null -ne $transaction) { $transaction.Rollback(); $transaction.Dispose() }
    $connection.Dispose()
}
