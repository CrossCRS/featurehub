using FeatureHub.Application.Common.Attributes;
using FeatureHub.Application.Common.Exceptions;
using FeatureHub.Application.Common.Interfaces;
using FeatureHub.Application.Common.Interfaces.Authorization;
using FeatureHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Paramore.Brighter;

namespace FeatureHub.Application.Projects.Commands.DeleteProject;

public class DeleteProjectCommand : Command
{
    public string UserId { get; }
    public int ProjectId { get; }

    public DeleteProjectCommand(string userId, int projectId) : base(Guid.NewGuid())
    {
        UserId = userId;
        ProjectId = projectId;
    }
}

public class DeleteProjectCommandHandler : RequestHandlerAsync<DeleteProjectCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IProjectAuthorization _projectAuthorization;

    public DeleteProjectCommandHandler(IApplicationDbContext context, IProjectAuthorization projectAuthorization)
    {
        _context = context;
        _projectAuthorization = projectAuthorization;
    }

    [ValidateRequest(step: 1)]
    public override async Task<DeleteProjectCommand> HandleAsync(DeleteProjectCommand command, CancellationToken cancellationToken = default)
    {
        var project = await _context.Projects.SingleOrDefaultAsync(p => p.Id == command.ProjectId, cancellationToken);

        if (project == null)
        {
            throw new NotFoundException(nameof(Project), command.ProjectId);
        }

        if (!await _projectAuthorization.UserCanModifyProjectAsync(command.ProjectId, command.UserId, cancellationToken))
        {
            throw new ForbiddenAccessException("You do not have permission to delete this project.");
        }

        project.IsDeleted = true;

        var environments = await _context.Environments
            .Where(e => e.ProjectId == command.ProjectId)
            .ToListAsync(cancellationToken);

        foreach (var environment in environments)
        {
            environment.IsDeleted = true;
        }

        var environmentIds = environments.Select(e => e.Id).ToList();
        var featureFlags = await _context.FeatureFlags
            .Where(f => environmentIds.Contains(f.EnvironmentId))
            .ToListAsync(cancellationToken);

        foreach (var flag in featureFlags)
        {
            flag.IsDeleted = true;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return await base.HandleAsync(command, cancellationToken);
    }
}