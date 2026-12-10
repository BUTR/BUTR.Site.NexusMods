using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveSteamWorkshopFromUser;

[ScopedService<IValidator<RemoveSteamWorkshopFromUserCommand>>]
internal sealed class RemoveSteamWorkshopFromUserCommandValidator : HasUserRefCommandValidator<RemoveSteamWorkshopFromUserCommand>;