using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.DependencyInjection;

using FluentValidation;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.AddNexusModsModToUser;

[ScopedService<IValidator<AddNexusModsModToUserCommand>>]
internal sealed class AddNexusModsModToUserCommandValidator : HasUserRefCommandValidator<AddNexusModsModToUserCommand>;