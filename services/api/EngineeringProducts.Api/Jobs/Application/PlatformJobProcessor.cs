using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Jobs.Domain;
using EngineeringProducts.Api.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Jobs.Application;

public sealed class PlatformJobProcessor(PlatformDbContext db)
{
    public async Task ProcessAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await db.Jobs.SingleOrDefaultAsync(x => x.Id == jobId, cancellationToken);
        if (job is null || job.Status != "pending") return;

        job.Status = "running";
        job.StartedAtUtc = DateTimeOffset.UtcNow;
        job.Attempts++;
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var workflow = await db.Workflows.SingleOrDefaultAsync(x =>
                x.Id == job.WorkflowDefinitionId && x.TenantId == job.TenantId, cancellationToken);
            if (workflow is null)
                throw new InvalidOperationException("Workflow definition is unavailable for this tenant.");

            var validation = EngineeringProducts.Api.Workflows.Application.WorkflowDefinitionValidator.Validate(workflow.DefinitionJson);
            if (!validation.IsValid)
                throw new InvalidOperationException(string.Join(" ", validation.Errors));

            using var document = JsonDocument.Parse(workflow.DefinitionJson);
            var notifications = new List<PlatformNotification>();
            foreach (var step in document.RootElement.GetProperty("steps").EnumerateArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                notifications.Add(new PlatformNotification
                {
                    Id = Guid.NewGuid(),
                    TenantId = job.TenantId,
                    RecipientSubjectId = workflow.CreatedBySubjectId,
                    Title = step.GetProperty("title").GetString()!,
                    Message = step.GetProperty("message").GetString()!,
                    IsRead = false,
                    CreatedAtUtc = DateTimeOffset.UtcNow
                });
            }

            db.Notifications.AddRange(notifications);
            job.ResultJson = JsonSerializer.Serialize(new { notificationsCreated = notifications.Count });
            job.Status = "completed";
            job.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            job.Status = "pending";
            job.Error = "Execution interrupted; job will be eligible for recovery.";
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            job.Status = "failed";
            job.Error = "Workflow execution failed. Inspect the workflow definition and server logs.";
            job.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}