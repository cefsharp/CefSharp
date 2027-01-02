// Copyright © 2027 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CefSharp.Handler;
using CefSharp.OffScreen;
using Xunit;

namespace CefSharp.Test.CookieManager
{
    [Collection(CefSharpFixtureCollection.Key)]
    public class CookieAccessFilterTests
    {
        [Fact]
        public Task ShouldAllowCookies()
        {
            return AssertCookieAccessAsync(returnFilter: true, allowSend: true, allowSave: true);
        }

        [Fact]
        public Task ShouldBlockSendingCookies()
        {
            return AssertCookieAccessAsync(returnFilter: true, allowSend: false, allowSave: true);
        }

        [Fact]
        public Task ShouldBlockSavingCookies()
        {
            return AssertCookieAccessAsync(returnFilter: true, allowSend: true, allowSave: false);
        }

        [Fact]
        public Task ShouldAllowCookiesWithoutFilter()
        {
            return AssertCookieAccessAsync(returnFilter: false, allowSend: true, allowSave: true);
        }

        private static async Task AssertCookieAccessAsync(bool returnFilter, bool allowSend, bool allowSave)
        {
            var state = new CookieAccessState(returnFilter, allowSend, allowSave);
            var schemeHandlerFactory = new CookieAccessSchemeHandlerFactory(state);

            using (var requestContext = new RequestContext())
            using (var browser = new ChromiumWebBrowser(string.Empty, requestContext: requestContext,
                useLegacyRenderHandler: false))
            {
                Assert.True(requestContext.RegisterSchemeHandlerFactory("https", CookieAccessSchemeHandlerFactory.Host,
                    schemeHandlerFactory));

                browser.RequestHandler = new CookieAccessRequestHandler(state);

                var response = await browser.LoadUrlAsync(CookieAccessSchemeHandlerFactory.FirstUrl);

                Assert.True(response.Success);
                Assert.Equal(200, response.HttpStatusCode);

                var documentCookies = await browser.EvaluateScriptAsync<string>("document.cookie");
                AssertCookiesEqual(GetExpectedDocumentCookies(allowSave), documentCookies);

                var storedCookies = await requestContext.GetCookieManagerAsync();
                var cookiesAfterFirstRequest = await storedCookies.VisitUrlCookiesAsync(
                    CookieAccessSchemeHandlerFactory.FirstUrl, includeHttpOnly: false);

                AssertCookiesEqual(GetExpectedDocumentCookies(allowSave), cookiesAfterFirstRequest);

                response = await browser.LoadUrlAsync(CookieAccessSchemeHandlerFactory.SecondUrl);

                Assert.True(response.Success);
                Assert.Equal(200, response.HttpStatusCode);

                documentCookies = await browser.EvaluateScriptAsync<string>("document.cookie");
                AssertCookiesEqual(GetExpectedDocumentCookies(allowSave), documentCookies);

                var cookiesAfterSecondRequest = await storedCookies.VisitUrlCookiesAsync(
                    CookieAccessSchemeHandlerFactory.SecondUrl, includeHttpOnly: false);

                AssertCookiesEqual(GetExpectedDocumentCookies(allowSave), cookiesAfterSecondRequest);
                AssertCookiesEqual(GetExpectedSentCookies(allowSend, allowSave),
                    state.GetRequestCookie(CookieAccessSchemeHandlerFactory.SecondUrl));

                Assert.Equal(2, state.GetFilterCount);
                Assert.Equal(returnFilter ? 1 : 0, state.SaveCookies.Count);
                Assert.Equal(returnFilter ? (allowSave ? 2 : 1) : 0, state.SendCookies.Count);
                AssertCookiesEqual(returnFilter ? GetExpectedDocumentCookies(allowSave) : Array.Empty<string>(),
                    state.SendCookies);
                Assert.All(state.Callbacks, callback => Assert.Null(callback.Error));
                Assert.Empty(state.UnexpectedRequests);

                if (returnFilter)
                {
                    Assert.Equal("name_net=value_net", state.SaveCookies.Single());
                }
            }
        }

