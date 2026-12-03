using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;
using System.Globalization;
using VS.Human.Business;
using VS.Human.Item;
using VS.Human.Rep;
using VS.Human.Rep.Model;

// Run: dotnet run --project tests/AttendanceRegression
// No database connection or test-framework dependency required.
var passed = 0;
var weekday = new DateTime(2026, 11, 2);
var rule = Rule("*", "08:00", "12:00", "13:00", "17:00");

Check("full day excludes lunch", () =>
{
    var result = Evaluate(Punch("07:30", "17:30"));
    Equal(1m, result.WorkDay); Equal(8m, result.WorkHours);
    Equal(0, result.LateMinutes); Equal(0, result.EarlyMinutes);
});
Check("half day", () => { var r = Evaluate(Punch("08:00", "12:00")); Equal(.5m, r.WorkDay); Equal(4m, r.WorkHours); });
Check("one punch cannot earn a day", () => { var p = Punch("08:00", "17:00"); p.CheckIn = null; Equal(0m, Evaluate(p).WorkDay); });
Check("duplicate single punch", () => Equal(0m, Evaluate(Punch("08:00", "08:00")).WorkDay));
Check("late and early minutes", () => { var r = Evaluate(Punch("08:15", "16:45")); Equal(15, r.LateMinutes); Equal(15, r.EarlyMinutes); });
Check("paid admin day without punches", () => { var r = Evaluate(Empty(), holiday: Holiday(true)); Equal(0m, r.WorkDay); Equal(1m, r.PaidLeaveDays); Equal(0m, r.UnpaidLeaveDays); });
Check("unpaid admin day without punches", () => { var r = Evaluate(Empty(), holiday: Holiday(false)); Equal(0m, r.PaidLeaveDays); Equal(1m, r.UnpaidLeaveDays); });
Check("half work and half paid leave", () => { var r = Evaluate(Punch("08:00", "12:00"), Leave(true, .5m)); Equal(.5m, r.WorkDay); Equal(.5m, r.PaidLeaveDays); });
Check("full work and holiday never double count", () => { var r = Evaluate(Punch("08:00", "17:00"), holiday: Holiday(true)); Equal(1m, r.WorkDay); Equal(0m, r.PaidLeaveDays); });
Check("holiday overrides leave payment policy", () => { var r = Evaluate(Empty(), Leave(true), Holiday(false)); Equal(0m, r.PaidLeaveDays); Equal(1m, r.UnpaidLeaveDays); });
Check("weekly off does not earn additional leave credit", () => { var p = Empty(); p.WorkDate = weekday.AddDays(6); var r = Evaluate(p, Leave(true), Holiday(true)); Equal(0m, r.PaidLeaveDays); });
Check("first Saturday is scheduled, third Saturday is off", () => { var p = Empty(); p.WorkDate = new DateTime(2026,11,7); Equal(1m, Evaluate(p, holiday: Holiday(true)).PaidLeaveDays); p.WorkDate = new DateTime(2026,11,21); Equal(0m, Evaluate(p, holiday: Holiday(true)).PaidLeaveDays); });
Check("cancelled leave clears old status and credit", () => { var p = Empty(); p.Symbol = "Annual leave"; p.SymbolPlus = "NP"; var r = Evaluate(p); Equal("ABSENT_UNEXCUSED", r.SymbolPlus); Equal(0m, r.PaidLeaveDays); Equal("Nghỉ không phép", r.Symbol); });
Check("deleted holiday clears old status", () => { var p = Empty(); p.SymbolPlus = "HOLIDAY"; var r = Evaluate(p); Equal("ABSENT_UNEXCUSED", r.SymbolPlus); Equal(0m, r.PaidLeaveDays); });
Check("overtime survives regular-hours evaluation", () => { var p = Punch("08:00", "17:00"); p.WorkHoursPlus = 2m; Equal(10m, Evaluate(p).TotalHours); });
Check("fractional request allocation skips weekly off", () =>
{
    var input = new AttendanceApprovedLeave { EmployeeId = 1, FromDate = new DateTime(2026,11,6), ToDate = new DateTime(2026,11,9), NumDays = 1.5m, IsPaid = true };
    var map = (Dictionary<string, AttendanceApprovedLeave>)Call("BuildApprovedLeaveMap", (object)new[] { input })!;
    Equal(2, map.Count); Equal(1.5m, map.Values.Sum(x => x.DayFraction));
});
Check("overlapping requests count once", () =>
{
    var a = new AttendanceApprovedLeave { EmployeeId = 1, FromDate = weekday, ToDate = weekday, NumDays = 1m, IsPaid = true };
    var b = new AttendanceApprovedLeave { EmployeeId = 1, FromDate = weekday, ToDate = weekday, NumDays = 1m, IsPaid = false };
    var map = (Dictionary<string, AttendanceApprovedLeave>)Call("BuildApprovedLeaveMap", (object)new[] { a, b })!;
    Equal(1, map.Count); Equal(false, map.Values.Single().IsPaid);
});

