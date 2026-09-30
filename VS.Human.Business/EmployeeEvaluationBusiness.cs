using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;
using System.Globalization;
using System.Text;
using VS.Human.Business.Imp;
using VS.Human.Item;
using VS.Human.Rep;
using VS.Human.Rep.Model;

namespace VS.Human.Business
{
    public class EmployeeEvaluationBusiness : BaseBusiness, IEmployeeEvaluationBusiness
    {
        private const string RoleAdmin = "1";
        private const string RoleLead = "3";
        private const string RoleBgd = "8";
        private const string RoleHcns = "9";
        private const string EntityType = "EMPLOYEE_EVALUATION";
        private const string NotificationType = "EmployeeEvaluation";
        private const string EvaluationRequestTemplateCode = "EMPLOYEE_EVALUATION_REQUEST";
        private const string EvaluationManagerReviewTemplateCode = "EMPLOYEE_EVALUATION_MANAGER_REVIEW";
        private const string EvaluationNoManagerTemplateCode = "EMPLOYEE_EVALUATION_NO_MANAGER";
        private const string EvaluationHrReviewTemplateCode = "EMPLOYEE_EVALUATION_HR_REVIEW";
        private const string EvaluationBgdReviewTemplateCode = "EMPLOYEE_EVALUATION_BGD_REVIEW";
        private const string EvaluationResultTemplateCode = "EMPLOYEE_EVALUATION_RESULT";

        private const int StatusWaitingEmployeeSurvey = 0;
        private const int StatusWaitingManager = 1;
        private const int StatusWaitingHr = 2;
        private const int StatusWaitingBgd = 3;
        private const int StatusApproved = 4;
        private const int StatusRejected = 5;

        private const string DecisionApprove = "Approve";
        private const string DecisionExtend = "Extend";
        private const string DecisionReject = "Reject";

        private readonly INotificationBusiness _notificationBusiness;
        private readonly IEmailConfigBusiness _emailConfigBusiness;
        private readonly IEmailService _emailService;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmployeeEvaluationBusiness> _logger;

