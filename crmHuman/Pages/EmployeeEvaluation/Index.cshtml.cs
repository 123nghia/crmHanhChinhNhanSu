using Microsoft.AspNetCore.Mvc;
using VS.Human.Business;
using VS.Human.Item;
using VS.Human.Rep.Model;

namespace crmHuman.Pages.EmployeeEvaluation
{
    public class IndexModel : BaseModel2
    {
        private readonly IEmployeeEvaluationBusiness _evaluationBusiness;
        private readonly IWebHostEnvironment _environment;
        private static readonly HashSet<string> AllowedAttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".png", ".jpg", ".jpeg"
        };

        public IndexModel(IEmployeeEvaluationBusiness evaluationBusiness, IWebHostEnvironment environment)
        {
            _evaluationBusiness = evaluationBusiness;
            _environment = environment;
            KeyPage = "EmployeeEvaluation";
            TitlePage = "Đánh giá nhân viên";
        }

        public BaseList EvaluationList { get; set; } = new BaseList();
        public int? FilterStatus { get; set; }
        public string Token { get; set; } = string.Empty;
        public int DeepLinkEvaluationId { get; set; }

        public async Task OnGetAsync(int page = 1, int limit = 20, int? status = null, int? id = null, string? token = null)
        {
            GetInfoUser();
            FilterStatus = status;
            Token = token ?? string.Empty;
            DeepLinkEvaluationId = id ?? 0;

            if (!(Permision.View ?? false))
            {
                EvaluationList = new BaseList();
                return;
            }

            EvaluationList = await _evaluationBusiness.GetAll(new EmployeeEvaluationRequest
            {
                Page = page,
                Limit = limit,
                Token = Token,
                EvaluationStatus = status
            }, UserData.UserId, UserData.RoleCode);

        }

        public async Task<IActionResult> OnGetDetailAsync(int id)
        {
            GetInfoUser();
            if (!(Permision.View ?? false))
            {
                return new JsonResult(new { success = false, message = "Bạn không có quyền xem phiếu đánh giá." });
            }

            var evaluation = await _evaluationBusiness.GetById(id, UserData.UserId, UserData.RoleCode);
            if (evaluation == null)
            {
                return new JsonResult(new { success = false, message = "Không tìm thấy phiếu đánh giá hoặc bạn không có quyền xem." });
            }

            var access = await _evaluationBusiness.GetAccessAsync(id, UserData.UserId, UserData.RoleCode);
            var history = await _evaluationBusiness.GetHistory(id, UserData.UserId, UserData.RoleCode);
            var criteria = await _evaluationBusiness.GetCriteria(true);
            var responses = await _evaluationBusiness.GetCriterionResponses(id, UserData.UserId, UserData.RoleCode);
            var attachments = await _evaluationBusiness.GetAttachments(id, UserData.UserId, UserData.RoleCode);
            return new JsonResult(new
            {
                success = true,
                evaluation,
                access,
                history,
                criteria,
                responses,
                attachments,
                canManageCriteria = IsHcnsOrAdmin(UserData.RoleCode),
                statusText = GetStatusText(evaluation.Status),
                statusBadgeClass = GetStatusBadgeClass(evaluation.Status)
            });
        }

        public async Task<IActionResult> OnGetCriteriaAsync()
        {
            GetInfoUser();
            if (!IsHcnsOrAdmin(UserData.RoleCode))
            {
                return new JsonResult(new { success = false, message = "Bạn không có quyền quản lý tiêu chí đánh giá." });
            }

            var criteria = await _evaluationBusiness.GetCriteria(false);
            return new JsonResult(new { success = true, criteria });
        }

        public async Task<IActionResult> OnGetEmployeeOptionsAsync(string? token = null)
        {
            GetInfoUser();
            if (!IsHcnsOrAdmin(UserData.RoleCode))
            {
                return new JsonResult(new { success = false, message = "Báº¡n khÃ´ng cÃ³ quyá»n táº¡o phiáº¿u Ä‘Ã¡nh giÃ¡." });
            }

            var employees = await _evaluationBusiness.GetEmployeeOptions(UserData.UserId, UserData.RoleCode, token);
            return new JsonResult(new { success = true, employees });
        }

        public async Task<IActionResult> OnPostSaveCriterionAsync([FromBody] EmployeeEvaluationCriterionSave model)
        {
            GetInfoUser();
            var id = await _evaluationBusiness.SaveCriterion(model, UserData.UserId, UserData.RoleCode);
            return new JsonResult(new
            {
                success = id > 0,
                id,
                message = id > 0 ? string.Empty : "Không thể lưu tiêu chí. Vui lòng kiểm tra quyền hoặc nội dung."
            });
        }