        private static string[] GetExpectedDocumentCookies(bool allowSave)
        {
            return allowSave
                ? new[] { "name_js=value_js", "name_net=value_net" }
                : new[] { "name_js=value_js" };
        }

        private static string[] GetExpectedSentCookies(bool allowSend, bool allowSave)
        {
            if (!allowSend)
            {
                return Array.Empty<string>();
            }

            return GetExpectedDocumentCookies(allowSave);
        }

        private static void AssertCookiesEqual(IEnumerable<string> expected, string actual)
        {
            var actualCookies = (actual ?? string.Empty)
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(cookie => cookie.Trim())
                .Where(cookie => cookie.Length > 0);

            Assert.Equal(expected.OrderBy(cookie => cookie), actualCookies.OrderBy(cookie => cookie));
        }

        private static void AssertCookiesEqual(IEnumerable<string> expected, IEnumerable<string> actual)
        {
            Assert.Equal(expected.OrderBy(cookie => cookie), actual.OrderBy(cookie => cookie));
        }

        private static void AssertCookiesEqual(IEnumerable<string> expected, IEnumerable<Cookie> actual)
        {
            Assert.Equal(expected.OrderBy(cookie => cookie),
                actual.Select(cookie => cookie.Name + "=" + cookie.Value).OrderBy(cookie => cookie));
        }

        private sealed class CookieAccessState : CookieAccessFilter
        {
            private readonly ConcurrentDictionary<string, string> requestCookies =
                new ConcurrentDictionary<string, string>();
            private int getFilterCount;

            public CookieAccessState(bool returnFilter, bool allowSend, bool allowSave)
            {
                ReturnFilter = returnFilter;
                AllowSend = allowSend;
                AllowSave = allowSave;
            }

            public bool ReturnFilter { get; }
            public bool AllowSend { get; }
            public bool AllowSave { get; }
            public int GetFilterCount => getFilterCount;
            public ConcurrentBag<string> SendCookies { get; } = new ConcurrentBag<string>();
            public ConcurrentBag<string> SaveCookies { get; } = new ConcurrentBag<string>();
            public ConcurrentBag<CallbackInfo> Callbacks { get; } = new ConcurrentBag<CallbackInfo>();
            public ConcurrentBag<string> UnexpectedRequests { get; } = new ConcurrentBag<string>();

            public void GetCookieAccessFilter()
            {
                Interlocked.Increment(ref getFilterCount);
            }

            public void RecordRequest(string url, string cookie)
            {
                if (!requestCookies.TryAdd(url, cookie ?? string.Empty))
                {
                    UnexpectedRequests.Add("Duplicate request: " + url);
                }
            }

            public string GetRequestCookie(string url)
            {
                string cookie;
                if (!requestCookies.TryGetValue(url, out cookie))
                {
                    UnexpectedRequests.Add("Missing request: " + url);
                    return string.Empty;
                }

                return cookie;
            }

            protected override bool CanSendCookie(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame,
                IRequest request, Cookie cookie)
            {
                SendCookies.Add(cookie.Name + "=" + cookie.Value);
                Callbacks.Add(CallbackInfo.Create(chromiumWebBrowser, browser, frame, request, null, cookie));

                return AllowSend;
            }

            protected override bool CanSaveCookie(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame,
                IRequest request, IResponse response, Cookie cookie)
            {
                SaveCookies.Add(cookie.Name + "=" + cookie.Value);
                Callbacks.Add(CallbackInfo.Create(chromiumWebBrowser, browser, frame, request, response, cookie));

                return AllowSave;
            }
        }

        private sealed class CookieAccessRequestHandler : RequestHandler
        {
            private readonly CookieAccessState state;

            public CookieAccessRequestHandler(CookieAccessState state)
            {
                this.state = state;
            }

