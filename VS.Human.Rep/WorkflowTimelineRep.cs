using Dapper;
using Microsoft.Extensions.Configuration;
using System.Data;
using VS.Human.Rep.Model;

namespace VS.Human.Rep
{
    public class WorkflowTimelineRep : RepositoryBase<WorkflowTimelineEvent>, IWorkflowTimelineRep
    {
        private const string TimelineTableName = "dbo.WorkflowTimelineEvents";

        public WorkflowTimelineRep(IConfiguration configuration) : base(configuration)
        {
        }

        public async Task<int> AddAsync(WorkflowTimelineEvent timelineEvent)
        {
            if (timelineEvent == null
                || string.IsNullOrWhiteSpace(timelineEvent.EntityType)
                || timelineEvent.EntityId <= 0
                || string.IsNullOrWhiteSpace(timelineEvent.EventCode))
            {
                return 0;
            }

            using var con = GetConnection();
            if (!await TableExistsAsync(con, TimelineTableName))
            {
                return 0;
            }

            const string sql = @"
INSERT INTO dbo.WorkflowTimelineEvents
(
    EntityType, EntityId, EventCode, EventTitle, CurrentStatus, CurrentStatusText,
    TriggeredBy, TriggeredByName, AssignedTo, AssignedToName, OccurredAt, DueAt, SlaHours,
    EmailSent, EmailFailed, EmailLogId, NotificationCreated, NotificationId,
    AttendanceSyncStatus, ErrorMessage, MetadataJson,
    Deleted, IsActive, CreatedBy, UpdatedBy, CreateAt, UpdateAt
)
VALUES
(
    @EntityType, @EntityId, @EventCode, @EventTitle, @CurrentStatus, @CurrentStatusText,
    @TriggeredBy, @TriggeredByName, @AssignedTo, @AssignedToName, ISNULL(@OccurredAt, GETDATE()), @DueAt, @SlaHours,
    @EmailSent, @EmailFailed, @EmailLogId, @NotificationCreated, @NotificationId,
    @AttendanceSyncStatus, @ErrorMessage, @MetadataJson,
    0, 1, @CreatedBy, @UpdatedBy, GETDATE(), GETDATE()
);
SELECT CAST(SCOPE_IDENTITY() AS int);";

            return await con.ExecuteScalarAsync<int>(sql, timelineEvent, commandType: CommandType.Text);
        }

        public async Task<List<WorkflowTimelineEvent>> GetByEntityAsync(string entityType, int entityId)
        {
            if (string.IsNullOrWhiteSpace(entityType) || entityId <= 0)
            {
                return new List<WorkflowTimelineEvent>();
            }

            using var con = GetConnection();
            if (!await TableExistsAsync(con, TimelineTableName))
            {
                return new List<WorkflowTimelineEvent>();
            }

            const string sql = @"
SELECT TOP 200 *
FROM dbo.WorkflowTimelineEvents
WHERE ISNULL(Deleted, 0) = 0
  AND EntityType = @EntityType
  AND EntityId = @EntityId
ORDER BY OccurredAt ASC, Id ASC;";

            var result = await con.QueryAsync<WorkflowTimelineEvent>(sql, new
            {
                EntityType = entityType.Trim().ToUpperInvariant(),
                EntityId = entityId
            });
            return result.ToList();
        }

