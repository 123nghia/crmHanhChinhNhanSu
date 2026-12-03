using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VS.Human.Business;
using VS.Human.Item;
using VS.Human.Rep.Model;
using MasterDataModel = VS.Human.Rep.Model.MasterData;

namespace crmHuman.Pages.Attendance
{
    public class ScheduleModel : BaseModel2
    {
        private const int DepartmentMasterType = 5;
        private static DateTime AttendanceToday => DateTime.UtcNow.AddHours(7).Date;
        private readonly IAttendanceBusiness _attendanceBusiness;
        private readonly ImasterDataBussiness _masterDataBusiness;
        private readonly ILogger<ScheduleModel> _logger;

        public ScheduleModel(
            IAttendanceBusiness attendanceBusiness,
            ImasterDataBussiness masterDataBusiness,
            ILogger<ScheduleModel> logger)
        {
            _attendanceBusiness = attendanceBusiness;
            _masterDataBusiness = masterDataBusiness;
            _logger = logger;
            KeyPage = "Attendance";
            TitlePage = "Cấu hình chấm công";
        }

        public List<MasterDataModel> Departments { get; private set; } = new List<MasterDataModel>();
        public List<AttendanceDepartmentRuleModel> DepartmentRules { get; private set; } = new List<AttendanceDepartmentRuleModel>();
        public List<AttendanceHolidayModel> Holidays { get; private set; } = new List<AttendanceHolidayModel>();
        public List<AttendanceLeaveTypeRuleModel> LeaveTypeRules { get; private set; } = new();

        [BindProperty]
        public DateTime EvaluationFrom { get; set; } = new DateTime(AttendanceToday.Year, AttendanceToday.Month, 1);
        [BindProperty]
        public DateTime EvaluationTo { get; set; } = AttendanceToday;

        [BindProperty]
        public AttendanceDepartmentRuleModel RuleForm { get; set; } = new AttendanceDepartmentRuleModel
        {
            IsActive = true
        };

        [BindProperty]
        public AttendanceHolidayModel HolidayForm { get; set; } = new AttendanceHolidayModel
        {
            FromDate = AttendanceToday,
            ToDate = AttendanceToday,
            IsActive = true
        };

        [BindProperty(SupportsGet = true)]
        public int EditId { get; set; }

        [BindProperty(SupportsGet = true)]
        public int EditHolidayId { get; set; }

        public bool CanManageRules { get; private set; }

        public async Task<IActionResult> OnGetAsync()
        {
            if (!HttpContext.User.Identity.IsAuthenticated)
            {
                return Redirect("/Login");
            }

            GetInfoUser();
            if (!(Permision.View ?? false))
            {
                return Page();
            }

            await LoadDataAsync();

            if (EditId > 0)
            {
                var editRule = DepartmentRules.FirstOrDefault(item => item.Id == EditId);
                if (editRule != null)
                {
                    RuleForm = CloneRule(editRule);
                }
            }

            if (EditHolidayId > 0)
            {
                var editHoliday = Holidays.FirstOrDefault(item => item.Id == EditHolidayId);
                if (editHoliday != null)
                {
                    HolidayForm = CloneHoliday(editHoliday);
                }
            }

            return Page();
        }

