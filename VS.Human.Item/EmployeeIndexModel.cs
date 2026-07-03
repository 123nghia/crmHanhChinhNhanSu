using System.Globalization;

namespace VS.Human.Item
{
    public class EmployeeIndexModel : BaseIndexModel
    {
        public string? UserName { get; set; }
        public string? FullName { get; set; }
        public string? Phone { get; set; }
        public string? Noted { get; set; }
        public string? RoleCode { get; set; }
        public string? Pass { get; set; }
        public DateTime? Dob { get; set; }
        public int Status { get; set; }
        public int IsActive { get; set; }
        public string? AvatarFile { get; set; }
        public DateTime? Onboard { get; set; }
        public DateTime? ResignationDate { get; set; }

        public string? GroupName { get; set; }
        public int? GroupId { get; set; }
        public int? ManagerId { get; set; }

        public string? LineCode { get; set; }
        public string? FingerprintCode { get; set; }
        public string TypeAccount { get; set; }
        public string DepartmentCode { get; set; }
        public string DocumentStatus { get; set; }
        public string? DocumentCheck { get; set; }
        public string? StatusWork { get; set; }
        public string PositionCode { get; set; }
        public string StatusText { get; set; }

        public string? TypeAccountText { get; set; }
        public string? DepartmentText { get; set; }
        public string? PositionText { get; set; }
        public string? DocumentStatusText { get; set; }
        public string? StatusWorkText { get; set; }
        public string? ReligionText { get; set; }
        public string? EthnicityText { get; set; }
        public string? EducationLevelText { get; set; }
        public string? MaritalstatusText { get; set; }

        public string OnboardDateDisplay
        {
            get
            {
                if (Onboard.HasValue)
                {
                    return Onboard.Value.ToString("yyyy-MM-dd",  CultureInfo.InvariantCulture);
                }
                return string.Empty;
            }
        }
    }

    /// <summary>
    /// Model mở rộng cho chế độ chỉnh sửa inline
    /// Kế thừa từ EmployeeIndexModel và thêm các trường chi tiết
    /// </summary>
    public class EmployeeExtendedModel : EmployeeIndexModel
    {
        // Thông tin cá nhân mở rộng
        public string? Gender { get; set; }
        public string? PlaceOfBirth { get; set; }
        public string? Ethnicity { get; set; }
        public string? ManagerName { get; set; }

        // HDLD Info
        public string? HD_SoHD { get; set; }
        public DateTime? HD_NgayBatDau { get; set; }
        public DateTime? HD_NgayKetThuc { get; set; }
        public string? HD_LoaiHD { get; set; }
        
        // Tax Info
        public string? Tax_MST { get; set; }
        public DateTime? Tax_NgayCap { get; set; }
        public DateTime? Tax_NgayHieuLuc { get; set; }
        public string? Tax_NguoiPhuThuoc { get; set; }
        
        // BHXH Info
        public string? BHXH_SoSo { get; set; }
        public string? BHXH_NoiDangKy { get; set; }
        public DateTime? BHXH_ThangBatDau { get; set; }
        public string? Religion { get; set; }
        public string? PersonalEmail { get; set; }
        public string? Email { get; set; }
        public string? EmergencyContact { get; set; }
        public string? RelationName { get; set; }
        public string? RelationCode { get; set; }
        public string? RelationText { get; set; }
        public string? RelationPhone { get; set; }
        public string? RelationAddress { get; set; }

        // Thông tin CCCD
        public string? NationalId { get; set; }
        public DateTime? NationalDate { get; set; }
        public string? NationalPlace { get; set; }

        // Thông tin địa chỉ
        public string? PermanentAddress { get; set; }
        public string? TemporaryAddress { get; set; }

        // Thông tin học vấn, hôn nhân
        public string? EducationLevel { get; set; }
        public string? Maritalstatus { get; set; }

        // Thông tin ngân hàng
        public string? BankName { get; set; }
        public string? BankAccount { get; set; }
        public string? BeneficiaryName { get; set; }

        // Display texts cho các ngày
        public string? DobDisplay { get; set; }
        public string? NationalDateDisplay { get; set; }
        public string? OnboardDisplay { get; set; }

        // Format ngày sinh cho input date
        public string DobInputFormat
        {
            get
            {
                if (Dob.HasValue)
                {
                    return Dob.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
                return string.Empty;
            }
        }

        // Format ngày cấp CCCD cho input date
        public string NationalDateInputFormat
        {
            get
            {
                if (NationalDate.HasValue)
                {
                    return NationalDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                }
                return string.Empty;
            }
        }
    }

