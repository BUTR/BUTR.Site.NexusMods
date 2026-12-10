using System;

namespace BUTR.Site.NexusMods.Domain.Enums;

[Flags]
public enum NotificationChannel
{
    None = 0,
    Email = 1,
    Discord = 2,
}