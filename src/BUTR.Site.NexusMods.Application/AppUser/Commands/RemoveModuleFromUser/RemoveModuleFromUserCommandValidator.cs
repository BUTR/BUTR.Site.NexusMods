using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveModuleFromUser;

[ScopedService<IValidator<RemoveModuleFromUserCommand>>]
internal sealed class RemoveModuleFromUserCommandValidator : HasUserRefCommandValidator<RemoveModuleFromUserCommand>;