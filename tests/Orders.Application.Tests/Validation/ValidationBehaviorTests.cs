using Comandas.Orders.Application.Common.Behaviors;
using FluentValidation;

namespace Comandas.Orders.Application.Tests.Validation;

/// <summary>The behavior in isolation, with a hand-made request, validators and "next" step.</summary>
public sealed class ValidationBehaviorTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Handle_ValidRequest_CallsTheHandler()
    {
        var behavior = new ValidationBehavior<SampleRequest, string>([new SampleRequestValidator()]);
        var handlerCalled = false;

        var response = await behavior.Handle(new SampleRequest("Ana", 30), _ =>
        {
            handlerCalled = true;
            return Task.FromResult("handled");
        }, Ct);

        handlerCalled.Should().BeTrue();
        response.Should().Be("handled");
    }

    [Fact]
    public async Task Handle_InvalidRequest_ThrowsWithEveryErrorAndNeverCallsTheHandler()
    {
        var behavior = new ValidationBehavior<SampleRequest, string>([new SampleRequestValidator()]);
        var handlerCalled = false;

        var act = () => behavior.Handle(new SampleRequest("", -1), _ =>
        {
            handlerCalled = true;
            return Task.FromResult("handled");
        }, Ct);

        var exception = await act.Should().ThrowAsync<ValidationException>();
        exception.Which.Errors.Select(error => error.PropertyName).Should().BeEquivalentTo("Name", "Age");
        handlerCalled.Should().BeFalse("an invalid request must never reach the handler");
    }

    [Fact]
    public async Task Handle_SeveralValidators_CombinesTheirErrorsWithoutDuplicates()
    {
        // Regression: sharing one ValidationContext across validators reported the first validator's error twice.
        var behavior = new ValidationBehavior<SampleRequest, string>(
            [new SampleRequestValidator(), new NoMinorsValidator()]);

        var act = () => behavior.Handle(new SampleRequest("", 10), _ => Task.FromResult("handled"), Ct);

        var exception = await act.Should().ThrowAsync<ValidationException>();
        exception.Which.Errors.Select(error => error.ErrorMessage).Should().OnlyHaveUniqueItems().And.HaveCount(2);
    }

    [Fact]
    public async Task Handle_RequestWithoutValidators_PassesThrough()
    {
        var behavior = new ValidationBehavior<SampleRequest, string>([]);

        var response = await behavior.Handle(new SampleRequest("", -1), _ => Task.FromResult("handled"), Ct);

        response.Should().Be("handled");
    }

    internal sealed record SampleRequest(string Name, int Age);

    private sealed class SampleRequestValidator : AbstractValidator<SampleRequest>
    {
        public SampleRequestValidator()
        {
            RuleFor(request => request.Name).NotEmpty();
            RuleFor(request => request.Age).GreaterThanOrEqualTo(0);
        }
    }

    private sealed class NoMinorsValidator : AbstractValidator<SampleRequest>
    {
        public NoMinorsValidator()
        {
            RuleFor(request => request.Age).GreaterThanOrEqualTo(18);
        }
    }
}
