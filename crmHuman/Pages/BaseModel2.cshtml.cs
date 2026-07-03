using crmHuman.Model;
using crmHuman.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;
using VS.Human.Business;
using VS.Human.Rep.Model;

namespace crmHuman.Pages
{


    [Authorize]
    public class BaseModel2 : PageModel
    {
        public PermisionUser Permision { get; set; }



        public GlobalVar GlobalData { get; set; }

        public UserActive UserDataGlobal { get; set; }

        public string TitlePage { get; set; }

        public string KeyPage { get; set; }

        public string NameController { get; set; }

        public string TitleList { get; set; }

        public int? RecordSource { get; set; }

        public UserThemeSetting? ThemeSetting { get; set; }
        public SystemBranding? Branding { get; set; }
        public string ThemeStyle { get; set; }
        public string LogoPath { get; set; }

        private bool _hasLoadedUserInfo;
        private bool _hasLoadedHeaderNotifications;
        private List<AppNotification>? _headerNotifications;
        private int _headerUnreadNotificationCount;


        public List<SelectDisplay> arrayRol =

            new List<SelectDisplay>()
        {
            new Model.SelectDisplay()
            {
                Code ="1", Name ="Admin"
            },
            new Model.SelectDisplay()
            {
            Code ="2", Name ="TC"
            },
            new Model.SelectDisplay()
            {
            Code ="9", Name ="HCNS"
            },
            new Model.SelectDisplay()
            {
            Code ="3", Name ="TL"
            },
             new Model.SelectDisplay()
            {
            Code ="8", Name ="BGĐ"
            }
        };

        public List<string> TableColumnText { get; set; }

        public string GetNameRoleCode(string value)
        {
            string temp = "";
            foreach (var item in arrayRol)
            {
                if (item.Code == value)
                {
                    temp = item.Name;
                    break;
                }
            }
            return temp;
        }

        public List<SelectDisplay> arrayStatus = new List<crmHuman.Model.SelectDisplay>()
        {
            new Model.SelectDisplay()
            {
                Code ="0", Name ="Không hoạt động"
            },
            new Model.SelectDisplay()
            {
            Code ="1", Name ="Hoạt động"
            }

        };

        public List<SelectDisplay> arrayDeleted = new List<crmHuman.Model.SelectDisplay>()
        {
            new Model.SelectDisplay()
            {
                Code ="0", Name ="Online"
            },
            new Model.SelectDisplay()
            {
            Code ="1", Name ="Deactivate"
            }

        };

        public string GetStatusDelete(bool code)
        {

            string temp = "";
            temp = "Online";
            foreach (var item in arrayDeleted)
            {
                var tempCondion = true;

                if (item.Code == "0")
                {
                    tempCondion = false;
                }
                if (tempCondion == code)
                {
                    temp = item.Name;
                    break;
                }
            }
            return temp;
        }

        public string GetNameStatus(int code)
        {
            if (code < 1)
            {
                return "Không hoạt động";
            }
            return "Hoạt động";


        }

        public string PhoneToXXX(string phone)
        {
            if (string.IsNullOrEmpty(phone))
            {
                return "";
            }
            var text = phone.Remove(0, 7);
            var textPhone = "xxxxxxx" + text;
            return textPhone;
        }
        public UserDataView UserData
        {
            get; set;
        }

        public BaseModel2()
        {
            UserData = new UserDataView()
            {
                UserId = -1
            };
            Permision = new PermisionUser();

            GlobalData = GlobalVar.GlobalData;
            UserDataGlobal = UserActive.DataActiveOnline;
            ThemeStyle = string.Empty;
            LogoPath = "/assets/img/logo.png";
        }


        private List<VS.Human.Rep.Model.PermissionConfigViewModel> _userPermissions;
        public List<VS.Human.Rep.Model.PermissionConfigViewModel> UserPermissions 
        { 
            get 
            {
                if (_userPermissions == null || !_userPermissions.Any())
                {
                    LoadAllPermissions();
                }
                return _userPermissions ?? new List<VS.Human.Rep.Model.PermissionConfigViewModel>();
            }
            set => _userPermissions = value;
        }

        public bool HasViewPermission(string pageCode)
        {
            if (UserData?.RoleCode == "1") return true; 
            return UserPermissions.Any(p => p.PageCode == pageCode && p.IsView);
        }

