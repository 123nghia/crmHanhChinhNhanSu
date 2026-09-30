using Dapper;
using Microsoft.Extensions.Configuration;
using System.Data;
using VS.Human.Item;
using VS.Human.Rep.Model;

namespace VS.Human.Rep
{
    public class EmployeeEvaluationRep : RepositoryBase<EmployeeEvaluation>, IEmployeeEvaluationRep
    {
        public EmployeeEvaluationRep(IConfiguration configuration)
            : base(configuration)
        {
            tableName = "EmployeeEvaluations";
        }

        public async Task<BaseList> GetAll(EmployeeEvaluationRequest request, int userId, string? roleCode)
        {
            var page = request.Page <= 0 ? 1 : request.Page;
            var limit = request.Limit <= 0 ? 20 : request.Limit;
            if (limit > 200)
            {
                limit = 200;
            }

            var offset = (page - 1) * limit;
            const string sql = @"
SELECT
    COUNT(1) OVER() AS TotalRecord,
    ev.*,
    e.FullName AS EmployeeName,
    e.UserName,
    e.Email,
    e.DepartmentCode,
    dbo.getDisplayMasterData(e.DepartmentCode) AS DepartmentName,
    e.PositionCode,
    dbo.getDisplayMasterData(e.PositionCode) AS PositionName,
    mgr.FullName AS ManagerName,
    hr.FullName AS HrReviewerName,
    bgd.FullName AS BgdApproverName
FROM dbo.EmployeeEvaluations ev
INNER JOIN dbo.Employees e ON e.Id = ev.EmployeeId
LEFT JOIN dbo.Employees mgr ON mgr.Id = ev.ManagerId
LEFT JOIN dbo.Employees hr ON hr.Id = ev.HrReviewerId
LEFT JOIN dbo.Employees bgd ON bgd.Id = ev.BgdApproverId
OUTER APPLY
(
    SELECT ISNULL(dbo.getDisplayMasterData(e.StatusWork), e.StatusWork) AS StatusWorkText
) statusWork
WHERE ISNULL(ev.Deleted, 0) = 0
  AND ISNULL(e.Deleted, 0) = 0
  AND (e.ResignationDate IS NULL OR CAST(e.ResignationDate AS date) > CAST(GETDATE() AS date))
  AND (
        e.StatusWork IN ('11106', '11107')
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%dang lam%'
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%thu viec%'
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%probation%'
      )
  AND (@Token = '' OR e.FullName LIKE N'%' + @Token + '%' OR e.UserName LIKE N'%' + @Token + '%' OR e.Email LIKE N'%' + @Token + '%')
  AND (@EmployeeId IS NULL OR ev.EmployeeId = @EmployeeId)
  AND (@Status IS NULL OR ev.Status = @Status)
  AND (@FromDate IS NULL OR ev.ProbationEndDate >= @FromDate)
  AND (@ToDate IS NULL OR ev.ProbationEndDate <= @ToDate)
  AND (
        @RoleCode IN ('1', '9')
        OR ev.EmployeeId = @UserId
        OR ev.ManagerId = @UserId
        OR (@RoleCode = '8' AND ev.Status >= 3)
      )
ORDER BY ev.ProbationEndDate DESC, ev.Id DESC
OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;";

            using var con = GetConnection();
            var data = (await con.QueryAsync<EmployeeEvaluationIndexModel>(sql, new
            {
                Token = request.Token ?? string.Empty,
                EmployeeId = request.EmployeeId,
                Status = request.EvaluationStatus,
                FromDate = request.From,
                ToDate = request.To,
                UserId = userId,
                RoleCode = NormalizeRoleCode(roleCode),
                Offset = offset,
                Limit = limit
            })).ToList();

            return new BaseList
            {
                Total = data.FirstOrDefault()?.TotalRecord ?? 0,
                Data = data
            };
        }

