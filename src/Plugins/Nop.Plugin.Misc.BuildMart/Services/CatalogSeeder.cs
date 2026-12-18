using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nop.Core.Domain;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Discounts;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Media;
using Nop.Core.Domain.Seo;
using Nop.Core.Domain.Stores;
using Nop.Core.Domain.Topics;
using Nop.Core.Infrastructure;
using Nop.Data;
using Nop.Services.Catalog;
using Nop.Services.Configuration;
using Nop.Services.Discounts;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Services.Media;
using Nop.Services.Seo;
using Nop.Services.Stores;
using Nop.Services.Topics;

namespace Nop.Plugin.Misc.BuildMart.Services;

/// <summary>
/// Creates the BuildMart store content: categories, products with pictures, vouchers, pages and store branding
/// </summary>
public class CatalogSeeder
{
    #region Fields

    private readonly ICategoryService _categoryService;
    private readonly INopDataProvider _dataProvider;
    private readonly IDiscountService _discountService;
    private readonly ILanguageService _languageService;
    private readonly ILocalizedEntityService _localizedEntityService;
    private readonly ILogger _logger;
    private readonly INopFileProvider _fileProvider;
    private readonly IPictureService _pictureService;
    private readonly IProductService _productService;
    private readonly IProductTagService _productTagService;
    private readonly ISettingService _settingService;
    private readonly IStoreService _storeService;
    private readonly ITopicService _topicService;
    private readonly IUrlRecordService _urlRecordService;

    private string _dataDir;
    private int _arabicId;

    #endregion

    #region Ctor

    public CatalogSeeder(ICategoryService categoryService,
        INopDataProvider dataProvider,
        IDiscountService discountService,
        ILanguageService languageService,
        ILocalizedEntityService localizedEntityService,
        ILogger logger,
        INopFileProvider fileProvider,
        IPictureService pictureService,
        IProductService productService,
        IProductTagService productTagService,
        ISettingService settingService,
        IStoreService storeService,
        ITopicService topicService,
        IUrlRecordService urlRecordService)
    {
        _categoryService = categoryService;
        _dataProvider = dataProvider;
        _discountService = discountService;
        _languageService = languageService;
        _localizedEntityService = localizedEntityService;
        _logger = logger;
        _fileProvider = fileProvider;
        _pictureService = pictureService;
        _productService = productService;
        _productTagService = productTagService;
        _settingService = settingService;
        _storeService = storeService;
        _topicService = topicService;
        _urlRecordService = urlRecordService;
    }

    #endregion

    #region Utilities

