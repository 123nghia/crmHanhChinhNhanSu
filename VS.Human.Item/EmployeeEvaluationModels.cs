using System;
using System.Globalization;

namespace VS.Human.Item
{
    public class EmployeeEvaluationRequest : BaseRequest
    {
        public int? EmployeeId { get; set; }
        public int? EvaluationStatus { get; set; }

        public EmployeeEvaluationRequest() : base()
        {
            Limit = 20;
            From = null;
            To = null;
        }
    }

    public class EmployeeEvaluationIndexModel : BaseIndexModel
    {
        public int EmployeeId { get; set; }
        public string? EmployeeName { get; set; }
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public string? DepartmentCode { get; set; }
        public string? DepartmentName { get; set; }
        public string? PositionCode { get; set; }
        public string? PositionName { get; set; }
        public int? ManagerId { get; set; }
        public string? ManagerName { get; set; }
        public DateTime ProbationStartDate { get; set; }
        public DateTime ProbationEndDate { get; set; }
        public int Status { get; set; }
        public DateTime? SurveySentAt { get; set; }
        public DateTime? EmployeeSubmittedAt { get; set; }
        public DateTime? ManagerSubmittedAt { get; set; }
        public DateTime? HrSubmittedAt { get; set; }
        public DateTime? BgdApprovedAt { get; set; }
        public int? EmployeeSelfScore { get; set; }
        public string? EmployeeSelfReview { get; set; }
        public string? EmployeeDifficulties { get; set; }
        public string? EmployeeProposal { get; set; }
        public int? ManagerScore { get; set; }
        public string? ManagerWorkResult { get; set; }
        public string? ManagerStrengths { get; set; }
        public string? ManagerImprovements { get; set; }
        public string? ManagerRecommendation { get; set; }
        public int? HrReviewerId { get; set; }
        public string? HrReviewerName { get; set; }
        public string? HrComment { get; set; }
        public string? HrRecommendation { get; set; }
        public int? BgdApproverId { get; set; }
        public string? BgdApproverName { get; set; }
        public string? BgdDecision { get; set; }
        public string? BgdComment { get; set; }
        public string? FinalResult { get; set; }

        public string ProbationStartDateDisplay => ProbationStartDate == default
            ? string.Empty
            : ProbationStartDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        public string ProbationEndDateDisplay => ProbationEndDate == default
            ? string.Empty
            : ProbationEndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    public class EmployeeEvaluationAccessResult
    {
        public bool CanView { get; set; }
        public bool CanSubmitEmployeeSurvey { get; set; }
        public bool CanSubmitManagerReview { get; set; }
        public bool CanSubmitHrReview { get; set; }
        public bool CanSubmitBgdDecision { get; set; }
        public string? Message { get; set; }
        public string? CurrentOwner { get; set; }
    }

    public class EmployeeEvaluationManualCreate
    {
        public int EmployeeId { get; set; }
        public int? ManagerId { get; set; }
        public DateTime? ProbationStartDate { get; set; }
        public DateTime? ProbationEndDate { get; set; }
        public bool SendNotification { get; set; } = true;
        public string? Note { get; set; }
    }

    public class EmployeeEvaluationEmployeeOptionModel : BaseIndexModel
    {
        public string? FullName { get; set; }
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public DateTime? Onboard { get; set; }
        public int? ManagerId { get; set; }
        public string? ManagerName { get; set; }
        public string? DepartmentCode { get; set; }
        public string? DepartmentName { get; set; }
        public string? PositionCode { get; set; }
        public string? PositionName { get; set; }
        public int IsActive { get; set; }
    }

    public class EmployeeEvaluationSurveyUpdate
    {
        public int Id { get; set; }
        public int? EmployeeSelfScore { get; set; }
        public string? EmployeeSelfReview { get; set; }
        public string? EmployeeDifficulties { get; set; }
        public string? EmployeeProposal { get; set; }
        public List<EmployeeEvaluationCriterionAnswerUpdate> CriteriaResponses { get; set; } = new();
    }

    public class ManagerEvaluationUpdate
    {
        public int Id { get; set; }
        public int? ManagerScore { get; set; }
        public string? ManagerWorkResult { get; set; }
        public string? ManagerStrengths { get; set; }
        public string? ManagerImprovements { get; set; }
        public string? ManagerRecommendation { get; set; }
        public List<EmployeeEvaluationCriterionAnswerUpdate> CriteriaResponses { get; set; } = new();
    }

    public class HrEvaluationUpdate
    {
        public int Id { get; set; }
        public string? HrComment { get; set; }
        public string? HrRecommendation { get; set; }
        public List<EmployeeEvaluationCriterionAnswerUpdate> CriteriaResponses { get; set; } = new();
    }

    public class BgdEvaluationDecisionUpdate
    {
        public int Id { get; set; }
        public string? BgdDecision { get; set; }
        public string? BgdComment { get; set; }
        public string? FinalResult { get; set; }
    }

    public class EmployeeEvaluationCriterionIndexModel : BaseIndexModel
    {
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string TargetStep { get; set; } = "EMPLOYEE";
        public string QuestionType { get; set; } = "TEXT";
        public bool IsRequired { get; set; }
        public int SortOrder { get; set; }
        public int IsActive { get; set; }
    }

    public class EmployeeEvaluationCriterionSave
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string TargetStep { get; set; } = "EMPLOYEE";
        public string QuestionType { get; set; } = "TEXT";
        public bool IsRequired { get; set; }
        public int SortOrder { get; set; }
        public int IsActive { get; set; } = 1;
    }

    public class EmployeeEvaluationCriterionAnswerUpdate
    {
        public int CriterionId { get; set; }
        public string? AnswerText { get; set; }
        public int? ScoreValue { get; set; }
    }

    public class EmployeeEvaluationCriterionResponseIndexModel : BaseIndexModel
    {
        public int EvaluationId { get; set; }
        public int CriterionId { get; set; }
        public string AnswerStep { get; set; } = string.Empty;
        public string? AnswerText { get; set; }
        public int? ScoreValue { get; set; }
        public int AnswerBy { get; set; }
        public string? AnswerByName { get; set; }
        public string? CriterionTitle { get; set; }
        public string? CriterionDescription { get; set; }
        public string? TargetStep { get; set; }
        public string? QuestionType { get; set; }
        public bool IsRequired { get; set; }
        public int SortOrder { get; set; }
    }

    public class EmployeeEvaluationAttachmentIndexModel : BaseIndexModel
    {
        public int EvaluationId { get; set; }
        public string StepCode { get; set; } = string.Empty;
        public string OriginalFileName { get; set; } = string.Empty;
        public string StoredFileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string? ContentType { get; set; }
        public long? FileSize { get; set; }
        public int UploadedBy { get; set; }
        public string? UploadedByName { get; set; }
    }
}