        public async Task<EmployeeEvaluationIndexModel?> GetById(int id)
        {
            const string sql = @"
SELECT TOP 1
    ev.*,
    e.FullName AS EmployeeName,
    e.UserName,
    e.Email,
    e.DepartmentCode,
    dbo.getDisplayMasterData(e.DepartmentCode) AS DepartmentName,
    e.PositionCode,
    dbo.getDisplayMasterData(e.PositionCode) AS PositionName,
    mgr.FullName AS ManagerName,
    hr.FullName AS HrReviewerName,
    bgd.FullName AS BgdApproverName
FROM dbo.EmployeeEvaluations ev
INNER JOIN dbo.Employees e ON e.Id = ev.EmployeeId
LEFT JOIN dbo.Employees mgr ON mgr.Id = ev.ManagerId
LEFT JOIN dbo.Employees hr ON hr.Id = ev.HrReviewerId
LEFT JOIN dbo.Employees bgd ON bgd.Id = ev.BgdApproverId
WHERE ev.Id = @Id
  AND ISNULL(ev.Deleted, 0) = 0
  AND ISNULL(e.Deleted, 0) = 0;";

            using var con = GetConnection();
            return await con.QueryFirstOrDefaultAsync<EmployeeEvaluationIndexModel>(sql, new { Id = id });
        }

        public async Task<int> Add(EmployeeEvaluation item)
        {
            const string sql = @"
INSERT INTO dbo.EmployeeEvaluations
(
    EmployeeId,
    ManagerId,
    ProbationStartDate,
    ProbationEndDate,
    Status,
    SurveySentAt,
    CreatedBy,
    UpdatedBy,
    CreateAt,
    UpdateAt,
    Deleted,
    IsActive
)
VALUES
(
    @EmployeeId,
    @ManagerId,
    @ProbationStartDate,
    @ProbationEndDate,
    @Status,
    @SurveySentAt,
    @CreatedBy,
    @UpdatedBy,
    GETDATE(),
    GETDATE(),
    0,
    1
);
SELECT CAST(SCOPE_IDENTITY() AS int);";

            using var con = GetConnection();
            return await con.ExecuteScalarAsync<int>(sql, item);
        }

        public async Task<int> GetExistingEvaluationId(int employeeId, DateTime probationEndDate)
        {
            const string sql = @"
SELECT TOP 1 Id
FROM dbo.EmployeeEvaluations
WHERE EmployeeId = @EmployeeId
  AND CAST(ProbationEndDate AS date) = @ProbationEndDate
  AND ISNULL(Deleted, 0) = 0
ORDER BY Id DESC;";

            using var con = GetConnection();
            return await con.ExecuteScalarAsync<int>(sql, new
            {
                EmployeeId = employeeId,
                ProbationEndDate = probationEndDate.Date
            });
        }

        public async Task<List<EmployeeEvaluationEmployeeOptionModel>> GetEmployeeOptions(string? token = null)
        {
            const string sql = @"
SELECT TOP 1000
    e.Id,
    e.FullName,
    e.UserName,
    e.Email,
    e.Onboard,
    managerSource.ManagerId,
    mgr.FullName AS ManagerName,
    e.DepartmentCode,
    dbo.getDisplayMasterData(e.DepartmentCode) AS DepartmentName,
    e.PositionCode,
    dbo.getDisplayMasterData(e.PositionCode) AS PositionName,
    ISNULL(e.IsActive, 0) AS IsActive
FROM dbo.Employees e
OUTER APPLY
(
    SELECT TOP 1 TRY_CONVERT(int, g.ManagerId) AS GroupManagerId
    FROM dbo.GroupMember gm
    INNER JOIN dbo.[Group] g ON g.Id = gm.GroupId AND ISNULL(g.Deleted, 0) = 0
    WHERE gm.MemberId = e.Id
      AND ISNULL(gm.Deleted, 0) = 0
    ORDER BY gm.Id DESC
) groupManager
OUTER APPLY
(
    SELECT CASE
        WHEN groupManager.GroupManagerId IS NOT NULL
             AND groupManager.GroupManagerId > 0
             AND groupManager.GroupManagerId <> e.Id THEN groupManager.GroupManagerId
        WHEN e.ManagerId IS NOT NULL
             AND e.ManagerId > 0
             AND e.ManagerId <> e.Id THEN e.ManagerId
        ELSE NULL
    END AS ManagerId
) managerSource
OUTER APPLY
(
    SELECT ISNULL(dbo.getDisplayMasterData(e.StatusWork), e.StatusWork) AS StatusWorkText
) statusWork
LEFT JOIN dbo.Employees mgr ON mgr.Id = managerSource.ManagerId AND ISNULL(mgr.Deleted, 0) = 0
WHERE ISNULL(e.Deleted, 0) = 0
  AND (e.ResignationDate IS NULL OR CAST(e.ResignationDate AS date) > CAST(GETDATE() AS date))
  AND (
        e.StatusWork IN ('11106', '11107')
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%dang lam%'
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%thu viec%'
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%probation%'
      )
  AND (
        @Token = ''
        OR e.FullName LIKE N'%' + @Token + '%'
        OR e.UserName LIKE N'%' + @Token + '%'
        OR e.Email LIKE N'%' + @Token + '%'
        OR e.Phone LIKE N'%' + @Token + '%'
      )
ORDER BY
    CASE WHEN ISNULL(e.IsActive, 0) = 1 THEN 0 ELSE 1 END,
    e.FullName,
    e.UserName;";

            using var con = GetConnection();
            var result = await con.QueryAsync<EmployeeEvaluationEmployeeOptionModel>(sql, new
            {
                Token = token?.Trim() ?? string.Empty
            });
            return result.ToList();
        }