        public bool HasApprovePermission(string pageCode)
        {
            if (UserData?.RoleCode == "1") return true;
            return UserPermissions.Any(p => p.PageCode == pageCode && p.IsApprove);
        }

        public List<AppNotification> HeaderNotifications
        {
            get
            {
                EnsureHeaderNotificationsLoaded();
                return _headerNotifications ?? new List<AppNotification>();
            }
        }

        public int HeaderUnreadNotificationCount
        {
            get
            {
                EnsureHeaderNotificationsLoaded();
                return _headerUnreadNotificationCount;
            }
        }

        private void LoadAllPermissions()
        {
            var identity = HttpContext?.User?.Identity as ClaimsIdentity;
            if (identity != null)
            {
                var roleCode = identity.Claims.FirstOrDefault(o => o.Type == "RoleCode")?.Value;
                Console.WriteLine($"[DEBUG Sidebar] HttpContext RoleCode: '{roleCode}'");
                if (!string.IsNullOrEmpty(roleCode))
                {
                    var permissionBusiness = HttpContext.RequestServices.GetService(typeof(VS.Human.Business.IPermissionBusiness)) as VS.Human.Business.IPermissionBusiness;
                    if (permissionBusiness != null)
                    {
                        _userPermissions = permissionBusiness.GetPermissionsByRoleSync(roleCode);
                        Console.WriteLine($"[DEBUG Sidebar] Loaded {_userPermissions?.Count ?? 0} permissions for role {roleCode}");
                        foreach (var p in _userPermissions ?? new List<VS.Human.Rep.Model.PermissionConfigViewModel>())
                        {
                            if (p.IsView) Console.WriteLine($"[DEBUG Sidebar] Page: {p.PageCode}, IsView: {p.IsView}");
                        }
                    }
                    else
                    {
                        Console.WriteLine("[DEBUG Sidebar] IPermissionBusiness is NULL");
                    }
                }
            }
            else
            {
                Console.WriteLine("[DEBUG Sidebar] Identity is NULL");
            }
        }

        public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
        {
            base.OnPageHandlerExecuting(context);
            if (_hasLoadedUserInfo)
            {
                return;
            }

            if (HttpContext?.User?.Identity?.IsAuthenticated ?? false)
            {
                GetInfoUser();
            }
        }

        public void GetInfoUser()
        {
            if (_hasLoadedUserInfo)
            {
                return;
            }

            var identity = HttpContext.User.Identity as ClaimsIdentity;

            if (identity != null)
            {
                var userClaims = identity.Claims;
                var idUser = identity.Claims.FirstOrDefault(o => o.Type == "userId")?.Value;
                var userName = userClaims.FirstOrDefault(o => o.Type == "UserName")?.Value;
                var roleCode = userClaims.FirstOrDefault(o => o.Type == "RoleCode")?.Value;
                var fullName = userClaims.FirstOrDefault(o => o.Type == "FullName")?.Value;
                var lineCode = userClaims.FirstOrDefault(o => o.Type == "LineCode")?.Value;
                if (UserData == null)
                {
                    UserData = new UserDataView();
                }
                UserData.UserName = userName;
                UserData.FullName = fullName;
                if (!string.IsNullOrEmpty(idUser)) UserData.UserId = int.Parse(idUser);
                UserData.RoleCode = roleCode;
                UserData.LineCode = lineCode;

                if (!string.IsNullOrEmpty(idUser))
                    UserDataGlobal.AddOrUpdate(idUser, userName, fullName);

                // Initialize permissions
                if (_userPermissions == null) LoadAllPermissions();

                if (!string.IsNullOrEmpty(KeyPage) && _userPermissions != null)
                {
                    var pagePerm = _userPermissions.FirstOrDefault(p => p.PageCode == KeyPage);
                    if (pagePerm != null)
                    {
                        Permision.View = pagePerm.IsView;
                        Permision.Add = pagePerm.IsAdd;
                        Permision.Edit = pagePerm.IsEdit;
                        Permision.Delete = pagePerm.IsDelete;
                        Permision.Approve = pagePerm.IsApprove; 
                    }
                }
            }

            _hasLoadedUserInfo = true;

            LoadThemeAndBranding();
        }

