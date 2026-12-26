using FeatureHub.Application.Common.DTOs.Project;
using FeatureHub.Application.Common.Exceptions;
using FeatureHub.Application.Common.Middleware;
using FeatureHub.Application.Projects.Queries.GetProjectById;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace FeatureHub.Application.Tests.Common;

public class ValidationQueryDecoratorTests
{
    private static readonly GetProjectById ValidQuery = new("deadbeef-0000-0000-0000-000000000042", 1);
    private static readonly GetProjectById InvalidQuery = new("deadbeef-0000-0000-0000-000000000042", 0);

    [Fact]
    public async Task ExecuteAsync_ShouldThrowValidationAppException_WhenQueryIsInvalid()
    {
        var decorator = CreateDecorator();
        var nextCalled = false;

        var action = () => decorator.ExecuteAsync(InvalidQuery, (_, _) =>
        {
            nextCalled = true;
            return Task.FromResult(CreateDto());
        }, (_, _) => Task.FromResult(CreateDto()));

        var exception = await Assert.ThrowsAsync<ValidationAppException>(action);
        Assert.False(nextCalled);
        Assert.Contains("Id", exception.Errors.Keys);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldInvokeNext_WhenQueryIsValid()
    {
        var decorator = CreateDecorator();
        var expected = CreateDto(1);

        var result = await decorator.ExecuteAsync(ValidQuery, (_, _) => Task.FromResult(expected),
            (_, _) => Task.FromResult(expected));

        Assert.Same(expected, result);
    }

    [Fact]
    public void Execute_ShouldThrowValidationAppException_WhenQueryIsInvalid()
    {
        var decorator = CreateDecorator();
        var nextCalled = false;

        var action = () => decorator.Execute(InvalidQuery, _ =>
        {
            nextCalled = true;
            return CreateDto();
        }, _ => CreateDto());

        Assert.Throws<ValidationAppException>(action);
        Assert.False(nextCalled);
    }

    [Fact]
    public void Execute_ShouldInvokeNext_WhenQueryIsValid()
    {
        var decorator = CreateDecorator();
        var expected = CreateDto(1);

        var result = decorator.Execute(ValidQuery, _ => expected, _ => expected);

        Assert.Same(expected, result);
    }

    private static ProjectDto CreateDto(int id = 0) =>
        new() { Id = id, OwnerId = "owner", Name = "project" };

    private static ValidationQueryDecorator<GetProjectById, ProjectDto> CreateDecorator()
    {
        var services = new ServiceCollection()
            .AddSingleton<IValidator<GetProjectById>, GetProjectByIdValidator>()
            .BuildServiceProvider();
        return new ValidationQueryDecorator<GetProjectById, ProjectDto>(services);
    }
}