        public async Task<bool> SubmitEmployeeSurvey(EmployeeEvaluationSurveyUpdate model, int userId)
        {
            const string sql = @"
UPDATE dbo.EmployeeEvaluations
SET EmployeeSelfScore = @EmployeeSelfScore,
    EmployeeSelfReview = @EmployeeSelfReview,
    EmployeeDifficulties = @EmployeeDifficulties,
    EmployeeProposal = @EmployeeProposal,
    EmployeeSubmittedAt = GETDATE(),
    Status = 1,
    UpdatedBy = @UserId,
    UpdateAt = GETDATE()
WHERE Id = @Id
  AND Status = 0
  AND ISNULL(Deleted, 0) = 0;";

            using var con = GetConnection();
            var affected = await con.ExecuteAsync(sql, new
            {
                model.Id,
                model.EmployeeSelfScore,
                model.EmployeeSelfReview,
                model.EmployeeDifficulties,
                model.EmployeeProposal,
                UserId = userId
            });
            return affected > 0;
        }

        public async Task<bool> SubmitManagerReview(ManagerEvaluationUpdate model, int userId)
        {
            const string sql = @"
UPDATE dbo.EmployeeEvaluations
SET ManagerScore = @ManagerScore,
    ManagerWorkResult = @ManagerWorkResult,
    ManagerStrengths = @ManagerStrengths,
    ManagerImprovements = @ManagerImprovements,
    ManagerRecommendation = @ManagerRecommendation,
    ManagerSubmittedAt = GETDATE(),
    Status = 2,
    UpdatedBy = @UserId,
    UpdateAt = GETDATE()
WHERE Id = @Id
  AND Status = 1
  AND ISNULL(Deleted, 0) = 0;";

            using var con = GetConnection();
            var affected = await con.ExecuteAsync(sql, new
            {
                model.Id,
                model.ManagerScore,
                model.ManagerWorkResult,
                model.ManagerStrengths,
                model.ManagerImprovements,
                model.ManagerRecommendation,
                UserId = userId
            });
            return affected > 0;
        }

        public async Task<bool> SubmitHrReview(HrEvaluationUpdate model, int userId)
        {
            const string sql = @"
UPDATE dbo.EmployeeEvaluations
SET HrReviewerId = @UserId,
    HrComment = @HrComment,
    HrRecommendation = @HrRecommendation,
    HrSubmittedAt = GETDATE(),
    Status = 3,
    UpdatedBy = @UserId,
    UpdateAt = GETDATE()
WHERE Id = @Id
  AND Status = 2
  AND ISNULL(Deleted, 0) = 0;";

            using var con = GetConnection();
            var affected = await con.ExecuteAsync(sql, new
            {
                model.Id,
                model.HrComment,
                model.HrRecommendation,
                UserId = userId
            });
            return affected > 0;
        }

