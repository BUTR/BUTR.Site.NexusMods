using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.AddModuleToUser;

[ScopedService<IValidator<AddModuleToUserCommand>>]
internal sealed class AddModuleToUserCommandValidator : HasUserRefCommandValidator<AddModuleToUserCommand>;