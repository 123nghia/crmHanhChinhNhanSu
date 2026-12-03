using System.Data.SqlClient;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Configuration;
using VS.Human.Business;
using VS.Human.Rep;
using VS.Human.Rep.Model;

// Deliberate maintenance command. It never starts the website, scheduled jobs,
// email service or attendance device connection.
if (!args.Contains("--apply"))
{
    Console.WriteLine("Usage: dotnet run --project tools/AttendanceMaintenance -- --apply --from yyyy-MM-dd --to yyyy-MM-dd [--activate-rule-ids 1,2,3]");
    return 1;
}
string? Option(string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}
if (!DateTime.TryParseExact(Option("--from"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)
    || !DateTime.TryParseExact(Option("--to"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var to)
    || from > to || (to - from).TotalDays > 366)
    throw new ArgumentException("Supply an explicit date range of no more than 366 days.");

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root != null && !File.Exists(Path.Combine(root.FullName, "crmHuman", "appsettings.json"))) root = root.Parent;
if (root == null) throw new InvalidOperationException("Repository configuration was not found.");
var configuration = new ConfigurationBuilder().AddJsonFile(Path.Combine(root.FullName, "crmHuman", "appsettings.json")).Build();
await using var connection = new SqlConnection(configuration.GetConnectionString("stringConnect7"));
await connection.OpenAsync();
if (await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.__MigrationHistory WHERE Version = 'V116' AND Success = 1") != 1)
    throw new InvalidOperationException("Apply migration V116 before recalculating production attendance.");

var repository = new AttendanceRep(configuration);
var unit = MaintenanceProxy.Create<IUnitOfWork>((method, _) => method.Name == "get_AttendanceRep" ? repository : throw new NotSupportedException(method.Name));
var business = new AttendanceBusiness(unit, null!, configuration);
var rules = await business.GetDepartmentRulesAsync();
var ruleIds = (Option("--activate-rule-ids") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).Distinct().ToArray();
foreach (var id in ruleIds)
    if (!rules.Any(rule => rule.Id == id)) throw new InvalidOperationException($"Configured shift {id} was not found.");

var parameters = new { From = from, To = to };
var beforeRows = (await connection.QueryAsync(@"
SELECT Id, EmployeeId, FingerprintCode, WorkDate, CheckIn, CheckOut, WorkDay, WorkHours,
       PaidLeaveDays, UnpaidLeaveDays, TotalHours, LateMinutes, EarlyMinutes, Symbol, SymbolPlus, ShiftName, UpdatedBy, UpdateAt
FROM dbo.AttendanceRecords WHERE WorkDate BETWEEN @From AND @To ORDER BY Id;", parameters))
    .Select(row => new Dictionary<string, object>((IDictionary<string, object>)row)).ToList();
var backupPath = Path.Combine(root.FullName, "_build_check", "attendance-repair-before-" + DateTime.UtcNow.AddHours(7).ToString("yyyyMMdd-HHmmss") + ".json");
Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
await File.WriteAllTextAsync(backupPath, JsonSerializer.Serialize(new { From = from, To = to, Rules = rules, Records = beforeRows }));
Console.WriteLine($"Saved pre-recalculation snapshot: {backupPath}");

foreach (var rule in rules.Where(rule => ruleIds.Contains(rule.Id)))
{
    if (rule.IsActive) continue;
    rule.IsActive = true;
    if (!await business.SaveDepartmentRuleAsync(rule, 0)) throw new InvalidOperationException($"Could not enable configured shift {rule.Id}.");
    Console.WriteLine($"Enabled existing shift {rule.Id}; configured hours preserved.");
}
var report = await business.RecalculateAttendanceRangeAsync(from, to, 0);
Console.WriteLine(JsonSerializer.Serialize(report));
var pending = await connection.ExecuteScalarAsync<int>(@"
SELECT COUNT(*) FROM dbo.AttendanceRecords a
WHERE a.WorkDate BETWEEN @From AND @To AND a.WorkDay IS NULL AND ISNULL(a.IsLocked,0) = 0
  AND NOT EXISTS (SELECT 1 FROM dbo.AttendanceLocks l WHERE l.IsLocked=1 AND ISNULL(l.Deleted,0)=0 AND a.WorkDate BETWEEN l.RangeFrom AND l.RangeTo)
  AND EXISTS (SELECT 1 FROM dbo.Employees e WHERE ISNULL(e.Deleted,0)=0
      AND (e.Id=a.EmployeeId OR (a.EmployeeId IS NULL AND e.FingerprintCode=a.FingerprintCode))
      AND EXISTS (SELECT 1 FROM dbo.AttendanceDepartmentRules r WHERE r.IsActive=1 AND ISNULL(r.Deleted,0)=0
          AND (r.DepartmentCode=e.DepartmentCode OR r.DepartmentCode='*')));", parameters);
if (pending > 0) throw new InvalidOperationException($"{pending} linked, unlocked records are still unevaluated.");

// Replay exactly the same punches through the actual repository/procedure.
// This reproduces the failure that previously wiped the calculated totals.
var sample = await connection.QueryFirstOrDefaultAsync<AttendanceRecord>(@"
SELECT TOP 1 * FROM dbo.AttendanceRecords a WHERE WorkDate BETWEEN @From AND @To
    AND WorkDay > 0 AND CheckIn IS NOT NULL AND CheckOut IS NOT NULL AND ISNULL(IsLocked,0)=0
    AND NOT EXISTS (SELECT 1 FROM dbo.AttendanceLocks l WHERE l.IsLocked=1 AND ISNULL(l.Deleted,0)=0 AND a.WorkDate BETWEEN l.RangeFrom AND l.RangeTo)
ORDER BY WorkDate DESC, Id DESC;", parameters);
if (sample == null) throw new InvalidOperationException("No calculated punch record was available to verify sync preservation.");
const string proofQuery = "SELECT WorkDay, WorkHours, TotalHours, PaidLeaveDays, UnpaidLeaveDays FROM dbo.AttendanceRecords WHERE Id=@Id";
var proofBefore = await connection.QuerySingleAsync<CalculationProof>(proofQuery, new { sample.Id });
sample.WorkDay = null;
sample.WorkHours = null;
sample.TotalHours = null;
for (var replay = 0; replay < 2; replay++)
{
    if (!await repository.UpsertAsync(sample, 0)) throw new InvalidOperationException("Punch replay failed.");
    var proofAfter = await connection.QuerySingleAsync<CalculationProof>(proofQuery, new { sample.Id });
    if (JsonSerializer.Serialize(proofBefore) != JsonSerializer.Serialize(proofAfter))
        throw new InvalidOperationException("Raw punch replay changed the successful calculation.");
}
Console.WriteLine("PASS: two raw punch sync replays preserved actual work and paid/unpaid leave.");
var totals = await connection.QueryAsync(@"
SELECT CONVERT(char(7),WorkDate,120) AS Month, COUNT(*) AS Records,
    SUM(CASE WHEN WorkDay IS NULL THEN 1 ELSE 0 END) AS Unevaluated,
    SUM(ISNULL(WorkDay,0)) AS WorkDays, SUM(ISNULL(WorkHours,0)) AS WorkHours,
    SUM(ISNULL(PaidLeaveDays,0)) AS PaidLeaveDays, SUM(ISNULL(UnpaidLeaveDays,0)) AS UnpaidLeaveDays
FROM dbo.AttendanceRecords WHERE WorkDate BETWEEN @From AND @To
GROUP BY CONVERT(char(7),WorkDate,120) ORDER BY Month;", parameters);
foreach (var row in totals) Console.WriteLine(JsonSerializer.Serialize(new Dictionary<string, object>((IDictionary<string, object>)row)));
Console.WriteLine("PASS: all linked, unlocked records covered by active shifts have a stored calculation.");
return 0;

public sealed class CalculationProof
{
    public decimal? WorkDay { get; set; }
    public decimal? WorkHours { get; set; }
    public decimal? TotalHours { get; set; }
    public decimal PaidLeaveDays { get; set; }
    public decimal UnpaidLeaveDays { get; set; }
}
public class MaintenanceProxy : DispatchProxy
{
    public Func<MethodInfo, object?[]?, object?> Handler { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Handler(method!, args);
    public static T Create<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    { var instance = Create<T, MaintenanceProxy>(); ((MaintenanceProxy)(object)instance).Handler = handler; return instance; }
}