        public async Task<bool> SubmitBgdDecision(BgdEvaluationDecisionUpdate model, int userId, int nextStatus)
        {
            const string sql = @"
UPDATE dbo.EmployeeEvaluations
SET BgdApproverId = @UserId,
    BgdDecision = @BgdDecision,
    BgdComment = @BgdComment,
    FinalResult = @FinalResult,
    BgdApprovedAt = GETDATE(),
    Status = @NextStatus,
    UpdatedBy = @UserId,
    UpdateAt = GETDATE()
WHERE Id = @Id
  AND Status = 3
  AND ISNULL(Deleted, 0) = 0;";

            using var con = GetConnection();
            var affected = await con.ExecuteAsync(sql, new
            {
                model.Id,
                model.BgdDecision,
                model.BgdComment,
                model.FinalResult,
                NextStatus = nextStatus,
                UserId = userId
            });
            return affected > 0;
        }

        public async Task<bool> AddHistory(EmployeeEvaluationHistory history)
        {
            const string sql = @"
INSERT INTO dbo.EmployeeEvaluationHistories
(
    EvaluationId,
    Action,
    ActionBy,
    ActionTime,
    Comment,
    StatusAfter,
    CreatedBy,
    UpdatedBy,
    CreateAt,
    UpdateAt,
    Deleted,
    IsActive
)
VALUES
(
    @EvaluationId,
    @Action,
    @ActionBy,
    GETDATE(),
    @Comment,
    @StatusAfter,
    @CreatedBy,
    @UpdatedBy,
    GETDATE(),
    GETDATE(),
    0,
    1
);";

            using var con = GetConnection();
            var affected = await con.ExecuteAsync(sql, history);
            return affected > 0;
        }

        public async Task<List<EmployeeEvaluationHistory>> GetHistory(int evaluationId)
        {
            const string sql = @"
SELECT h.*, e.FullName AS ActionByName
FROM dbo.EmployeeEvaluationHistories h
LEFT JOIN dbo.Employees e ON e.Id = h.ActionBy
WHERE h.EvaluationId = @EvaluationId
  AND ISNULL(h.Deleted, 0) = 0
ORDER BY h.ActionTime DESC, h.Id DESC;";

            using var con = GetConnection();
            var result = await con.QueryAsync<EmployeeEvaluationHistory>(sql, new { EvaluationId = evaluationId });
            return result.ToList();
        }

        public async Task<List<EmployeeEvaluationCandidate>> GetDueCandidates(DateTime fromDate, DateTime toDate)
        {
            const string sql = @"
SELECT
    e.Id AS EmployeeId,
    e.FullName AS EmployeeName,
    e.UserName,
    CASE
        WHEN groupManager.GroupManagerId IS NOT NULL
             AND groupManager.GroupManagerId > 0
             AND groupManager.GroupManagerId <> e.Id THEN groupManager.GroupManagerId
        WHEN e.ManagerId IS NOT NULL
             AND e.ManagerId > 0
             AND e.ManagerId <> e.Id THEN e.ManagerId
        ELSE NULL
    END AS ManagerId,
    CAST(e.Onboard AS date) AS ProbationStartDate,
    DATEADD(month, 2, CAST(e.Onboard AS date)) AS ProbationEndDate
FROM dbo.Employees e
OUTER APPLY
(
    SELECT TOP 1 TRY_CONVERT(int, g.ManagerId) AS GroupManagerId
    FROM dbo.GroupMember gm
    INNER JOIN dbo.[Group] g ON g.Id = gm.GroupId AND ISNULL(g.Deleted, 0) = 0
    WHERE gm.MemberId = e.Id
      AND ISNULL(gm.Deleted, 0) = 0
    ORDER BY gm.Id DESC
) groupManager
OUTER APPLY
(
    SELECT ISNULL(dbo.getDisplayMasterData(e.StatusWork), e.StatusWork) AS StatusWorkText
) statusWork
WHERE ISNULL(e.Deleted, 0) = 0
  AND (e.ResignationDate IS NULL OR CAST(e.ResignationDate AS date) > CAST(GETDATE() AS date))
  AND (
        e.StatusWork IN ('11106', '11107')
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%dang lam%'
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%thu viec%'
        OR statusWork.StatusWorkText COLLATE Latin1_General_CI_AI LIKE N'%probation%'
      )
  AND e.Onboard IS NOT NULL
  -- TTS không thuộc luồng gửi phiếu đánh giá thử việc tự động.
  AND ISNULL(dbo.getDisplayMasterData(e.PositionCode), e.PositionCode) COLLATE Latin1_General_CI_AI NOT LIKE N'%TTS%'
  AND ISNULL(dbo.getDisplayMasterData(e.PositionCode), e.PositionCode) COLLATE Latin1_General_CI_AI NOT LIKE N'%thuc tap%'
  AND DATEADD(month, 2, CAST(e.Onboard AS date)) BETWEEN @FromDate AND @ToDate
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.EmployeeEvaluations ev
      WHERE ev.EmployeeId = e.Id
        AND CAST(ev.ProbationEndDate AS date) = DATEADD(month, 2, CAST(e.Onboard AS date))
        AND ISNULL(ev.Deleted, 0) = 0
  );";

