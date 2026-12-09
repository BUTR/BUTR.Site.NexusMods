using System;

namespace BUTR.Site.NexusMods.Server.Tenant;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class TenantRequiredAttribute : Attribute;