        public EmployeeEvaluationBusiness(
            IUnitOfWork unitOfWork,
            IHttpContextAccessor contextAccessor,
            INotificationBusiness notificationBusiness,
            IEmailConfigBusiness emailConfigBusiness,
            IEmailService emailService,
            IConfiguration configuration,
            ILogger<EmployeeEvaluationBusiness> logger)
            : base(unitOfWork, contextAccessor)
        {
            _notificationBusiness = notificationBusiness;
            _emailConfigBusiness = emailConfigBusiness;
            _emailService = emailService;
            _httpContextAccessor = contextAccessor;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<BaseList> GetAll(EmployeeEvaluationRequest request, int userId, string? roleCode)
        {
            return await _unitOfWork.EmployeeEvaluationRep.GetAll(request, userId, NormalizeRoleCode(roleCode));
        }

        public async Task<EmployeeEvaluationIndexModel?> GetById(int id, int userId, string? roleCode)
        {
            var item = await _unitOfWork.EmployeeEvaluationRep.GetById(id);
            var access = BuildAccess(item, userId, roleCode);
            return access.CanView ? item : null;
        }

        public async Task<EmployeeEvaluationAccessResult> GetAccessAsync(int id, int userId, string? roleCode)
        {
            var item = await _unitOfWork.EmployeeEvaluationRep.GetById(id);
            return BuildAccess(item, userId, roleCode);
        }

        public async Task<List<EmployeeEvaluationHistory>> GetHistory(int evaluationId, int userId, string? roleCode)
        {
            var item = await _unitOfWork.EmployeeEvaluationRep.GetById(evaluationId);
            var access = BuildAccess(item, userId, roleCode);
            if (!access.CanView)
            {
                return new List<EmployeeEvaluationHistory>();
            }

            return await _unitOfWork.EmployeeEvaluationRep.GetHistory(evaluationId);
        }

        public async Task<List<EmployeeEvaluationEmployeeOptionModel>> GetEmployeeOptions(int userId, string? roleCode, string? token = null)
        {
            if (!CanManageCriteria(roleCode))
            {
                return new List<EmployeeEvaluationEmployeeOptionModel>();
            }

            return await _unitOfWork.EmployeeEvaluationRep.GetEmployeeOptions(token);
        }

        public async Task<int> EnsureDueEvaluationsAsync(DateTime? referenceDate = null, int daysBefore = 5)
        {
            var fromDate = (referenceDate ?? DateTime.Today).Date;
            var toDate = fromDate.AddDays(daysBefore < 0 ? 5 : daysBefore).Date;
            var candidates = await _unitOfWork.EmployeeEvaluationRep.GetDueCandidates(fromDate, toDate);
            var createdCount = 0;

            foreach (var candidate in candidates)
            {
                try
                {
                    var evaluation = new EmployeeEvaluation
                    {
                        EmployeeId = candidate.EmployeeId,
                        ManagerId = candidate.ManagerId,
                        ProbationStartDate = candidate.ProbationStartDate.Date,
                        ProbationEndDate = candidate.ProbationEndDate.Date,
                        Status = StatusWaitingEmployeeSurvey,
                        SurveySentAt = DateTime.Now,
                        CreatedBy = 0,
                        UpdatedBy = 0
                    };

                    var id = await _unitOfWork.EmployeeEvaluationRep.Add(evaluation);
                    if (id <= 0)
                    {
                        continue;
                    }

                    createdCount++;
                    await AddHistoryAsync(id, "CREATE", 0, "Tạo phiếu đánh giá thử việc tự động", StatusWaitingEmployeeSurvey);

                    await NotifyAsync(
                        candidate.EmployeeId,
                        $"Bạn có phiếu khảo sát thử việc cần hoàn thành trước ngày {candidate.ProbationEndDate:dd/MM/yyyy}.",
                        id,
                        "ACTION_REQUIRED",
                        candidate.ProbationEndDate,
                        null);

                    await TrySendEvaluationRequestEmailAsync(
                        id,
                        candidate.EmployeeId,
                        candidate.ManagerId,
                        candidate.ProbationStartDate,
                        candidate.ProbationEndDate,
                        null);

                    if (!candidate.ManagerId.HasValue || candidate.ManagerId.Value <= 0)
                    {
                        await NotifyRoleAsync(
                            new[] { RoleHcns },
                            $"Nhân viên {candidate.EmployeeName ?? candidate.UserName} đến hạn đánh giá thử việc nhưng chưa có quản lý trực tiếp.",
                            id,
                            "ACTION_REQUIRED",
                            candidate.ProbationEndDate,
                            null);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Unable to create probation evaluation for employee {EmployeeId}", candidate.EmployeeId);
                }
            }

            return createdCount;
        }

        public async Task<int> CreateManualEvaluation(EmployeeEvaluationManualCreate model, int userId, string? roleCode)
        {
            if (!CanManageCriteria(roleCode) || model.EmployeeId <= 0)
            {
                return 0;
            }

            var employee = await _unitOfWork.EmployeeRep.GetById(model.EmployeeId);
            if (employee == null || employee.Id <= 0 || !IsEmployeeActiveForEvaluation(employee))
            {
                return 0;
            }

            var probationStartDate = (model.ProbationStartDate ?? employee.Onboard ?? DateTime.Today).Date;
            var probationEndDate = (model.ProbationEndDate ?? probationStartDate.AddMonths(2)).Date;
            if (probationEndDate < probationStartDate)
            {
                return 0;
            }

            var existingId = await _unitOfWork.EmployeeEvaluationRep.GetExistingEvaluationId(employee.Id, probationEndDate);
            if (existingId > 0)
            {
                return -existingId;
            }

            int? managerId = null;
            if (model.ManagerId.HasValue && model.ManagerId.Value > 0 && model.ManagerId.Value != employee.Id)
            {
                var manager = await _unitOfWork.EmployeeRep.GetById(model.ManagerId.Value);
                if (manager != null && manager.Id > 0 && IsEmployeeActiveForEvaluation(manager))
                {
                    managerId = manager.Id;
                }
            }

            if (!managerId.HasValue && employee.ManagerId.HasValue && employee.ManagerId.Value > 0 && employee.ManagerId.Value != employee.Id)
            {
                managerId = employee.ManagerId.Value;
            }

            var evaluation = new EmployeeEvaluation
            {
                EmployeeId = employee.Id,
                ManagerId = managerId,
                ProbationStartDate = probationStartDate,
                ProbationEndDate = probationEndDate,
                Status = StatusWaitingEmployeeSurvey,
                SurveySentAt = model.SendNotification ? DateTime.Now : null,
                CreatedBy = userId,
                UpdatedBy = userId
            };

            try
            {
                var id = await _unitOfWork.EmployeeEvaluationRep.Add(evaluation);
                if (id <= 0)
                {
                    return 0;
                }

                var note = string.IsNullOrWhiteSpace(model.Note)
                    ? "HCNS táº¡o phiáº¿u Ä‘Ã¡nh giÃ¡ thá»§ cÃ´ng"
                    : $"HCNS táº¡o phiáº¿u Ä‘Ã¡nh giÃ¡ thá»§ cÃ´ng: {model.Note.Trim()}";
                await AddHistoryAsync(id, "CREATE", userId, note, StatusWaitingEmployeeSurvey);

                if (model.SendNotification)
                {
                    await NotifyAsync(
                        employee.Id,
                        $"Báº¡n cÃ³ phiáº¿u kháº£o sÃ¡t thá»­ viá»‡c cáº§n hoÃ n thÃ nh trÆ°á»›c ngÃ y {probationEndDate:dd/MM/yyyy}.",
                        id,
                        "ACTION_REQUIRED",
                        probationEndDate,
                        userId);

                    await TrySendEvaluationRequestEmailAsync(
                        id,
                        employee.Id,
                        managerId,
                        probationStartDate,
                        probationEndDate,
                        userId);
                }

                return id;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to manually create probation evaluation for employee {EmployeeId}", employee.Id);
                existingId = await _unitOfWork.EmployeeEvaluationRep.GetExistingEvaluationId(employee.Id, probationEndDate);
                return existingId > 0 ? -existingId : 0;
            }
        }

        public async Task<bool> SubmitEmployeeSurvey(EmployeeEvaluationSurveyUpdate model, int userId, string? roleCode)
        {
            var current = await _unitOfWork.EmployeeEvaluationRep.GetById(model.Id);
            var access = BuildAccess(current, userId, roleCode);
            if (!access.CanSubmitEmployeeSurvey
                || !HasContent(model.EmployeeSelfReview)
                || !await ValidateCriterionResponsesAsync("EMPLOYEE", model.CriteriaResponses))
            {
                return false;
            }

            model.EmployeeSelfScore = NormalizeScore(model.EmployeeSelfScore);
            var ok = await _unitOfWork.EmployeeEvaluationRep.SubmitEmployeeSurvey(model, userId);
            if (!ok)
            {
                return false;
            }

            await _unitOfWork.EmployeeEvaluationRep.SaveCriterionResponses(model.Id, "EMPLOYEE", model.CriteriaResponses, userId);
            await AddHistoryAsync(model.Id, "EMPLOYEE_SURVEY", userId, "Nhân viên hoàn thành phiếu tự đánh giá", StatusWaitingManager);
            var after = await _unitOfWork.EmployeeEvaluationRep.GetById(model.Id);
            if (after?.ManagerId > 0)
            {
                await NotifyAsync(
                    after.ManagerId.Value,
                    $"Nhân viên {after.EmployeeName ?? after.UserName} đã hoàn thành khảo sát thử việc. Vui lòng đánh giá.",
                    after.Id,
                    "ACTION_REQUIRED",
                    DateTime.Now.AddDays(2),
                    userId);

                await TrySendEvaluationStageEmailAsync(
                    EvaluationManagerReviewTemplateCode,
                    after,
                    new[] { after.ManagerId.Value },
                    userId);
            }
            else
            {
                await NotifyRoleAsync(
                    new[] { RoleHcns },
                    $"Nhân viên {after?.EmployeeName ?? after?.UserName} đã hoàn thành khảo sát thử việc nhưng chưa có quản lý trực tiếp.",
                    model.Id,
                    "ACTION_REQUIRED",
                    DateTime.Now.AddDays(1),
                    userId);

                if (after != null)
                {
                    await TrySendEvaluationStageEmailAsync(
                        EvaluationNoManagerTemplateCode,
                        after,
                        await GetRoleUserIdsAsync(RoleHcns),
                        userId);
                }
            }

            return true;
        }

        public async Task<bool> SubmitManagerReview(ManagerEvaluationUpdate model, int userId, string? roleCode)
        {
            var current = await _unitOfWork.EmployeeEvaluationRep.GetById(model.Id);
            var access = BuildAccess(current, userId, roleCode);
            if (!access.CanSubmitManagerReview
                || !HasContent(model.ManagerWorkResult)
                || !await ValidateCriterionResponsesAsync("MANAGER", model.CriteriaResponses))
            {
                return false;
            }

            model.ManagerScore = NormalizeScore(model.ManagerScore);
            var ok = await _unitOfWork.EmployeeEvaluationRep.SubmitManagerReview(model, userId);
            if (!ok)
            {
                return false;
            }

            await _unitOfWork.EmployeeEvaluationRep.SaveCriterionResponses(model.Id, "MANAGER", model.CriteriaResponses, userId);
            await AddHistoryAsync(model.Id, "MANAGER_REVIEW", userId, "Quản lý trực tiếp hoàn thành đánh giá", StatusWaitingHr);
            var after = await _unitOfWork.EmployeeEvaluationRep.GetById(model.Id);
            await NotifyRoleAsync(
                new[] { RoleHcns },
                $"Phiếu đánh giá thử việc của {after?.EmployeeName ?? after?.UserName} đang chờ Phòng HCNS rà soát.",
                model.Id,
                "ACTION_REQUIRED",
                DateTime.Now.AddDays(1),
                userId);

            if (after != null)
            {
                await TrySendEvaluationStageEmailAsync(
                    EvaluationHrReviewTemplateCode,
                    after,
                    await GetRoleUserIdsAsync(RoleHcns),
                    userId);
            }

            return true;
        }

        public async Task<bool> SubmitHrReview(HrEvaluationUpdate model, int userId, string? roleCode)
        {
            var current = await _unitOfWork.EmployeeEvaluationRep.GetById(model.Id);
            var access = BuildAccess(current, userId, roleCode);
            if (!access.CanSubmitHrReview
                || !HasContent(model.HrComment)
                || !await ValidateCriterionResponsesAsync("HR", model.CriteriaResponses))
            {
                return false;
            }

            var ok = await _unitOfWork.EmployeeEvaluationRep.SubmitHrReview(model, userId);
            if (!ok)
            {
                return false;
            }

            await _unitOfWork.EmployeeEvaluationRep.SaveCriterionResponses(model.Id, "HR", model.CriteriaResponses, userId);
            await AddHistoryAsync(model.Id, "HR_REVIEW", userId, "Phòng HCNS hoàn thành rà soát", StatusWaitingBgd);
            var after = await _unitOfWork.EmployeeEvaluationRep.GetById(model.Id);
            await NotifyRoleAsync(
                new[] { RoleBgd },
                $"Phiếu đánh giá thử việc của {after?.EmployeeName ?? after?.UserName} đang chờ BGĐ quyết định.",
                model.Id,
                "ACTION_REQUIRED",
                DateTime.Now.AddDays(2),
                userId);

            if (after != null)
            {
                await TrySendEvaluationStageEmailAsync(
                    EvaluationBgdReviewTemplateCode,
                    after,
                    await GetRoleUserIdsAsync(RoleBgd),
                    userId);
            }

            return true;
        }

        public async Task<bool> SubmitBgdDecision(BgdEvaluationDecisionUpdate model, int userId, string? roleCode)
        {
            var current = await _unitOfWork.EmployeeEvaluationRep.GetById(model.Id);
            var access = BuildAccess(current, userId, roleCode);
            var normalizedDecision = NormalizeBgdDecision(model.BgdDecision);
            if (!access.CanSubmitBgdDecision || normalizedDecision == null)
            {
                return false;
            }

            model.BgdDecision = normalizedDecision;
            var nextStatus = IsRejectDecision(normalizedDecision) ? StatusRejected : StatusApproved;
            if (string.IsNullOrWhiteSpace(model.FinalResult))
            {
                model.FinalResult = GetDecisionText(normalizedDecision);
            }

            var ok = await _unitOfWork.EmployeeEvaluationRep.SubmitBgdDecision(model, userId, nextStatus);
            if (!ok)
            {
                return false;
            }

            await AddHistoryAsync(model.Id, "BGD_DECISION", userId, "BGĐ hoàn tất quyết định đánh giá", nextStatus);
            var after = await _unitOfWork.EmployeeEvaluationRep.GetById(model.Id);
            if (after == null)
            {
                return true;
            }

            var receivers = new List<int> { after.EmployeeId };
            if (after.ManagerId.HasValue)
            {
                receivers.Add(after.ManagerId.Value);
            }

            receivers.AddRange(await GetRoleUserIdsAsync(RoleHcns));
            foreach (var receiverId in receivers.Where(id => id > 0).Distinct())
            {
                await NotifyAsync(
                    receiverId,
                    $"Phiếu đánh giá thử việc của {after.EmployeeName ?? after.UserName} đã có kết quả: {after.FinalResult ?? GetStatusText(after.Status)}.",
                    after.Id,
                    "FYI",
                    null,
                    userId);
            }

            await TrySendEvaluationStageEmailAsync(
                EvaluationResultTemplateCode,
                after,
                receivers,
                userId);

            return true;
        }

        public async Task<List<EmployeeEvaluationCriterionIndexModel>> GetCriteria(bool activeOnly = false)
        {
            return await _unitOfWork.EmployeeEvaluationRep.GetCriteria(activeOnly);
        }

        public async Task<int> SaveCriterion(EmployeeEvaluationCriterionSave model, int userId, string? roleCode)
        {
            if (!CanManageCriteria(roleCode) || string.IsNullOrWhiteSpace(model.Title))
            {
                return 0;
            }

            model.TargetStep = NormalizeTargetStep(model.TargetStep);
            model.QuestionType = NormalizeQuestionType(model.QuestionType);
            return await _unitOfWork.EmployeeEvaluationRep.SaveCriterion(model, userId);
        }

        public async Task<bool> DeleteCriterion(int id, int userId, string? roleCode)
        {
            if (!CanManageCriteria(roleCode) || id <= 0)
            {
                return false;
            }

            return await _unitOfWork.EmployeeEvaluationRep.DeleteCriterion(id, userId);
        }

        public async Task<List<EmployeeEvaluationCriterionResponseIndexModel>> GetCriterionResponses(int evaluationId, int userId, string? roleCode)
        {
            var item = await _unitOfWork.EmployeeEvaluationRep.GetById(evaluationId);
            var access = BuildAccess(item, userId, roleCode);
            if (!access.CanView)
            {
                return new List<EmployeeEvaluationCriterionResponseIndexModel>();
            }

            return await _unitOfWork.EmployeeEvaluationRep.GetCriterionResponses(evaluationId);
        }

        public async Task<List<EmployeeEvaluationAttachmentIndexModel>> GetAttachments(int evaluationId, int userId, string? roleCode)
        {
            var item = await _unitOfWork.EmployeeEvaluationRep.GetById(evaluationId);
            var access = BuildAccess(item, userId, roleCode);
            if (!access.CanView)
            {
                return new List<EmployeeEvaluationAttachmentIndexModel>();
            }

            return await _unitOfWork.EmployeeEvaluationRep.GetAttachments(evaluationId);
        }

        public async Task<EmployeeEvaluationAttachmentIndexModel?> GetAttachmentById(int attachmentId, int userId, string? roleCode)
        {
            var attachment = await _unitOfWork.EmployeeEvaluationRep.GetAttachmentById(attachmentId);
            if (attachment == null)
            {
                return null;
            }

            var item = await _unitOfWork.EmployeeEvaluationRep.GetById(attachment.EvaluationId);
            var access = BuildAccess(item, userId, roleCode);
            return access.CanView ? attachment : null;
        }

        public async Task<int> AddAttachment(EmployeeEvaluationAttachment item, int userId, string? roleCode)
        {
            var evaluation = await _unitOfWork.EmployeeEvaluationRep.GetById(item.EvaluationId);
            var access = BuildAccess(evaluation, userId, roleCode);
            if (!access.CanView || string.IsNullOrWhiteSpace(item.FilePath) || string.IsNullOrWhiteSpace(item.OriginalFileName))
            {
                return 0;
            }

            item.StepCode = NormalizeTargetStep(item.StepCode);
            item.UploadedBy = userId;
            return await _unitOfWork.EmployeeEvaluationRep.AddAttachment(item);
        }

        public async Task<bool> DeleteAttachment(int attachmentId, int evaluationId, int userId, string? roleCode)
        {
            var attachment = await _unitOfWork.EmployeeEvaluationRep.GetAttachmentById(attachmentId);
            if (attachment == null || attachment.EvaluationId != evaluationId)
            {
                return false;
            }

            var evaluation = await _unitOfWork.EmployeeEvaluationRep.GetById(evaluationId);
            var access = BuildAccess(evaluation, userId, roleCode);
            var canDelete = access.CanView && (attachment.UploadedBy == userId || CanManageCriteria(roleCode));
            if (!canDelete)
            {
                return false;
            }

            return await _unitOfWork.EmployeeEvaluationRep.DeleteAttachment(attachmentId, evaluationId, userId);
        }

        private EmployeeEvaluationAccessResult BuildAccess(EmployeeEvaluationIndexModel? item, int userId, string? roleCode)
        {
            var result = new EmployeeEvaluationAccessResult
            {
                Message = "Bạn không có quyền xem hoặc xử lý phiếu đánh giá này."
            };

            if (item == null || item.Id <= 0)
            {
                result.Message = "Không tìm thấy phiếu đánh giá.";
                return result;
            }

            var normalizedRoleCode = NormalizeRoleCode(roleCode);
            var isAdmin = normalizedRoleCode == RoleAdmin;
            var isHcns = normalizedRoleCode == RoleHcns;
            var isBgd = normalizedRoleCode == RoleBgd;
            var isSelf = item.EmployeeId == userId;
            var isManager = item.ManagerId.HasValue && item.ManagerId.Value == userId;
            var hasManager = item.ManagerId.HasValue && item.ManagerId.Value > 0;

            result.CanSubmitEmployeeSurvey = isSelf && item.Status == StatusWaitingEmployeeSurvey;
            result.CanSubmitManagerReview = (isManager || isAdmin || (isHcns && !hasManager)) && item.Status == StatusWaitingManager;
            result.CanSubmitHrReview = (isHcns || isAdmin) && item.Status == StatusWaitingHr;
            result.CanSubmitBgdDecision = (isBgd || isAdmin) && item.Status == StatusWaitingBgd && !isSelf;
            result.CanView =
                isAdmin
                || isHcns
                || isSelf
                || isManager
                || (isBgd && item.Status >= StatusWaitingBgd);

            result.CurrentOwner = item.Status switch
            {
                StatusWaitingEmployeeSurvey => item.EmployeeName ?? "Nhân viên",
                StatusWaitingManager => item.ManagerName ?? "Phòng HCNS (chưa có quản lý)",
                StatusWaitingHr => "Phòng HCNS",
                StatusWaitingBgd => "Ban Giám đốc",
                StatusApproved => "Đã hoàn tất",
                StatusRejected => "Đã hoàn tất",
                _ => string.Empty
            };

            if (result.CanView)
            {
                result.Message = null;
            }

            return result;
        }

        private async Task AddHistoryAsync(int evaluationId, string action, int actionBy, string comment, int statusAfter)
        {
            await _unitOfWork.EmployeeEvaluationRep.AddHistory(new EmployeeEvaluationHistory
            {
                EvaluationId = evaluationId,
                Action = action,
                ActionBy = actionBy,
                Comment = comment,
                StatusAfter = statusAfter,
                CreatedBy = actionBy,
                UpdatedBy = actionBy
            });
        }

        private async Task NotifyRoleAsync(IEnumerable<string> roleCodes, string message, int evaluationId, string category, DateTime? dueAt, int? senderId)
        {
            var receiverIds = await GetRoleUserIdsAsync(roleCodes.ToArray());
            foreach (var receiverId in receiverIds)
            {
                await NotifyAsync(receiverId, message, evaluationId, category, dueAt, senderId);
            }
        }

        private async Task NotifyAsync(int receiverId, string message, int evaluationId, string category, DateTime? dueAt, int? senderId)
        {
            if (receiverId <= 0)
            {
                return;
            }

            await _notificationBusiness.CreateNotificationWithId(new AppNotification
            {
                ReceiverId = receiverId,
                SenderId = senderId,
                Message = message,
                Link = BuildEvaluationLink(evaluationId),
                Type = NotificationType,
                Category = category,
                RelatedEntityType = EntityType,
                RelatedEntityId = evaluationId,
                EventCode = "NOTIFICATION_CREATED",
                DueAt = dueAt
            });
        }

        private async Task TrySendEvaluationRequestEmailAsync(
            int evaluationId,
            int employeeId,
            int? managerId,
            DateTime probationStartDate,
            DateTime probationEndDate,
            int? senderId)
        {
            try
            {
                if (evaluationId <= 0 || employeeId <= 0)
                {
                    return;
                }

                var employee = await _unitOfWork.EmployeeRep.GetById(employeeId);
                if (employee == null || employee.Id <= 0)
                {
                    return;
                }

                var toEmail = GetPreferredEmail(employee);
                if (string.IsNullOrWhiteSpace(toEmail))
                {
                    _logger.LogWarning(
                        "Skip employee evaluation email because employee has no valid email. EvaluationId={EvaluationId}, EmployeeId={EmployeeId}",
                        evaluationId,
                        employeeId);
                    return;
                }

                Employee? manager = null;
                if (managerId.HasValue && managerId.Value > 0)
                {
                    manager = await _unitOfWork.EmployeeRep.GetById(managerId.Value);
                }

                var effectiveSenderId = senderId.GetValueOrDefault() > 0 ? senderId.Value : employee.Id;
                await _emailConfigBusiness.EnsureDefaultTemplates(effectiveSenderId);

                var tokens = BuildEvaluationEmailTokens(
                    evaluationId,
                    employee,
                    manager,
                    probationStartDate,
                    probationEndDate);

                var sendResult = await _emailService.SendTemplateWithErrorAsync(
                    EvaluationRequestTemplateCode,
                    new[] { toEmail },
                    tokens,
                    null,
                    null,
                    manager?.Id,
                    effectiveSenderId,
                    new EmailSendContext
                    {
                        RelatedEntityType = EntityType,
                        RelatedEntityId = evaluationId
                    });

                if (!sendResult.Success)
                {
                    _logger.LogWarning(
                        "Employee evaluation email failed. EvaluationId={EvaluationId}, EmployeeId={EmployeeId}, Recipient={Recipient}, Error={Error}",
                        evaluationId,
                        employeeId,
                        toEmail,
                        sendResult.Error ?? "Unknown error");
                    return;
                }

                _logger.LogInformation(
                    "Employee evaluation email sent. EvaluationId={EvaluationId}, EmployeeId={EmployeeId}, Recipient={Recipient}",
                    evaluationId,
                    employeeId,
                    toEmail);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Unexpected error while sending employee evaluation email. EvaluationId={EvaluationId}, EmployeeId={EmployeeId}",
                    evaluationId,
                    employeeId);
            }
        }

        private async Task TrySendEvaluationStageEmailAsync(
            string templateCode,
            EmployeeEvaluationIndexModel evaluation,
            IEnumerable<int> recipientIds,
            int? senderId)
        {
            try
            {
                if (evaluation == null || evaluation.Id <= 0 || string.IsNullOrWhiteSpace(templateCode))
                {
                    return;
                }

                var employee = await _unitOfWork.EmployeeRep.GetById(evaluation.EmployeeId);
                if (employee == null || employee.Id <= 0)
                {
                    return;
                }

                var toEmails = await GetPreferredEmailsAsync(recipientIds);
                if (toEmails.Count == 0)
                {
                    _logger.LogWarning(
                        "Skip employee evaluation stage email because no recipient has a valid email. EvaluationId={EvaluationId}, Template={TemplateCode}",
                        evaluation.Id,
                        templateCode);
                    return;
                }

                Employee? manager = null;
                if (evaluation.ManagerId.HasValue && evaluation.ManagerId.Value > 0)
                {
                    manager = await _unitOfWork.EmployeeRep.GetById(evaluation.ManagerId.Value);
                }

                var effectiveSenderId = senderId.GetValueOrDefault() > 0 ? senderId.Value : employee.Id;
                await _emailConfigBusiness.EnsureDefaultTemplates(effectiveSenderId);

                var tokens = BuildEvaluationEmailTokens(
                    evaluation.Id,
                    employee,
                    manager,
                    evaluation.ProbationStartDate,
                    evaluation.ProbationEndDate);
                tokens["EvaluationStatus"] = GetStatusText(evaluation.Status);
                tokens["EmployeeSelfScore"] = evaluation.EmployeeSelfScore?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                tokens["ManagerScore"] = evaluation.ManagerScore?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                tokens["ManagerWorkResult"] = evaluation.ManagerWorkResult ?? string.Empty;
                tokens["ManagerRecommendation"] = evaluation.ManagerRecommendation ?? string.Empty;
                tokens["HrComment"] = evaluation.HrComment ?? string.Empty;
                tokens["HrRecommendation"] = evaluation.HrRecommendation ?? string.Empty;
                tokens["BgdDecision"] = GetDecisionText(evaluation.BgdDecision);
                tokens["BgdComment"] = evaluation.BgdComment ?? string.Empty;
                tokens["FinalResult"] = evaluation.FinalResult ?? GetDecisionText(evaluation.BgdDecision);

                var sendResult = await _emailService.SendTemplateWithErrorAsync(
                    templateCode,
                    toEmails,
                    tokens,
                    null,
                    null,
                    evaluation.ManagerId,
                    effectiveSenderId,
                    new EmailSendContext
                    {
                        RelatedEntityType = EntityType,
                        RelatedEntityId = evaluation.Id
                    });

                if (!sendResult.Success)
                {
                    _logger.LogWarning(
                        "Employee evaluation stage email failed. EvaluationId={EvaluationId}, Template={TemplateCode}, Recipients={Recipients}, Error={Error}",
                        evaluation.Id,
                        templateCode,
                        string.Join(", ", toEmails),
                        sendResult.Error ?? "Unknown error");
                    return;
                }

                _logger.LogInformation(
                    "Employee evaluation stage email sent. EvaluationId={EvaluationId}, Template={TemplateCode}, Recipients={Recipients}",
                    evaluation.Id,
                    templateCode,
                    string.Join(", ", toEmails));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Unexpected error while sending employee evaluation stage email. EvaluationId={EvaluationId}, Template={TemplateCode}",
                    evaluation?.Id,
                    templateCode);
            }
        }