        public bool CanViewNotification(AppNotification? notification)
        {
            if (notification == null)
            {
                return false;
            }

            var link = notification.Link?.Trim();
            if (string.IsNullOrWhiteSpace(link))
            {
                return true;
            }

            if (link.StartsWith("/Leave/LeaveApproval", StringComparison.OrdinalIgnoreCase))
            {
                return IsLeaveApprovalRole(UserData?.RoleCode)
                    && (HasViewPermission("LeaveApproval") || HasApprovePermission("LeaveApproval"));
            }

            if (link.StartsWith("/Leave/LeaveRequest", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("LeaveRequest");
            }

            if (link.StartsWith("/EmployeeInfo", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("Employee") || HasViewPermission("LeaveBalance");
            }

            if (link.StartsWith("/CandidateDetail", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("Candidate");
            }

            if (link.StartsWith("/ScheduleInterview", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("ScheduleInterview");
            }

            if (link.StartsWith("/Contract", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("Contract");
            }

            if (link.StartsWith("/EmployeeEvaluation", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("EmployeeEvaluation");
            }

            if (link.StartsWith("/InternalNews", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("InternalNews");
            }

            if (link.StartsWith("/SupportRequest/Processing", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("SupportRequestProcessing");
            }

            if (link.StartsWith("/SupportRequest/Request", StringComparison.OrdinalIgnoreCase))
            {
                return HasViewPermission("SupportRequest");
            }

            return true;
        }

        private void EnsureHeaderNotificationsLoaded()
        {
            if (_hasLoadedHeaderNotifications)
            {
                return;
            }

            _hasLoadedHeaderNotifications = true;
            _headerNotifications = new List<AppNotification>();
            _headerUnreadNotificationCount = 0;

            if (!(HttpContext?.User?.Identity?.IsAuthenticated ?? false))
            {
                return;
            }

            if (!_hasLoadedUserInfo)
            {
                GetInfoUser();
            }

            if (UserData == null || UserData.UserId <= 0)
            {
                return;
            }

            try
            {
                var notificationBusiness = HttpContext.RequestServices.GetService(typeof(INotificationBusiness)) as INotificationBusiness;
                if (notificationBusiness == null)
                {
                    return;
                }

                var notifications = notificationBusiness.GetByReceiverId(UserData.UserId, 8).GetAwaiter().GetResult();
                _headerNotifications = notifications
                    .Where(CanViewNotification)
                    .Take(6)
                    .ToList();
                _headerUnreadNotificationCount = notificationBusiness.GetUnreadCount(UserData.UserId).GetAwaiter().GetResult();
            }
            catch
            {
            }
        }

        private void LoadThemeAndBranding()
        {
            try
            {
                var brandingBusiness = HttpContext.RequestServices.GetService(typeof(IBrandingBusiness)) as IBrandingBusiness;
                if (brandingBusiness != null)
                {
                    Branding = brandingBusiness.GetActiveAsync().GetAwaiter().GetResult();
                    if (!string.IsNullOrWhiteSpace(Branding?.LogoPath))
                    {
                        LogoPath = Branding.LogoPath;
                    }
                }
            }
            catch
            {
            }

            try
            {
                var themeBusiness = HttpContext.RequestServices.GetService(typeof(IThemeSettingBusiness)) as IThemeSettingBusiness;
                if (themeBusiness != null && UserData != null && UserData.UserId > 0)
                {
                    ThemeSetting = themeBusiness.GetByUserIdAsync(UserData.UserId).GetAwaiter().GetResult();
                    ThemeStyle = ThemeStyleBuilder.Build(ThemeSetting);
                }
            }
            catch
            {
            }

            try
            {
                var empBusiness = HttpContext.RequestServices.GetService(typeof(IEmpBusiness)) as IEmpBusiness;
                if (empBusiness != null && UserData != null && UserData.UserId > 0)
                {
                    var employee = empBusiness.GetById(UserData.UserId).GetAwaiter().GetResult();
                    if (employee != null && employee.Id > 0)
                    {
                        UserData.AvatarFile = employee.AvatarFile ?? string.Empty;
                    }
                }
            }
            catch
            {
            }
        }

        private static bool IsLeaveApprovalRole(string? roleCode)
        {
            return roleCode == "1" || roleCode == "3" || roleCode == "8" || roleCode == "9";
        }




    }
}