        public async Task<IActionResult> OnPostSaveRuleAsync()
        {
            if (!HttpContext.User.Identity.IsAuthenticated)
            {
                return Redirect("/Login");
            }

            GetInfoUser();
            if (!CanManage())
            {
                TempData["ErrorMessage"] = "Bạn không có quyền cập nhật cấu hình chấm công.";
                return RedirectToPage();
            }

            NormalizeRuleForm();
            if (HasFormErrors("RuleForm"))
            {
                TempData["ErrorMessage"] = "Dữ liệu ca làm việc không hợp lệ.";
                return RedirectToPage();
            }
            var validationError = ValidateRuleForm();
            if (!string.IsNullOrWhiteSpace(validationError))
            {
                TempData["ErrorMessage"] = validationError;
                return RedirectToPage(new { editId = RuleForm.Id });
            }

            var saved = await _attendanceBusiness.SaveDepartmentRuleAsync(RuleForm, UserData.UserId);
            if (!saved)
            {
                TempData["ErrorMessage"] = "Không thể lưu cấu hình giờ làm việc.";
                return RedirectToPage(new { editId = RuleForm.Id });
            }

            if (!await TryRecalculateSavedConfigurationAsync()) return RedirectToPage();
            TempData["SuccessMessage"] = "Đã lưu ca và tính lại tháng hiện tại. Chọn khoảng ngày để tính lại các tháng cũ.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostDeleteRuleAsync(int id)
        {
            if (!HttpContext.User.Identity.IsAuthenticated)
            {
                return Redirect("/Login");
            }

            GetInfoUser();
            if (!CanManage())
            {
                TempData["ErrorMessage"] = "Bạn không có quyền xóa cấu hình chấm công.";
                return RedirectToPage();
            }

            var deleted = await _attendanceBusiness.DeleteDepartmentRuleAsync(id, UserData.UserId);
            if (!deleted)
            {
                TempData["ErrorMessage"] = "Không thể xóa cấu hình giờ làm việc.";
                return RedirectToPage();
            }

            TempData["SuccessMessage"] = "Đã xóa cấu hình giờ làm việc.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSetRuleStatusAsync(int id, bool? isActive)
        {
            if (!HttpContext.User.Identity.IsAuthenticated) return Redirect("/Login");
            GetInfoUser();
            if (!CanManage()) return Forbid();
            if (id <= 0 || !isActive.HasValue || HasFormErrors(nameof(id)) || HasFormErrors(nameof(isActive)))
                return BadRequest();

            var rule = (await _attendanceBusiness.GetDepartmentRulesAsync()).FirstOrDefault(item => item.Id == id);
            if (rule == null) return NotFound();
            rule.IsActive = isActive.Value;
            if (!await _attendanceBusiness.SaveDepartmentRuleAsync(rule, UserData.UserId))
            {
                TempData["ErrorMessage"] = "Không thể thay đổi trạng thái ca làm việc.";
                return RedirectToPage();
            }
            if (!(await _attendanceBusiness.GetDepartmentRulesAsync()).Any(item => item.IsActive))
            {
                TempData["SuccessMessage"] = "Đã tắt ca. Hiện chưa có ca đang áp dụng để tính công.";
                return RedirectToPage();
            }
            if (!await TryRecalculateSavedConfigurationAsync()) return RedirectToPage();
            TempData["SuccessMessage"] = isActive.Value
                ? "Đã bật ca và tính lại tháng hiện tại. Chọn Tính lại công để xử lý các tháng cũ."
                : "Đã tắt ca và tính lại tháng hiện tại cho các bộ phận còn ca áp dụng.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSaveHolidayAsync()
        {
            if (!HttpContext.User.Identity.IsAuthenticated)
            {
                return Redirect("/Login");
            }

            GetInfoUser();
            if (!CanManage())
            {
                TempData["ErrorMessage"] = "Bạn không có quyền cập nhật ngày nghỉ.";
                return RedirectToPage();
            }

            NormalizeHolidayForm();
            if (HasFormErrors("HolidayForm"))
            {
                TempData["ErrorMessage"] = "Dữ liệu ngày nghỉ không hợp lệ.";
                return RedirectToPage();
            }
            var validationError = ValidateHolidayForm();
            if (!string.IsNullOrWhiteSpace(validationError))
            {
                TempData["ErrorMessage"] = validationError;
                return RedirectToPage(new { editHolidayId = HolidayForm.Id });
            }

            bool saved;
            try { saved = await _attendanceBusiness.SaveHolidayAsync(HolidayForm, UserData.UserId); }
            catch (AttendanceConfigurationRecalculationException ex)
            {
                _logger.LogError(ex, "Holiday saved but attendance recalculation failed");
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToPage();
            }
            if (!saved)
            {
                TempData["ErrorMessage"] = "Không thể lưu ngày nghỉ.";
                return RedirectToPage(new { editHolidayId = HolidayForm.Id });
            }

            TempData["SuccessMessage"] = "Đã lưu ngày nghỉ. Chấm công được cập nhật cho các bộ phận có ca đang áp dụng.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostDeleteHolidayAsync(int id)
        {
            if (!HttpContext.User.Identity.IsAuthenticated)
            {
                return Redirect("/Login");
            }

            GetInfoUser();
            if (!CanManage())
            {
                TempData["ErrorMessage"] = "Bạn không có quyền xóa ngày nghỉ.";
                return RedirectToPage();
            }

            bool deleted;
            try { deleted = await _attendanceBusiness.DeleteHolidayAsync(id, UserData.UserId); }
            catch (AttendanceConfigurationRecalculationException ex)
            {
                _logger.LogError(ex, "Holiday deleted but attendance recalculation failed");
                TempData["ErrorMessage"] = ex.Message;
                return RedirectToPage();
            }
            if (!deleted)
            {
                TempData["ErrorMessage"] = "Không thể xóa ngày nghỉ.";
                return RedirectToPage();
            }

            TempData["SuccessMessage"] = "Đã xóa ngày nghỉ.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostRunEvaluationAsync()
        {
            if (!HttpContext.User.Identity.IsAuthenticated)
            {
                return Redirect("/Login");
            }

            GetInfoUser();
            if (!CanManage())
            {
                TempData["ErrorMessage"] = "Bạn không có quyền chạy đánh giá chấm công.";
                return RedirectToPage();
            }

            if (HasFormErrors("EvaluationFrom") || HasFormErrors("EvaluationTo")
                || EvaluationFrom == DateTime.MinValue || EvaluationTo == DateTime.MinValue
                || EvaluationFrom > EvaluationTo || (EvaluationTo - EvaluationFrom).TotalDays > 366)
            {
                TempData["ErrorMessage"] = "Chọn khoảng tính công hợp lệ, tối đa 366 ngày.";
                return RedirectToPage();
            }
            try
            {
                _logger.LogInformation("Manual attendance recalculation requested by {UserId} for {From:yyyy-MM-dd} -> {To:yyyy-MM-dd}", UserData.UserId, EvaluationFrom, EvaluationTo);
                var result = await _attendanceBusiness.RecalculateAttendanceRangeAsync(EvaluationFrom, EvaluationTo, UserData.UserId);
                TempData[result.UpdatedCount == 0 || result.HasWarnings ? "WarningMessage" : "SuccessMessage"]
                    = $"Kết quả từ {EvaluationFrom:dd/MM/yyyy} đến {EvaluationTo:dd/MM/yyyy}: " + result.Message;
                _logger.LogInformation("Manual attendance recalculation finished: {Updated}/{Total}, locked={Locked}, missingRule={MissingRule}, unmapped={Unmapped}", result.UpdatedCount, result.TotalRecords, result.LockedCount, result.MissingRuleCount, result.UnmappedEmployeeCount);
            }
            catch (InvalidOperationException ex) { TempData["ErrorMessage"] = ex.Message; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Manual attendance recalculation failed");
                TempData["ErrorMessage"] = "Tính lại công chưa hoàn tất. Vui lòng thử lại hoặc kiểm tra nhật ký lỗi.";
            }
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSaveLeaveTypeRuleAsync(string leaveTypeCode, bool isPaid)
        {
            if (!HttpContext.User.Identity.IsAuthenticated) return Redirect("/Login");
            GetInfoUser();
            if (!CanManage()) return Forbid();
            if (HasFormErrors("leaveTypeCode") || HasFormErrors("isPaid")) return BadRequest();
            var saved = await _attendanceBusiness.SaveLeaveTypeRuleAsync(leaveTypeCode, isPaid, UserData.UserId);
            if (saved)
            {
                if (!await TryRecalculateSavedConfigurationAsync()) return RedirectToPage();
                TempData["SuccessMessage"] = "Đã lưu chế độ hưởng lương và tính lại tháng hiện tại. Chọn khoảng ngày để tính lại các tháng cũ.";
            }
            else TempData["ErrorMessage"] = "Không thể lưu chế độ hưởng lương.";
            return RedirectToPage();
        }

        public string FormatTime(TimeSpan? value)
        {
            return value.HasValue ? value.Value.ToString(@"hh\:mm") : string.Empty;
        }

        private async Task LoadDataAsync()
        {
            CanManageRules = CanManage();

            Departments = (await _masterDataBusiness.GetallByTypeData(DepartmentMasterType))
                .Where(item => item != null && !string.IsNullOrWhiteSpace(item.Code))
                .OrderBy(item => item.Name ?? item.Code)
                .ToList();

            DepartmentRules = (await _attendanceBusiness.GetDepartmentRulesAsync())
                .OrderBy(item => item.DepartmentText ?? item.DepartmentCode)
                .ToList();

            Holidays = (await _attendanceBusiness.GetHolidaysAsync())
                .OrderByDescending(item => item.FromDate)
                .ThenByDescending(item => item.ToDate)
                .ThenBy(item => item.HolidayName)
                .ToList();
            LeaveTypeRules = await _attendanceBusiness.GetLeaveTypeRulesAsync();
        }

        private bool CanManage()
        {
            return (Permision.Add ?? false)
                || (Permision.Edit ?? false)
                || string.Equals(UserData?.RoleCode, "1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(UserData?.RoleCode, "8", StringComparison.OrdinalIgnoreCase);
        }

        private bool HasFormErrors(string prefix) => ModelState.Any(item =>
            (item.Key.Equals(prefix, StringComparison.OrdinalIgnoreCase)
                || item.Key.StartsWith(prefix + ".", StringComparison.OrdinalIgnoreCase))
            && item.Value.Errors.Count > 0);

        private void NormalizeRuleForm()
        {
            RuleForm.DepartmentCode = RuleForm.DepartmentCode?.Trim() ?? string.Empty;
        }

        private void NormalizeHolidayForm()
        {
            HolidayForm.HolidayName = HolidayForm.HolidayName?.Trim() ?? string.Empty;
            HolidayForm.FromDate = HolidayForm.FromDate.Date;
            HolidayForm.ToDate = HolidayForm.ToDate.Date;
        }

        private string ValidateRuleForm()
        {
            if (string.IsNullOrWhiteSpace(RuleForm.DepartmentCode))
            {
                return "Vui lòng chọn bộ phận.";
            }

            if (!RuleForm.WorkStartTime.HasValue
                || !RuleForm.LunchStartTime.HasValue
                || !RuleForm.LunchEndTime.HasValue
                || !RuleForm.WorkEndTime.HasValue)
            {
                return "Vui lòng nhập đầy đủ giờ vào, nghỉ trưa, vào lại và tan làm.";
            }

            if (!(RuleForm.WorkStartTime.Value < RuleForm.LunchStartTime.Value
                && RuleForm.LunchStartTime.Value <= RuleForm.LunchEndTime.Value
                && RuleForm.LunchEndTime.Value < RuleForm.WorkEndTime.Value))
            {
                return "Thứ tự thời gian không hợp lệ. Cần theo thứ tự: vào làm < nghỉ trưa <= vào lại < tan làm.";
            }

            return string.Empty;
        }

        private string ValidateHolidayForm()
        {
            if (string.IsNullOrWhiteSpace(HolidayForm.HolidayName))
            {
                return "Vui lòng nhập tên ngày nghỉ.";
            }

            if (HolidayForm.FromDate == DateTime.MinValue || HolidayForm.ToDate == DateTime.MinValue)
            {
                return "Vui lòng chọn từ ngày và đến ngày.";
            }

            if (HolidayForm.FromDate.Date > HolidayForm.ToDate.Date)
            {
                return "Khoảng ngày nghỉ không hợp lệ.";
            }

            return string.Empty;
        }

        private async Task<int> RecalculateCurrentMonthAsync()
        {
            var fromDate = new DateTime(AttendanceToday.Year, AttendanceToday.Month, 1);
            return await _attendanceBusiness.EvaluateAttendanceRangeAsync(fromDate, AttendanceToday, UserData.UserId);
        }

        private async Task<bool> TryRecalculateSavedConfigurationAsync()
        {
            if (!(await _attendanceBusiness.GetDepartmentRulesAsync()).Any(item => item.IsActive))
            {
                TempData["WarningMessage"] = "Đã lưu cấu hình. Hiện chưa có ca đang áp dụng nên chưa tính lại công; admin cần bật ca trước.";
                return false;
            }
            try { await RecalculateCurrentMonthAsync(); return true; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Configuration saved but attendance recalculation failed");
                TempData["ErrorMessage"] = "Đã lưu cấu hình nhưng chưa tính lại được công. Vui lòng chạy tính lại khoảng ngày cần xem.";
                return false;
            }
        }

        private static AttendanceDepartmentRuleModel CloneRule(AttendanceDepartmentRuleModel source)
        {
            return new AttendanceDepartmentRuleModel
            {
                Id = source.Id,
                DepartmentCode = source.DepartmentCode,
                DepartmentText = source.DepartmentText,
                WorkStartTime = source.WorkStartTime,
                LunchStartTime = source.LunchStartTime,
                LunchEndTime = source.LunchEndTime,
                WorkEndTime = source.WorkEndTime,
                IsActive = source.IsActive,
                ExpectedWorkHours = source.ExpectedWorkHours
            };
        }

        private static AttendanceHolidayModel CloneHoliday(AttendanceHolidayModel source)
        {
            return new AttendanceHolidayModel
            {
                Id = source.Id,
                HolidayName = source.HolidayName,
                FromDate = source.FromDate,
                ToDate = source.ToDate,
                IsPaid = source.IsPaid,
                IsActive = source.IsActive
            };
        }
    }
}
