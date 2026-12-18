using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Localization;
using Nop.Services.Catalog;
using Nop.Services.Discounts;
using Nop.Services.Localization;
using Nop.Services.Seo;

namespace Nop.Plugin.Misc.BuildMart.Services;

/// <summary>
/// One catalogue product prepared for retrieval (both languages are kept so Arabic and English questions work)
/// </summary>
/// <summary>Converts the primary-currency price of the catalogue to the shopper's currency</summary>
public sealed record PriceFormat(decimal Rate, string Code)
{
    public decimal Convert(decimal price) => Math.Round(price * Rate, 2, MidpointRounding.AwayFromZero);

    public string Money(decimal price) => Convert(price).ToString("0.##", CultureInfo.InvariantCulture) + " " + Code;

    public IEnumerable<string> Numbers(decimal price)
    {
        var v = Convert(price);
        yield return v.ToString("0.##", CultureInfo.InvariantCulture);
        yield return v.ToString("0.00", CultureInfo.InvariantCulture);
    }
}

public class KbProduct
{
    public int Id { get; set; }
    public string Sku { get; set; }
    public string NameEn { get; set; }
    public string NameAr { get; set; }
    public string ShortEn { get; set; }
    public string ShortAr { get; set; }
    public List<string> FeaturesEn { get; set; } = new();
    public List<string> FeaturesAr { get; set; } = new();
    public decimal Price { get; set; }
    public decimal OldPrice { get; set; }
    public string CategoryEn { get; set; }
    public string CategoryAr { get; set; }
    public int Stock { get; set; }
    public string Slug { get; set; }
    public int PictureId { get; set; }
    public HashSet<string> NameTokens { get; set; } = new();
    public HashSet<string> AllTokens { get; set; } = new();
    public string NormNameEn { get; set; }
    public string NormNameAr { get; set; }
}

public class KbCategory
{
    public string NameEn { get; set; }
    public string NameAr { get; set; }
    public int Count { get; set; }
    public decimal Min { get; set; }
    public decimal Max { get; set; }
}

public class KbSnapshot
{
    public DateTime LoadedUtc { get; set; }
    public List<KbProduct> Products { get; set; } = new();
    public List<KbCategory> Categories { get; set; } = new();
    public List<string> Vouchers { get; set; } = new();
}

/// <summary>
/// Reads the published catalogue, keeps a cached snapshot and finds the products most relevant to a question
/// </summary>
public class ProductKnowledge
{
    private static readonly SemaphoreSlim _lock = new(1, 1);
    private static KbSnapshot _snapshot;
    private static readonly TimeSpan _ttl = TimeSpan.FromMinutes(5);

    private static readonly HashSet<string> _stop = new(StringComparer.Ordinal)
    {
        "the", "a", "an", "of", "for", "and", "or", "is", "are", "do", "does", "you", "your", "have", "has", "what", "which", "how", "much", "many",
        "me", "my", "i", "in", "to", "with", "on", "any", "can", "it", "this", "that", "about", "tell", "show", "need", "want", "please", "best", "good",
        "من", "في", "على", "عن", "هل", "ما", "ماذا", "كم", "لدي", "عندكم", "عندك", "بدي", "شو", "ايش", "اريد", "يوجد", "لو", "او", "و", "الى", "هذا", "هذه", "ذلك",
        "انا", "لي", "لك", "عن", "مع", "كيف", "اي", "افضل", "سعر", "اسعار", "ثمن", "كام", "قديش", "بكم", "اعطني", "اعرض", "عرض", "معلومات", "احتاج", "محتاج"
    };

    private readonly ICategoryService _categoryService;
    private readonly IDiscountService _discountService;
    private readonly ILocalizationService _localizationService;
    private readonly ILanguageService _languageService;
    private readonly IProductService _productService;
    private readonly IUrlRecordService _urlRecordService;

    public ProductKnowledge(ICategoryService categoryService,
        IDiscountService discountService,
        ILocalizationService localizationService,
        ILanguageService languageService,
        IProductService productService,
        IUrlRecordService urlRecordService)
    {
        _categoryService = categoryService;
        _discountService = discountService;
        _localizationService = localizationService;
        _languageService = languageService;
        _productService = productService;
        _urlRecordService = urlRecordService;
    }

    #region Text helpers

    public static bool ContainsArabic(string text) => !string.IsNullOrEmpty(text) && text.Any(c => c >= 0x0600 && c <= 0x06FF);

