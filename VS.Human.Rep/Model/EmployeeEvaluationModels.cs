namespace VS.Human.Rep.Model
{
    public class EmployeeEvaluation : BaseModel
    {
        public int EmployeeId { get; set; }
        public int? ManagerId { get; set; }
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
        public string? HrComment { get; set; }
        public string? HrRecommendation { get; set; }
        public int? BgdApproverId { get; set; }
        public string? BgdDecision { get; set; }
        public string? BgdComment { get; set; }
        public string? FinalResult { get; set; }
    }

    public class EmployeeEvaluationHistory : BaseModel
    {
        public int EvaluationId { get; set; }
        public string Action { get; set; } = string.Empty;
        public int ActionBy { get; set; }
        public string? ActionByName { get; set; }
        public DateTime ActionTime { get; set; }
        public string? Comment { get; set; }
        public int StatusAfter { get; set; }
    }

    public class EmployeeEvaluationCandidate
    {
        public int EmployeeId { get; set; }
        public string? EmployeeName { get; set; }
        public string? UserName { get; set; }
        public int? ManagerId { get; set; }
        public DateTime ProbationStartDate { get; set; }
        public DateTime ProbationEndDate { get; set; }
    }

    public class EmployeeEvaluationCriterion : BaseModel
    {
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string TargetStep { get; set; } = "EMPLOYEE";
        public string QuestionType { get; set; } = "TEXT";
        public bool IsRequired { get; set; }
        public int SortOrder { get; set; }
    }

    public class EmployeeEvaluationCriterionResponse : BaseModel
    {
        public int EvaluationId { get; set; }
        public int CriterionId { get; set; }
        public string AnswerStep { get; set; } = string.Empty;
        public string? AnswerText { get; set; }
        public int? ScoreValue { get; set; }
        public int AnswerBy { get; set; }
    }

    public class EmployeeEvaluationAttachment : BaseModel
    {
        public int EvaluationId { get; set; }
        public string StepCode { get; set; } = string.Empty;
        public string OriginalFileName { get; set; } = string.Empty;
        public string StoredFileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string? ContentType { get; set; }
        public long? FileSize { get; set; }
        public int UploadedBy { get; set; }
    }
}
