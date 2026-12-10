using System.ComponentModel.DataAnnotations;

namespace BUTR.Site.NexusMods.Domain.Enums;

public enum CrashReportFingerprintStatus
{
    [Display(Name = "Unresolved")]
    Unresolved = 1,
    [Display(Name = "Not My Fault")]
    NotMyFault = 2,
    [Display(Name = "Known Issue")]
    Known = 3,
    [Display(Name = "Duplicate")]
    Duplicate = 4,
    [Display(Name = "Cannot Reproduce")]
    CannotReproduce = 5,
    [Display(Name = "Fixed")]
    Fixed = 6,
}