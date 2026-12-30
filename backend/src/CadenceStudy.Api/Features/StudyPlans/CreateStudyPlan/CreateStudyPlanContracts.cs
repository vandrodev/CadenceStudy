using System.Text.Json.Serialization;
using CadenceStudy.Api.Features.StudyPlans.GetStudyPlan;
using CadenceStudy.Api.Infrastructure.Limits;

namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateStudyPlanRequest(
    string Subject,
    string Goal,
    int DailyMinutes,
    string? Title = null);

public enum CreateStudyPlanStatus
{
    Created,
    ValidationFailed,
    PlanLimitExceeded,
    AiPaused,
    LimitExceeded,
    InvalidAiOutput,
    AiFailed
}

public sealed record CreateStudyPlanResult(
    CreateStudyPlanStatus Status,
    StudyPlanDetailResponse? Response = null,
    Dictionary<string, string[]>? ValidationErrors = null,
    AiReservationResult? Reservation = null,
    string? Error = null)
{
    public bool IsValid => Status == CreateStudyPlanStatus.Created;

    public static CreateStudyPlanResult Created(StudyPlanDetailResponse response) =>
        new(CreateStudyPlanStatus.Created, Response: response);

    public static CreateStudyPlanResult ValidationFailed(Dictionary<string, string[]> errors) =>
        new(CreateStudyPlanStatus.ValidationFailed, ValidationErrors: errors);

    public static CreateStudyPlanResult PlanLimitExceeded(string message) =>
        new(
            CreateStudyPlanStatus.PlanLimitExceeded,
            ValidationErrors: new Dictionary<string, string[]> { ["StudyPlans"] = [message] });

    public static CreateStudyPlanResult AiPaused(AiReservationResult reservation) =>
        new(CreateStudyPlanStatus.AiPaused, Reservation: reservation);

    public static CreateStudyPlanResult LimitExceeded(AiReservationResult reservation) =>
        new(CreateStudyPlanStatus.LimitExceeded, Reservation: reservation);

    public static CreateStudyPlanResult InvalidAiOutput(string error) =>
        new(CreateStudyPlanStatus.InvalidAiOutput, Error: error);

    public static CreateStudyPlanResult AiFailed(string error) =>
        new(CreateStudyPlanStatus.AiFailed, Error: error);
}
