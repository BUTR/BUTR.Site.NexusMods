using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveNexusModsModFromUser;

[ScopedService<IValidator<RemoveNexusModsModFromUserCommand>>]
internal sealed class RemoveNexusModsModFromUserCommandValidator : HasUserRefCommandValidator<RemoveNexusModsModFromUserCommand>;