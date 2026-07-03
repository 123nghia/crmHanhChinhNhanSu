let currentEvaluationId = 0;
let currentEvaluationData = null;
let isSavingEvaluation = false;
let criteriaCache = [];
let manualEvaluationEmployees = [];
let manualEvaluationEmployeesLoaded = false;

function getEvaluationToken() {
    return $('input[name="__RequestVerificationToken"]').val();
}

function escapeEvaluationHtml(value) {
    return String(value ?? '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#039;');
}

function formatEvaluationDate(value) {
    if (!value) {
        return '--';
    }

    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? '--' : date.toLocaleDateString('vi-VN');
}

function formatEvaluationDateTime(value) {
    if (!value) {
        return '--';
    }

    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? '--' : date.toLocaleString('vi-VN');
}

function formatFileSize(bytes) {
    const value = Number(bytes || 0);
    if (!value) {
        return '--';
    }

    if (value < 1024 * 1024) {
        return `${Math.round(value / 1024)} KB`;
    }

    return `${(value / 1024 / 1024).toFixed(1)} MB`;
}

function normalizeEvaluationStep(step) {
    switch (String(step || '').trim().toUpperCase()) {
        case 'MANAGER':
            return 'MANAGER';
        case 'HR':
        case 'HCNS':
            return 'HR';
        default:
            return 'EMPLOYEE';
    }
}

function stepText(step) {
    switch (normalizeEvaluationStep(step)) {
        case 'MANAGER':
            return 'Quản lý';
        case 'HR':
            return 'HCNS';
        default:
            return 'Nhân viên';
    }
}

function questionTypeText(type) {
    switch (String(type || '').trim().toUpperCase()) {
        case 'SCORE':
            return 'Chấm điểm';
        case 'YESNO':
            return 'Có/Không';
        default:
            return 'Nhập nội dung';
    }
}

function yesNoText(value) {
    const normalized = String(value || '').trim().toLowerCase();
    if (normalized === 'yes' || normalized === 'true' || normalized === 'co' || normalized === 'có') {
        return 'Có';
    }

    if (normalized === 'no' || normalized === 'false' || normalized === 'khong' || normalized === 'không') {
        return 'Không';
    }

    return value || '--';
}

function recommendationText(value) {
    switch (String(value || '').toLowerCase()) {
        case 'continue':
        case 'approve':
        case 'pass':
            return 'Tiếp tục làm việc';
        case 'extend':
            return 'Gia hạn thử việc';
        case 'stop':
        case 'reject':
        case 'fail':
            return 'Không tiếp tục';
        default:
            return value || '--';
    }
}

function showEvaluationAlert(message, tone) {
    const alert = $('#evaluationAlert');
    alert.removeClass('d-none alert-success alert-danger alert-warning alert-info');
    alert.addClass(`alert-${tone || 'info'}`);
    alert.text(message);
}

function hideEvaluationAlert() {
    $('#evaluationAlert').addClass('d-none').text('');
}

function showCriteriaAlert(message, tone) {
    const alert = $('#criteriaAlert');
    alert.removeClass('d-none alert-success alert-danger alert-warning alert-info');
    alert.addClass(`alert-${tone || 'info'}`);
    alert.text(message);
}

function hideCriteriaAlert() {
    $('#criteriaAlert').addClass('d-none').text('');
}

function showCreateEvaluationAlert(message, tone) {
    const alert = $('#createEvaluationAlert');
    alert.removeClass('d-none alert-success alert-danger alert-warning alert-info');
    alert.addClass(`alert-${tone || 'info'}`);
    alert.text(message);
}

function hideCreateEvaluationAlert() {
    $('#createEvaluationAlert').addClass('d-none').text('');
}

function readonlyItem(label, value) {
    const text = value === null || value === undefined || value === '' ? '--' : value;
    return `<div class="evaluation-readonly-item"><strong>${escapeEvaluationHtml(label)}</strong><span>${escapeEvaluationHtml(text)}</span></div>`;
}

function setEvaluationSaving(isSaving) {
    isSavingEvaluation = isSaving;
    $('.evaluation-action-form button').prop('disabled', isSaving);
}

async function openEvaluation(id) {
    currentEvaluationId = id;
    hideEvaluationAlert();

    try {
        const response = await fetch(`?handler=Detail&id=${id}`);
        const data = await response.json();
        if (!data.success) {
            alert(data.message || 'Không thể mở phiếu đánh giá.');
            return;
        }

        renderEvaluationDetail(data);
        $('#evaluationModal').modal('show');
    } catch (error) {
        console.error(error);
        alert('Lỗi hệ thống khi mở phiếu đánh giá.');
    }
}

