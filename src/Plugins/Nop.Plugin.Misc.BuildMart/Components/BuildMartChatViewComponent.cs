using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Plugin.Misc.BuildMart.Models;
using Nop.Web.Framework.Components;

namespace Nop.Plugin.Misc.BuildMart.Components;

/// <summary>
/// Renders the floating BuildMart AI assistant on every public page
/// </summary>
public class BuildMartChatViewComponent : NopViewComponent
{
    private readonly BuildMartSettings _settings;
    private readonly IWorkContext _workContext;

    public BuildMartChatViewComponent(BuildMartSettings settings, IWorkContext workContext)
    {
        _settings = settings;
        _workContext = workContext;
    }

    public async Task<IViewComponentResult> InvokeAsync(string widgetZone, object additionalData)
    {
        if (!_settings.ChatEnabled)
            return Content(string.Empty);

        var language = await _workContext.GetWorkingLanguageAsync();
        var model = new ChatWidgetModel
        {
            Rtl = language.Rtl,
            Name = _settings.AssistantName,
            Url = Url.RouteUrl(BuildMartDefaults.ChatRouteName)
        };

        return View("~/Plugins/Misc.BuildMart/Views/Chat.cshtml", model);
    }
}
