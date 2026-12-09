using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Statistics.Models;

public record TopExceptionsEntryModel(ExceptionTypeId Type, decimal Percentage);