    public class GroupIndexModel : BaseIndexModel
    {

        public string? Code { get; set; }
        public string? Name { get; set; }
        public int ManagerId { get; set; }
        public int Status { get; set; }
        public int IsActive { get; set; }
        public string? Noted { get; set; }

        public string ManagerName { get; set; }
    }

    public class CommonIndexModel : BaseIndexModel
    {

        public string? ShortName { get; set; }

        public string? Code { get; set; }
        public string? Name { get; set; }

        public int IsActive { get; set; }

        public string? Extra { get; set; }

        public int TypeData { get; set; }

        public int ApplyFor { get; set; }


    }


    public class RegionalIndexModel : BaseIndexModel
    {
        public string? Code { get; set; }
        public string? Name { get; set; }
    }

    public class ParrentChildIndexModel : BaseIndexModel
    {
        public string? Text { get; set; }
        public int Id { get; set; }

    }
    public class GroupMemberIndexModel : BaseIndexModel
    {

        public string? GroupId { get; set; }
        public string? MemberId { get; set; }
        public int Deleted { get; set; }

        public string? MemberName { get; set; }

    }


    public class JobIndexModel : BaseIndexModel
    {

        public string? Code { get; set; }
        public string? Name { get; set; }
        public int? Field { get; set; }
        public int? CareerId { get; set; }
        public string? Content { get; set; }
        public string? ShortDes { get; set; }
        public int? IsActive { get; set; }
        public string? Noted
        {
            get; set;
        }
        public int? Status { get; set; }

        public string CareerIdText { get; set; }
        public string FieldText { get; set; }

        public int? WarrantyDate { get; set; }

    }
    public class ManagerLeadIndex : BaseIndexModel
    {
        public string UserName { get; set; }

        public string FullName { get; set; }

        public string? RoleLabel { get; set; }

        public int Id { get; set; }
    }


    public class ScheduleInterviewIndexModel : BaseIndexModel
    {

        public int? RelId { get; set; }

        public string? RelCode { get; set; }
        public int? Type { get; set; }

        public DateTime? ScheduleDate { get; set; }

        public string? AddressInfo { get; set; }

        public string? Noted { get; set; }
        public int? Status { get; set; }
        public int? InterviewerId { get; set; }
        public int? InterviewMode { get; set; }
        public int? InterviewResult { get; set; }
        public string? CandidateFullName { get; set; }
        public string? PositionText { get; set; }

        public string ScheduleDateDisplay
        {
            get
            {
                if (ScheduleDate == null || !ScheduleDate.HasValue)
                {
                    return string.Empty;
                }
                return ScheduleDate.Value.ToString("dd/MM/yyyy HH:mm");
            }
        }

    }


    public class DocumentDataIndexModel : BaseIndexModel
    {
        public int? RelId { get; set; }
        public string? RelCode { get; set; }
        public int? Type { get; set; }
        public string? Code { get; set; }
        public string? DisplayText { get; set; }
        public string? ValueFile { get; set; }
        public int? ParentId { get; set; }
        public bool IsFolder { get; set; }
        public int AccessLevel { get; set; }
        public string? AuthorName { get; set; }
        public bool IsSignedInternal { get; set; }
        public DateTime? SignedAt { get; set; }
        public int? SignedBy { get; set; }
        public string? SignedByUserName { get; set; }
        public string? SignedByFullName { get; set; }
        public string? SignedByUserNameSnapshot { get; set; }
        public string? SignedByFullNameSnapshot { get; set; }
        public string? SignedIpAddress { get; set; }
        public string? SignedUserAgent { get; set; }
        public string? SignedFileArchivePath { get; set; }
        public string? SignatureImagePath { get; set; }
        public string? SignatureHash { get; set; }
        public string? FileHash { get; set; }
        public string? SignNote { get; set; }
        public string? SignMethod { get; set; }
        public string? SignatureIntentText { get; set; }
        public bool IsSignatureRequested { get; set; }
        public DateTime? SignatureRequestedAt { get; set; }
        public int? SignatureRequestedBy { get; set; }
        public string? SignatureRequestedByUserName { get; set; }
        public string? SignatureRequestedByFullName { get; set; }
        public DateTime? TermsAcceptedAt { get; set; }
    }

    public class CandidateIndexModel : BaseIndexModel
    {
        public string? Code { get; set; }
        public string? Name { get; set; }
        public DateTime? Dob { get; set; }
        public string? Email { get; set; }
        public string AvatarLink { get; set; }
        public string CVLink { get; set; }
        public string? ShortDes { get; set; }
        public int? IsActive { get; set; }
        public string? Phone { get; set; }
        public string? Source { get; set; }
        public string? Noted
        {
            get; set;
        }

