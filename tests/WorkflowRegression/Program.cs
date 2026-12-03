using System.Data.SqlClient;
using System.Reflection;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Configuration;
using VS.Human.Rep;
using VS.Human.Rep.Model;

// SQL fixtures use connection-local temporary tables only. The live checks are read-only;
// this console does not start the web host, mail, device sync or scheduled jobs.
// Run from the repository root: dotnet run --project tests/WorkflowRegression -c Release
using var settings = JsonDocument.Parse(File.ReadAllText("crmHuman/appsettings.json"));
var connectionString = settings.RootElement.GetProperty("ConnectionStrings").GetProperty("stringConnect7").GetString()!;
var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{
    ["ConnectionStrings:stringConnect7"] = connectionString
}).Build();
using var connection = new SqlConnection(connectionString);
await connection.OpenAsync();
var sql = (string)typeof(WorkflowTimelineRep).GetField("PendingTasksSql", BindingFlags.Static | BindingFlags.NonPublic)!.GetRawConstantValue()!;
var fixtureSql = sql.Replace("dbo.LeaveRequests", "#Leaves").Replace("dbo.Employees", "#Employees")
    .Replace("dbo.GroupMember", "#Members").Replace("dbo.[Group]", "#Groups").Replace("dbo.LeaveHistories", "#History");
await connection.ExecuteAsync(@"
CREATE TABLE #Leaves (Id int, EmployeeId int, Status int, CreateAt datetime, UpdateAt datetime,
    LeadApproveAt datetime NULL, HCNSApproveAt datetime NULL, Deleted bit);
CREATE TABLE #Employees (Id int, FullName nvarchar(80), UserName varchar(30), ManagerId int NULL);
CREATE TABLE #Members (Id int, GroupId int, MemberId int, Deleted bit);
CREATE TABLE #Groups (Id int, ManagerId varchar(30), Deleted bit);
CREATE TABLE #History (Id int IDENTITY, LeaveId int, ActionTime datetime, StatusAfter int NULL, Action nvarchar(50));
INSERT #Employees VALUES (1,N'Admin','admin',4),(3,N'Group manager','group',NULL),
    (4,N'Direct manager','direct',NULL),(8,N'BGD','bgd',4),(9,N'HCNS','hcns',4),
    (101,N'Member','member',4),(102,N'Fallback member','fallback',4);
INSERT #Groups VALUES (10,'3',0),(20,'999999',0),(30,'4',0);
INSERT #Members VALUES (1,30,101,0),(2,10,101,0),(3,30,101,1),(4,20,102,0);
DECLARE @i int = 1;
WHILE @i <= 61
BEGIN
    INSERT #Leaves VALUES (@i,101,0,DATEADD(day,-10,GETDATE()),GETDATE(),NULL,NULL,0);
    INSERT #History VALUES (@i,DATEADD(day,-10,GETDATE()),0,'Create'),(@i,GETDATE(),0,'Update');
    SET @i += 1;
END;");
var passed = 0;
async Task<List<WorkflowTaskItem>> Tasks(int userId, string role) =>
    (await connection.QueryAsync<WorkflowTaskItem>(fixtureSql, new { UserId = userId, RoleCode = role })).ToList();