function renderEvaluationDetail(data) {
    currentEvaluationData = data;

    const item = data.evaluation || {};
    const access = data.access || {};
    const statusText = data.statusText || '';
    const badgeClass = data.statusBadgeClass || 'bg-secondary';
    const responses = data.responses || [];
    const criteria = data.criteria || [];

    $('#evaluationCode').text(`EVALUATION-${item.id}`);
    $('#evaluationTitle').text(`${item.employeeName || item.userName || ''} - đánh giá thử việc`);
    $('#evaluationHeader').html(`
        <div class="evaluation-kpi">
            <div class="evaluation-kpi-label">Trạng thái</div>
            <div class="evaluation-kpi-value"><span class="badge ${escapeEvaluationHtml(badgeClass)}">${escapeEvaluationHtml(statusText)}</span></div>
        </div>
        <div class="evaluation-kpi">
            <div class="evaluation-kpi-label">Hạn thử việc</div>
            <div class="evaluation-kpi-value">${formatEvaluationDate(item.probationEndDate)}</div>
        </div>
        <div class="evaluation-kpi">
            <div class="evaluation-kpi-label">Chủ xử lý</div>
            <div class="evaluation-kpi-value">${escapeEvaluationHtml(access.currentOwner || '--')}</div>
        </div>
        <div class="evaluation-kpi">
            <div class="evaluation-kpi-label">Kết quả</div>
            <div class="evaluation-kpi-value">${escapeEvaluationHtml(item.finalResult || '--')}</div>
        </div>
    `);

    $('#employeeSurveyReadonly').html([
        readonlyItem('Điểm tự đánh giá', item.employeeSelfScore ? `${item.employeeSelfScore}/10` : ''),
        readonlyItem('Kết quả công việc', item.employeeSelfReview),
        readonlyItem('Khó khăn hoặc hỗ trợ cần thiết', item.employeeDifficulties),
        readonlyItem('Đề xuất của nhân viên', item.employeeProposal),
        renderReadonlyCriteria('EMPLOYEE', criteria, responses),
        readonlyItem('Thời gian gửi', formatEvaluationDateTime(item.employeeSubmittedAt))
    ].join(''));

    $('#managerReviewReadonly').html([
        readonlyItem('Điểm quản lý đánh giá', item.managerScore ? `${item.managerScore}/10` : ''),
        readonlyItem('Kết quả làm việc', item.managerWorkResult),
        readonlyItem('Điểm mạnh', item.managerStrengths),
        readonlyItem('Điểm cần cải thiện', item.managerImprovements),
        readonlyItem('Đề xuất của quản lý', recommendationText(item.managerRecommendation)),
        renderReadonlyCriteria('MANAGER', criteria, responses),
        readonlyItem('Thời gian gửi', formatEvaluationDateTime(item.managerSubmittedAt))
    ].join(''));

    $('#hrReviewReadonly').html([
        readonlyItem('Người rà soát', item.hrReviewerName),
        readonlyItem('Nhận xét HCNS', item.hrComment),
        readonlyItem('Đề xuất HCNS', recommendationText(item.hrRecommendation)),
        renderReadonlyCriteria('HR', criteria, responses),
        readonlyItem('Thời gian gửi', formatEvaluationDateTime(item.hrSubmittedAt))
    ].join(''));

    $('#bgdDecisionReadonly').html([
        readonlyItem('Người quyết định', item.bgdApproverName),
        readonlyItem('Quyết định', recommendationText(item.bgdDecision)),
        readonlyItem('Kết quả thông báo', item.finalResult),
        readonlyItem('Ghi chú', item.bgdComment),
        readonlyItem('Thời gian quyết định', formatEvaluationDateTime(item.bgdApprovedAt))
    ].join(''));

    renderEvaluationHistory(data.history || []);
    renderAttachments(data.attachments || []);
    fillEvaluationForms(item);
    renderCriteriaFields('EMPLOYEE', '#employeeCriteriaFields', criteria, responses);
    renderCriteriaFields('MANAGER', '#managerCriteriaFields', criteria, responses);
    renderCriteriaFields('HR', '#hrCriteriaFields', criteria, responses);

    $('#employeeSurveyForm').toggleClass('d-none', !access.canSubmitEmployeeSurvey);
    $('#managerReviewForm').toggleClass('d-none', !access.canSubmitManagerReview);
    $('#hrReviewForm').toggleClass('d-none', !access.canSubmitHrReview);
    $('#bgdDecisionForm').toggleClass('d-none', !access.canSubmitBgdDecision);
}

function fillEvaluationForms(item) {
    $('#employeeSelfScore').val(item.employeeSelfScore || '');
    $('#employeeSelfReview').val(item.employeeSelfReview || '');
    $('#employeeDifficulties').val(item.employeeDifficulties || '');
    $('#employeeProposal').val(item.employeeProposal || '');

    $('#managerScore').val(item.managerScore || '');
    $('#managerWorkResult').val(item.managerWorkResult || '');
    $('#managerStrengths').val(item.managerStrengths || '');
    $('#managerImprovements').val(item.managerImprovements || '');
    $('#managerRecommendation').val(item.managerRecommendation || 'Continue');

    $('#hrComment').val(item.hrComment || '');
    $('#hrRecommendation').val(item.hrRecommendation || item.managerRecommendation || 'Continue');

    $('#bgdDecision').val(item.bgdDecision || resolveBgdDecisionFromRecommendation(item.hrRecommendation || item.managerRecommendation));
    $('#finalResult').val(item.finalResult || '');
    $('#bgdComment').val(item.bgdComment || '');
}