        public async Task<IActionResult> OnPostDeleteCriterionAsync(int id)
        {
            GetInfoUser();
            var ok = await _evaluationBusiness.DeleteCriterion(id, UserData.UserId, UserData.RoleCode);
            return new JsonResult(new { success = ok, message = ok ? string.Empty : "Không thể xóa tiêu chí." });
        }

        public async Task<IActionResult> OnPostEnsureDueAsync()
        {
            GetInfoUser();
            if (!IsHcnsOrAdmin(UserData.RoleCode))
            {
                return new JsonResult(new { success = false, message = "Chỉ HCNS hoặc Admin được quét phiếu đến hạn." });
            }

            var count = await _evaluationBusiness.EnsureDueEvaluationsAsync(DateTime.Today, 5);
            return new JsonResult(new { success = true, count });
        }

        public async Task<IActionResult> OnPostCreateManualAsync([FromBody] EmployeeEvaluationManualCreate model)
        {
            GetInfoUser();
            var id = await _evaluationBusiness.CreateManualEvaluation(model, UserData.UserId, UserData.RoleCode);
            if (id > 0)
            {
                return new JsonResult(new
                {
                    success = true,
                    id,
                    created = true,
                    message = "ÄÃ£ táº¡o phiáº¿u Ä‘Ã¡nh giÃ¡ má»›i."
                });
            }

            if (id < 0)
            {
                return new JsonResult(new
                {
                    success = true,
                    id = Math.Abs(id),
                    created = false,
                    message = "NhÃ¢n viÃªn nÃ y Ä‘Ã£ cÃ³ phiáº¿u Ä‘Ã¡nh giÃ¡ cho ngÃ y háº¿t háº¡n thá»­ viá»‡c Ä‘Ã£ chá»n."
                });
            }

            return new JsonResult(new { success = false, message = "KhÃ´ng thá»ƒ táº¡o phiáº¿u Ä‘Ã¡nh giÃ¡. Vui lÃ²ng kiá»ƒm tra nhÃ¢n viÃªn, ngÃ y thá»­ viá»‡c hoáº·c quyá»n thao tÃ¡c." });
        }

        public async Task<IActionResult> OnPostEmployeeSurveyAsync([FromBody] EmployeeEvaluationSurveyUpdate model)
        {
            GetInfoUser();
            var ok = await _evaluationBusiness.SubmitEmployeeSurvey(model, UserData.UserId, UserData.RoleCode);
            return new JsonResult(new { success = ok, message = ok ? string.Empty : "Không thể lưu phiếu tự đánh giá. Vui lòng kiểm tra quyền hoặc trạng thái phiếu." });
        }

        public async Task<IActionResult> OnPostManagerReviewAsync([FromBody] ManagerEvaluationUpdate model)
        {
            GetInfoUser();
            var ok = await _evaluationBusiness.SubmitManagerReview(model, UserData.UserId, UserData.RoleCode);
            return new JsonResult(new { success = ok, message = ok ? string.Empty : "Không thể lưu đánh giá của quản lý. Vui lòng kiểm tra quyền hoặc trạng thái phiếu." });
        }

        public async Task<IActionResult> OnPostHrReviewAsync([FromBody] HrEvaluationUpdate model)
        {
            GetInfoUser();
            var ok = await _evaluationBusiness.SubmitHrReview(model, UserData.UserId, UserData.RoleCode);
            return new JsonResult(new { success = ok, message = ok ? string.Empty : "Không thể lưu rà soát của HCNS. Vui lòng kiểm tra quyền hoặc trạng thái phiếu." });
        }

        public async Task<IActionResult> OnPostBgdDecisionAsync([FromBody] BgdEvaluationDecisionUpdate model)
        {
            GetInfoUser();
            var ok = await _evaluationBusiness.SubmitBgdDecision(model, UserData.UserId, UserData.RoleCode);
            return new JsonResult(new { success = ok, message = ok ? string.Empty : "Không thể lưu quyết định của BGĐ. Vui lòng kiểm tra quyền hoặc trạng thái phiếu." });
        }