void Check(string name, bool condition)
{
    if (!condition) throw new InvalidOperationException("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
    passed++;
}
var tasks = await Tasks(1, "1");
Check("SQL returns all 61 requests before preview limit", tasks.Count == 61 && tasks.All(x => x.IsOverdue));
Check("latest nondeleted group membership wins without duplicate tasks", (await Tasks(3, "3")).Count == 61 && (await Tasks(4, "3")).Count == 0);
Check("content updates do not restart current-step SLA", tasks.All(x => x.WaitingHours >= 239 && x.DueAt == x.StepStartedAt.AddHours(24)));
Check("member role has no actionable queue", (await Tasks(101, "4")).Count == 0);
await connection.ExecuteAsync(@"
INSERT #Leaves VALUES
 (1001,101,1,DATEADD(day,-30,GETDATE()),GETDATE(),DATEADD(day,-3,GETDATE()),NULL,0),
 (1002,101,2,DATEADD(day,-30,GETDATE()),GETDATE(),NULL,DATEADD(day,-2,GETDATE()),0),
 (1003,101,0,DATEADD(day,-30,GETDATE()),GETDATE(),NULL,NULL,0),
 (1004,101,3,GETDATE(),GETDATE(),NULL,NULL,0),
 (1005,101,0,GETDATE(),GETDATE(),NULL,NULL,1),
 (1006,1,0,GETDATE(),GETDATE(),NULL,NULL,0),
 (1007,9,1,GETDATE(),GETDATE(),NULL,NULL,0),
 (1008,8,2,GETDATE(),GETDATE(),NULL,NULL,0),
 (1009,102,0,GETDATE(),GETDATE(),NULL,NULL,0),
 (1010,101,0,DATEADD(day,1,GETDATE()),GETDATE(),NULL,NULL,0),
 (1011,101,1,DATEADD(day,-30,GETDATE()),GETDATE(),DATEADD(day,-5,GETDATE()),NULL,0),
 (1012,101,0,DATEADD(day,-20,GETDATE()),GETDATE(),NULL,NULL,0);
INSERT #History VALUES
 (1001,DATEADD(day,-30,GETDATE()),0,'Create'),(1001,DATEADD(day,-3,GETDATE()),1,'Agree'),(1001,GETDATE(),1,'Update'),
 (1003,DATEADD(day,-30,GETDATE()),0,'Create'),(1003,DATEADD(day,-3,GETDATE()),5,'Reject'),
 (1003,DATEADD(day,-2,GETDATE()),0,'Create'),(1003,GETDATE(),0,'Update'),
 (1011,GETDATE(),1,'Update'),(1012,GETDATE(),0,'Update');
");
tasks = await Tasks(1, "1");
var hcns = tasks.Single(x => x.EntityId == 1001);
Check("HCNS step starts on transition and uses 12-hour SLA", hcns.WaitingHours >= 71 && hcns.WaitingHours < 73 && hcns.DueAt == hcns.StepStartedAt.AddHours(12));
var bgd = tasks.Single(x => x.EntityId == 1002);
Check("legacy record without history uses recorded approval time", bgd.WaitingHours >= 47 && bgd.WaitingHours < 49);
var reopened = tasks.Single(x => x.EntityId == 1003);
Check("re-entering a status restarts that step without using latest update", reopened.WaitingHours >= 47 && reopened.WaitingHours < 49);
Check("admin cannot process own request or deleted/completed requests", tasks.All(x => x.EntityId != 1004 && x.EntityId != 1005 && x.EntityId != 1006));
Check("HCNS queue matches approval access including own HCNS request", (await Tasks(9, "9")).Select(x => x.EntityId).OrderBy(x => x).SequenceEqual(new[] { 1001, 1007, 1011 }));
Check("BGD sees BGD queue and cannot process own request", (await Tasks(8, "8")).Select(x => x.EntityId).SequenceEqual(new[] { 1002 }));
Check("missing group manager falls back to existing direct manager", (await Tasks(4, "3")).Any(x => x.EntityId == 1009));
Check("future timestamps never produce negative waiting hours", tasks.Single(x => x.EntityId == 1010).WaitingHours == 0);
Check("missing transition history does not use an Update as HCNS step start", tasks.Single(x => x.EntityId == 1011).WaitingHours >= 119);
Check("missing creation history falls back to creation rather than Update", tasks.Single(x => x.EntityId == 1012).WaitingHours >= 479);
Check("waiting duration is readable in days and hours", new WorkflowTaskItem { WaitingHours = 3354 }.WaitingTimeText == "139 ngày 18 giờ");

var repository = new WorkflowTimelineRep(configuration);
var adminId = await connection.QuerySingleAsync<int>("SELECT Id FROM dbo.Employees WHERE UserName='admin'");
var actual = await repository.GetActionCenterAsync(adminId, "1");
var expected = await connection.QuerySingleAsync<int>(@"
SELECT COUNT(*) FROM dbo.LeaveRequests l JOIN dbo.Employees e ON e.Id=l.EmployeeId
WHERE ISNULL(l.Deleted,0)=0 AND l.Status IN(0,1,2) AND l.EmployeeId<>@UserId", new { UserId = adminId });
Check("live repository count matches independent full pending count", actual.MyTaskCount == expected);
Check("live preview stays limited while total remains complete", actual.MyTasks.Count == Math.Min(20, expected));
Check("live health and overdue counts share actionable scope", actual.WorkflowHealth.Sum(x => x.PendingCount) == expected
    && actual.WorkflowHealth.Sum(x => x.OverdueCount) == actual.MyOverdueTaskCount);
var leaveSummary = await new LeaveRep(configuration).GetLeaveSummary(adminId, "1");
Check("leave summary excludes completed requests from pending count", (int)leaveSummary.PendingApproval == expected);
foreach (var role in new[] { ("3", "TL"), ("9", "hcns"), ("8", "BGD") })
{
    var userId = await connection.QueryFirstOrDefaultAsync<int>("SELECT TOP 1 Id FROM Employees WHERE RoleCode=@Role AND ISNULL(Deleted,0)=0 ORDER BY Id", new { Role = role.Item1 });
    if (userId <= 0) throw new InvalidOperationException("A live account is required for role " + role.Item1);
    var primary = await repository.GetActionCenterAsync(userId, role.Item1);
    var alias = await repository.GetActionCenterAsync(userId, role.Item2);
    Check("live role alias and queue scope " + role.Item1, primary.MyTaskCount == alias.MyTaskCount
        && primary.WorkflowHealth.Sum(x => x.PendingCount) == primary.MyTaskCount
        && primary.MyTasks.All(x => x.Status == (role.Item1 == "3" ? 0 : role.Item1 == "9" ? 1 : 2)));
}
Check("unauthenticated user has empty summary", (await repository.GetActionCenterAsync(0, "1")).MyTaskCount == 0);
Console.WriteLine($"{passed} workflow regression checks passed. Live pending={actual.MyTaskCount}, overdue={actual.MyOverdueTaskCount}, preview={actual.MyTasks.Count}.");