// Exercise the public range workflow with an in-memory repository.
var records = new List<AttendanceEvaluationRecord>();
var rules = new List<AttendanceDepartmentRuleModel>();
var leaves = new List<AttendanceApprovedLeave>();
var holidays = new List<AttendanceHolidayModel>();
var updates = new List<AttendanceEvaluationUpdate>();
var allowUpdates = true;
var employee = new AttendanceEvaluationEmployee { EmployeeId = 1, FingerprintCode = "TEST", DepartmentCode = "D1", OnboardDate = weekday };
var repository = Proxy.Create<IAttendanceRep>((method, args) => method.Name switch
{
    "GetDepartmentRulesAsync" => Task.FromResult(rules),
    "GetEmployeesForEvaluationAsync" => Task.FromResult(new List<AttendanceEvaluationEmployee> { employee }),
    "GetRecordsForEvaluationAsync" => Task.FromResult(records.ToList()),
    "GetApprovedLeavesForEvaluationAsync" => Task.FromResult(leaves),
    "GetHolidaysForEvaluationAsync" => Task.FromResult(holidays),
    "UpsertAsync" => SaveSynthetic((AttendanceRecord)args![0]!),
    "UpdateEvaluationAsync" => SaveUpdate((AttendanceEvaluationUpdate)args![0]!),
    _ => throw new NotSupportedException(method.Name)
});
var unit = Proxy.Create<IUnitOfWork>((method, _) => method.Name == "get_AttendanceRep" ? repository : throw new NotSupportedException(method.Name));
var business = new AttendanceBusiness(unit, null!, new ConfigurationBuilder().Build());
await CheckAsync("missing configuration is explicit", async () =>
{
    try { await business.EvaluateAttendanceRangeAsync(weekday, weekday, 1); throw new Exception("Expected configuration error"); }
    catch (InvalidOperationException e) when (e.Message.Contains("Chưa có ca")) { }
    Equal(0, updates.Count);
});
rules.Add(rule);
holidays.Add(Holiday(true));
await CheckAsync("default shift creates paid holiday with no punches", async () =>
{
    Equal(1, await business.EvaluateAttendanceRangeAsync(weekday, weekday, 1));
    Equal(1m, updates.Last().PaidLeaveDays); Equal(1, records.Count);
});
await CheckAsync("repeated evaluation is stable", async () =>
{
    await business.EvaluateAttendanceRangeAsync(weekday, weekday, 1);
    Equal(1, records.Count); Equal(1m, updates.Last().PaidLeaveDays);
});
holidays.Clear();
await CheckAsync("holiday removal recalculates synthetic row", async () =>
{
    await business.EvaluateAttendanceRangeAsync(weekday, weekday, 1);
    Equal(0m, updates.Last().PaidLeaveDays); Equal("ABSENT_UNEXCUSED", updates.Last().SymbolPlus);
});
rules.Add(Rule("D1", "09:00", "12:00", "13:00", "18:00"));
records[0].CheckIn = TimeSpan.Parse("08:00"); records[0].CheckOut = TimeSpan.Parse("17:00");
await CheckAsync("department rule overrides default", async () =>
{
    await business.EvaluateAttendanceRangeAsync(weekday, weekday, 1);
    Equal(7m, updates.Last().WorkHours); Equal(60, updates.Last().EarlyMinutes);
});
await CheckAsync("reports unmatched punches instead of claiming all rows were recalculated", async () =>
{
    records.Add(new AttendanceEvaluationRecord { Id = 2, FingerprintCode = "UNKNOWN", WorkDate = weekday });
    var result = await business.RecalculateAttendanceRangeAsync(weekday, weekday, 1);
    Equal(2, result.TotalRecords); Equal(1, result.UpdatedCount); Equal(1, result.UnmappedEmployeeCount); Equal(true, result.HasWarnings);
    records.RemoveAt(1);
});
await CheckAsync("reports missing department rule instead of silent success", async () =>
{
    rules.Remove(rule);
    records.Add(new AttendanceEvaluationRecord { Id = 2, EmployeeId = 2, FingerprintCode = "OTHER", DepartmentCode = "OTHER", DepartmentText = "Other department", WorkDate = weekday });
    var result = await business.RecalculateAttendanceRangeAsync(weekday, weekday, 1);
    Equal(1, result.MissingRuleCount); Equal(1, result.UpdatedCount); Equal("Other department", result.MissingDepartments.Single());
    records.RemoveAt(1);
    rules.Insert(0, rule);
});
await CheckAsync("locked rows are reported separately from updated rows", async () =>
{
    allowUpdates = false;
    try
    {
        var result = await business.RecalculateAttendanceRangeAsync(weekday, weekday, 1);
        Equal(0, result.UpdatedCount); Equal(1, result.LockedCount); Equal(true, result.HasWarnings);
    }
    finally { allowUpdates = true; }
});
await CheckAsync("sync cannot complete when no shifts are active", async () =>
{
    var stub = Proxy.Create<IAttendanceBusiness>((method, _) => method.Name == "GetDepartmentRulesAsync"
        ? Task.FromResult(new List<AttendanceDepartmentRuleModel>()) : throw new NotSupportedException(method.Name));
    using var service = new crmHuman.Services.AttendanceRealtimeSyncService(new ConfigurationBuilder().Build(), stub, NullLogger<crmHuman.Services.AttendanceRealtimeSyncService>.Instance);
    try { await RunDirtyDates(service); throw new Exception("Sync must fail when recalculation cannot run."); }
    catch (InvalidOperationException e) when (e.Message.Contains("chưa có ca")) { }
});
await CheckAsync("sync cannot claim completion when recalculation was skipped", async () =>
{
    var stub = Proxy.Create<IAttendanceBusiness>((method, _) => method.Name == "GetDepartmentRulesAsync"
        ? Task.FromResult(new List<AttendanceDepartmentRuleModel> { rule }) : throw new NotSupportedException(method.Name));
    // An empty connection configuration prevents acquiring the distributed job
    // lock. This must be retried rather than marked as a completed calculation.
    using var service = new crmHuman.Services.AttendanceRealtimeSyncService(new ConfigurationBuilder().Build(), stub, NullLogger<crmHuman.Services.AttendanceRealtimeSyncService>.Instance);
    try { await RunDirtyDates(service); throw new Exception("Skipped recalculation must not count as completion."); }
    catch (InvalidOperationException e) when (e.Message.Contains("chưa tính lại công")) { }
});
await CheckAsync("checked rule survives hidden false field", async () => Equal(true, await BindCheckbox("true", "false")));
await CheckAsync("unchecked rule is disabled", async () => Equal(false, await BindCheckbox("false")));
Check("both attendance forms put hidden false after the checkbox", () =>
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory != null && !File.Exists(Path.Combine(directory.FullName, "crmHuman", "Pages", "Attendance", "Schedule.cshtml"))) directory = directory.Parent;
    var form = File.ReadAllText(Path.Combine(directory!.FullName, "crmHuman", "Pages", "Attendance", "Schedule.cshtml"));
    foreach (var prefix in new[] { "RuleForm", "HolidayForm" })
    {
        var checkbox = form.IndexOf($"name=\"{prefix}.IsActive\" value=\"true\"", StringComparison.Ordinal);
        var hidden = form.IndexOf($"name=\"{prefix}.IsActive\" value=\"false\"", StringComparison.Ordinal);
        Equal(true, checkbox >= 0 && hidden > checkbox);
    }
});
Console.WriteLine($"PASS: {passed} attendance regression checks.");

