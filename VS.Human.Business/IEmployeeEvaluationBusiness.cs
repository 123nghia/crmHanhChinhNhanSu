using VS.Human.Item;
using VS.Human.Rep.Model;

namespace VS.Human.Business
{
    public interface IEmployeeEvaluationBusiness
    {
        Task<BaseList> GetAll(EmployeeEvaluationRequest request, int userId, string? roleCode);
        Task<EmployeeEvaluationIndexModel?> GetById(int id, int userId, string? roleCode);
        Task<EmployeeEvaluationAccessResult> GetAccessAsync(int id, int userId, string? roleCode);
        Task<List<EmployeeEvaluationHistory>> GetHistory(int evaluationId, int userId, string? roleCode);
        Task<List<EmployeeEvaluationEmployeeOptionModel>> GetEmployeeOptions(int userId, string? roleCode, string? token = null);
        Task<int> CreateManualEvaluation(EmployeeEvaluationManualCreate model, int userId, string? roleCode);
        Task<int> EnsureDueEvaluationsAsync(DateTime? referenceDate = null, int daysBefore = 5);
        Task<bool> SubmitEmployeeSurvey(EmployeeEvaluationSurveyUpdate model, int userId, string? roleCode);
        Task<bool> SubmitManagerReview(ManagerEvaluationUpdate model, int userId, string? roleCode);
        Task<bool> SubmitHrReview(HrEvaluationUpdate model, int userId, string? roleCode);
        Task<bool> SubmitBgdDecision(BgdEvaluationDecisionUpdate model, int userId, string? roleCode);
        Task<List<EmployeeEvaluationCriterionIndexModel>> GetCriteria(bool activeOnly = false);
        Task<int> SaveCriterion(EmployeeEvaluationCriterionSave model, int userId, string? roleCode);
        Task<bool> DeleteCriterion(int id, int userId, string? roleCode);
        Task<List<EmployeeEvaluationCriterionResponseIndexModel>> GetCriterionResponses(int evaluationId, int userId, string? roleCode);
        Task<List<EmployeeEvaluationAttachmentIndexModel>> GetAttachments(int evaluationId, int userId, string? roleCode);
        Task<EmployeeEvaluationAttachmentIndexModel?> GetAttachmentById(int attachmentId, int userId, string? roleCode);
        Task<int> AddAttachment(EmployeeEvaluationAttachment item, int userId, string? roleCode);
        Task<bool> DeleteAttachment(int attachmentId, int evaluationId, int userId, string? roleCode);
    }
}
