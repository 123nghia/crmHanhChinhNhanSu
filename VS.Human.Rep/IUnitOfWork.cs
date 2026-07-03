namespace VS.Human.Rep
{
    public interface IUnitOfWork
    {
        public IOnboardMemberRep OnboardMemberRep { get; set; }
        public IEmployeeRep EmployeeRep { get; set; }

        public IGroupRep GroupRep { get; set; }

        public IPartnerRep PartnerRep { get; set; }

        public IlocationRep LocationRep { get; set; }

        public IMasterDataRep MasterDataRep { get; set; }

        public IJobItemRep JobItemRep { get; set; }

        public ICandidateRep CandidateRep { get; set; }
        public IOrderRep OrderRep { get; set; }
        public IDashboardRep DashboardRep { get; set; }
        public IGlobalDataRep GlobalDataRep { get; set; }
        public IParrentChildRep ParrentChildRep { get; set; }
        public IReportTalkTimeRepository ReportTalkTimeRepository { get; set; }
        public IReportRepository ReportRepository { get; set; }

        public IReportTalkTimeGroupByDay ReportTalkTimeGroupByDay { get; }

        public IScheduleInterviewRep ScheduleInterviewRep { get; set; }
        public IDocumentDataRep DocumentDataRep { get; set; }

        public IBHXHItemRep BHXHItemRep { get; set; }
        public ITaxtItemRep TaxtItemRep { get; set; }

        public IRelationItemRep RelationItemRep { get; set; }
        public IHDLDItemRep HDLDItemRep { get; set; }
        public IPermissionRep PermissionRep { get; set; }
        public ILeaveRep LeaveRep { get; set; }
        public IInternalNewsRep InternalNewsRep { get; set; }
        public IFormTemplateRep FormTemplateRep { get; set; }
        public IMailGroupRep MailGroupRep { get; set; }
        public INotificationRep NotificationRep { get; set; }
        public IAttendanceRep AttendanceRep { get; set; }
        public IEmailConfigRep EmailConfigRep { get; set; }
        public IEmailSentLogRep EmailSentLogRep { get; set; }
        public IWorkflowTimelineRep WorkflowTimelineRep { get; set; }
        public ICallLogRep CallLogRep { get; set; }
        public ISipRep SipRep { get; set; }
        public IMeetingRoomRep MeetingRoomRep { get; set; }
        public ILateEarlyRep LateEarlyRep { get; set; }
        public ISupportRequestRep SupportRequestRep { get; set; }
        public ILogHistoryRep LogHistoryRep { get; set; }
        public IAuditLogRep AuditLogRep { get; set; }
        public IUserThemeSettingRep UserThemeSettingRep { get; set; }
        public ISystemBrandingRep SystemBrandingRep { get; set; }
        public IContractRep ContractRep { get; set; }
        public IReportAnalyticsRep ReportAnalyticsRep { get; set; }
        public IEmployeeEvaluationRep EmployeeEvaluationRep { get; set; }

    }
}