Task RunDirtyDates(crmHuman.Services.AttendanceRealtimeSyncService service) =>
    (Task)typeof(crmHuman.Services.AttendanceRealtimeSyncService).GetMethod("RunDirtyDateRecalculationsAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
        .Invoke(service, new object[] { new[] { weekday }, new VS.Human.Business.Model.AttendanceMachineOptions(), CancellationToken.None })!;

async Task<bool> BindCheckbox(params string[] values)
{
    var context = DefaultModelBindingContext.CreateBindingContext(
        new Microsoft.AspNetCore.Mvc.ActionContext(new DefaultHttpContext(), new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor(), new ModelStateDictionary()),
        new FormValueProvider(BindingSource.Form, new FormCollection(new Dictionary<string, StringValues> { ["RuleForm.IsActive"] = values }), CultureInfo.InvariantCulture),
        new EmptyModelMetadataProvider().GetMetadataForType(typeof(bool)),
        bindingInfo: null, modelName: "RuleForm.IsActive");
    await new SimpleTypeModelBinder(typeof(bool), NullLoggerFactory.Instance).BindModelAsync(context);
    return (bool)context.Result.Model!;
}

AttendanceDepartmentRuleModel Rule(string code, string start, string lunch, string resume, string end) => new()
{ DepartmentCode = code, WorkStartTime = TimeSpan.Parse(start), LunchStartTime = TimeSpan.Parse(lunch), LunchEndTime = TimeSpan.Parse(resume), WorkEndTime = TimeSpan.Parse(end) };
AttendanceEvaluationRecord Empty() => new() { Id = 1, EmployeeId = 1, WorkDate = weekday };
AttendanceEvaluationRecord Punch(string start, string end) { var p = Empty(); p.CheckIn = TimeSpan.Parse(start); p.CheckOut = TimeSpan.Parse(end); return p; }
AttendanceHolidayModel Holiday(bool paid) => new() { HolidayName = "Admin day", FromDate = weekday, ToDate = weekday, IsPaid = paid };
AttendanceApprovedLeave Leave(bool paid, decimal fraction = 1m) => new() { IsPaid = paid, LeaveTypeCode = paid ? "NP" : "NKL", DayFraction = fraction };
AttendanceEvaluationUpdate Evaluate(AttendanceEvaluationRecord record, AttendanceApprovedLeave? leave = null, AttendanceHolidayModel? holiday = null)
    => (AttendanceEvaluationUpdate)Call("BuildAttendanceEvaluation", record, rule, leave, holiday)!;
object? Call(string name, params object?[] args) => typeof(AttendanceBusiness).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args);
void Equal<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}"); }
void Check(string name, Action action) { try { action(); passed++; } catch (Exception e) { throw new Exception(name, e); } }
async Task CheckAsync(string name, Func<Task> action) { try { await action(); passed++; } catch (Exception e) { throw new Exception(name, e); } }
Task<bool> SaveSynthetic(AttendanceRecord r)
{
    records.Add(new AttendanceEvaluationRecord { Id = records.Count + 1, EmployeeId = r.EmployeeId, FingerprintCode = r.FingerprintCode, WorkDate = r.WorkDate, DepartmentCode = employee.DepartmentCode, Symbol = r.Symbol, SymbolPlus = r.SymbolPlus });
    return Task.FromResult(true);
}
Task<bool> SaveUpdate(AttendanceEvaluationUpdate update) { if (allowUpdates) updates.Add(update); return Task.FromResult(allowUpdates); }

public class Proxy : DispatchProxy
{
    public Func<MethodInfo, object?[]?, object?> Handler { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Handler(method!, args);
    public static T Create<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    { var instance = Create<T, Proxy>(); ((Proxy)(object)instance).Handler = handler; return instance; }
}
