using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace CommUnity.Services;

public sealed class ArticleImageService
{
    private static readonly ConcurrentDictionary<string, string?> Cache = new();
    private readonly HttpClient _httpClient;

    public ArticleImageService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient();
        if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
        {
            _httpClient.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("Mozilla", "5.0"));
        }
        if (!_httpClient.DefaultRequestHeaders.Accept.Any())
        {
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("text/html"));
        }
        if (_httpClient.Timeout == TimeSpan.FromSeconds(100))
        {
            _httpClient.Timeout = TimeSpan.FromSeconds(10);
        }
    }

    public async Task<string?> GetArticleImageUrlAsync(
        string? articleUrl,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(articleUrl) ||
            !Uri.TryCreate(articleUrl, UriKind.Absolute, out var baseUri))
        {
            return null;
        }

        var cacheKey = baseUri.AbsoluteUri;
        if (Cache.TryGetValue(cacheKey, out var cachedUrl) && !string.IsNullOrWhiteSpace(cachedUrl))
        {
            return cachedUrl;
        }

        try
        {
            using var response = await _httpClient.GetAsync(
                baseUri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var finalUri = response.RequestMessage?.RequestUri ?? baseUri;
            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            var rawImageUrl = ExtractImageFromHtml(html);
            var resolvedUrl = ResolveImageUrl(finalUri, rawImageUrl);

            if (!string.IsNullOrWhiteSpace(resolvedUrl))
            {
                Cache[cacheKey] = resolvedUrl;
            }

            return resolvedUrl;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static string? ExtractImageFromHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return null;

        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        // 1. Open Graph og:image
        var ogImage = doc.DocumentNode
            .SelectSingleNode("//meta[@property='og:image' or @name='og:image']")
            ?.GetAttributeValue("content", null);

        if (!string.IsNullOrWhiteSpace(ogImage))
            return ogImage.Trim();

        // 2. Twitter Card twitter:image
        var twitterImage = doc.DocumentNode
            .SelectSingleNode("//meta[@name='twitter:image' or @property='twitter:image']")
            ?.GetAttributeValue("content", null);

        if (!string.IsNullOrWhiteSpace(twitterImage))
            return twitterImage.Trim();

        // 3. Fallback: article <img> checking src, data-src, data-lazy-src
        var imgs = doc.DocumentNode.SelectNodes("//img");
        if (imgs != null)
        {
            foreach (var img in imgs)
            {
                var src = (img.GetAttributeValue("src", null)
                    ?? img.GetAttributeValue("data-src", null)
                    ?? img.GetAttributeValue("data-lazy-src", null))?.Trim();

                if (string.IsNullOrWhiteSpace(src) ||
                    src.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
                    src.Contains(".svg", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var lower = src.ToLowerInvariant();
                if (lower.Contains("logo") || lower.Contains("icon") || lower.Contains("avatar") || lower.Contains("sprite"))
                    continue;

                return src;
            }
        }

        // 4. Regex fallback handling both attribute orders
        var match = Regex.Match(
            html,
            @"<meta\b[^>]*(?:(?:property|name)\s*=\s*[""'](?:og:image|twitter:image)[""'][^>]*content\s*=\s*[""']([^""']+)[""']|content\s*=\s*[""']([^""']+)[""'][^>]*(?:property|name)\s*=\s*[""'](?:og:image|twitter:image)[""'])",
            RegexOptions.IgnoreCase);

        if (match.Success)
        {
            var val = !string.IsNullOrWhiteSpace(match.Groups[1].Value)
                ? match.Groups[1].Value
                : match.Groups[2].Value;
            return val.Trim();
        }

        return null;
    }

    private static string? ResolveImageUrl(Uri baseUri, string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
            return null;

        var decoded = System.Net.WebUtility.HtmlDecode(rawUrl).Trim();

        if (decoded.StartsWith("//"))
            decoded = $"{baseUri.Scheme}:{decoded}";

        if (Uri.TryCreate(decoded, UriKind.Absolute, out var absoluteUri) &&
            (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps))
        {
            return absoluteUri.AbsoluteUri;
        }

        if (Uri.TryCreate(baseUri, decoded, out var combinedUri) &&
            (combinedUri.Scheme == Uri.UriSchemeHttp || combinedUri.Scheme == Uri.UriSchemeHttps))
        {
            return combinedUri.AbsoluteUri;
        }

        return null;
    }
}