function resolveBgdDecisionFromRecommendation(value) {
    switch (String(value || '').toLowerCase()) {
        case 'stop':
        case 'reject':
        case 'fail':
            return 'Reject';
        case 'extend':
            return 'Extend';
        default:
            return 'Approve';
    }
}

function getCriteriaForStep(criteria, step) {
    const normalizedStep = normalizeEvaluationStep(step);
    return (criteria || [])
        .filter(item => normalizeEvaluationStep(item.targetStep) === normalizedStep)
        .sort((a, b) => (Number(a.sortOrder || 0) - Number(b.sortOrder || 0)) || (Number(a.id || 0) - Number(b.id || 0)));
}

function buildResponseMap(responses, step) {
    const normalizedStep = normalizeEvaluationStep(step);
    const map = {};

    (responses || []).forEach(response => {
        if (normalizeEvaluationStep(response.answerStep || response.targetStep) === normalizedStep && response.criterionId) {
            map[response.criterionId] = response;
        }
    });

    return map;
}

function renderReadonlyCriteria(step, criteria, responses) {
    const stepCriteria = getCriteriaForStep(criteria, step);
    if (!stepCriteria.length) {
        return '';
    }

    const responseMap = buildResponseMap(responses, step);
    const html = stepCriteria.map(criterion => {
        const response = responseMap[criterion.id] || {};
        const value = criterionValueText(criterion, response);
        return readonlyItem(criterion.title, value);
    }).join('');

    return `<div class="evaluation-readonly-dynamic">${html}</div>`;
}

function criterionValueText(criterion, response) {
    const questionType = String(criterion.questionType || '').toUpperCase();
    if (questionType === 'SCORE') {
        return response.scoreValue ? `${response.scoreValue}/10` : '--';
    }

    if (questionType === 'YESNO') {
        return yesNoText(response.answerText);
    }

    return response.answerText || '--';
}

function renderCriteriaFields(step, containerSelector, criteria, responses) {
    const stepCriteria = getCriteriaForStep(criteria, step);
    const responseMap = buildResponseMap(responses, step);

    if (!stepCriteria.length) {
        $(containerSelector).empty();
        return;
    }

    const html = stepCriteria.map(criterion => {
        const questionType = String(criterion.questionType || 'TEXT').toUpperCase();
        const response = responseMap[criterion.id] || {};
        const title = escapeEvaluationHtml(criterion.title || '');
        const description = criterion.description
            ? `<div class="evaluation-field-description">${escapeEvaluationHtml(criterion.description)}</div>`
            : '';
        const required = criterion.isRequired ? '<span class="text-danger">*</span>' : '';
        const answer = renderCriterionInput(criterion, response);

        return `
            <div class="mb-3 evaluation-criterion-field"
                 data-criterion-id="${Number(criterion.id || 0)}"
                 data-question-type="${escapeEvaluationHtml(questionType)}"
                 data-required="${criterion.isRequired ? 'true' : 'false'}"
                 data-title="${title}">
                <label class="form-label">${title} ${required}</label>
                ${description}
                ${answer}
            </div>
        `;
    }).join('');

    $(containerSelector).html(html);
}

function renderCriterionInput(criterion, response) {
    const questionType = String(criterion.questionType || 'TEXT').toUpperCase();
    const criterionId = Number(criterion.id || 0);

    if (questionType === 'SCORE') {
        return `<input type="number" min="1" max="10" class="form-control evaluation-criterion-answer" data-field="scoreValue" id="criterionScore${criterionId}" value="${response.scoreValue || ''}" />`;
    }

    if (questionType === 'YESNO') {
        const value = String(response.answerText || '');
        return `
            <select class="form-select evaluation-criterion-answer" data-field="answerText" id="criterionYesNo${criterionId}">
                <option value="">-- Chọn --</option>
                <option value="Yes" ${value.toLowerCase() === 'yes' || value.toLowerCase() === 'có' ? 'selected' : ''}>Có</option>
                <option value="No" ${value.toLowerCase() === 'no' || value.toLowerCase() === 'không' ? 'selected' : ''}>Không</option>
            </select>
        `;
    }

    return `<textarea class="form-control evaluation-criterion-answer" data-field="answerText" id="criterionText${criterionId}" rows="3">${escapeEvaluationHtml(response.answerText || '')}</textarea>`;
}