        public int? Status { get; set; }
        public int? StatusHuman { get; set; }
        public int? ManagerId { get; set; }
        public string? ManagerName { get; set; }
        public string? NationalId { get; set; }
        public string? Address { get; set; }

        public string? SourceName { get; set; }
        public int? Position { get; set; }
        public int? DepartmentId { get; set; }

        public string DepartmentName { get; set; }

        public string PostionName { get; set; }

        public string DocumentStatusName { get; set; }

        public string DocumentStatusText
        {

            get
            {
                return "Đang bổ sung";
            }
        }

        public string StatusName
        {
            get; set;
        }
        // Thêm property UserName để fix lỗi
        public string? UserName { get; set; }
        public DateTime? ExpectedOnboardDate { get; set; }
        public string ExpectedOnboardDateDisplay
        {
            get
            {
                if (ExpectedOnboardDate == null)
                {
                    return string.Empty;
                }
                return ExpectedOnboardDate.Value.ToString("dd/MM/yyyy");
            }
        }
    }


    public class CountCVIndexModel : BaseIndexModel
    {
        public int? Total { get; set; }
        public int? Assignee { get; set; }
        public string? UserName { get; set; }
        public DateTime? DateCreate { get; set; }
    }


    public class CandidateOfMemberIndexModel : BaseIndexModel
    {

        public string? Name { get; set; }

        public string? Phone { get; set; }

        public string? Noted
        {
            get; set;
        }
        public int? Status { get; set; }

    }
    public class OnboardMemberIndexModel : BaseIndexModel
    {

        public int OrderId { get; set; }
        public string? Code { get; set; }
        public int? JobId { get; set; }
        public int? Status { get; set; }
        public int? SystemStatus { get; set; }
        public int? CandidateId { get; set; }
        public int? PartnerId { get; set; }
        public int? ProjectId { get; set; }
        public string? OrderCode { get; set; }
        public int? Source { get; set; }
        public string? CVLink { get; set; }
        public string? ShortDes { get; set; }
        public DateTime? OnboardDate { get; set; }
        public int? Assignee { get; set; }
        public DateTime? Warrantydate { get; set; }
        public int? Dpd { get; set; }
        public string? PositionText { get; set; }

        public string? UserNameText { get; set; }

        public string? CandidateName { get; set; }

        public string? JobName
        {
            get; set;
        }

        public string? AssigeeName { get; set; }
        public string? StatusText { get; set; }
        public string? ExtraColor { get; set; }

        public string? PartnerName { get; set; }

        public string? ProjectName { get; set; }

        public string? SystemStatusText { get; set; }

        public int? Result { get; set; }

        public string ResultText
        {
            get
            {
                if (Result == null || Result == 0)
                {
                    return "Trong bảo hành";
                }

                if (Result == 1)
                {
                    return "Pass";
                }
                else
                {
                    return "Failed";
                }
            }
        }

        public string? Noted
        {
            get; set;
        }
    }

    public class MemberOnboardIndexModel : OrderIndexModel
    {
        public int? SystemStatus { get; set; }
        public int? PartnerId { get; set; }
        public string? OrderCode { get; set; }
        public DateTime? OnboardDate { get; set; }
        public DateTime? Warrantydate { get; set; }
        public string? SystemStatusText { get; set; }
        public int OrderId { get; set; }
        public int? Dpd { get; set; }

    }
    public class OrderIndexModel : BaseIndexModel
    {

        public string? CandidateFullName { get; set; }
        public string? Code { get; set; }
        public string? Status { get; set; }
        public int? CandidateId { get; set; }
        public int? JobId { get; set; }
        public string? CVLink { get; set; }
        public string? ShortDes { get; set; }

        public string? ExtraColor { get; set; }

        public string? PositionText { get; set; }

        public string? UserNameText { get; set; }

        public string? AssigeeName { get; set; }
        public string? StatusText { get; set; }
        public string? Source { get; set; }
        public int? ProjectId { get; set; }

        public string? PartnerName { get; set; }
        public string? ProjectName { get; set; }
        public string? Noted
        {
            get; set;
        }
        public DateTime? DateGet { get; set; }


        public int? Assignee { get; set; }

        public int? IsClose { get; set; }
        public int? Result { get; set; }

        public int? Isapply { get; set; }

        public string? SourceName { get; set; }