        private async Task<List<string>> GetPreferredEmailsAsync(IEnumerable<int>? employeeIds)
        {
            var emails = new List<string>();
            foreach (var employeeId in employeeIds?.Where(id => id > 0).Distinct() ?? Enumerable.Empty<int>())
            {
                var employee = await _unitOfWork.EmployeeRep.GetById(employeeId);
                var email = GetPreferredEmail(employee);
                if (!string.IsNullOrWhiteSpace(email))
                {
                    emails.Add(email);
                }
            }

            return emails
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private Dictionary<string, string> BuildEvaluationEmailTokens(
            int evaluationId,
            Employee employee,
            Employee? manager,
            DateTime probationStartDate,
            DateTime probationEndDate)
        {
            var employeeName = employee.FullName ?? employee.UserName ?? string.Empty;
            var evaluationUrl = BuildEvaluationUrl(evaluationId);

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["EmployeeName"] = employeeName,
                ["UserName"] = employee.UserName ?? string.Empty,
                ["EmployeeEmail"] = GetPreferredEmail(employee) ?? string.Empty,
                ["ManagerName"] = manager?.FullName ?? manager?.UserName ?? string.Empty,
                ["ProbationStartDate"] = FormatDate(probationStartDate),
                ["ProbationEndDate"] = FormatDate(probationEndDate),
                ["DueDate"] = FormatDate(probationEndDate),
                ["EvaluationId"] = evaluationId.ToString(CultureInfo.InvariantCulture),
                ["EvaluationLink"] = BuildEvaluationLink(evaluationId),
                ["EvaluationUrl"] = evaluationUrl
            };
        }

