using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.AddSteamWorkshopToUser;

[ScopedService<IValidator<AddSteamWorkshopToUserCommand>>]
internal sealed class AddSteamWorkshopToUserCommandValidator : HasUserRefCommandValidator<AddSteamWorkshopToUserCommand>;