        public async Task<WorkflowActionCenterSummary> GetActionCenterAsync(int userId, string? roleCode)
        {
            var summary = new WorkflowActionCenterSummary();
            if (userId <= 0)
            {
                return summary;
            }

            using var con = GetConnection();
            var normalizedRole = NormalizeRoleCode(roleCode);
            var canViewAll = normalizedRole is "1" or "8" or "9";

            // Count the complete actionable queue before limiting the dashboard preview.
            // Health, totals and preview share the same permission and SLA calculation.
            var pendingTasks = await GetPendingTasksAsync(con, userId, normalizedRole);
            summary.MyTaskCount = pendingTasks.Count;
            summary.MyOverdueTaskCount = pendingTasks.Count(x => x.IsOverdue);
            summary.MyTasks = pendingTasks.Take(20).ToList();
            summary.WorkflowHealth = pendingTasks
                .GroupBy(x => x.Status)
                .OrderBy(x => x.Key)
                .Select(group => new WorkflowHealthItem
                {
                    StepCode = group.Key switch { 0 => "MANAGER", 1 => "HCNS", _ => "BGD" },
                    StepName = group.First().CurrentStep ?? string.Empty,
                    PendingCount = group.Count(),
                    OverdueCount = group.Count(x => x.IsOverdue)
                }).ToList();
            summary.SystemIssues = (await con.QueryAsync<WorkflowSystemIssue>(@"
SELECT
    'ATTENDANCE_SYNC_FAILED' AS IssueType,
    N'Approved leave attendance sync failed' AS Title,
    COUNT(1) AS Count,
    '/Leave/LeaveApproval?issue=attendance-sync' AS Url,
    'danger' AS Severity
FROM dbo.LeaveRequests
WHERE ISNULL(Deleted, 0) = 0
  AND Status IN (3, 4)
  AND ISNULL(AttendanceSyncStatus, '') = 'Failed'
HAVING COUNT(1) > 0
UNION ALL
SELECT
    'ATTENDANCE_SYNC_PENDING' AS IssueType,
    N'Approved leave waiting attendance sync' AS Title,
    COUNT(1) AS Count,
    '/Leave/LeaveApproval?issue=attendance-sync-pending' AS Url,
    'warning' AS Severity
FROM dbo.LeaveRequests
WHERE ISNULL(Deleted, 0) = 0
  AND Status IN (3, 4)
  AND ISNULL(AttendanceSyncStatus, '') = 'Pending'
HAVING COUNT(1) > 0;")).ToList();

            if (await TableExistsAsync(con, "dbo.EmailSentLogs"))
            {
                var emailIssues = await con.QueryAsync<WorkflowSystemIssue>(@"
SELECT
    'EMAIL_FAILED' AS IssueType,
    N'Email sending failed in last 7 days' AS Title,
    COUNT(1) AS Count,
    '/System/MailGroup/EmailLogs?sendStatus=0' AS Url,
    'warning' AS Severity
FROM dbo.EmailSentLogs
WHERE ISNULL(Deleted, 0) = 0
  AND ISNULL(SendSuccess, 0) = 0
  AND CreateAt >= DATEADD(day, -7, GETDATE())
HAVING COUNT(1) > 0;");
                summary.SystemIssues.AddRange(emailIssues);
            }

            if (await TableExistsAsync(con, TimelineTableName))
            {
                summary.RecentTimeline = (await con.QueryAsync<WorkflowTimelineEvent>(@"
SELECT TOP 15 *
FROM dbo.WorkflowTimelineEvents
WHERE ISNULL(Deleted, 0) = 0
  AND (
        @CanViewAll = 1
        OR TriggeredBy = @UserId
        OR AssignedTo = @UserId
      )
ORDER BY OccurredAt DESC, Id DESC;", new
                {
                    UserId = userId,
                    CanViewAll = canViewAll
                })).ToList();
            }

            return summary;
        }

        internal static string NormalizeRoleCode(string? roleCode) => (roleCode ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "TL" => "3",
            "HCNS" => "9",
            "BGD" => "8",
            var value => value
        };

        internal static async Task<List<WorkflowTaskItem>> GetPendingTasksAsync(IDbConnection connection, int userId, string? roleCode)
        {
            return (await connection.QueryAsync<WorkflowTaskItem>(PendingTasksSql, new
            {
                UserId = userId,
                RoleCode = NormalizeRoleCode(roleCode)
            })).ToList();
        }

        // No TOP here: totals must include every actionable request, even when only
        // twenty are returned in MyTasks. Group ownership matches LeaveBusiness.
        private const string PendingTasksSql = @"
SELECT
    'LEAVE' AS EntityType,
    l.Id AS EntityId,
    CONCAT('LEAVE-', l.Id) AS RequestCode,
    CONCAT(N'Nghỉ phép: ', COALESCE(NULLIF(e.FullName, ''), e.UserName, CONCAT(N'NV ', e.Id))) AS Title,
    COALESCE(NULLIF(e.FullName, ''), e.UserName, CONCAT(N'NV ', e.Id)) AS EmployeeName,
    l.Status,
    CASE l.Status WHEN 0 THEN N'Chờ quản lý duyệt' WHEN 1 THEN N'Chờ HCNS duyệt' ELSE N'Chờ BGĐ duyệt' END AS StatusText,
    CASE l.Status WHEN 0 THEN N'Quản lý' WHEN 1 THEN N'HCNS' ELSE N'BGĐ' END AS CurrentStep,
    CASE WHEN l.Status = 0 THEN COALESCE(groupManager.Id, directManager.Id) END AS CurrentOwnerId,
    CASE l.Status
        WHEN 0 THEN COALESCE(NULLIF(groupManager.FullName, ''), NULLIF(groupManager.UserName, ''),
                            NULLIF(directManager.FullName, ''), NULLIF(directManager.UserName, ''), N'Chưa có quản lý')
        WHEN 1 THEN N'Phòng HCNS' ELSE N'Ban Giám đốc'
    END AS CurrentOwnerName,
    l.CreateAt AS CreatedAt,
    timing.StepStartedAt,
    DATEADD(hour, timing.SlaHours, timing.StepStartedAt) AS DueAt,
    CASE WHEN timing.StepStartedAt > GETDATE() THEN 0
         ELSE CONVERT(int, DATEDIFF_BIG(second, timing.StepStartedAt, GETDATE()) / 3600) END AS WaitingHours,
    CAST(CASE WHEN DATEADD(hour, timing.SlaHours, timing.StepStartedAt) < GETDATE() THEN 1 ELSE 0 END AS bit) AS IsOverdue,
    CONCAT('/Leave/LeaveApproval?id=', l.Id) AS Url
FROM dbo.LeaveRequests l
INNER JOIN dbo.Employees e ON e.Id = l.EmployeeId
OUTER APPLY
(
    SELECT TOP 1 gm.GroupId
    FROM dbo.GroupMember gm
    WHERE gm.MemberId = e.Id AND ISNULL(gm.Deleted, 0) = 0
    ORDER BY gm.Id DESC
) membership
LEFT JOIN dbo.[Group] g ON g.Id = membership.GroupId
LEFT JOIN dbo.Employees groupManager ON groupManager.Id = TRY_CONVERT(int, g.ManagerId)
    AND groupManager.Id > 0 AND groupManager.Id <> e.Id
LEFT JOIN dbo.Employees directManager ON directManager.Id = e.ManagerId
    AND directManager.Id > 0 AND directManager.Id <> e.Id
OUTER APPLY
(
    SELECT TOP 1 h.ActionTime, h.Id
    FROM dbo.LeaveHistories h
    WHERE h.LeaveId = l.Id AND h.StatusAfter <> l.Status
    ORDER BY h.ActionTime DESC, h.Id DESC
) previousStep
OUTER APPLY
(
    -- Only creation/approval enters a pending step. An Update must not become
    -- the SLA start even if the older transition history is missing.
    SELECT MIN(h.ActionTime) AS ActionTime
    FROM dbo.LeaveHistories h
    WHERE h.LeaveId = l.Id AND h.StatusAfter = l.Status
      AND h.Action IN ('Create', 'Agree')
      AND (previousStep.Id IS NULL OR h.ActionTime > previousStep.ActionTime
           OR (h.ActionTime = previousStep.ActionTime AND h.Id > previousStep.Id))
) enteredStep
CROSS APPLY
(
    SELECT COALESCE(enteredStep.ActionTime,
                    CASE l.Status WHEN 1 THEN l.LeadApproveAt WHEN 2 THEN l.HCNSApproveAt END,
                    l.CreateAt) AS StepStartedAt,
           CASE l.Status WHEN 1 THEN 12 ELSE 24 END AS SlaHours
) timing
WHERE ISNULL(l.Deleted, 0) = 0
  AND l.Status IN (0, 1, 2)
  AND (
        (@RoleCode = '1' AND l.EmployeeId <> @UserId)
        OR (@RoleCode = '3' AND l.Status = 0 AND COALESCE(groupManager.Id, directManager.Id) = @UserId)
        OR (@RoleCode = '9' AND l.Status = 1)
        OR (@RoleCode = '8' AND l.Status = 2 AND l.EmployeeId <> @UserId)
      )
ORDER BY IsOverdue DESC, DueAt ASC, l.Id DESC;";

        private static async Task<bool> TableExistsAsync(IDbConnection connection, string tableName)
        {
            const string sql = "SELECT CASE WHEN OBJECT_ID(@TableName, 'U') IS NULL THEN 0 ELSE 1 END";
            var exists = await connection.ExecuteScalarAsync<int>(sql, new { TableName = tableName });
            return exists == 1;
        }
    }
}
