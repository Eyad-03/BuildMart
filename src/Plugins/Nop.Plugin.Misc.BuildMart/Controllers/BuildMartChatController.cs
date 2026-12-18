using Microsoft.AspNetCore.Http;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Nop.Core;
using Nop.Services.Catalog;
using Nop.Services.Directory;
using Nop.Services.Helpers;
using Nop.Plugin.Misc.BuildMart.Services;
using Nop.Services.Logging;
using Nop.Services.Media;
using Nop.Web.Controllers;

namespace Nop.Plugin.Misc.BuildMart.Controllers;

/// <summary>
/// Public endpoint of the BuildMart AI shopping assistant (streams newline-delimited JSON)
/// </summary>
public class BuildMartChatController : BasePublicController
{
    private static readonly ConcurrentDictionary<string, Queue<DateTime>> _hits = new();
    private static readonly SemaphoreSlim _gpu = new(2, 2);

    private readonly BuildMartSettings _settings;
    private readonly ILogger _logger;
    private readonly IPictureService _pictureService;
    private readonly OllamaChatService _chat;
    private readonly IWebHelper _webHelper;
    private readonly ICurrencyService _currencyService;
    private readonly IWorkContext _workContext;
    private readonly ICompareProductsService _compareProductsService;

    private static readonly ConcurrentDictionary<string, string> _compareCache = new();

    public BuildMartChatController(BuildMartSettings settings, ILogger logger, IPictureService pictureService,
        OllamaChatService chat, IWebHelper webHelper, ICurrencyService currencyService, IWorkContext workContext,
        ICompareProductsService compareProductsService)
    {
        _compareProductsService = compareProductsService;
        _settings = settings;
        _logger = logger;
        _pictureService = pictureService;
        _chat = chat;
        _webHelper = webHelper;
        _currencyService = currencyService;
        _workContext = workContext;
    }

    private async Task Write(object value)
    {
        await Response.WriteAsync(JsonSerializer.Serialize(value) + "\n", Encoding.UTF8);
        await Response.Body.FlushAsync();
    }

    private bool RateLimited()
    {
        var key = _webHelper.GetCurrentIpAddress() ?? "unknown";
        var queue = _hits.GetOrAdd(key, _ => new Queue<DateTime>());
        lock (queue)
        {
            var now = DateTime.UtcNow;
            while (queue.Count > 0 && now - queue.Peek() > TimeSpan.FromMinutes(1))
                queue.Dequeue();
            if (queue.Count >= 20)
                return true;
            queue.Enqueue(now);
            return false;
        }
    }

