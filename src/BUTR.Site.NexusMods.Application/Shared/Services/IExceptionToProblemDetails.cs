using Microsoft.AspNetCore.Mvc;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

public interface IExceptionToProblemDetails
{
    ProblemDetails Convert(Exception? exception);
}