            protected override IResourceRequestHandler GetResourceRequestHandler(IWebBrowser chromiumWebBrowser,
                IBrowser browser, IFrame frame, IRequest request, bool isNavigation, bool isDownload,
                string requestInitiator, ref bool disableDefaultHandling)
            {
                if (CookieAccessSchemeHandlerFactory.IsTestUrl(request.Url))
                {
                    return new CookieAccessResourceRequestHandler(state);
                }

                return null;
            }
        }

        private sealed class CookieAccessResourceRequestHandler : ResourceRequestHandler
        {
            private readonly CookieAccessState state;

            public CookieAccessResourceRequestHandler(CookieAccessState state)
            {
                this.state = state;
            }

            protected override ICookieAccessFilter GetCookieAccessFilter(IWebBrowser chromiumWebBrowser,
                IBrowser browser, IFrame frame, IRequest request)
            {
                state.GetCookieAccessFilter();

                return state.ReturnFilter ? state : null;
            }
        }

        private sealed class CookieAccessSchemeHandlerFactory : ISchemeHandlerFactory
        {
            public const string Host = "cookieaccessfilter.test";
            public const string FirstUrl = "https://" + Host + "/first.html";
            public const string SecondUrl = "https://" + Host + "/second.html";

            private const string FirstPage =
                "<html><head><script>document.cookie='name_js=value_js; path=/';</script></head>" +
                "<body>Cookie access test 1</body></html>";
            private const string SecondPage =
                "<html><head><script>void 0;</script></head><body>Cookie access test 2</body></html>";

            private readonly CookieAccessState state;

            public CookieAccessSchemeHandlerFactory(CookieAccessState state)
            {
                this.state = state;
            }

            public static bool IsTestUrl(string url)
            {
                return string.Equals(url, FirstUrl, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(url, SecondUrl, StringComparison.OrdinalIgnoreCase);
            }

            public IResourceHandler Create(IBrowser browser, IFrame frame, string schemeName, IRequest request)
            {
                if (string.Equals(request.Url, FirstUrl, StringComparison.OrdinalIgnoreCase))
                {
                    state.RecordRequest(request.Url, request.GetHeaderByName("Cookie"));

                    var handler = ResourceHandler.FromStream(
                        ResourceHandler.GetMemoryStream(FirstPage, System.Text.Encoding.UTF8, false),
                        autoDisposeStream: true);
                    handler.Headers.Add("Set-Cookie", "name_net=value_net; path=/");

                    return handler;
                }

                if (string.Equals(request.Url, SecondUrl, StringComparison.OrdinalIgnoreCase))
                {
                    state.RecordRequest(request.Url, request.GetHeaderByName("Cookie"));

                    return ResourceHandler.FromString(SecondPage);
                }

                var uri = new Uri(request.Url);
                if (uri.Host != Host || (uri.AbsolutePath != "/" && uri.AbsolutePath != "/favicon.ico"))
                {
                    state.UnexpectedRequests.Add(request.Url);
                }

                return ResourceHandler.FromString(string.Empty, mimeType: "text/plain");
            }
        }

        private sealed class CallbackInfo
        {
            public string Error { get; private set; }

            public static CallbackInfo Create(IWebBrowser chromiumWebBrowser, IBrowser browser, IFrame frame,
                IRequest request, IResponse response, Cookie cookie)
            {
                var info = new CallbackInfo();

                if (chromiumWebBrowser == null)
                {
                    info.Error = "ChromiumWebBrowser is null";
                }
                else if (browser == null)
                {
                    info.Error = "Browser is null";
                }
                else if (frame == null)
                {
                    info.Error = "Frame is null";
                }
                else if (request == null || request.IsDisposed)
                {
                    info.Error = "Request is null or disposed";
                }
                else if (cookie == null)
                {
                    info.Error = "Cookie is null";
                }
                else if (response == null && cookie.Name == "name_net" &&
                    request.Url == CookieAccessSchemeHandlerFactory.FirstUrl)
                {
                    info.Error = "Response is null";
                }
                else if (!CookieAccessSchemeHandlerFactory.IsTestUrl(request.Url))
                {
                    info.Error = "Unexpected callback URL: " + request.Url;
                }

                return info;
            }
        }
    }
}
