namespace Vairas.SchoolManagement.Business;

public static class DependencyInjection
{
    public static IServiceCollection AddBusiness(this IServiceCollection services)
    {
        services.AddScoped<ISchoolService, SchoolService>();
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<ITrainingGroupService, TrainingGroupService>();
        services.AddScoped<ISchoolDirectoryService, SchoolDirectoryService>();
        services.AddScoped<IEnrollmentService, EnrollmentService>();
        services.AddScoped<IPlanningInputsService, PlanningInputsService>();
        services.AddScoped<IInvitationService, InvitationService>();
        services.AddScoped<IInvitationAcceptanceService, InvitationAcceptanceService>();
        services.AddScoped<ISchoolProvisioningService, SchoolProvisioningService>();
        services.AddScoped<IMembershipReviewService, MembershipReviewService>();
        services.AddScoped<IUserDeactivationService, UserDeactivationService>();
        services.AddScoped<IVehicleAuthorityService, VehicleAuthorityService>();
        services.AddScoped<ISchedulingEligibilityService, SchedulingEligibilityService>();
        services.AddScoped<ISchedulingAuthorityService, SchedulingAuthorityService>();
        services.AddScoped<ISchedulingReferenceService, SchedulingReferenceService>();
        services.AddScoped<ISchoolChangeService, SchoolChangeService>();
        services.AddScoped<ISchoolChangeCoordinator, SchoolChangeCoordinator>();
        services.AddScoped<ISchoolChangeValidator, SchoolChangeValidator>();
        services.AddScoped<ISchoolChangeApplier, SchoolChangeApplier>();
        services.AddScoped<ISchedulingTransitionBuilder, SchedulingTransitionBuilder>();
        services.AddScoped<ILearningEventWriter, LearningEventWriter>();
        services.AddScoped<ISchoolAdmission, SchoolAdmission>();
        services.AddScoped<IOperationJournal, OperationJournal>();
        services.AddScoped<IIdentityHoldGuard, IdentityHoldGuard>();
        services.AddScoped<ISchoolLearningService, SchoolLearningService>();
        services.AddScoped<ISchoolDocumentService, SchoolDocumentService>();
        services.AddScoped<IAssistantAccessService, AssistantAccessService>();
        services.AddScoped<INotificationRecipientsService, NotificationRecipientsService>();
        return services;
    }
}
