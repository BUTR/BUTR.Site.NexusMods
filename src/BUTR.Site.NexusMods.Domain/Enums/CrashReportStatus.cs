using System.ComponentModel.DataAnnotations;

namespace BUTR.Site.NexusMods.Domain.Enums;

public enum CrashReportStatus
{
    [Display(Name = "New")]
    New = 1,
    [Display(Name = "Being Looked At")]
    BeingLookedAt = 2,
    [Display(Name = "Not My Fault")]
    NotMyFault = 3,
    [Display(Name = "Known Issue")]
    Known = 4,
    [Display(Name = "Duplicate")]
    Duplicate = 5,
    [Display(Name = "Cannot Reproduce")]
    CannotReproduce = 6,
    [Display(Name = "Fixed")]
    Fixed = 7,
}