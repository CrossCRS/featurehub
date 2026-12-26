using FeatureHub.Application.Common.Middleware;
using Paramore.Darker.Attributes;

namespace FeatureHub.Application.Common.Attributes;

[AttributeUsage(AttributeTargets.Method)]
public class ValidateQueryAttribute : QueryHandlerAttribute
{
    public ValidateQueryAttribute(int step) : base(step)
    {
    }

    public override object[] GetAttributeParams() => [];

    public override Type GetDecoratorType() => typeof(ValidationQueryDecorator<,>);
}
