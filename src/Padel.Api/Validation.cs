using FluentValidation;

namespace Padel.Api;

public sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingRequestValidator()
    {
        RuleFor(x => x.CourtId).NotEmpty();
        RuleFor(x => x.SlotStart).NotEqual(default(DateTimeOffset)).WithMessage("'Slot Start' is required.");
    }
}

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.Email).NotEmpty().MaximumLength(254).EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(10).MaximumLength(128);
        RuleFor(x => x.Level).InclusiveBetween(1.0m, 7.0m).PrecisionScale(2, 1, ignoreTrailingZeros: true);
    }
}

public sealed class PublishMatchRequestValidator : AbstractValidator<PublishMatchRequest>
{
    public PublishMatchRequestValidator()
    {
        RuleFor(x => x.LevelFrom).InclusiveBetween(1.0m, 7.0m).PrecisionScale(2, 1, ignoreTrailingZeros: true);
        RuleFor(x => x.LevelTo).InclusiveBetween(1.0m, 7.0m).PrecisionScale(2, 1, ignoreTrailingZeros: true);
        RuleFor(x => x).Must(x => x.LevelFrom <= x.LevelTo).WithName("Level").WithMessage("'Level From' must not be above 'Level To'.");
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(254);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

/// <summary>Runs the FluentValidation validator for the request body and answers 400 with field errors.</summary>
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var body = context.Arguments.OfType<T>().FirstOrDefault();
        if (body is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["A request body is required."] });
        }

        var result = await validator.ValidateAsync(body, context.HttpContext.RequestAborted);
        if (result.IsValid)
        {
            return await next(context);
        }

        return Results.ValidationProblem(result.ToDictionary());
    }
}
