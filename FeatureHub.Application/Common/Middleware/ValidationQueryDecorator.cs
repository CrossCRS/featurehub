using FeatureHub.Application.Common.Exceptions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.DependencyInjection;
using Paramore.Darker;

namespace FeatureHub.Application.Common.Middleware;

public class ValidationQueryDecorator<TQuery, TResult> : IQueryHandlerDecorator<TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    private readonly IServiceProvider _serviceProvider;

    public ValidationQueryDecorator(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public IQueryContext Context { get; set; } = null!;

    public void InitializeFromAttributeParams(object[] attributeParams)
    {
    }

    public TResult Execute(TQuery query, Func<TQuery, TResult> next, Func<TQuery, TResult> fallback)
    {
        var failures = new List<ValidationFailure>();
        var context = new ValidationContext<TQuery>(query);

        foreach (var validator in GetValidators(query))
        {
            var result = validator.Validate(context);
            if (!result.IsValid)
            {
                failures.AddRange(result.Errors);
            }
        }

        ThrowIfInvalid(failures);
        return next(query);
    }

    public async Task<TResult> ExecuteAsync(
        TQuery query,
        Func<TQuery, CancellationToken, Task<TResult>> next,
        Func<TQuery, CancellationToken, Task<TResult>> fallback,
        CancellationToken cancellationToken = default)
    {
        var failures = new List<ValidationFailure>();
        var context = new ValidationContext<TQuery>(query);

        foreach (var validator in GetValidators(query))
        {
            var result = await validator.ValidateAsync(context, cancellationToken);
            if (!result.IsValid)
            {
                failures.AddRange(result.Errors);
            }
        }

        ThrowIfInvalid(failures);
        return await next(query, cancellationToken);
    }

    // Darker builds decorators with TQuery = IQuery<TResult>, so validators must be
    // resolved for the concrete query type at execution time.
    private IEnumerable<IValidator> GetValidators(TQuery query)
    {
        var serviceType = typeof(IEnumerable<>).MakeGenericType(typeof(IValidator<>).MakeGenericType(query.GetType()));
        return (IEnumerable<IValidator>)_serviceProvider.GetRequiredService(serviceType);
    }

    private static void ThrowIfInvalid(List<ValidationFailure> failures)
    {
        if (failures.Count > 0)
        {
            throw new ValidationAppException(failures);
        }
    }
}
