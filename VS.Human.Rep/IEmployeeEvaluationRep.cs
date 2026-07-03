using VS.Human.Item;
using VS.Human.Rep.Model;

namespace VS.Human.Rep
{
    public interface IEmployeeEvaluationRep
    {
        Task<BaseList> GetAll(EmployeeEvaluationRequest request, int userId, string? roleCode);
        Task<EmployeeEvaluationIndexModel?> GetById(int id);
        Task<int> Add(EmployeeEvaluation item);
        Task<int> GetExistingEvaluationId(int employeeId, DateTime probationEndDate);
        Task<List<EmployeeEvaluationEmployeeOptionModel>> GetEmployeeOptions(string? token = null);
        Task<bool> SubmitEmployeeSurvey(EmployeeEvaluationSurveyUpdate model, int userId);
        Task<bool> SubmitManagerReview(ManagerEvaluationUpdate model, int userId);
        Task<bool> SubmitHrReview(HrEvaluationUpdate model, int userId);
        Task<bool> SubmitBgdDecision(BgdEvaluationDecisionUpdate model, int userId, int nextStatus);
        Task<bool> AddHistory(EmployeeEvaluationHistory history);
        Task<List<EmployeeEvaluationHistory>> GetHistory(int evaluationId);
        Task<List<EmployeeEvaluationCandidate>> GetDueCandidates(DateTime fromDate, DateTime toDate);
        Task<List<EmployeeEvaluationCriterionIndexModel>> GetCriteria(bool activeOnly = false);
        Task<int> SaveCriterion(EmployeeEvaluationCriterionSave model, int userId);
        Task<bool> DeleteCriterion(int id, int userId);
        Task<List<EmployeeEvaluationCriterionResponseIndexModel>> GetCriterionResponses(int evaluationId);
        Task<bool> SaveCriterionResponses(int evaluationId, string answerStep, IEnumerable<EmployeeEvaluationCriterionAnswerUpdate> responses, int userId);
        Task<List<EmployeeEvaluationAttachmentIndexModel>> GetAttachments(int evaluationId);
        Task<EmployeeEvaluationAttachmentIndexModel?> GetAttachmentById(int id);
        Task<int> AddAttachment(EmployeeEvaluationAttachment item);
        Task<bool> DeleteAttachment(int id, int evaluationId, int userId);
    }
}