    private static string Slug(string value)
    {
        var sb = new StringBuilder();
        foreach (var ch in value.ToLowerInvariant())
            sb.Append(char.IsAsciiLetterOrDigit(ch) ? ch : '-');
        return string.Join('-', sb.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
    }

    private async Task<Picture> AddPictureAsync(string relativePath, string name)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(_dataDir, relativePath));
        return await _pictureService.InsertPictureAsync(bytes, "image/png", Slug(name), name, name);
    }

    private async Task SaveSlugAsync<T>(T entity, string name) where T : Nop.Core.BaseEntity, ISlugSupported
    {
        var seName = await _urlRecordService.ValidateSeNameAsync(entity, null, name, true);
        await _urlRecordService.SaveSlugAsync(entity, seName, 0);
    }

    private async Task Loc<T>(T entity, System.Linq.Expressions.Expression<Func<T, string>> selector, string value)
        where T : Nop.Core.BaseEntity, ILocalizedEntity
    {
        if (_arabicId > 0 && !string.IsNullOrWhiteSpace(value))
            await _localizedEntityService.SaveLocalizedValueAsync(entity, selector, value, _arabicId);
    }

    #endregion

    #region Methods

    public async Task SeedAsync(BuildMartSettings settings)
    {
        _dataDir = _fileProvider.MapPath("~/Plugins/Misc.BuildMart/Data");
        var seedPath = Path.Combine(_dataDir, "seed.json");
        if (!File.Exists(seedPath))
        {
            await _logger.WarningAsync("BuildMart: seed.json not found, catalogue was not created");
            return;
        }

        var seed = JsonSerializer.Deserialize<SeedFile>(await File.ReadAllTextAsync(seedPath),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        var languages = await _languageService.GetAllLanguagesAsync(true);
        _arabicId = languages.FirstOrDefault(l => l.UniqueSeoCode == "ar")?.Id ?? 0;

        if (!settings.Seeded)
            await RemoveSampleCatalogAsync(seed);

        var categories = await CreateCategoriesAsync(seed);
        await CreateProductsAsync(seed, categories);
        await CreateDiscountsAsync(categories);
        await ConfigureStoreAsync(categories);

        settings.Seeded = true;
        await _settingService.SaveSettingAsync(settings);
        await _logger.InformationAsync($"BuildMart: created {seed.Categories.Count} categories and {seed.Products.Count} products");
    }

    private async Task RemoveSampleCatalogAsync(SeedFile seed)
    {
        //The demo catalogue of a fresh nopCommerce install is retired with plain SQL (soft delete: Deleted = 1).
        //The service layer cannot be used here: entity-deleted event consumers of other plugins open connections
        //while the plugin installer still holds a completed transaction scope.
        var skus = string.Join(",", seed.Products.Select(p => "N'" + p.Sku.Replace("'", "''") + "'"));
        var names = string.Join(",", seed.Categories.Select(c => "N'" + c.En.Name.Replace("'", "''") + "'"));
        var codes = "N'WELCOME10',N'SAVE10',N'SAFETY15',N'PAINT12'";

        await _dataProvider.ExecuteNonQueryAsync($"UPDATE [Product] SET [Deleted] = 1, [Published] = 0 WHERE [Deleted] = 0 AND ([Sku] IS NULL OR [Sku] NOT IN ({skus}))");
        await _dataProvider.ExecuteNonQueryAsync($"UPDATE [Category] SET [Deleted] = 1, [Published] = 0 WHERE [Deleted] = 0 AND [Name] NOT IN ({names})");
        await _dataProvider.ExecuteNonQueryAsync($"UPDATE [Discount] SET [IsActive] = 0 WHERE [CouponCode] IS NULL OR [CouponCode] NOT IN ({codes})");

        //demo manufacturers, poll, news and blog posts of the default install do not belong to a construction store
        await _dataProvider.ExecuteNonQueryAsync("UPDATE [Manufacturer] SET [Deleted] = 1, [Published] = 0");
        foreach (var sql in new[]
                 {
                     "IF OBJECT_ID(N'[Poll]') IS NOT NULL UPDATE [Poll] SET [Published] = 0",
                     "IF OBJECT_ID(N'[News]') IS NOT NULL UPDATE [News] SET [Published] = 0",
                     "IF OBJECT_ID(N'[BlogPost]') IS NOT NULL UPDATE [BlogPost] SET [IncludeInSitemap] = 0"
                 })
        {
            try { await _dataProvider.ExecuteNonQueryAsync(sql); }
            catch (Exception exception) { await _logger.WarningAsync("BuildMart: could not retire demo content: " + exception.Message); }
        }

        //Jordanian dinar is pegged to the US dollar (1 USD = 0.709 JOD); the default install keeps a rate of 1
        await _dataProvider.ExecuteNonQueryAsync("UPDATE [Currency] SET [Rate] = 0.709 WHERE [CurrencyCode] = N'JOD' AND [Rate] = 1");
    }

    private async Task<Dictionary<string, Category>> CreateCategoriesAsync(SeedFile seed)
    {
        var result = new Dictionary<string, Category>();
        var existing = await _categoryService.GetAllCategoriesAsync(showHidden: true);

        foreach (var sc in seed.Categories)
        {
            var category = existing.FirstOrDefault(c => c.Name == sc.En.Name);
            if (category == null)
            {
                var picture = await AddPictureAsync(sc.Image, sc.En.Name);
                category = new Category
                {
                    Name = sc.En.Name,
                    Description = sc.En.Desc,
                    CategoryTemplateId = 1,
                    MetaTitle = sc.En.Name,
                    MetaDescription = Regex.Replace(sc.En.Desc, "<.*?>", string.Empty),
                    PageSize = 12,
                    AllowCustomersToSelectPageSize = true,
                    PageSizeOptions = "12, 24, 48",
                    PictureId = picture.Id,
                    ShowOnHomepage = true,
                    Published = true,
                    DisplayOrder = sc.Order,
                    PriceRangeFiltering = true,
                    ManuallyPriceRange = false,
                    CreatedOnUtc = DateTime.UtcNow,
                    UpdatedOnUtc = DateTime.UtcNow
                };
                await _categoryService.InsertCategoryAsync(category);
                await SaveSlugAsync(category, category.Name);
                await Loc(category, c => c.Name, sc.Ar.Name);
                await Loc(category, c => c.Description, sc.Ar.Desc);
                await Loc(category, c => c.MetaTitle, sc.Ar.Name);
            }

            result[sc.Key] = category;
        }

        return result;
    }

    private async Task CreateProductsAsync(SeedFile seed, Dictionary<string, Category> categories)
    {
        var categoryList = seed.Categories.Select(c => categories[c.Key]).ToList();

        foreach (var sp in seed.Products)
        {
            if (await _productService.GetProductBySkuAsync(sp.Sku) != null)
                continue;

            var now = DateTime.UtcNow;
            var product = new Product
            {
                ProductType = ProductType.SimpleProduct,
                VisibleIndividually = true,
                Name = sp.En.Name,
                ShortDescription = sp.En.Short,
                FullDescription = sp.En.Full,
                MetaKeywords = string.Join(", ", sp.Tags),
                MetaDescription = sp.En.Short,
                MetaTitle = sp.En.Name,
                ProductTemplateId = 1,
                AllowCustomerReviews = true,
                Sku = sp.Sku,
                IsShipEnabled = true,
                ManageInventoryMethodId = 1,
                StockQuantity = sp.Stock,
                DisplayStockAvailability = true,
                DisplayStockQuantity = false,
                NotifyAdminForQuantityBelow = 5,
                BackorderModeId = 0,
                OrderMinimumQuantity = 1,
                OrderMaximumQuantity = 10000,
                Price = sp.Price,
                OldPrice = sp.OldPrice,
                Weight = sp.Weight,
                Length = 1,
                Width = 1,
                Height = 1,
                MarkAsNew = sp.MarkAsNew,
                MarkAsNewStartDateTimeUtc = sp.MarkAsNew ? now.AddDays(-2) : null,
                MarkAsNewEndDateTimeUtc = sp.MarkAsNew ? now.AddDays(60) : null,
                ShowOnHomepage = sp.ShowOnHomepage,
                DisplayOrder = sp.Order,
                Published = true,
                CreatedOnUtc = now,
                UpdatedOnUtc = now
            };
            await _productService.InsertProductAsync(product);
            await SaveSlugAsync(product, product.Name);

            await Loc(product, p => p.Name, sp.Ar.Name);
            await Loc(product, p => p.ShortDescription, sp.Ar.Short);
            await Loc(product, p => p.FullDescription, sp.Ar.Full);
            await Loc(product, p => p.MetaTitle, sp.Ar.Name);
            await Loc(product, p => p.MetaDescription, sp.Ar.Short);
            await Loc(product, p => p.MetaKeywords, sp.Keywords);

            var picture = await AddPictureAsync(sp.Image, sp.En.Name);
            await _productService.InsertProductPictureAsync(new ProductPicture { ProductId = product.Id, PictureId = picture.Id, DisplayOrder = 1 });

            await _categoryService.InsertProductCategoryAsync(new ProductCategory
            {
                ProductId = product.Id,
                CategoryId = categoryList[sp.Category].Id,
                DisplayOrder = sp.Order,
                IsFeaturedProduct = sp.ShowOnHomepage
            });

            if (sp.Tags.Count > 0)
                await _productTagService.UpdateProductTagsAsync(product, sp.Tags.ToArray());
        }
    }

    private async Task CreateDiscountsAsync(Dictionary<string, Category> categories)
    {
        async Task Add(string name, string code, bool percentage, decimal value, decimal? max, DiscountType type, string comment, Category category = null)
        {
            if ((await _discountService.GetAllDiscountsAsync(couponCode: code, showHidden: true, isActive: null)).Any())
                return;

            var discount = new Discount
            {
                Name = name,
                AdminComment = comment,
                DiscountType = type,
                UsePercentage = percentage,
                DiscountPercentage = percentage ? value : 0,
                DiscountAmount = percentage ? 0 : value,
                MaximumDiscountAmount = max,
                RequiresCouponCode = true,
                CouponCode = code,
                IsCumulative = false,
                DiscountLimitation = DiscountLimitationType.Unlimited,
                IsActive = true
            };
            await _discountService.InsertDiscountAsync(discount);

            if (category != null)
                await _categoryService.InsertDiscountCategoryMappingAsync(new DiscountCategoryMapping { DiscountId = discount.Id, EntityId = category.Id });
        }

        await Add("Welcome offer – 10% off your order", "WELCOME10", true, 10, 100, DiscountType.AssignedToOrderTotal,
            "10% voucher for the whole order, capped at 100.");
        await Add("Site saving – 10 off your order", "SAVE10", false, 10, null, DiscountType.AssignedToOrderTotal,
            "Fixed 10 voucher for the whole order.");
        await Add("Safety first – 15% off Protective Clothing", "SAFETY15", true, 15, null, DiscountType.AssignedToCategories,
            "15% off every product in the Protective Clothing category.", categories["protective-clothing"]);
        await Add("Painter's deal – 12% off Paints & Finishing", "PAINT12", true, 12, null, DiscountType.AssignedToCategories,
            "12% off every product in the Paints & Finishing category.", categories["paints-finishing"]);
    }

    private async Task SetTopicAsync(string systemName, string enTitle, string enBody, string arTitle, string arBody)
    {
        var topic = await _topicService.GetTopicBySystemNameAsync(systemName);
        if (topic == null)
            return;

        topic.Title = enTitle;
        topic.Body = enBody;
        topic.Published = true;
        await _topicService.UpdateTopicAsync(topic);
        await Loc(topic, t => t.Title, arTitle);
        await Loc(topic, t => t.Body, arBody);
    }

    private async Task ConfigureStoreAsync(Dictionary<string, Category> categories)
    {
        //logo
        var logo = await AddPictureAsync("logo.png", "buildmart-logo");
        var storeInfo = await _settingService.LoadSettingAsync<StoreInformationSettings>();
        storeInfo.LogoPictureId = logo.Id;
        storeInfo.DefaultStoreTheme = "BuildMart";
        storeInfo.AllowCustomerToSelectTheme = false;
        storeInfo.FacebookLink = storeInfo.XLink = storeInfo.YoutubeLink = storeInfo.InstagramLink = string.Empty;
        await _settingService.SaveSettingAsync(storeInfo);

        var catalog = await _settingService.LoadSettingAsync<CatalogSettings>();
        catalog.ShowSkuOnCatalogPages = true;
        catalog.ShowSkuOnProductDetailsPage = true;
        await _settingService.SaveSettingAsync(catalog);

        var store = (await _storeService.GetAllStoresAsync()).First();
        store.Name = "BuildMart";
        store.CompanyName = "BuildMart Construction Supplies";
        store.CompanyPhoneNumber = string.Empty;
        store.DefaultTitle = "BuildMart – Construction Supplies";
        store.HomepageTitle = "BuildMart – Building materials, safety gear, tools & paints";
        store.HomepageDescription = "Online store for building materials, protective clothing, construction equipment, paints and finishing supplies.";
        await _storeService.UpdateStoreAsync(store);
        await Loc(store, s => s.HomepageTitle, "BuildMart – مواد البناء وملابس الحماية والمعدات والدهانات");
        await Loc(store, s => s.HomepageDescription, "متجر إلكتروني لمواد البناء وملابس الحماية ومعدات البناء والدهانات ومستلزمات التشطيب.");

        //pages
        var bm = await _urlRecordService.GetSeNameAsync(categories["building-materials"]);
        var pc = await _urlRecordService.GetSeNameAsync(categories["protective-clothing"]);
        await SetTopicAsync("HomepageText",
            "Build it right. Build it with BuildMart.",
            "<p>Your one-stop shop for building materials, protective clothing, construction equipment and paints – delivered to your site at contractor prices.</p>" +
            $"<p><a class=\"button-1\" href=\"/{bm}\">Shop building materials</a><a class=\"button-2\" href=\"/{pc}\">Safety gear</a></p>" +
            "<p><img src=\"/Themes/BuildMart/Content/images/hero.png\" alt=\"BuildMart construction supplies\" /></p>",
            "ابنِ بالطريقة الصحيحة مع BuildMart",
            "<p>وجهتك الواحدة لمواد البناء وملابس الحماية ومعدات البناء والدهانات – نوصلها إلى موقعك بأسعار المقاولين.</p>" +
            $"<p><a class=\"button-1\" href=\"/{bm}\">تسوّق مواد البناء</a><a class=\"button-2\" href=\"/{pc}\">معدات السلامة</a></p>" +
            "<p><img src=\"/Themes/BuildMart/Content/images/hero.png\" alt=\"BuildMart\" /></p>");

        await SetTopicAsync("AboutUs",
            "About BuildMart",
            "<p><strong>BuildMart</strong> is an online construction-supplies store built for contractors, workshops and home builders. " +
            "We bring everything for a job site into one place: <em>building materials</em>, <em>protective clothing</em>, <em>construction equipment</em> and <em>paints &amp; finishing</em>.</p>" +
            "<ul><li>Over 60 carefully selected products from trusted suppliers</li><li>Clear prices and live stock information</li>" +
            "<li>Vouchers and discounts for new and returning customers</li><li>BuildBot – our AI assistant that answers questions about our products, 24/7</li></ul>",
            "عن BuildMart",
            "<p><strong>BuildMart</strong> متجر إلكتروني لمستلزمات البناء مصمم للمقاولين والورش وبناة المنازل. " +
            "نجمع كل ما يحتاجه موقع العمل في مكان واحد: <em>مواد البناء</em> و<em>ملابس الحماية</em> و<em>معدات البناء</em> و<em>الدهانات والتشطيبات</em>.</p>" +
            "<ul><li>أكثر من 60 منتجًا مختارًا بعناية من موردين موثوقين</li><li>أسعار واضحة ومعلومات مخزون مباشرة</li>" +
            "<li>قسائم وخصومات للعملاء الجدد والدائمين</li><li>BuildBot – مساعدنا الذكي الذي يجيب عن أسئلتك حول منتجاتنا على مدار الساعة</li></ul>");

        await SetTopicAsync("ContactUs",
            "Contact us",
            "<p>Questions about a product, a quantity or a delivery? Send us a message with the form below and our sales team will get back to you. " +
            "You can also ask <strong>BuildBot</strong>, the chat assistant at the bottom corner of every page, about any product in our catalogue.</p>",
            "اتصل بنا",
            "<p>هل لديك سؤال عن منتج أو كمية أو توصيل؟ أرسل لنا رسالة عبر النموذج أدناه وسيتواصل معك فريق المبيعات. " +
            "ويمكنك أيضًا سؤال <strong>BuildBot</strong>، مساعد الدردشة في أسفل كل صفحة، عن أي منتج في متجرنا.</p>");

        await SetTopicAsync("ShippingInfo",
            "Shipping & returns",
            "<h3>Delivery</h3><p>Orders are prepared within 24 hours. Heavy items (cement, blocks, rebar, sand) are delivered by truck to your site; small items ship by courier.</p>" +
            "<h3>Pick-up</h3><p>Choose <em>Pick up in store</em> at checkout to collect your order from our warehouse at no charge.</p>" +
            "<h3>Returns</h3><p>Unopened and unused products can be returned within 14 days. Cut-to-size and mixed items cannot be returned.</p>",
            "الشحن والإرجاع",
            "<h3>التوصيل</h3><p>تُجهّز الطلبات خلال 24 ساعة. تُوصَّل المواد الثقيلة (الإسمنت والبلوك والحديد والرمل) بالشاحنات إلى موقعك، وتُشحن القطع الصغيرة بشركات التوصيل.</p>" +
            "<h3>الاستلام من المتجر</h3><p>اختر <em>الاستلام من المتجر</em> عند إتمام الطلب لتستلم طلبك من مستودعنا دون رسوم.</p>" +
            "<h3>الإرجاع</h3><p>يمكن إرجاع المنتجات غير المفتوحة وغير المستعملة خلال 14 يومًا. لا تُرجع المنتجات المقطوعة حسب الطلب أو المخلوطة.</p>");

        await SetTopicAsync("ConditionsOfUse",
            "Conditions of use",
            "<p>By using BuildMart you agree to provide accurate information when ordering, to pay for the goods you purchase, and to use the site lawfully. " +
            "Prices and availability can change without notice. Product images are illustrative.</p>",
            "شروط الاستخدام",
            "<p>باستخدامك BuildMart فإنك توافق على تقديم معلومات صحيحة عند الطلب ودفع ثمن المشتريات واستخدام الموقع بشكل قانوني. " +
            "قد تتغير الأسعار والتوفر دون إشعار مسبق. صور المنتجات توضيحية.</p>");

        await SetTopicAsync("PrivacyInfo",
            "Privacy notice",
            "<p>We only collect the information needed to process your orders (name, address, phone and e-mail). We never sell your data. " +
            "Messages you send to BuildBot are processed on our own server and are not shared with third parties.</p>",
            "إشعار الخصوصية",
            "<p>نجمع فقط المعلومات اللازمة لمعالجة طلباتك (الاسم والعنوان والهاتف والبريد الإلكتروني) ولا نبيع بياناتك أبدًا. " +
            "تُعالج الرسائل التي ترسلها إلى BuildBot على خادمنا الخاص ولا تُشارك مع أي طرف ثالث.</p>");
    }

    #endregion
}