function collectCriteriaResponses(step, containerSelector) {
    const responses = [];
    const missing = [];

    $(containerSelector).find('.evaluation-criterion-field').each(function () {
        const field = $(this);
        const criterionId = parseNullableInt(field.attr('data-criterion-id'));
        const questionType = String(field.attr('data-question-type') || 'TEXT').toUpperCase();
        const isRequired = field.attr('data-required') === 'true';
        const title = field.attr('data-title') || 'Tiêu chí bắt buộc';
        const answerInput = field.find('.evaluation-criterion-answer');
        let answerText = null;
        let scoreValue = null;
        let hasAnswer = false;

        if (questionType === 'SCORE') {
            scoreValue = parseNullableInt(answerInput.val());
            hasAnswer = scoreValue !== null;
        } else {
            answerText = answerInput.val();
            hasAnswer = !!(answerText && answerText.trim());
        }

        if (isRequired && !hasAnswer) {
            missing.push(title);
        }

        if (criterionId > 0) {
            responses.push({
                criterionId,
                answerText,
                scoreValue
            });
        }
    });

    return {
        isValid: missing.length === 0,
        missing,
        responses
    };
}

function renderEvaluationHistory(history) {
    if (!history.length) {
        $('#evaluationHistory').html('<div class="text-muted">Chưa có lịch sử xử lý.</div>');
        return;
    }

    const html = history.map(item => `
        <div class="evaluation-history-item">
            <div class="fw-bold">${escapeEvaluationHtml(actionText(item.action))}</div>
            <div class="small text-muted">${formatEvaluationDateTime(item.actionTime)} ${item.actionByName ? '- ' + escapeEvaluationHtml(item.actionByName) : ''}</div>
            <div class="small">${escapeEvaluationHtml(item.comment || '')}</div>
        </div>
    `).join('');

    $('#evaluationHistory').html(html);
}

function actionText(action) {
    switch (action) {
        case 'CREATE':
            return 'Tạo phiếu đánh giá';
        case 'EMPLOYEE_SURVEY':
            return 'Nhân viên tự đánh giá';
        case 'MANAGER_REVIEW':
            return 'Quản lý đánh giá';
        case 'HR_REVIEW':
            return 'HCNS rà soát';
        case 'BGD_DECISION':
            return 'BGĐ quyết định';
        default:
            return action || '';
    }
}

function renderAttachments(attachments) {
    if (!attachments.length) {
        $('#attachmentList').html('<div class="text-muted">Chưa có file phiếu đánh giá.</div>');
        return;
    }

    const html = attachments.map(item => `
        <div class="evaluation-attachment-item">
            <div class="evaluation-attachment-info">
                <div class="fw-semibold">${escapeEvaluationHtml(item.originalFileName)}</div>
                <div class="small text-muted">
                    ${escapeEvaluationHtml(stepText(item.stepCode))}
                    · ${escapeEvaluationHtml(formatFileSize(item.fileSize))}
                    · ${escapeEvaluationHtml(item.uploadedByName || '')}
                    · ${formatEvaluationDateTime(item.createAt)}
                </div>
            </div>
            <div class="d-flex gap-2">
                <a class="btn btn-sm btn-outline-primary" href="?handler=DownloadAttachment&id=${Number(item.id || 0)}" target="_blank" rel="noopener">
                    <i class="bi bi-download"></i>
                </a>
                <button type="button" class="btn btn-sm btn-outline-danger" onclick="deleteEvaluationAttachment(${Number(item.id || 0)})">
                    <i class="bi bi-trash"></i>
                </button>
            </div>
        </div>
    `).join('');

    $('#attachmentList').html(html);
}

async function uploadEvaluationAttachment() {
    const fileInput = $('#evaluationAttachmentFile')[0];
    const file = fileInput?.files?.[0];
    if (!currentEvaluationId || !file) {
        showEvaluationAlert('Vui lòng chọn file cần tải lên.', 'warning');
        return;
    }

    const formData = new FormData();
    formData.append('file', file);

    try {
        const response = await fetch(`?handler=UploadAttachment&evaluationId=${currentEvaluationId}&stepCode=${encodeURIComponent($('#attachmentStep').val() || 'EMPLOYEE')}`, {
            method: 'POST',
            headers: {
                'RequestVerificationToken': getEvaluationToken()
            },
            body: formData
        });
        const result = await response.json();
        if (!result.success) {
            showEvaluationAlert(result.message || 'Không thể tải file lên.', 'danger');
            return;
        }

        $('#evaluationAttachmentFile').val('');
        await openEvaluation(currentEvaluationId);
        showEvaluationAlert('Đã tải file lên.', 'success');
    } catch (error) {
        console.error(error);
        showEvaluationAlert('Lỗi hệ thống khi tải file lên.', 'danger');
    }
}

