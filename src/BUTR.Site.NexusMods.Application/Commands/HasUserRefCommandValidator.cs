using BUTR.Site.NexusMods.Domain.Enums;

using FluentValidation;

using System;

namespace BUTR.Site.NexusMods.Application.Commands;

internal abstract class HasUserRefCommandValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : IHasUserRef
{
    protected HasUserRefCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("A user reference is required.");

        RuleFor(x => x.UserId)
            .Must(userId => Guid.TryParse(userId, out _))
            .When(x => x.UserIntegrationType == IntegrationType.None)
            .WithMessage("A valid user id is required.");
    }
}