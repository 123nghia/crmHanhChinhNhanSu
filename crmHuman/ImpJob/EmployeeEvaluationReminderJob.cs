using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;
using VS.Human.Business;

namespace crmHuman.ImpJob
{
    public class EmployeeEvaluationReminderJob : IJob
    {
        public static IServiceProvider? ServiceProvider { get; set; }

        public async Task Execute(IJobExecutionContext context)
        {
            var provider = ServiceProvider;
            if (provider == null)
            {
                return;
            }

            using var scope = provider.CreateScope();
            var evaluationBusiness = scope.ServiceProvider.GetService<IEmployeeEvaluationBusiness>();
            var logger = scope.ServiceProvider.GetService<ILogger<EmployeeEvaluationReminderJob>>();
            if (evaluationBusiness == null)
            {
                return;
            }

            var daysBefore = context.MergedJobDataMap.GetInt("DaysBefore");
            if (daysBefore <= 0)
            {
                daysBefore = 5;
            }

            try
            {
                var createdCount = await evaluationBusiness.EnsureDueEvaluationsAsync(DateTime.Today, daysBefore);
                logger?.LogInformation("Employee evaluation reminder job created {Count} evaluation(s).", createdCount);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Employee evaluation reminder job failed.");
            }
        }
    }
}
