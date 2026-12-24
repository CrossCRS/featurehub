using FeatureHub.Application.Common.Exceptions;
using FeatureHub.Application.Common.Interfaces;
using FeatureHub.Application.Common.Interfaces.Authorization;
using FeatureHub.Application.Environments.Commands.DeleteEnvironment;
using FeatureHub.Domain.Entities;
using MockQueryable.Moq;
using Moq;

namespace FeatureHub.Application.Tests.Environments.Commands;

public class DeleteEnvironmentCommandTests
{
    private readonly Mock<IApplicationDbContext> _mockContext = new();
    private readonly Mock<IProjectAuthorization> _mockProjectAuthorization = new();

    public DeleteEnvironmentCommandTests()
    {
        _mockContext.Setup(c => c.FeatureFlags).Returns(new List<FeatureFlag>().BuildMockDbSet().Object);
    }

    [Fact]
    public async Task DeleteEnvironment_ShouldSetIsDeleted_WhenEnvironmentExistsAndUserHasAccess()
    {
        var environments = new List<FeatureHub.Domain.Entities.Environment>
        {
            new() { Id = 1, ProjectId = 1, Name = "Environment 1", Token = "deadbeef000000000000000000000042", IsActive = true, IsDeleted = false },
        };
        var mockDbSet = environments.BuildMockDbSet();
        _mockContext.Setup(c => c.Environments).Returns(mockDbSet.Object);
        _mockProjectAuthorization.Setup(a => a.UserCanModifyProjectAsync(1, "owner1", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var handler = new DeleteEnvironmentCommandHandler(_mockContext.Object, _mockProjectAuthorization.Object);
        var command = new DeleteEnvironmentCommand("owner1", 1, 1);

        await handler.HandleAsync(command);

        Assert.True(environments[0].IsDeleted);
        _mockContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteEnvironment_ShouldCascadeSoftDeleteToFeatureFlags_OnlyForThatEnvironment()
    {
        var environments = new List<FeatureHub.Domain.Entities.Environment>
        {
            new() { Id = 1, ProjectId = 1, Name = "Environment 1", Token = "token-1" },
            new() { Id = 2, ProjectId = 1, Name = "Environment 2", Token = "token-2" }
        };
        var featureFlags = new List<FeatureFlag>
        {
            new() { Id = 1, EnvironmentId = 1, Name = "Flag1", Value = true },
            new() { Id = 2, EnvironmentId = 1, Name = "Flag2", Value = true },
            new() { Id = 3, EnvironmentId = 2, Name = "OtherFlag", Value = true }
        };

        _mockContext.Setup(c => c.Environments).Returns(environments.BuildMockDbSet().Object);
        _mockContext.Setup(c => c.FeatureFlags).Returns(featureFlags.BuildMockDbSet().Object);
        _mockProjectAuthorization.Setup(a => a.UserCanModifyProjectAsync(1, "owner1", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var handler = new DeleteEnvironmentCommandHandler(_mockContext.Object, _mockProjectAuthorization.Object);

        await handler.HandleAsync(new DeleteEnvironmentCommand("owner1", 1, 1));

        Assert.True(environments[0].IsDeleted);
        Assert.All(featureFlags.Where(f => f.EnvironmentId == 1), f => Assert.True(f.IsDeleted));
        Assert.False(environments[1].IsDeleted);
        Assert.False(featureFlags.Single(f => f.EnvironmentId == 2).IsDeleted);
        _mockContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteEnvironment_ShouldThrowNotFoundException_WhenEnvironmentDoesNotExist()
    {
        var environments = new List<FeatureHub.Domain.Entities.Environment>();
        var mockDbSet = environments.BuildMockDbSet();
        _mockContext.Setup(c => c.Environments).Returns(mockDbSet.Object);

        var handler = new DeleteEnvironmentCommandHandler(_mockContext.Object, _mockProjectAuthorization.Object);
        var command = new DeleteEnvironmentCommand("owner1", 1, 999);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task DeleteEnvironment_ShouldThrowForbiddenAccessException_WhenUserHasNoAccess()
    {
        var environments = new List<FeatureHub.Domain.Entities.Environment>
        {
            new() { Id = 1, ProjectId = 1, Name = "Environment 1", Token = "deadbeef000000000000000000000042", IsActive = true, IsDeleted = false },
        };
        var mockDbSet = environments.BuildMockDbSet();
        _mockContext.Setup(c => c.Environments).Returns(mockDbSet.Object);
        _mockProjectAuthorization.Setup(a => a.UserCanModifyProjectAsync(1, "other-user", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var handler = new DeleteEnvironmentCommandHandler(_mockContext.Object, _mockProjectAuthorization.Object);
        var command = new DeleteEnvironmentCommand("other-user", 1, 1);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.HandleAsync(command));
    }
}