            using var con = GetConnection();
            var result = await con.QueryAsync<EmployeeEvaluationCandidate>(sql, new
            {
                FromDate = fromDate.Date,
                ToDate = toDate.Date
            });
            return result.ToList();
        }

        public async Task<List<EmployeeEvaluationCriterionIndexModel>> GetCriteria(bool activeOnly = false)
        {
            const string sql = @"
SELECT
    Id,
    Title,
    Description,
    TargetStep,
    QuestionType,
    IsRequired,
    SortOrder,
    IsActive,
    CreateAt,
    CreatedBy,
    UpdateAt,
    UpdatedBy,
    Deleted
FROM dbo.EmployeeEvaluationCriteria
WHERE ISNULL(Deleted, 0) = 0
  AND (@ActiveOnly = 0 OR ISNULL(IsActive, 0) = 1)
ORDER BY
    CASE UPPER(TargetStep)
        WHEN 'EMPLOYEE' THEN 1
        WHEN 'MANAGER' THEN 2
        WHEN 'HR' THEN 3
        ELSE 9
    END,
    SortOrder,
    Id;";

            using var con = GetConnection();
            var result = await con.QueryAsync<EmployeeEvaluationCriterionIndexModel>(sql, new { ActiveOnly = activeOnly });
            return result.ToList();
        }

        public async Task<int> SaveCriterion(EmployeeEvaluationCriterionSave model, int userId)
        {
            var targetStep = NormalizeTargetStep(model.TargetStep);
            var questionType = NormalizeQuestionType(model.QuestionType);

            if (model.Id > 0)
            {
                const string updateSql = @"
UPDATE dbo.EmployeeEvaluationCriteria
SET Title = @Title,
    Description = @Description,
    TargetStep = @TargetStep,
    QuestionType = @QuestionType,
    IsRequired = @IsRequired,
    SortOrder = @SortOrder,
    IsActive = @IsActive,
    UpdatedBy = @UserId,
    UpdateAt = GETDATE()
WHERE Id = @Id
  AND ISNULL(Deleted, 0) = 0;
SELECT @Id;";

                using var con = GetConnection();
                return await con.ExecuteScalarAsync<int>(updateSql, new
                {
                    model.Id,
                    Title = model.Title?.Trim() ?? string.Empty,
                    Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                    TargetStep = targetStep,
                    QuestionType = questionType,
                    model.IsRequired,
                    model.SortOrder,
                    model.IsActive,
                    UserId = userId
                });
            }

            const string insertSql = @"
INSERT INTO dbo.EmployeeEvaluationCriteria
(
    Title,
    Description,
    TargetStep,
    QuestionType,
    IsRequired,
    SortOrder,
    IsActive,
    CreatedBy,
    UpdatedBy,
    CreateAt,
    UpdateAt,
    Deleted
)
VALUES
(
    @Title,
    @Description,
    @TargetStep,
    @QuestionType,
    @IsRequired,
    @SortOrder,
    @IsActive,
    @UserId,
    @UserId,
    GETDATE(),
    GETDATE(),
    0
);
SELECT CAST(SCOPE_IDENTITY() AS int);";

            using (var con = GetConnection())
            {
                return await con.ExecuteScalarAsync<int>(insertSql, new
                {
                    Title = model.Title?.Trim() ?? string.Empty,
                    Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                    TargetStep = targetStep,
                    QuestionType = questionType,
                    model.IsRequired,
                    model.SortOrder,
                    model.IsActive,
                    UserId = userId
                });
            }
        }