        private async Task<List<int>> GetRoleUserIdsAsync(params string[] roleCodes)
        {
            var employees = await _unitOfWork.EmployeeRep.GetByRoleCodes(roleCodes);
            return employees
                .Where(employee => employee.Id > 0)
                .Select(employee => employee.Id)
                .Distinct()
                .ToList();
        }

        private static string BuildEvaluationLink(int evaluationId)
        {
            return $"/EmployeeEvaluation?id={evaluationId}";
        }

        private string BuildEvaluationUrl(int evaluationId)
        {
            var relativeUrl = BuildEvaluationLink(evaluationId);
            var request = _httpContextAccessor.HttpContext?.Request;
            if (request != null)
            {
                return $"{request.Scheme}://{request.Host}{request.PathBase}{relativeUrl}";
            }

            var configuredBaseUrl = _configuration["Application:BaseUrl"]?.Trim()
                ?? _configuration["App:BaseUrl"]?.Trim()
                ?? _configuration["SiteUrl"]?.Trim()
                ?? _configuration["BaseUrl"]?.Trim();
            if (!string.IsNullOrWhiteSpace(configuredBaseUrl))
            {
                return $"{configuredBaseUrl.TrimEnd('/')}{relativeUrl}";
            }

            return relativeUrl;
        }

