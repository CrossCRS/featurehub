using FeatureHub.Application.Common.Exceptions;
using FeatureHub.Application.Common.Interfaces;
using FeatureHub.Application.Common.Interfaces.Authorization;
using FeatureHub.Application.Projects.Commands.DeleteProject;
using FeatureHub.Domain.Entities;
using MockQueryable.Moq;
using Moq;

namespace FeatureHub.Application.Tests.Projects.Commands;

public class DeleteProjectCommandTests
{
    private readonly Mock<IApplicationDbContext> _mockContext = new();
    private readonly Mock<IProjectAuthorization> _mockProjectAuthorization = new();

    public DeleteProjectCommandTests()
    {
        _mockContext.Setup(c => c.Environments).Returns(new List<Domain.Entities.Environment>().BuildMockDbSet().Object);
        _mockContext.Setup(c => c.FeatureFlags).Returns(new List<FeatureFlag>().BuildMockDbSet().Object);
    }

    [Fact]
    public async Task DeleteProject_ShouldSetIsDeleted_WhenProjectExistsAndUserHasAccess()
    {
        var projects = new List<Project>
        {
            new() { Id = 1, OwnerId = "owner1", Name = "Project 1", IsActive = true, IsDeleted = false },
        };
        var mockDbSet = projects.BuildMockDbSet();
        _mockContext.Setup(c => c.Projects).Returns(mockDbSet.Object);
        _mockProjectAuthorization.Setup(a => a.UserCanModifyProjectAsync(1, "owner1", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var handler = new DeleteProjectCommandHandler(_mockContext.Object, _mockProjectAuthorization.Object);
        var command = new DeleteProjectCommand("owner1", 1);

        await handler.HandleAsync(command);

        Assert.True(projects[0].IsDeleted);
        _mockContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteProject_ShouldCascadeSoftDeleteToEnvironmentsAndFeatureFlags_OnlyForThatProject()
    {
        var projects = new List<Project>
        {
            new() { Id = 1, OwnerId = "owner1", Name = "Project 1", IsActive = true, IsDeleted = false },
            new() { Id = 2, OwnerId = "owner1", Name = "Project 2", IsActive = true, IsDeleted = false }
        };
        var environments = new List<Domain.Entities.Environment>
        {
            new() { Id = 1, ProjectId = 1, Name = "Production", Token = "token-1" },
            new() { Id = 2, ProjectId = 1, Name = "Staging", Token = "token-2" },
            new() { Id = 3, ProjectId = 2, Name = "Other", Token = "token-3" }
        };
        var featureFlags = new List<FeatureFlag>
        {
            new() { Id = 1, EnvironmentId = 1, Name = "Flag1", Value = true },
            new() { Id = 2, EnvironmentId = 2, Name = "Flag2", Value = true },
            new() { Id = 3, EnvironmentId = 3, Name = "OtherFlag", Value = true }
        };

        _mockContext.Setup(c => c.Projects).Returns(projects.BuildMockDbSet().Object);
        _mockContext.Setup(c => c.Environments).Returns(environments.BuildMockDbSet().Object);
        _mockContext.Setup(c => c.FeatureFlags).Returns(featureFlags.BuildMockDbSet().Object);
        _mockProjectAuthorization.Setup(a => a.UserCanModifyProjectAsync(1, "owner1", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var handler = new DeleteProjectCommandHandler(_mockContext.Object, _mockProjectAuthorization.Object);

        await handler.HandleAsync(new DeleteProjectCommand("owner1", 1));

        Assert.True(projects[0].IsDeleted);
        Assert.All(environments.Where(e => e.ProjectId == 1), e => Assert.True(e.IsDeleted));
        Assert.All(featureFlags.Where(f => f.EnvironmentId != 3), f => Assert.True(f.IsDeleted));
        Assert.False(projects[1].IsDeleted);
        Assert.False(environments.Single(e => e.ProjectId == 2).IsDeleted);
        Assert.False(featureFlags.Single(f => f.EnvironmentId == 3).IsDeleted);
        _mockContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteProject_ShouldThrowNotFoundException_WhenProjectDoesNotExist()
    {
        var projects = new List<Project>();
        var mockDbSet = projects.BuildMockDbSet();
        _mockContext.Setup(c => c.Projects).Returns(mockDbSet.Object);

        var handler = new DeleteProjectCommandHandler(_mockContext.Object, _mockProjectAuthorization.Object);
        var command = new DeleteProjectCommand("owner1", 999);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task DeleteProject_ShouldThrowForbiddenAccessException_WhenUserHasNoAccess()
    {
        var projects = new List<Project>
        {
            new() { Id = 1, OwnerId = "owner1", Name = "Project 1", IsActive = true, IsDeleted = false },
        };
        var mockDbSet = projects.BuildMockDbSet();
        _mockContext.Setup(c => c.Projects).Returns(mockDbSet.Object);
        _mockProjectAuthorization.Setup(a => a.UserCanModifyProjectAsync(1, "other-user", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var handler = new DeleteProjectCommandHandler(_mockContext.Object, _mockProjectAuthorization.Object);
        var command = new DeleteProjectCommand("other-user", 1);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.HandleAsync(command));
    }
}