async function deleteEvaluationAttachment(id) {
    if (!id || !currentEvaluationId || !confirm('Xóa file đính kèm này?')) {
        return;
    }

    try {
        const response = await fetch(`?handler=DeleteAttachment&id=${id}&evaluationId=${currentEvaluationId}`, {
            method: 'POST',
            headers: {
                'RequestVerificationToken': getEvaluationToken()
            }
        });
        const result = await response.json();
        if (!result.success) {
            showEvaluationAlert(result.message || 'Không thể xóa file đính kèm.', 'danger');
            return;
        }

        await openEvaluation(currentEvaluationId);
        showEvaluationAlert('Đã xóa file đính kèm.', 'success');
    } catch (error) {
        console.error(error);
        showEvaluationAlert('Lỗi hệ thống khi xóa file đính kèm.', 'danger');
    }
}

async function postEvaluation(handler, payload) {
    if (isSavingEvaluation) {
        return null;
    }

    setEvaluationSaving(true);
    hideEvaluationAlert();

    try {
        const response = await fetch(`?handler=${handler}`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': getEvaluationToken()
            },
            body: JSON.stringify(payload)
        });

        const result = await response.json();
        if (!result.success) {
            showEvaluationAlert(result.message || 'Không thể lưu dữ liệu.', 'danger');
            return result;
        }

        await openEvaluation(currentEvaluationId);
        showEvaluationAlert('Lưu thành công.', 'success');
        return result;
    } catch (error) {
        console.error(error);
        showEvaluationAlert('Lỗi hệ thống khi lưu dữ liệu.', 'danger');
        return null;
    } finally {
        setEvaluationSaving(false);
    }
}

function submitEmployeeSurvey() {
    const selfReview = $('#employeeSelfReview').val();
    if (!selfReview || !selfReview.trim()) {
        showEvaluationAlert('Vui lòng nhập kết quả công việc trong thời gian thử việc.', 'warning');
        return;
    }

    const criteriaResult = collectCriteriaResponses('EMPLOYEE', '#employeeCriteriaFields');
    if (!criteriaResult.isValid) {
        showEvaluationAlert(`Vui lòng trả lời tiêu chí bắt buộc: ${criteriaResult.missing.join(', ')}`, 'warning');
        return;
    }

    postEvaluation('EmployeeSurvey', {
        id: currentEvaluationId,
        employeeSelfScore: parseNullableInt($('#employeeSelfScore').val()),
        employeeSelfReview: selfReview,
        employeeDifficulties: $('#employeeDifficulties').val(),
        employeeProposal: $('#employeeProposal').val(),
        criteriaResponses: criteriaResult.responses
    });
}

function submitManagerReview() {
    const workResult = $('#managerWorkResult').val();
    if (!workResult || !workResult.trim()) {
        showEvaluationAlert('Vui lòng nhập kết quả làm việc của nhân viên.', 'warning');
        return;
    }

    const criteriaResult = collectCriteriaResponses('MANAGER', '#managerCriteriaFields');
    if (!criteriaResult.isValid) {
        showEvaluationAlert(`Vui lòng trả lời tiêu chí bắt buộc: ${criteriaResult.missing.join(', ')}`, 'warning');
        return;
    }

    postEvaluation('ManagerReview', {
        id: currentEvaluationId,
        managerScore: parseNullableInt($('#managerScore').val()),
        managerWorkResult: workResult,
        managerStrengths: $('#managerStrengths').val(),
        managerImprovements: $('#managerImprovements').val(),
        managerRecommendation: $('#managerRecommendation').val(),
        criteriaResponses: criteriaResult.responses
    });
}

function submitHrReview() {
    const comment = $('#hrComment').val();
    if (!comment || !comment.trim()) {
        showEvaluationAlert('Vui lòng nhập nhận xét của HCNS.', 'warning');
        return;
    }

    const criteriaResult = collectCriteriaResponses('HR', '#hrCriteriaFields');
    if (!criteriaResult.isValid) {
        showEvaluationAlert(`Vui lòng trả lời tiêu chí bắt buộc: ${criteriaResult.missing.join(', ')}`, 'warning');
        return;
    }

    postEvaluation('HrReview', {
        id: currentEvaluationId,
        hrComment: comment,
        hrRecommendation: $('#hrRecommendation').val(),
        criteriaResponses: criteriaResult.responses
    });
}

function submitBgdDecision() {
    postEvaluation('BgdDecision', {
        id: currentEvaluationId,
        bgdDecision: $('#bgdDecision').val(),
        finalResult: $('#finalResult').val(),
        bgdComment: $('#bgdComment').val()
    });
}

async function ensureDueEvaluations() {
    if (!confirm('Quét và tạo phiếu đánh giá cho nhân viên sắp hết hạn thử việc?')) {
        return;
    }

    try {
        const response = await fetch('?handler=EnsureDue', {
            method: 'POST',
            headers: {
                'RequestVerificationToken': getEvaluationToken()
            }
        });
        const result = await response.json();
        if (result.success) {
            alert(`Đã tạo ${result.count || 0} phiếu đánh giá mới.`);
            location.reload();
        } else {
            alert(result.message || 'Không thể quét phiếu đến hạn.');
        }
    } catch (error) {
        console.error(error);
        alert('Lỗi hệ thống khi quét phiếu đến hạn.');
    }
}