        public async Task<IActionResult> OnPostUploadAttachmentAsync(int evaluationId, string? stepCode, IFormFile? file)
        {
            GetInfoUser();
            if (evaluationId <= 0 || file == null || file.Length <= 0)
            {
                return new JsonResult(new { success = false, message = "Vui lòng chọn file cần tải lên." });
            }

            if (file.Length > 10 * 1024 * 1024)
            {
                return new JsonResult(new { success = false, message = "File không được vượt quá 10MB." });
            }

            var originalFileName = Path.GetFileName(file.FileName);
            var extension = Path.GetExtension(originalFileName);
            if (!AllowedAttachmentExtensions.Contains(extension))
            {
                return new JsonResult(new { success = false, message = "Chỉ hỗ trợ PDF, Word, Excel hoặc ảnh." });
            }

            var uploadRoot = Path.Combine(_environment.WebRootPath, "uploads", "evaluations", evaluationId.ToString());
            Directory.CreateDirectory(uploadRoot);

            var storedFileName = $"{Guid.NewGuid():N}{extension}";
            var fullPath = Path.Combine(uploadRoot, storedFileName);
            await using (var stream = new FileStream(fullPath, FileMode.CreateNew))
            {
                await file.CopyToAsync(stream);
            }

            var relativePath = $"/uploads/evaluations/{evaluationId}/{storedFileName}";
            var attachmentId = await _evaluationBusiness.AddAttachment(new EmployeeEvaluationAttachment
            {
                EvaluationId = evaluationId,
                StepCode = stepCode ?? "EMPLOYEE",
                OriginalFileName = originalFileName,
                StoredFileName = storedFileName,
                FilePath = relativePath,
                ContentType = file.ContentType,
                FileSize = file.Length
            }, UserData.UserId, UserData.RoleCode);

            if (attachmentId <= 0)
            {
                try
                {
                    global::System.IO.File.Delete(fullPath);
                }
                catch
                {
                }

                return new JsonResult(new { success = false, message = "Không thể lưu thông tin file. Vui lòng kiểm tra quyền." });
            }

            return new JsonResult(new { success = true, id = attachmentId });
        }

        public async Task<IActionResult> OnGetDownloadAttachmentAsync(int id)
        {
            GetInfoUser();
            var attachment = await _evaluationBusiness.GetAttachmentById(id, UserData.UserId, UserData.RoleCode);
            if (attachment == null)
            {
                return NotFound();
            }

            var filePath = attachment.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.Combine(_environment.WebRootPath, filePath));
            var webRoot = Path.GetFullPath(_environment.WebRootPath);
            if (!fullPath.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase) || !global::System.IO.File.Exists(fullPath))
            {
                return NotFound();
            }

            var contentType = string.IsNullOrWhiteSpace(attachment.ContentType)
                ? "application/octet-stream"
                : attachment.ContentType;
            return PhysicalFile(fullPath, contentType, attachment.OriginalFileName);
        }

        public async Task<IActionResult> OnPostDeleteAttachmentAsync(int id, int evaluationId)
        {
            GetInfoUser();
            var attachment = await _evaluationBusiness.GetAttachmentById(id, UserData.UserId, UserData.RoleCode);
            var ok = await _evaluationBusiness.DeleteAttachment(id, evaluationId, UserData.UserId, UserData.RoleCode);
            if (ok && attachment != null)
            {
                try
                {
                    var filePath = attachment.FilePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                    var fullPath = Path.GetFullPath(Path.Combine(_environment.WebRootPath, filePath));
                    var webRoot = Path.GetFullPath(_environment.WebRootPath);
                    if (fullPath.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        global::System.IO.File.Delete(fullPath);
                    }
                }
                catch
                {
                }
            }

            return new JsonResult(new { success = ok, message = ok ? string.Empty : "Không thể xóa file đính kèm." });
        }

        public string GetStatusText(int status)
        {
            return status switch
            {
                0 => "Chờ nhân viên tự đánh giá",
                1 => "Chờ quản lý đánh giá",
                2 => "Chờ HCNS rà soát",
                3 => "Chờ BGĐ quyết định",
                4 => "Đã phê duyệt",
                5 => "Không phê duyệt",
                _ => "Không xác định"
            };
        }

        public string GetStatusBadgeClass(int status)
        {
            return status switch
            {
                0 => "bg-warning text-dark",
                1 => "bg-info text-dark",
                2 => "bg-primary",
                3 => "bg-dark",
                4 => "bg-success",
                5 => "bg-danger",
                _ => "bg-secondary"
            };
        }

        public string GetCurrentOwner(EmployeeEvaluationIndexModel item)
        {
            return item.Status switch
            {
                0 => item.EmployeeName ?? "Nhân viên",
                1 => item.ManagerName ?? "Phòng HCNS (chưa có quản lý)",
                2 => "Phòng HCNS",
                3 => "Ban Giám đốc",
                _ => item.FinalResult ?? "Đã hoàn tất"
            };
        }

        public bool IsHcnsOrAdmin(string? roleCode)
        {
            return roleCode == "1" || roleCode == "9" || string.Equals(roleCode, "HCNS", StringComparison.OrdinalIgnoreCase);
        }
    }
}
