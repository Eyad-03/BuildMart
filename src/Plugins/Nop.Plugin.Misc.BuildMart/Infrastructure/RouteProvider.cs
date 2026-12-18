using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Nop.Web.Framework.Mvc.Routing;

namespace Nop.Plugin.Misc.BuildMart.Infrastructure;

public class RouteProvider : IRouteProvider
{
    public void RegisterRoutes(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder.MapControllerRoute(name: BuildMartDefaults.ChatRouteName,
            pattern: "buildmart/chat",
            defaults: new { controller = "BuildMartChat", action = "Chat" });

        endpointRouteBuilder.MapControllerRoute(name: BuildMartDefaults.CompareRouteName,
            pattern: "buildmart/compare-recommendation",
            defaults: new { controller = "BuildMartChat", action = "CompareRecommendation" });
    }

    public int Priority => 0;
}