async function openCreateEvaluationModal() {
    resetManualEvaluationForm();
    hideCreateEvaluationAlert();
    $('#createEvaluationModal').modal('show');
    await loadManualEvaluationEmployeeOptions();
}

function resetManualEvaluationForm() {
    $('#manualEvaluationEmployeeSearch').val('');
    $('#manualEvaluationEmployeeId').val('');
    $('#manualEvaluationStartDate').val('');
    $('#manualEvaluationEndDate').val('');
    $('#manualEvaluationManagerSearch').val('');
    $('#manualEvaluationManagerId').val('');
    $('#manualEvaluationNote').val('');
    $('#manualEvaluationSendNotification').prop('checked', true);
    $('#manualEvaluationEmployeeInfo').text('Chọn nhân viên để hệ thống tự gợi ý ngày thử việc.');
}

async function loadManualEvaluationEmployeeOptions(forceReload) {
    if (manualEvaluationEmployeesLoaded && !forceReload) {
        renderManualEvaluationEmployeeOptions();
        return;
    }

    $('#manualEvaluationEmployeeSearch').attr('placeholder', 'Đang tải danh sách nhân viên...');
    $('#manualEvaluationManagerSearch').attr('placeholder', 'Đang tải danh sách quản lý...');
    $('#manualEvaluationEmployeeList').empty();
    $('#manualEvaluationManagerList').empty();

    try {
        const response = await fetch('?handler=EmployeeOptions');
        const data = await response.json();
        if (!data.success) {
            manualEvaluationEmployees = [];
            manualEvaluationEmployeesLoaded = false;
            $('#manualEvaluationEmployeeSearch').attr('placeholder', 'Không tải được danh sách nhân viên');
            $('#manualEvaluationManagerSearch').attr('placeholder', 'Không tải được danh sách quản lý');
            showCreateEvaluationAlert(data.message || 'Không thể tải danh sách nhân viên.', 'danger');
            return;
        }

        manualEvaluationEmployees = data.employees || [];
        manualEvaluationEmployeesLoaded = true;
        renderManualEvaluationEmployeeOptions();
        if (!manualEvaluationEmployees.length) {
            showCreateEvaluationAlert('Chưa tìm thấy nhân viên trong hệ thống.', 'warning');
        }
    } catch (error) {
        console.error(error);
        manualEvaluationEmployees = [];
        manualEvaluationEmployeesLoaded = false;
        $('#manualEvaluationEmployeeSearch').attr('placeholder', 'Không tải được danh sách nhân viên');
        $('#manualEvaluationManagerSearch').attr('placeholder', 'Không tải được danh sách quản lý');
        showCreateEvaluationAlert('Lỗi hệ thống khi tải danh sách nhân viên.', 'danger');
    }
}

function renderManualEvaluationEmployeeOptions() {
    const options = manualEvaluationEmployees
        .map(item => `<option value="${escapeEvaluationHtml(employeeOptionText(item))}"></option>`)
        .join('');

    $('#manualEvaluationEmployeeList').html(options);
    $('#manualEvaluationManagerList').html(options);
    $('#manualEvaluationEmployeeSearch').attr('placeholder', manualEvaluationEmployees.length ? 'Gõ tên, username hoặc email để tìm...' : 'Chưa có nhân viên đang hoạt động');
    $('#manualEvaluationManagerSearch').attr('placeholder', manualEvaluationEmployees.length ? 'Gõ tên hoặc username quản lý...' : 'Chưa có nhân viên đang hoạt động');
}

function employeeOptionText(item) {
    const name = item.fullName || item.userName || `#${item.id}`;
    const userName = item.userName ? ` (${item.userName})` : '';
    const email = item.email ? ` - ${item.email}` : '';
    return `${name}${userName}${email}`;
}

function findManualEvaluationEmployeeByText(value) {
    const text = String(value || '').trim().toLowerCase();
    if (!text) {
        return null;
    }

    return manualEvaluationEmployees.find(item => employeeOptionText(item).toLowerCase() === text) || null;
}

function syncManualEvaluationEmployeeDefaults() {
    const employee = findManualEvaluationEmployeeByText($('#manualEvaluationEmployeeSearch').val());
    $('#manualEvaluationEmployeeId').val(employee?.id || '');

    if (!employee) {
        $('#manualEvaluationStartDate').val('');
        $('#manualEvaluationEndDate').val('');
        $('#manualEvaluationManagerSearch').val('');
        $('#manualEvaluationManagerId').val('');
        $('#manualEvaluationEmployeeInfo').text('Chọn nhân viên để hệ thống tự gợi ý ngày thử việc.');
        return;
    }

    const onboard = toInputDateFromValue(employee.onboard);
    const endDate = onboard ? addMonthsInputDate(onboard, 2) : '';
    const managerId = employee.managerId ? String(employee.managerId) : '';
    const manager = managerId
        ? manualEvaluationEmployees.find(item => Number(item.id) === Number(managerId))
        : null;
    const department = employee.departmentName || '--';
    const position = employee.positionName || '--';
    const managerName = employee.managerName || 'Chưa thiết lập';

    $('#manualEvaluationStartDate').val(onboard || todayInputDate());
    $('#manualEvaluationEndDate').val(endDate || addMonthsInputDate($('#manualEvaluationStartDate').val(), 2));
    $('#manualEvaluationManagerId').val(managerId);
    $('#manualEvaluationManagerSearch').val(manager ? employeeOptionText(manager) : '');
    $('#manualEvaluationEmployeeInfo').text(`Phòng ban: ${department} · Chức vụ: ${position} · Quản lý: ${managerName}`);
}

