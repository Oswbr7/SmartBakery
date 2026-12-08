using FluentValidation;
using MediatR;
using NSubstitute;
using SmartBakery.Application.Common.Behaviors;
using SmartBakery.Application.Common.Exceptions;
using ValidationException = SmartBakery.Application.Common.Exceptions.ValidationException;

namespace SmartBakery.UnitTests.Common;

public class ValidationBehaviorTests
{
    private sealed record TestRequest(string Name) : IRequest<string>;

    private sealed class TestRequestValidator : AbstractValidator<TestRequest>
    {
        public TestRequestValidator() => RuleFor(r => r.Name).NotEmpty();
    }

    [Fact]
    public async Task Handle_InvalidRequest_ThrowsValidationException_AndSkipsHandler()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([new TestRequestValidator()]);
        var nextCalled = false;
        RequestHandlerDelegate<string> next = _ =>
        {
            nextCalled = true;
            return Task.FromResult("ok");
        };

        await Assert.ThrowsAsync<ValidationException>(() =>
            behavior.Handle(new TestRequest(""), next, TestContext.Current.CancellationToken));

        Assert.False(nextCalled);
    }

    [Fact]
    public async Task Handle_ValidRequest_CallsHandler()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([new TestRequestValidator()]);
        RequestHandlerDelegate<string> next = _ => Task.FromResult("ok");

        var result = await behavior.Handle(new TestRequest("Pastel"), next, TestContext.Current.CancellationToken);

        Assert.Equal("ok", result);
    }

    [Fact]
    public async Task Handle_NoValidators_CallsHandler()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([]);
        RequestHandlerDelegate<string> next = _ => Task.FromResult("ok");

        var result = await behavior.Handle(new TestRequest(""), next, TestContext.Current.CancellationToken);

        Assert.Equal("ok", result);
    }

    [Fact]
    public async Task Handle_InvalidRequest_ErrorsAreGroupedByProperty()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([new TestRequestValidator()]);
        RequestHandlerDelegate<string> next = Substitute.For<RequestHandlerDelegate<string>>();

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            behavior.Handle(new TestRequest(""), next, TestContext.Current.CancellationToken));

        Assert.True(exception.Errors.ContainsKey(nameof(TestRequest.Name)));
    }
}
