using Microsoft.AspNetCore.Http;
using VS.Human.Item;

namespace VS.Human.Business
{
    public sealed class AttendanceConfigurationRecalculationException : InvalidOperationException
    {
        public AttendanceConfigurationRecalculationException(string message, Exception innerException)
            : base(message, innerException) { }
    }

    public interface IAttendanceBusiness
    {
        Task<BaseList> GetSummary(AttendanceRequest request);
        Task<List<AttendanceDetailModel>> GetDetails(int? employeeId, string? fingerprintCode, DateTime fromDate, DateTime toDate, int userId);
        Task<List<AttendanceDepartmentRuleModel>> GetDepartmentRulesAsync();
        Task<bool> SaveDepartmentRuleAsync(AttendanceDepartmentRuleModel rule, int userId);
        Task<bool> DeleteDepartmentRuleAsync(int id, int userId);
        Task<List<AttendanceHolidayModel>> GetHolidaysAsync();
        Task<List<AttendanceLeaveTypeRuleModel>> GetLeaveTypeRulesAsync();
        Task<bool> SaveLeaveTypeRuleAsync(string leaveTypeCode, bool isPaid, int userId);
        Task<bool> SaveHolidayAsync(AttendanceHolidayModel holiday, int userId);
        Task<bool> DeleteHolidayAsync(int id, int userId);
        Task<int> EvaluateAttendanceRangeAsync(DateTime fromDate, DateTime toDate, int userId);
        Task<AttendanceEvaluationResult> RecalculateAttendanceRangeAsync(DateTime fromDate, DateTime toDate, int userId);
        Task<AttendanceImportResult> ImportAsync(IFormFile file, int userId);
        Task<AttendanceImportResult> SyncConfiguredAsync(DateTime fromDate, DateTime toDate, int userId, bool evaluateAttendance = true);
        Task<AttendanceImportResult> SyncFromAccessAsync(DateTime fromDate, DateTime toDate, int userId, bool evaluateAttendance = true);
        Task<AttendanceImportResult> SyncFromDeviceAsync(DateTime fromDate, DateTime toDate, int userId, bool evaluateAttendance = true);
        Task<AttendanceImportResult> SyncFromDirectSqlAsync(DateTime fromDate, DateTime toDate, int userId, bool evaluateAttendance = true);
    }

    public class AttendanceImportResult
    {
        public int Total { get; set; }
        public int TotalSuccess { get; set; }
        public int TotalError { get; set; }
        public List<AttendanceImportError> Errors { get; set; } = new List<AttendanceImportError>();
        public List<DateTime> ChangedWorkDates { get; set; } = new List<DateTime>();
    }

    public class AttendanceEvaluationResult
    {
        public int TotalRecords { get; set; }
        public int UpdatedCount { get; set; }
        public int LockedCount { get; set; }
        public int MissingRuleCount { get; set; }
        public int UnmappedEmployeeCount { get; set; }
        public List<string> MissingDepartments { get; set; } = new();
        public bool HasWarnings => LockedCount > 0 || MissingRuleCount > 0 || UnmappedEmployeeCount > 0;

        public string Message => $"Đã cập nhật {UpdatedCount}/{TotalRecords} dòng chấm công. "
            + $"Bỏ qua: {LockedCount} dòng bị khóa, {MissingRuleCount} dòng chưa có ca áp dụng, {UnmappedEmployeeCount} dòng chưa ghép nhân viên."
            + (MissingDepartments.Count > 0 ? " Bộ phận cần cấu hình: " + string.Join(", ", MissingDepartments) + "." : string.Empty);
    }

    public class AttendanceImportError
    {
        public int Row { get; set; }
        public string Content { get; set; } = string.Empty;
    }
}