        public async Task<bool> DeleteCriterion(int id, int userId)
        {
            const string sql = @"
UPDATE dbo.EmployeeEvaluationCriteria
SET Deleted = 1,
    IsActive = 0,
    UpdatedBy = @UserId,
    UpdateAt = GETDATE()
WHERE Id = @Id
  AND ISNULL(Deleted, 0) = 0;";

            using var con = GetConnection();
            var affected = await con.ExecuteAsync(sql, new { Id = id, UserId = userId });
            return affected > 0;
        }

        public async Task<List<EmployeeEvaluationCriterionResponseIndexModel>> GetCriterionResponses(int evaluationId)
        {
            const string sql = @"
SELECT
    r.*,
    c.Title AS CriterionTitle,
    c.Description AS CriterionDescription,
    c.TargetStep,
    c.QuestionType,
    c.IsRequired,
    c.SortOrder,
    e.FullName AS AnswerByName
FROM dbo.EmployeeEvaluationCriterionResponses r
INNER JOIN dbo.EmployeeEvaluationCriteria c ON c.Id = r.CriterionId
LEFT JOIN dbo.Employees e ON e.Id = r.AnswerBy
WHERE r.EvaluationId = @EvaluationId
  AND ISNULL(r.Deleted, 0) = 0
ORDER BY
    CASE UPPER(r.AnswerStep)
        WHEN 'EMPLOYEE' THEN 1
        WHEN 'MANAGER' THEN 2
        WHEN 'HR' THEN 3
        ELSE 9
    END,
    c.SortOrder,
    c.Id;";

            using var con = GetConnection();
            var result = await con.QueryAsync<EmployeeEvaluationCriterionResponseIndexModel>(sql, new { EvaluationId = evaluationId });
            return result.ToList();
        }