function syncManualEvaluationManagerValue() {
    const manager = findManualEvaluationEmployeeByText($('#manualEvaluationManagerSearch').val());
    $('#manualEvaluationManagerId').val(manager?.id || '');
}

async function createManualEvaluation() {
    hideCreateEvaluationAlert();
    syncManualEvaluationManagerValue();

    const employeeId = parseNullableInt($('#manualEvaluationEmployeeId').val());
    const startDate = $('#manualEvaluationStartDate').val();
    const endDate = $('#manualEvaluationEndDate').val();

    if (!employeeId) {
        showCreateEvaluationAlert('Vui lòng chọn nhân viên cần đánh giá.', 'warning');
        return;
    }

    if (!startDate || !endDate) {
        showCreateEvaluationAlert('Vui lòng nhập đủ ngày bắt đầu và ngày hết hạn thử việc.', 'warning');
        return;
    }

    if (endDate < startDate) {
        showCreateEvaluationAlert('Ngày hết hạn thử việc phải lớn hơn hoặc bằng ngày bắt đầu.', 'warning');
        return;
    }

    const payload = {
        employeeId,
        managerId: parseNullableInt($('#manualEvaluationManagerId').val()),
        probationStartDate: startDate,
        probationEndDate: endDate,
        sendNotification: $('#manualEvaluationSendNotification').is(':checked'),
        note: $('#manualEvaluationNote').val()
    };

    try {
        const response = await fetch('?handler=CreateManual', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': getEvaluationToken()
            },
            body: JSON.stringify(payload)
        });
        const result = await response.json();
        if (!result.success) {
            showCreateEvaluationAlert(result.message || 'Không thể tạo phiếu đánh giá.', 'danger');
            return;
        }

        const targetUrl = new URL(window.location.href);
        targetUrl.searchParams.set('id', result.id);
        window.location.href = targetUrl.toString();
    } catch (error) {
        console.error(error);
        showCreateEvaluationAlert('Lỗi hệ thống khi tạo phiếu đánh giá.', 'danger');
    }
}

function todayInputDate() {
    const today = new Date();
    return toInputDate(today);
}

function toInputDateFromValue(value) {
    if (!value) {
        return '';
    }

    if (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}/.test(value)) {
        return value.substring(0, 10);
    }

    return toInputDate(new Date(value));
}

function addMonthsInputDate(value, months) {
    const date = value ? new Date(`${value}T00:00:00`) : new Date();
    date.setMonth(date.getMonth() + months);
    return toInputDate(date);
}

function toInputDate(date) {
    if (!(date instanceof Date) || Number.isNaN(date.getTime())) {
        return '';
    }

    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
}

async function openCriteriaManager() {
    hideCriteriaAlert();
    resetCriterionForm();
    await loadCriteriaList();
    $('#criteriaModal').modal('show');
}

async function loadCriteriaList() {
    try {
        const response = await fetch('?handler=Criteria');
        const data = await response.json();
        if (!data.success) {
            showCriteriaAlert(data.message || 'Không thể tải danh sách tiêu chí.', 'danger');
            return;
        }

        criteriaCache = data.criteria || [];
        renderCriteriaList(criteriaCache);
    } catch (error) {
        console.error(error);
        showCriteriaAlert('Lỗi hệ thống khi tải danh sách tiêu chí.', 'danger');
    }
}