        public string Regional { get; set; }
        public string SchoolName { get; set; }
        public int RankLevel { get; set; }
        public int Gender { get; set; }
        public string Introduction { get; set; }
        public int Experience { get; set; }
    }


    public class OrderInfoIndexModel : OrderIndexModel
    {

        public int? Isapply { get; set; }

        public int? Ispush { get; set; }
        public string StatusName
        {
            get; set;
        }

        public int? LinhvucId { get; set; }


        public int? PartnerId { get; set; }

        public int? ApplyFor { get; set; }

    }


    public class OrderStatusIndexModel : BaseIndexModel
    {
        public string? Total { get; set; }

        public string? Name { get; set; }
        public int? Id { get; set; }




    }
    public class OrderImpactReportIndexModel : BaseIndexModel
    {
        public string? OrderCode { get; set; }

        public string? ObjectInfo { get; set; }
        public int? OldStatus { get; set; }
        public int? NewStatus { get; set; }

        public string? StatusName { get; set; }
        public string? Noted
        {
            get; set;
        }

        public string Content
        {
            get
            {

                var temp = "";
                if (string.IsNullOrEmpty(TxtTimer))
                {
                    temp += TxtTimer;
                }

                if (string.IsNullOrEmpty(TxtPlace))
                {
                    temp += TxtPlace;
                }

                return temp;
            }
        }

        public string? TxtTimer { get; set; }
        public DateTime? DateFrom { get; set; }

        public string? TxtPlace { get; set; }

        public string? AuthorName { get; set; }

        public string? UpdatedByName { get; set; }




    }
    public class OrderImpactIndexModel : BaseIndexModel
    {
        public string? OrderCode { get; set; }

        public string? ObjectInfo { get; set; }
        public int? OldStatus { get; set; }
        public int? NewStatus { get; set; }

        public string? StatusName { get; set; }
        public string? Noted
        {
            get; set;
        }

        public string? TxtTimer { get; set; }
        public DateTime? DateFrom { get; set; }

        public string? TxtPlace { get; set; }

        public string? CreatedByName { get; set; }

        public string? UpdatedByName { get; set; }




    }


    public class OrderLastestIndexModel : BaseIndexModel
    {

        public string? Code { get; set; }
        public string OrderCode { get; set; }

        public string? Status { get; set; }
        public string? CandidateName { get; set; }
        public int? JobId { get; set; }
        public string? JobName { get; set; }

        public string? UserNameText { get; set; }
        public string? StatusText { get; set; }
        public string? Noted
        {
            get; set;
        }
    }

    public class OrderImpactDashboardIndexModel : BaseIndexModel
    {

        public string? OrderCode { get; set; }

        public string? ObjectInfo { get; set; }
        public int? OldStatus { get; set; }
        public int? NewStatus { get; set; }

        public string? StatusName { get; set; }
        public string? Noted
        {
            get; set;
        }

        public string? TxtTimer { get; set; }
        public DateTime? DateFrom { get; set; }

        public string? TxtPlace { get; set; }

        public string? CreatedByName { get; set; }

        public string? UpdatedByName { get; set; }
    }

    public class ParamDashboard : BaseIndexModel
    {

        public int? CountOrderd { get; set; }

        public int? CountCandidate { get; set; }
        public ParamDashboard()
        {
            CountCandidate = 0;
            CountOrderd = 0;
        }
    }


    public class OrderMarkettingDashboard : BaseIndexModel
    {
        public string? Code { get; set; }
        public string? Status { get; set; }
        public int? CandidateId { get; set; }
        public int? JobId { get; set; }
        public string? CVLink { get; set; }
        public string? ShortDes { get; set; }

        public string? PositionText { get; set; }

        public string? UserNameText { get; set; }

        public string? AssigeeName { get; set; }
        public string? StatusText { get; set; }
        public string? Source { get; set; }
        public int? ProjectId { get; set; }

        public string? PartnerName { get; set; }
        public string? ProjectName { get; set; }
        public string? Noted
        {
            get; set;
        }
        public DateTime? DateGet { get; set; }


        public int? Assignee { get; set; }

        public int? Result { get; set; }
    }


    public class StatusDashboardReport : BaseIndexModel
    {

        public double? Total { get; set; }

        public string? Name { get; set; }


        public int? Id { get; set; }

    }

    public class OrderStatusDashboard : BaseIndexModel
    {
        public int? Total { get; set; }
        public int? StatusiD { get; set; }
        public string? StatusName { get; set; }


        public OrderStatusDashboard()
        {
            Total = 0;

        }
    }

    public class GlobaleDataIndex : BaseIndexModel
    {
        public int Total { get; set; }

    }



}