    public static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        foreach (var ch0 in text.Normalize(NormalizationForm.FormC))
        {
            var ch = ch0;
            if (ch is >= '\u064B' and <= '\u065F' or '\u0670' or '\u0640')
                continue; //diacritics, tatweel
            ch = ch switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ى' or 'ئ' => 'ي',
                'ة' => 'ه',
                'ؤ' => 'و',
                _ => ch
            };
            sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : ' ');
        }

        return sb.ToString();
    }

    public static List<string> Tokens(string text, bool dropStopWords = true)
    {
        var result = new List<string>();
        foreach (var raw in Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var t = raw;
            if (t.Length > 4 && t.StartsWith("ال"))
                t = t[2..];
            else if (t.Length > 3 && t.StartsWith("وال"))
                t = t[3..];
            if (t.Length > 3 && t.EndsWith("s") && !t.EndsWith("ss"))
                t = t[..^1];
            if (dropStopWords && (_stop.Contains(t) || _stop.Contains(raw)))
                continue;
            if (t.Length == 1 && !char.IsDigit(t[0]))
                continue;
            result.Add(t);
        }

        return result;
    }

    private static List<string> ListItems(string html)
    {
        if (string.IsNullOrEmpty(html))
            return new List<string>();
        return Regex.Matches(html, "<li>(.*?)</li>", RegexOptions.Singleline)
            .Select(m => Regex.Replace(m.Groups[1].Value, "<.*?>", string.Empty).Trim())
            .Where(s => s.Length > 0).ToList();
    }

    #endregion

    #region Snapshot

    public async Task<KbSnapshot> GetSnapshotAsync()
    {
        var snapshot = _snapshot;
        if (snapshot != null && DateTime.UtcNow - snapshot.LoadedUtc < _ttl)
            return snapshot;

        await _lock.WaitAsync();
        try
        {
            if (_snapshot != null && DateTime.UtcNow - _snapshot.LoadedUtc < _ttl)
                return _snapshot;

            _snapshot = await LoadAsync();
            return _snapshot;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<KbSnapshot> LoadAsync()
    {
        var arabic = (await _languageService.GetAllLanguagesAsync()).FirstOrDefault(l => l.UniqueSeoCode == "ar");
        var arId = arabic?.Id ?? 0;

        string L<T>(T entity, System.Linq.Expressions.Expression<Func<T, string>> selector, int languageId)
            where T : Nop.Core.BaseEntity, ILocalizedEntity
            => _localizationService.GetLocalizedAsync(entity, selector, languageId, true, false).GetAwaiter().GetResult();

        var snapshot = new KbSnapshot { LoadedUtc = DateTime.UtcNow };
        var categories = (await _categoryService.GetAllCategoriesAsync()).ToDictionary(c => c.Id);

        var products = await _productService.SearchProductsAsync(pageSize: int.MaxValue, orderBy: ProductSortingEnum.Position);
        foreach (var p in products)
        {
            var pcs = await _categoryService.GetProductCategoriesByProductIdAsync(p.Id);
            var cat = pcs.Select(pc => categories.GetValueOrDefault(pc.CategoryId)).FirstOrDefault(c => c != null);
            var pictures = await _productService.GetProductPicturesByProductIdAsync(p.Id);
            var full = p.FullDescription;
            var kb = new KbProduct
            {
                Id = p.Id,
                Sku = p.Sku,
                NameEn = p.Name,
                NameAr = arId > 0 ? L(p, x => x.Name, arId) : p.Name,
                ShortEn = p.ShortDescription,
                ShortAr = arId > 0 ? L(p, x => x.ShortDescription, arId) : p.ShortDescription,
                FeaturesEn = ListItems(full),
                FeaturesAr = ListItems(arId > 0 ? L(p, x => x.FullDescription, arId) : full),
                Price = p.Price,
                OldPrice = p.OldPrice,
                CategoryEn = cat?.Name ?? string.Empty,
                CategoryAr = cat == null ? string.Empty : (arId > 0 ? L(cat, x => x.Name, arId) : cat.Name),
                Stock = p.ManageInventoryMethodId == 0 ? 999 : Math.Max(0, p.StockQuantity),
                Slug = await _urlRecordService.GetSeNameAsync(p),
                PictureId = pictures.FirstOrDefault()?.PictureId ?? 0
            };

            kb.NormNameEn = string.Join(' ', Tokens(kb.NameEn, false));
            kb.NormNameAr = string.Join(' ', Tokens(kb.NameAr, false));
            foreach (var t in Tokens(kb.NameEn).Concat(Tokens(kb.NameAr)))
                kb.NameTokens.Add(t);
            var blob = string.Join(' ', kb.NameEn, kb.NameAr, kb.ShortEn, kb.ShortAr, kb.CategoryEn, kb.CategoryAr, kb.Sku,
                string.Join(' ', kb.FeaturesEn), string.Join(' ', kb.FeaturesAr), p.MetaKeywords,
                arId > 0 ? L(p, x => x.MetaKeywords, arId) : string.Empty);
            foreach (var t in Tokens(blob))
                kb.AllTokens.Add(t);
            snapshot.Products.Add(kb);
        }

        snapshot.Categories = snapshot.Products.GroupBy(p => p.CategoryEn).Where(g => g.Key.Length > 0)
            .Select(g => new KbCategory
            {
                NameEn = g.Key,
                NameAr = g.First().CategoryAr,
                Count = g.Count(),
                Min = g.Min(x => x.Price),
                Max = g.Max(x => x.Price)
            }).ToList();

        foreach (var d in await _discountService.GetAllDiscountsAsync(showHidden: false, isActive: true))
            if (d.RequiresCouponCode && !string.IsNullOrEmpty(d.CouponCode))
                snapshot.Vouchers.Add($"{d.CouponCode}: {d.Name}");

        return snapshot;
    }

    #endregion

    #region Retrieval

    /// <summary>
    /// Finds the products most relevant to the question (the previous question is used for short follow-ups)
    /// </summary>
    public List<KbProduct> Search(KbSnapshot kb, string message, string previousUserMessage, int take)
    {
        var current = Tokens(message);
        var query = current.ToDictionary(t => t, _ => 1.0);
        if (!string.IsNullOrWhiteSpace(previousUserMessage) && current.Count <= 3)
            foreach (var t in Tokens(previousUserMessage))
                query.TryAdd(t, 0.5);

        if (query.Count == 0)
            return new List<KbProduct>();

        var skuHit = Regex.Matches(message ?? string.Empty, @"\b[A-Za-z]{2}-\d{3}\b").Select(m => m.Value.ToUpperInvariant()).ToHashSet();

        var scored = new List<(KbProduct product, double score)>();
        foreach (var p in kb.Products)
        {
            double score = skuHit.Contains((p.Sku ?? string.Empty).ToUpperInvariant()) ? 50 : 0;
            foreach (var (token, weight) in query)
            {
                double s = 0;
                if (p.NameTokens.Contains(token))
                    s = 6;
                else if (token.Length >= 3 && (p.NormNameEn.Contains(token) || p.NormNameAr.Contains(token)))
                    s = 3;
                else if (p.AllTokens.Contains(token))
                    s = 2;
                else if (token.Length >= 4 && p.AllTokens.Any(t => t.Length >= 4 && (t.StartsWith(token) || token.StartsWith(t))))
                    s = 1;
                score += s * weight;
            }

            if (score > 0)
                scored.Add((p, score));
        }

        return scored.OrderByDescending(x => x.score).ThenBy(x => x.product.Price).Take(take).Select(x => x.product).ToList();
    }

    /// <summary>
    /// Products mentioned in the assistant's answer (shown as cards under the answer): the answer contains the product
    /// SKU or most of the words of its name together with its price (or the complete name)
    /// </summary>
    public List<KbProduct> MentionedIn(KbSnapshot kb, string answer, PriceFormat price, int take = 4)
    {
        var answerTokens = new HashSet<string>(Tokens(answer));
        var norm = " " + string.Join(' ', Tokens(answer, false)) + " ";
        var list = new List<(KbProduct p, int pos)>();
        foreach (var p in kb.Products)
        {
            var pos = -1;
            if (!string.IsNullOrEmpty(p.Sku))
                pos = answer.IndexOf(p.Sku, StringComparison.OrdinalIgnoreCase);

            if (pos < 0)
            {
                var hasPrice = price.Numbers(p.Price).Any(n => Regex.IsMatch(answer, @"(?<![\d.,])" + Regex.Escape(n) + @"(?![\d])"));
                foreach (var name in new[] { p.NormNameEn, p.NormNameAr })
                {
                    var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !_stop.Contains(w)).ToList();
                    if (words.Count == 0)
                        continue;
                    var phrase = norm.IndexOf(" " + name + " ", StringComparison.Ordinal);
                    var ratio = words.Count(w => answerTokens.Contains(w)) / (double)words.Count;
                    if (phrase >= 0 || (hasPrice && ratio >= 0.75))
                    {
                        var first = words.Select(w => norm.IndexOf(" " + w, StringComparison.Ordinal)).Where(i => i >= 0).DefaultIfEmpty(0).Min();
                        pos = pos < 0 ? Math.Max(0, phrase >= 0 ? phrase : first) : Math.Min(pos, Math.Max(0, phrase >= 0 ? phrase : first));
                    }
                }
            }

            if (pos >= 0)
                list.Add((p, pos));
        }

        return list.OrderBy(x => x.pos).Take(take).Select(x => x.p).ToList();
    }

    #endregion

    #region Prompt

    /// <summary>
    /// Facts about the products the shopper put in the "compare products" list (the only data the model may use)
    /// </summary>
    public string BuildCompareData(List<KbProduct> compared, PriceFormat price, bool arabic)
    {
        string Name(KbProduct p) => arabic ? p.NameAr : p.NameEn;
        var sb = new StringBuilder();
        sb.AppendLine("=== COMPARED PRODUCTS (BuildMart) ===");
        sb.AppendLine($"Currency: {price.Code}. Category of all products: {(arabic ? compared[0].CategoryAr : compared[0].CategoryEn)}.");
        sb.AppendLine($"Answer language: {(arabic ? "Arabic" : "English")}. Write product names exactly as they appear below.");
        sb.AppendLine();
        foreach (var p in compared)
        {
            sb.AppendLine($"* {Name(p)} [SKU {p.Sku}]");
            sb.AppendLine($"  Price: {price.Money(p.Price)}" + (p.OldPrice > p.Price ? $" (was {price.Money(p.OldPrice)}, on sale)" : string.Empty));
            sb.AppendLine($"  Stock: {(p.Stock > 0 ? $"in stock ({p.Stock} units)" : "out of stock")}");
            sb.AppendLine($"  About: {(arabic ? p.ShortAr : p.ShortEn)}");
            sb.AppendLine($"  Features: {string.Join("; ", arabic ? p.FeaturesAr : p.FeaturesEn)}");
        }

        sb.AppendLine("=== END OF COMPARED PRODUCTS ===");
        return sb.ToString();
    }

    public string BuildStoreData(KbSnapshot kb, List<KbProduct> relevant, PriceFormat price, bool arabic)
    {
        //only one language is sent to the model: it is shorter, faster and the answer uses the product names the shopper reads in the store
        string Name(KbProduct p) => arabic ? p.NameAr : p.NameEn;
        var sb = new StringBuilder();
        sb.AppendLine("=== STORE DATA (BuildMart) ===");
        sb.AppendLine($"Currency: {price.Code}. Delivery: heavy items by truck, small items by courier, free pick-up from the warehouse. Orders prepared within 24 hours. Returns accepted for unopened items within 14 days. Payment: checkout offers the available payment methods; vouchers are entered in the cart.");
        sb.AppendLine($"Answer language: {(arabic ? "Arabic" : "English")}. Write product names exactly as they appear below.");
        sb.AppendLine();
        sb.AppendLine("CATEGORIES:");
        foreach (var c in kb.Categories)
            sb.AppendLine($"- {(arabic ? c.NameAr : c.NameEn)}: {c.Count} products, prices {price.Money(c.Min)} to {price.Money(c.Max)}");
        sb.AppendLine();
        sb.AppendLine("VOUCHERS (enter the code in the shopping cart):");
        foreach (var v in kb.Vouchers)
            sb.AppendLine("- " + v);
        sb.AppendLine();

        if (relevant.Count > 0)
        {
            sb.AppendLine("MOST RELEVANT PRODUCTS (full details):");
            foreach (var p in relevant)
            {
                sb.AppendLine($"* {Name(p)} [SKU {p.Sku}]");
                sb.AppendLine($"  Category: {(arabic ? p.CategoryAr : p.CategoryEn)}");
                sb.AppendLine($"  Price: {price.Money(p.Price)}" + (p.OldPrice > p.Price ? $" (was {price.Money(p.OldPrice)}, on sale)" : string.Empty));
                sb.AppendLine($"  Stock: {(p.Stock > 0 ? $"in stock ({p.Stock} units)" : "out of stock")}");
                sb.AppendLine($"  About: {(arabic ? p.ShortAr : p.ShortEn)}");
                sb.AppendLine($"  Features: {string.Join("; ", arabic ? p.FeaturesAr : p.FeaturesEn)}");
            }

            sb.AppendLine();
        }

        sb.AppendLine("FULL PRODUCT LIST (SKU | name | price):");
        foreach (var p in kb.Products)
            sb.AppendLine($"{p.Sku} | {Name(p)} | {price.Money(p.Price)}");
        sb.AppendLine("=== END OF STORE DATA ===");
        return sb.ToString();
    }

    #endregion
}
