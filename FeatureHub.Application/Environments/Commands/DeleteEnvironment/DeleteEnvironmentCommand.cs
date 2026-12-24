using FeatureHub.Application.Common.Attributes;
using FeatureHub.Application.Common.Exceptions;
using FeatureHub.Application.Common.Interfaces;
using FeatureHub.Application.Common.Interfaces.Authorization;
using Microsoft.EntityFrameworkCore;
using Paramore.Brighter;

namespace FeatureHub.Application.Environments.Commands.DeleteEnvironment;

public class DeleteEnvironmentCommand : Command
{
    public string UserId { get; }
    public int ProjectId { get; }
    public int EnvironmentId { get; }

    public DeleteEnvironmentCommand(string userId, int projectId, int environmentId) : base(Guid.NewGuid())
    {
        UserId = userId;
        ProjectId = projectId;
        EnvironmentId = environmentId;
    }
}

public class DeleteEnvironmentCommandHandler : RequestHandlerAsync<DeleteEnvironmentCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IProjectAuthorization _projectAuthorization;

    public DeleteEnvironmentCommandHandler(IApplicationDbContext context, IProjectAuthorization projectAuthorization)
    {
        _context = context;
        _projectAuthorization = projectAuthorization;
    }

    [ValidateRequest(step: 1)]
    public override async Task<DeleteEnvironmentCommand> HandleAsync(DeleteEnvironmentCommand command, CancellationToken cancellationToken = default)
    {
        var environment = await _context.Environments
            .SingleOrDefaultAsync(e => e.Id == command.EnvironmentId, cancellationToken);

        if (environment == null)
        {
            throw new NotFoundException(nameof(Domain.Entities.Environment), command.EnvironmentId);
        }

        if (!await _projectAuthorization.UserCanModifyProjectAsync(environment.ProjectId, command.UserId, cancellationToken))
        {
            throw new ForbiddenAccessException("You do not have permission to delete this environment.");
        }

        environment.IsDeleted = true;

        var featureFlags = await _context.FeatureFlags
            .Where(f => f.EnvironmentId == command.EnvironmentId)
            .ToListAsync(cancellationToken);

        foreach (var flag in featureFlags)
        {
            flag.IsDeleted = true;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return await base.HandleAsync(command, cancellationToken);
    }
}