        private static string FormatDate(DateTime date)
        {
            return date == default
                ? string.Empty
                : date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        private static string? GetPreferredEmail(Employee? employee)
        {
            if (employee == null || employee.Id <= 0)
            {
                return null;
            }

            var companyEmail = NormalizeEmail(employee.Email);
            if (!string.IsNullOrWhiteSpace(companyEmail))
            {
                return companyEmail;
            }

            return NormalizeEmail(employee.PersonalEmail);
        }

        private static string? NormalizeEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            var trimmed = email.Trim();
            return MailboxAddress.TryParse(trimmed, out var mailbox) ? mailbox.Address : null;
        }

        private static bool HasContent(string? value)
        {
            return !string.IsNullOrWhiteSpace(value);
        }

        private static bool IsEmployeeActiveForEvaluation(Employee? employee)
        {
            if (employee == null || employee.Id <= 0 || employee.Deleted)
            {
                return false;
            }

            if (employee.ResignationDate.HasValue && employee.ResignationDate.Value.Date <= DateTime.Today)
            {
                return false;
            }

            var statusCode = employee.StatusWork?.Trim();
            if (string.Equals(statusCode, "11106", StringComparison.OrdinalIgnoreCase)
                || string.Equals(statusCode, "11107", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var statusText = NormalizeSearchText(employee.StatusWorkText);
            if (string.IsNullOrWhiteSpace(statusText))
            {
                return false;
            }

            return statusText.Contains("dang lam")
                || statusText.Contains("thu viec")
                || statusText.Contains("probation");
        }

        private static string NormalizeSearchText(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var normalized = value.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(normalized.Length);
            foreach (var ch in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(char.ToLowerInvariant(ch));
                }
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        private async Task<bool> ValidateCriterionResponsesAsync(string targetStep, List<EmployeeEvaluationCriterionAnswerUpdate>? responses)
        {
            var step = NormalizeTargetStep(targetStep);
            var requiredCriteria = (await _unitOfWork.EmployeeEvaluationRep.GetCriteria(true))
                .Where(x => string.Equals(NormalizeTargetStep(x.TargetStep), step, StringComparison.OrdinalIgnoreCase) && x.IsRequired)
                .ToList();

            if (requiredCriteria.Count == 0)
            {
                return true;
            }

            var responseMap = responses?
                .Where(x => x != null && x.CriterionId > 0)
                .GroupBy(x => x.CriterionId)
                .ToDictionary(g => g.Key, g => g.Last())
                ?? new Dictionary<int, EmployeeEvaluationCriterionAnswerUpdate>();

            foreach (var criterion in requiredCriteria)
            {
                if (!responseMap.TryGetValue(criterion.Id, out var response))
                {
                    return false;
                }

                var hasAnswer = criterion.QuestionType?.Trim().ToUpperInvariant() == "SCORE"
                    ? response.ScoreValue.HasValue
                    : !string.IsNullOrWhiteSpace(response.AnswerText);

                if (!hasAnswer)
                {
                    return false;
                }
            }

            return true;
        }

        private static int? NormalizeScore(int? score)
        {
            if (!score.HasValue)
            {
                return null;
            }

            if (score.Value < 1)
            {
                return 1;
            }

            if (score.Value > 10)
            {
                return 10;
            }

            return score.Value;
        }

        private static string? NormalizeBgdDecision(string? decision)
        {
            return decision?.Trim().ToUpperInvariant() switch
            {
                "APPROVE" => DecisionApprove,
                "PASS" => DecisionApprove,
                "EXTEND" => DecisionExtend,
                "REJECT" => DecisionReject,
                "FAIL" => DecisionReject,
                "STOP" => DecisionReject,
                _ => null
            };
        }

        private static bool IsRejectDecision(string? decision)
        {
            return string.Equals(NormalizeBgdDecision(decision), DecisionReject, StringComparison.OrdinalIgnoreCase);
        }

        private static string GetDecisionText(string? decision)
        {
            return decision?.Trim().ToUpperInvariant() switch
            {
                "APPROVE" => "Đạt thử việc",
                "PASS" => "Đạt thử việc",
                "EXTEND" => "Gia hạn thử việc",
                "REJECT" => "Không đạt thử việc",
                "FAIL" => "Không đạt thử việc",
                "STOP" => "Không đạt thử việc",
                _ => decision ?? string.Empty
            };
        }

        private static string GetStatusText(int status)
        {
            return status switch
            {
                StatusWaitingEmployeeSurvey => "Chờ nhân viên tự đánh giá",
                StatusWaitingManager => "Chờ quản lý đánh giá",
                StatusWaitingHr => "Chờ HCNS rà soát",
                StatusWaitingBgd => "Chờ BGĐ quyết định",
                StatusApproved => "Đã phê duyệt",
                StatusRejected => "Không phê duyệt",
                _ => "Không xác định"
            };
        }

        private static string NormalizeRoleCode(string? roleCode)
        {
            return roleCode?.Trim().ToUpperInvariant() switch
            {
                "HCNS" => RoleHcns,
                "BGD" => RoleBgd,
                "TL" => RoleLead,
                _ => roleCode?.Trim() ?? string.Empty
            };
        }

        private static bool CanManageCriteria(string? roleCode)
        {
            var normalizedRoleCode = NormalizeRoleCode(roleCode);
            return normalizedRoleCode == RoleAdmin || normalizedRoleCode == RoleHcns;
        }

        private static string NormalizeTargetStep(string? targetStep)
        {
            return targetStep?.Trim().ToUpperInvariant() switch
            {
                "MANAGER" => "MANAGER",
                "HR" => "HR",
                "HCNS" => "HR",
                _ => "EMPLOYEE"
            };
        }

        private static string NormalizeQuestionType(string? questionType)
        {
            return questionType?.Trim().ToUpperInvariant() switch
            {
                "SCORE" => "SCORE",
                "YESNO" => "YESNO",
                _ => "TEXT"
            };
        }
    }
}
