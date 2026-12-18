using MealMind.Modules.Training.Domain.TrainingPlan;
using MealMind.Shared.Abstractions.Kernel.ValueObjects.Ids;

namespace MealMind.Modules.Training.Tests.Unit;

internal static class TrainingPlanFactory
{
    public static TrainingPlan CreatePlan(UserId? userId = null)
        => TrainingPlan.Create("Push day", DayOfWeek.Monday, userId ?? UserId.New());

    /// <summary>Plan with one template session (created, not started).</summary>
    public static TrainingPlan CreatePlanWithSession(out TrainingSession session, UserId? userId = null)
    {
        var plan = CreatePlan(userId);
        session = TrainingSession.Create("Upper body", "Template session");
        plan.AddSession(session);
        return plan;
    }

    /// <summary>Plan with a template session and a started (in-progress) clone of it.</summary>
    public static TrainingPlan CreatePlanWithStartedSession(out TrainingSession template, out TrainingSession started,
        UserId? userId = null)
    {
        var plan = CreatePlanWithSession(out template, userId);
        started = plan.StartNewSession(template);
        plan.AddSession(started);
        return plan;
    }
}