        public async Task<bool> SaveCriterionResponses(int evaluationId, string answerStep, IEnumerable<EmployeeEvaluationCriterionAnswerUpdate> responses, int userId)
        {
            var normalizedStep = NormalizeTargetStep(answerStep);
            var responseList = responses?
                .Where(x => x != null && x.CriterionId > 0)
                .GroupBy(x => x.CriterionId)
                .Select(g => g.Last())
                .ToList()
                ?? new List<EmployeeEvaluationCriterionAnswerUpdate>();

            using var con = GetConnection();
            using var transaction = con.BeginTransaction();

            try
            {
                const string deleteSql = @"
UPDATE dbo.EmployeeEvaluationCriterionResponses
SET Deleted = 1,
    UpdatedBy = @UserId,
    UpdateAt = GETDATE()
WHERE EvaluationId = @EvaluationId
  AND AnswerStep = @AnswerStep
  AND ISNULL(Deleted, 0) = 0;";

                await con.ExecuteAsync(deleteSql, new
                {
                    EvaluationId = evaluationId,
                    AnswerStep = normalizedStep,
                    UserId = userId
                }, transaction);

                const string insertSql = @"
INSERT INTO dbo.EmployeeEvaluationCriterionResponses
(
    EvaluationId,
    CriterionId,
    AnswerStep,
    AnswerText,
    ScoreValue,
    AnswerBy,
    CreatedBy,
    UpdatedBy,
    CreateAt,
    UpdateAt,
    Deleted,
    IsActive
)
VALUES
(
    @EvaluationId,
    @CriterionId,
    @AnswerStep,
    @AnswerText,
    @ScoreValue,
    @AnswerBy,
    @UserId,
    @UserId,
    GETDATE(),
    GETDATE(),
    0,
    1
);";

                foreach (var response in responseList)
                {
                    var answerText = string.IsNullOrWhiteSpace(response.AnswerText) ? null : response.AnswerText.Trim();
                    var scoreValue = response.ScoreValue;
                    if (scoreValue.HasValue)
                    {
                        scoreValue = Math.Clamp(scoreValue.Value, 1, 10);
                    }

                    if (string.IsNullOrWhiteSpace(answerText) && !scoreValue.HasValue)
                    {
                        continue;
                    }

                    await con.ExecuteAsync(insertSql, new
                    {
                        EvaluationId = evaluationId,
                        response.CriterionId,
                        AnswerStep = normalizedStep,
                        AnswerText = answerText,
                        ScoreValue = scoreValue,
                        AnswerBy = userId,
                        UserId = userId
                    }, transaction);
                }

                transaction.Commit();
                return true;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

        public async Task<List<EmployeeEvaluationAttachmentIndexModel>> GetAttachments(int evaluationId)
        {
            const string sql = @"
SELECT a.*, e.FullName AS UploadedByName
FROM dbo.EmployeeEvaluationAttachments a
LEFT JOIN dbo.Employees e ON e.Id = a.UploadedBy
WHERE a.EvaluationId = @EvaluationId
  AND ISNULL(a.Deleted, 0) = 0
ORDER BY a.CreateAt DESC, a.Id DESC;";

            using var con = GetConnection();
            var result = await con.QueryAsync<EmployeeEvaluationAttachmentIndexModel>(sql, new { EvaluationId = evaluationId });
            return result.ToList();
        }

        public async Task<EmployeeEvaluationAttachmentIndexModel?> GetAttachmentById(int id)
        {
            const string sql = @"
SELECT TOP 1 a.*, e.FullName AS UploadedByName
FROM dbo.EmployeeEvaluationAttachments a
LEFT JOIN dbo.Employees e ON e.Id = a.UploadedBy
WHERE a.Id = @Id
  AND ISNULL(a.Deleted, 0) = 0;";

            using var con = GetConnection();
            return await con.QueryFirstOrDefaultAsync<EmployeeEvaluationAttachmentIndexModel>(sql, new { Id = id });
        }

        public async Task<int> AddAttachment(EmployeeEvaluationAttachment item)
        {
            const string sql = @"
INSERT INTO dbo.EmployeeEvaluationAttachments
(
    EvaluationId,
    StepCode,
    OriginalFileName,
    StoredFileName,
    FilePath,
    ContentType,
    FileSize,
    UploadedBy,
    CreatedBy,
    UpdatedBy,
    CreateAt,
    UpdateAt,
    Deleted,
    IsActive
)
VALUES
(
    @EvaluationId,
    @StepCode,
    @OriginalFileName,
    @StoredFileName,
    @FilePath,
    @ContentType,
    @FileSize,
    @UploadedBy,
    @UploadedBy,
    @UploadedBy,
    GETDATE(),
    GETDATE(),
    0,
    1
);
SELECT CAST(SCOPE_IDENTITY() AS int);";

            using var con = GetConnection();
            return await con.ExecuteScalarAsync<int>(sql, item);
        }

        public async Task<bool> DeleteAttachment(int id, int evaluationId, int userId)
        {
            const string sql = @"
UPDATE dbo.EmployeeEvaluationAttachments
SET Deleted = 1,
    UpdatedBy = @UserId,
    UpdateAt = GETDATE()
WHERE Id = @Id
  AND EvaluationId = @EvaluationId
  AND ISNULL(Deleted, 0) = 0;";

            using var con = GetConnection();
            var affected = await con.ExecuteAsync(sql, new
            {
                Id = id,
                EvaluationId = evaluationId,
                UserId = userId
            });
            return affected > 0;
        }

        private static string NormalizeRoleCode(string? roleCode)
        {
            return roleCode?.Trim().ToUpperInvariant() switch
            {
                "HCNS" => "9",
                "BGD" => "8",
                "TL" => "3",
                _ => roleCode?.Trim() ?? string.Empty
            };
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