    /// <summary>
    /// AI recommendation for the "compare products" page: which of the compared products is the best choice.
    /// The products come from the shopper's own compare list (nothing is taken from the request body).
    /// </summary>
    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task CompareRecommendation()
    {
        Response.ContentType = "application/x-ndjson; charset=utf-8";
        Response.Headers["Cache-Control"] = "no-store";
        HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

        var language = await _workContext.GetWorkingLanguageAsync();
        var arabic = language.Rtl || string.Equals(language.UniqueSeoCode, "ar", StringComparison.OrdinalIgnoreCase);

        if (!_settings.ChatEnabled)
        {
            await Write(new { error = arabic ? "المساعد الذكي غير مفعّل حاليًا." : "The assistant is currently disabled." });
            return;
        }

        if (RateLimited())
        {
            await Write(new { error = arabic ? "طلبات كثيرة خلال وقت قصير، حاول بعد قليل." : "Too many requests in a short time, please try again in a moment." });
            return;
        }

        var ct = HttpContext.RequestAborted;
        var acquired = false;
        try
        {
            var kb = await _chat.Knowledge.GetSnapshotAsync();
            var compared = new List<KbProduct>();
            foreach (var product in await _compareProductsService.GetComparedProductsAsync())
            {
                var item = kb.Products.FirstOrDefault(p => p.Id == product.Id);
                if (item != null)
                    compared.Add(item);
            }

            if (compared.Count < 2)
            {
                await Write(new
                {
                    notice = arabic ? "أضف منتجين على الأقل إلى المقارنة للحصول على توصية الذكاء الاصطناعي."
                                    : "Add at least two products to the comparison to get an AI recommendation."
                });
                return;
            }

            if (compared.Select(p => p.CategoryEn).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 1 || string.IsNullOrEmpty(compared[0].CategoryEn))
            {
                await Write(new
                {
                    notice = arabic ? "توصية الذكاء الاصطناعي متاحة عند مقارنة منتجات من الفئة نفسها فقط."
                                    : "The AI recommendation is available only when you compare products from the same category."
                });
                return;
            }

            var currency = await _workContext.GetWorkingCurrencyAsync();
            var rate = (await _currencyService.ConvertFromPrimaryStoreCurrencyAsync(1000m, currency)) / 1000m;
            var price = new PriceFormat(rate, currency.CurrencyCode);

            var key = string.Join('|', arabic ? "ar" : "en", currency.CurrencyCode, kb.LoadedUtc.Ticks,
                string.Join(',', compared.Select(p => p.Id).OrderBy(id => id)));
            if (_compareCache.TryGetValue(key, out var cached))
            {
                await Write(new { d = cached });
                await Write(new { done = true });
                return;
            }

            acquired = await _gpu.WaitAsync(TimeSpan.FromSeconds(90), ct);
            if (!acquired)
            {
                await Write(new { error = arabic ? "المساعد مشغول حاليًا، حاول مرة أخرى بعد لحظات." : "The assistant is busy right now, please try again shortly." });
                return;
            }

            var prompt = _chat.ComparePrompt(_chat.Knowledge.BuildCompareData(compared, price, arabic), arabic);
            var request = new ChatRequest
            {
                Message = arabic ? "قارن بين هذه المنتجات وأخبرني أيها الأفضل." : "Compare these products and tell me which one is the best choice."
            };

            var answer = new StringBuilder();
            await foreach (var piece in _chat.StreamAsync(prompt, request, ct))
            {
                answer.Append(piece);
                await Write(new { d = piece });
            }

            if (answer.Length > 0)
            {
                if (_compareCache.Count > 200)
                    _compareCache.Clear();
                _compareCache[key] = answer.ToString();
            }

            await Write(new { done = true });
        }
        catch (OperationCanceledException)
        {
            //client left the page or the request timed out
        }
        catch (Exception exception)
        {
            await _logger.ErrorAsync("BuildMart compare recommendation failed: " + exception.Message, exception);
            await Write(new
            {
                error = arabic
                    ? "تعذّر الوصول إلى المساعد الذكي الآن. تأكد من تشغيل Ollama ثم حاول مجددًا."
                    : "The AI assistant is not reachable right now. Please make sure Ollama is running and try again."
            });
        }
        finally
        {
            if (acquired)
                _gpu.Release();
        }
    }

    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task Chat([FromBody] ChatRequest request)
    {
        Response.ContentType = "application/x-ndjson; charset=utf-8";
        Response.Headers["Cache-Control"] = "no-store";
        HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

        var message = (request?.Message ?? string.Empty).Trim();
        var arabic = ProductKnowledge.ContainsArabic(message);

        if (!_settings.ChatEnabled)
        {
            await Write(new { error = arabic ? "المساعد الذكي غير مفعّل حاليًا." : "The assistant is currently disabled." });
            return;
        }

        if (message.Length == 0)
        {
            await Write(new { error = arabic ? "اكتب سؤالك أولًا." : "Please type your question first." });
            return;
        }

        if (message.Length > 600)
            request.Message = message = message[..600];

        if (RateLimited())
        {
            await Write(new { error = arabic ? "رسائل كثيرة خلال وقت قصير، حاول بعد قليل." : "Too many messages in a short time, please try again in a moment." });
            return;
        }

        var ct = HttpContext.RequestAborted;
        var acquired = false;
        try
        {
            acquired = await _gpu.WaitAsync(TimeSpan.FromSeconds(90), ct);
            if (!acquired)
            {
                await Write(new { error = arabic ? "المساعد مشغول حاليًا، حاول مرة أخرى بعد لحظات." : "The assistant is busy right now, please try again shortly." });
                return;
            }

            var knowledge = _chat.Knowledge;
            var kb = await knowledge.GetSnapshotAsync();
            var previousUser = request.History?.LastOrDefault(t => string.Equals(t.Role, "user", StringComparison.OrdinalIgnoreCase))?.Content;
            var relevant = knowledge.Search(kb, message, previousUser, Math.Max(1, _settings.MaxContextProducts));
            var currency = await _workContext.GetWorkingCurrencyAsync();
            var rate = (await _currencyService.ConvertFromPrimaryStoreCurrencyAsync(1000m, currency)) / 1000m;
            var price = new PriceFormat(rate, currency.CurrencyCode);
            var prompt = _chat.SystemPrompt(knowledge.BuildStoreData(kb, relevant, price, arabic), price.Code);

            var answer = new StringBuilder();
            await foreach (var piece in _chat.StreamAsync(prompt, request, ct))
            {
                answer.Append(piece);
                await Write(new { d = piece });
            }

            var mentioned = knowledge.MentionedIn(kb, answer.ToString(), price);
            var cards = new List<object>();
            foreach (var p in mentioned)
            {
                var image = p.PictureId > 0 ? await _pictureService.GetPictureUrlAsync(p.PictureId, 160) : null;
                cards.Add(new
                {
                    name = arabic ? p.NameAr : p.NameEn,
                    price = price.Money(p.Price),
                    oldPrice = p.OldPrice > p.Price ? price.Money(p.OldPrice) : null,
                    url = "/" + p.Slug,
                    image
                });
            }

            await Write(new { done = true, cards });
        }
        catch (OperationCanceledException)
        {
            //client closed the chat or the request timed out
        }
        catch (Exception exception)
        {
            await _logger.ErrorAsync("BuildMart chat failed: " + exception.Message, exception);
            if (!Response.HasStarted || true)
                await Write(new
                {
                    error = arabic
                        ? "تعذّر الوصول إلى المساعد الذكي الآن. تأكد من تشغيل Ollama ثم حاول مجددًا."
                        : "The AI assistant is not reachable right now. Please make sure Ollama is running and try again."
                });
        }
        finally
        {
            if (acquired)
                _gpu.Release();
        }
    }
}
