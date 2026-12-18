using Nop.Core.Domain.Cms;
using Nop.Core.Infrastructure;
using Nop.Plugin.Misc.BuildMart.Components;
using Nop.Plugin.Misc.BuildMart.Services;
using Nop.Services.Cms;
using Nop.Services.Configuration;
using Nop.Services.Localization;
using Nop.Services.Plugins;
using Nop.Web.Framework.Infrastructure;

namespace Nop.Plugin.Misc.BuildMart;

/// <summary>
/// BuildMart: creates the construction-supplies store content and adds the AI shopping assistant widget
/// </summary>
public class BuildMartPlugin : BasePlugin, IWidgetPlugin
{
    private readonly ILanguageService _languageService;
    private readonly ILocalizationService _localizationService;
    private readonly ISettingService _settingService;
    private readonly WidgetSettings _widgetSettings;

    public BuildMartPlugin(ILanguageService languageService, ILocalizationService localizationService, ISettingService settingService, WidgetSettings widgetSettings)
    {
        _languageService = languageService;
        _localizationService = localizationService;
        _settingService = settingService;
        _widgetSettings = widgetSettings;
    }

    public Task<IList<string>> GetWidgetZonesAsync()
        => Task.FromResult<IList<string>>(new List<string> { PublicWidgetZones.BodyEndHtmlTagBefore });

    public Type GetWidgetViewComponent(string widgetZone) => typeof(BuildMartChatViewComponent);

    public bool HideInWidgetList => false;

    public override async Task InstallAsync()
    {
        var settings = await _settingService.LoadSettingAsync<BuildMartSettings>();
        await _settingService.SaveSettingAsync(settings);

        if (!_widgetSettings.ActiveWidgetSystemNames.Contains(BuildMartDefaults.SystemName))
        {
            _widgetSettings.ActiveWidgetSystemNames.Add(BuildMartDefaults.SystemName);
            await _settingService.SaveSettingAsync(_widgetSettings);
        }

        await SaveThemeTextsAsync();

        //the seeder is resolved on demand: plugin start-up services are only registered once the plugin is installed
        var seeder = (CatalogSeeder)EngineContext.Current.ResolveUnregistered(typeof(CatalogSeeder));
        await seeder.SeedAsync(settings);
        await base.InstallAsync();
    }

    /// <summary>
    /// Texts of the theme (the BuildMart theme reads them by key and falls back to English defaults)
    /// </summary>
    private async Task SaveThemeTextsAsync()
    {
        var english = new Dictionary<string, string>
        {
            ["Themes.Torque.Header.Expert"] = "Questions? Ask our team",
            ["Themes.Torque.Header.ExpertLink"] = "Contact us",
            ["Themes.Torque.Footer.Hotline"] = "Sales hotline",
            ["Themes.Torque.Footer.PaymentMethods"] = "Payment methods",
            ["Themes.Torque.Search.Placeholder"] = "Search products or SKU",
            ["Themes.Torque.Home.Categories"] = "Shop by category",
            ["Themes.Torque.BackToTop"] = "Back to top",
            ["Themes.Torque.Header.Cart"] = "Cart"
        };
        var arabic = new Dictionary<string, string>
        {
            ["Themes.Torque.Header.Expert"] = "هل لديك سؤال؟ تواصل مع فريقنا",
            ["Themes.Torque.Header.ExpertLink"] = "اتصل بنا",
            ["Themes.Torque.Footer.Hotline"] = "خط المبيعات",
            ["Themes.Torque.Footer.PaymentMethods"] = "طرق الدفع",
            ["Themes.Torque.Search.Placeholder"] = "ابحث عن منتج أو رمز SKU",
            ["Themes.Torque.Home.Categories"] = "تسوّق حسب القسم",
            ["Themes.Torque.BackToTop"] = "العودة للأعلى",
            ["Themes.Torque.Header.Cart"] = "السلة"
        };

        foreach (var language in await _languageService.GetAllLanguagesAsync(true))
            await _localizationService.AddOrUpdateLocaleResourceAsync(language.UniqueSeoCode == "ar" ? arabic : english, language.Id);
    }

    public override async Task UninstallAsync()
    {
        if (_widgetSettings.ActiveWidgetSystemNames.Contains(BuildMartDefaults.SystemName))
        {
            _widgetSettings.ActiveWidgetSystemNames.Remove(BuildMartDefaults.SystemName);
            await _settingService.SaveSettingAsync(_widgetSettings);
        }

        await base.UninstallAsync();
    }
}