function renderCriteriaList(criteria) {
    if (!criteria.length) {
        $('#criteriaList').html('<div class="text-muted">Chưa có tiêu chí đánh giá.</div>');
        return;
    }

    const html = criteria.map(item => {
        const isActive = item.isActive === true || item.isActive === 1 || item.isActive === '1';
        const activeBadge = isActive
            ? '<span class="badge bg-success">Đang dùng</span>'
            : '<span class="badge bg-secondary">Tạm ẩn</span>';
        const requiredBadge = item.isRequired
            ? '<span class="badge bg-warning text-dark">Bắt buộc</span>'
            : '';

        return `
            <div class="criteria-list-item">
                <div>
                    <div class="fw-semibold">${escapeEvaluationHtml(item.title)}</div>
                    <div class="small text-muted">
                        ${escapeEvaluationHtml(stepText(item.targetStep))}
                        · ${escapeEvaluationHtml(questionTypeText(item.questionType))}
                        · Thứ tự ${Number(item.sortOrder || 0)}
                    </div>
                    <div class="criteria-badges">${activeBadge} ${requiredBadge}</div>
                    ${item.description ? `<div class="small mt-1">${escapeEvaluationHtml(item.description)}</div>` : ''}
                </div>
                <div class="criteria-actions">
                    <button type="button" class="btn btn-sm btn-outline-primary" onclick="editCriterion(${Number(item.id || 0)})">
                        <i class="bi bi-pencil"></i>
                    </button>
                    <button type="button" class="btn btn-sm btn-outline-danger" onclick="deleteCriterion(${Number(item.id || 0)})">
                        <i class="bi bi-trash"></i>
                    </button>
                </div>
            </div>
        `;
    }).join('');

    $('#criteriaList').html(html);
}

function editCriterion(id) {
    const item = criteriaCache.find(x => Number(x.id) === Number(id));
    if (!item) {
        return;
    }

    $('#criterionId').val(item.id || 0);
    $('#criterionTitle').val(item.title || '');
    $('#criterionDescription').val(item.description || '');
    $('#criterionTargetStep').val(normalizeEvaluationStep(item.targetStep));
    $('#criterionQuestionType').val(String(item.questionType || 'TEXT').toUpperCase());
    $('#criterionSortOrder').val(item.sortOrder || 0);
    $('#criterionIsRequired').prop('checked', !!item.isRequired);
    $('#criterionIsActive').val((item.isActive === true || item.isActive === 1 || item.isActive === '1') ? '1' : '0');
    hideCriteriaAlert();
}

function resetCriterionForm() {
    $('#criterionId').val(0);
    $('#criterionTitle').val('');
    $('#criterionDescription').val('');
    $('#criterionTargetStep').val('EMPLOYEE');
    $('#criterionQuestionType').val('TEXT');
    $('#criterionSortOrder').val(0);
    $('#criterionIsRequired').prop('checked', false);
    $('#criterionIsActive').val('1');
}

async function saveCriterion() {
    const title = $('#criterionTitle').val();
    if (!title || !title.trim()) {
        showCriteriaAlert('Vui lòng nhập tên tiêu chí.', 'warning');
        return;
    }

    const payload = {
        id: parseNullableInt($('#criterionId').val()) || 0,
        title,
        description: $('#criterionDescription').val(),
        targetStep: $('#criterionTargetStep').val(),
        questionType: $('#criterionQuestionType').val(),
        sortOrder: parseNullableInt($('#criterionSortOrder').val()) || 0,
        isRequired: $('#criterionIsRequired').is(':checked'),
        isActive: parseNullableInt($('#criterionIsActive').val()) || 0
    };

    try {
        const response = await fetch('?handler=SaveCriterion', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': getEvaluationToken()
            },
            body: JSON.stringify(payload)
        });
        const result = await response.json();
        if (!result.success) {
            showCriteriaAlert(result.message || 'Không thể lưu tiêu chí.', 'danger');
            return;
        }

        resetCriterionForm();
        await loadCriteriaList();
        showCriteriaAlert('Đã lưu tiêu chí.', 'success');
    } catch (error) {
        console.error(error);
        showCriteriaAlert('Lỗi hệ thống khi lưu tiêu chí.', 'danger');
    }
}

async function deleteCriterion(id) {
    if (!id || !confirm('Xóa tiêu chí này? Các câu trả lời cũ vẫn được giữ trong lịch sử dữ liệu.')) {
        return;
    }

    try {
        const response = await fetch(`?handler=DeleteCriterion&id=${id}`, {
            method: 'POST',
            headers: {
                'RequestVerificationToken': getEvaluationToken()
            }
        });
        const result = await response.json();
        if (!result.success) {
            showCriteriaAlert(result.message || 'Không thể xóa tiêu chí.', 'danger');
            return;
        }

        resetCriterionForm();
        await loadCriteriaList();
        showCriteriaAlert('Đã xóa tiêu chí.', 'success');
    } catch (error) {
        console.error(error);
        showCriteriaAlert('Lỗi hệ thống khi xóa tiêu chí.', 'danger');
    }
}

function parseNullableInt(value) {
    if (value === null || value === undefined || value === '') {
        return null;
    }

    const parsed = parseInt(value, 10);
    return Number.isNaN(parsed) ? null : parsed;
}

$(document).ready(function () {
    $('#manualEvaluationEmployeeSearch').on('change input blur', syncManualEvaluationEmployeeDefaults);
    $('#manualEvaluationManagerSearch').on('change input blur', syncManualEvaluationManagerValue);

    const deepLinkId = parseInt($('.employee-evaluation-page').attr('data-deep-link-id') || '0', 10);
    if (deepLinkId > 0) {
        openEvaluation(deepLinkId);
    }
});
