using BUTR.Site.NexusMods.Domain.Primitives;

using JetBrains.Annotations;

using Microsoft.AspNetCore.Routing.Constraints;

namespace BUTR.Site.NexusMods.Server.Utils.Routing;

[RouteParameterConstraint("modId", ProposedType = typeof(ModId))]
public sealed class ModIdRouteConstraint : GuidRouteConstraint;

[RouteParameterConstraint("crashReportViewId", ProposedType = typeof(CrashReportSavedViewId))]
public sealed class CrashReportSavedViewIdRouteConstraint : GuidRouteConstraint;

[RouteParameterConstraint("apiKeyId", ProposedType = typeof(ApiKeyId))]
public sealed class ApiKeyIdRouteConstraint : GuidRouteConstraint;

[RouteParameterConstraint("webhookSubscriptionId", ProposedType = typeof(WebhookSubscriptionId))]
public sealed class WebhookSubscriptionIdRouteConstraint : GuidRouteConstraint;