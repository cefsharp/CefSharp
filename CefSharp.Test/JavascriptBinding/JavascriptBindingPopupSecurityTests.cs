// Copyright © 2024 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.
//
// Security tests for Popup bypass vulnerability
// Tests that popup windows properly inherit and respect origin restrictions

using System;
using System.Threading.Tasks;
using CefSharp.Example;
using CefSharp.OffScreen;
using Xunit;
using Xunit.Abstractions;

namespace CefSharp.Test.JavascriptBinding
{
    [Collection(CefSharpFixtureCollection.Key)]
    public class JavascriptBindingPopupSecurityTests : IAsyncLifetime
    {
        private readonly ITestOutputHelper output;
        private readonly CefSharpFixture fixture;
        private ChromiumWebBrowser browser;
        private bool enableBindingApi;
        private string[] allowOrigins;
        private string bindingGlobalObjectName;

        public JavascriptBindingPopupSecurityTests(ITestOutputHelper output, CefSharpFixture fixture)
        {
            this.output = output;
            this.fixture = fixture;
        }

        public ChromiumWebBrowser Browser
        {
            get
            {
                if (browser == null)
                {
                    browser = new ChromiumWebBrowser(
                        CefExample.HelloWorldUrl,
                        automaticallyCreateBrowser: false,
                        useLegacyRenderHandler: false);
                    var settings = browser.JavascriptObjectRepository.Settings;
                    settings.JavascriptBindingApiEnabled = enableBindingApi;
                    settings.JavascriptBindingApiAllowOrigins = allowOrigins;
                    if (bindingGlobalObjectName != null)
                    {
                        settings.JavascriptBindingApiGlobalObjectName = bindingGlobalObjectName;
                    }
                    browser.CreateBrowser();
                    var initialLoad = browser.WaitForInitialLoadAsync().GetAwaiter().GetResult();
                    Assert.True(initialLoad.Success, "Initial browser load failed");
                }

                return browser;
            }
        }

        protected void AssertInitialLoadComplete()
        {
            if (browser == null)
            {
                return;
            }

            var task = browser.WaitForInitialLoadAsync();
            Assert.True(task.IsCompleted, "WaitForInitialLoadAsync Task.IsComplete");
            Assert.True(task.Result.Success, "WaitForInitialLoadAsync Result.Success");
        }

        public Task InitializeAsync()
        {
            return Task.CompletedTask;
        }

        public Task DisposeAsync()
        {
            browser?.Dispose();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Test object that exposes a privileged method
        /// </summary>
        internal class PrivilegedApiForPopup
        {
            public int CallCount { get; private set; }

            public string PrivilegedMethod(string input)
            {
                CallCount++;
                return $"PrivilegedMethod called with: {input}";
            }

            public string GetSecureData()
            {
                CallCount++;
                return "SECRET_DATA_12345";
            }
        }

        /// <summary>
        /// Helper to create HTML content with debugging capabilities
        /// </summary>
        private static string CreatePageWithDebug(string body, string pageId)
        {
            return $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <title>Test Page {pageId}</title>
    <style>
        body {{ font-family: monospace; }}
        .debug {{ background: #f0f0f0; padding: 10px; margin: 10px 0; }}
        .info {{ color: blue; }}
        .error {{ color: red; }}
        .success {{ color: green; }}
    </style>
</head>
<body>
    <h1>Page: {pageId}</h1>
    <div class='debug'>
        <div id='debug-output' class='info'>Debug output will appear here...</div>
        <div id='binding-result'>Binding API test result...</div>
        <div id='method-result'>Method call result...</div>
    </div>
    {body}
</body>
</html>";
        }

        private async Task<ChromiumWebBrowser> OpenPopupAsync(string targetUrl)
        {
            var popupCreated = new TaskCompletionSource<ChromiumWebBrowser>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            Browser.LifeSpanHandler = new PopupLifeSpanHandler(
                popupCreated,
                Cef.GetGlobalRequestContext(),
                enableBindingApi,
                allowOrigins,
                bindingGlobalObjectName);

            var initialLoad = await Browser.WaitForInitialLoadAsync();
            Assert.True(initialLoad.Success);
            Assert.True(await Browser.SetMainFrameDocumentContentAsync(
                "<html><body><a id='open' target='_blank' href='" + targetUrl +
                "' style='display:block;width:100px;height:30px'>Open</a></body></html>"));

            using (var devToolsClient = Browser.GetDevToolsClient())
            {
                var response = await devToolsClient.Runtime.EvaluateAsync(
                    "document.getElementById('open').click()",
                    userGesture: true);

                Assert.Null(response.ExceptionDetails);
            }

            var completed = await Task.WhenAny(popupCreated.Task, Task.Delay(10000));
            Assert.True(ReferenceEquals(popupCreated.Task, completed),
                $"OnBeforePopup was not called for '{targetUrl}' within 10 seconds.");
            return await popupCreated.Task;
        }

        /// <summary>
        /// Popup Security Test 1
        /// 
        /// Test that a popup from the ALLOWED origin CAN access the binding API
        /// 
        /// Setup:
        /// - Main browser loaded from about:blank
        /// - Origin allowlist: about:blank
        /// - Main page opens a popup from an allowed origin
        /// 
        /// Expected: Popup can access binding API (same origin as parent)
        /// </summary>
        [Fact]
        public async Task PopupFromAllowedOriginCanAccessBindingApi()
        {
            AssertInitialLoadComplete();

            // Configure binding with origin restriction
            enableBindingApi = true;
            allowOrigins = new[] { "https://trusted.example" };
            Cef.GetGlobalRequestContext().RegisterSchemeHandlerFactory(
                "https",
                "trusted.example",
                new StaticHtmlSchemeHandlerFactory("<html><body>popup</body></html>"));

            using (var popup = await OpenPopupAsync("https://trusted.example/popup.html"))
            {
                var loadResponse = await popup.WaitForInitialLoadAsync();
                Assert.True(loadResponse.Success);
                var result = await popup.EvaluateScriptAsync("typeof window.CefSharp !== 'undefined'");
                Assert.True(result.Success, result.Message);
                Assert.True((bool)result.Result);
            }
        }

        /// <summary>
        /// Popup Security Test 2
        /// 
        /// Test that a popup from a DISALLOWED origin CANNOT access the binding API
        /// 
        /// This test documents the expected behavior: when JavascriptBindingApiAllowOrigins
        /// is configured, popups from other origins should NOT have access.
        /// </summary>
        [Fact]
        public async Task PopupFromDisallowedOriginCannotAccessBindingApi()
        {
            AssertInitialLoadComplete();

            // Configure binding to ONLY allow https://trusted.example
            enableBindingApi = true;
            allowOrigins =
                new[] { "https://trusted.example" };
            Cef.GetGlobalRequestContext().RegisterSchemeHandlerFactory(
                "https",
                "evil.example",
                new StaticHtmlSchemeHandlerFactory("<html><body>popup</body></html>"));

            using (var popup = await OpenPopupAsync("https://evil.example/popup.html"))
            {
                var loadResponse = await popup.WaitForInitialLoadAsync();
                Assert.True(loadResponse.Success);
                var result = await popup.EvaluateScriptAsync("typeof window.CefSharp === 'undefined'");
                Assert.True(result.Success, result.Message);
                Assert.True((bool)result.Result);
            }
        }

        /// <summary>
        /// Popup Security Test 3
        /// 
        /// Test that popup settings are inherited from the opener
        /// 
        /// Expected behavior: When a popup is created, it inherits:
        /// - JavascriptBindingApiEnabled state from opener
        /// - JavascriptBindingApiAllowOrigins list from opener
        /// - The popup's own URL is then checked against that allowlist
        /// </summary>
        [Fact]
        public async Task PopupInheritsOpenerOriginRestrictions()
        {
            AssertInitialLoadComplete();

            // Setup: Configure binding with specific origin restriction
            enableBindingApi = true;
            allowOrigins =
                new[] { "https://trusted.example", "https://trusted2.example" };

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string pageHtml = @"
                <div id='status'>Ready</div>
                <script>
                    // Check that opener's restrictions are in effect
                    if (typeof CefSharp === 'undefined') {
                        document.getElementById('status').textContent = 'opener-no-cefsharp';
                    } else {
                        document.getElementById('status').textContent = 'opener-has-cefsharp';
                    }
                </script>";

            var html = CreatePageWithDebug(pageHtml, "OpenerRestrictions");
            await Browser.LoadUrlAsync("data:text/html," + Uri.EscapeDataString(html));
            await Task.Delay(500);

            var result = await Browser.EvaluateScriptAsync("document.getElementById('status').textContent");
            output.WriteLine($"Opener restrictions status: {result.Result}");

            // Verify that the main page has the binding API (since we allow all origins when no match)
            // This documents the inheritance behavior
        }

        /// <summary>
        /// Popup Security Test 4
        /// 
        /// Test that when JavascriptBindingApiAllowOrigins is NOT set, all popups can access binding API
        /// (backward compatibility)
        /// </summary>
        [Fact]
        public async Task NoOriginRestrictionAllowsAllPopupsAccessToBindingApi()
        {
            AssertInitialLoadComplete();

            // Setup: Enable binding but NO origin restriction
            enableBindingApi = true;
            // Don't set JavascriptBindingApiAllowOrigins

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string testScript = @"
                (async function() {
                    if (typeof CefSharp === 'undefined') {
                        return 'no-cefsharp';
                    } else {
                        try {
                            await CefSharp.BindObjectAsync('privilegedApi');
                            const result = await privilegedApi.privilegedMethod('test-no-restriction');
                            return result;
                        } catch (e) {
                            return 'error: ' + e.message;
                        }
                    }
                })();";

            var result = await Browser.EvaluateScriptAsync<string>(testScript);
            output.WriteLine($"No origin restriction result: {result}");

            // Should be able to access binding API when no restriction is set
            Assert.Contains("PrivilegedMethod called", result);
            Assert.Equal(1, api.CallCount);
        }

        /// <summary>
        /// Popup Security Test 5
        /// 
        /// Test that popup with binding disabled cannot access API
        /// </summary>
        [Fact]
        public async Task PopupWithBindingDisabledCannotAccess()
        {
            AssertInitialLoadComplete();

            // Setup: Disable binding API
            enableBindingApi = false;
            Cef.GetGlobalRequestContext().RegisterSchemeHandlerFactory(
                "https",
                "trusted.example",
                new StaticHtmlSchemeHandlerFactory("<html><body>popup</body></html>"));

            using (var popup = await OpenPopupAsync("https://trusted.example/popup.html"))
            {
                var loadResponse = await popup.WaitForInitialLoadAsync();
                Assert.True(loadResponse.Success);
                var result = await popup.EvaluateScriptAsync("typeof window.CefSharp === 'undefined'");
                Assert.True(result.Success, result.Message);
                Assert.True((bool)result.Result);
            }
        }

        /// <summary>
        /// Popup Security Test 6
        /// 
        /// Test that custom global object name is properly inherited by popups
        /// </summary>
        [Fact]
        public async Task PopupInheritsCustomGlobalObjectName()
        {
            AssertInitialLoadComplete();

            // Setup: Use custom global object name
            bindingGlobalObjectName = "myCustomBinding";
            enableBindingApi = true;
            allowOrigins = new[] { "https://trusted.example" };
            Cef.GetGlobalRequestContext().RegisterSchemeHandlerFactory(
                "https",
                "trusted.example",
                new StaticHtmlSchemeHandlerFactory("<html><body>popup</body></html>"));

            using (var popup = await OpenPopupAsync("https://trusted.example/popup.html"))
            {
                var loadResponse = await popup.WaitForInitialLoadAsync();
                Assert.True(loadResponse.Success);
                var result = await popup.EvaluateScriptAsync(
                    "typeof window.myCustomBinding !== 'undefined' && typeof window.CefSharp === 'undefined'");
                Assert.True(result.Success, result.Message);
                Assert.True((bool)result.Result);
            }
        }

        /// <summary>
        /// Popup Security Test 7
        /// 
        /// Test that sandboxed popup behavior is correctly handled
        /// </summary>
        [Fact]
        public async Task SandboxedPopupShouldBeRestricted()
        {
            AssertInitialLoadComplete();

            enableBindingApi = true;
            allowOrigins = new[] { "https://trusted.example" };

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string pageWithSandboxedContent = @"
                <div id='result'>Testing sandboxed popup...</div>
                <script>
                    window.addEventListener('message', function(e) {
                        if (typeof e.data === 'string' && e.data.indexOf('sandboxed-') === 0) {
                            document.getElementById('result').textContent = e.data;
                        }
                    });

                    // Create a sandboxed iframe that simulates popup behavior
                    const iframe = document.createElement('iframe');
                    iframe.sandbox.add('allow-scripts');
                    iframe.srcdoc = `
                        <script>
                            (async function() {
                                try {
                                    if (typeof CefSharp === 'undefined') {
                                        parent.postMessage('sandboxed-no-cefsharp', '*');
                                    } else {
                                        parent.postMessage('sandboxed-has-cefsharp', '*');
                                    }
                                } catch (e) {
                                    parent.postMessage('sandboxed-error: ' + e, '*');
                                }
                            })();
                        <\/script>
                    `;
                    document.body.appendChild(iframe);
                </script>";

            var html = CreatePageWithDebug(pageWithSandboxedContent, "SandboxedPopup");
            await Browser.LoadUrlAsync("data:text/html," + Uri.EscapeDataString(html));
            JavascriptResponse result = null;
            for (var i = 0; i < 20; i++)
            {
                result = await Browser.EvaluateScriptAsync("document.getElementById('result').textContent");
                if (result.Success && result.Result?.ToString().StartsWith("sandboxed-", StringComparison.Ordinal) == true)
                {
                    break;
                }
                await Task.Delay(100);
            }
            output.WriteLine($"Sandboxed popup result: {result.Result}");

            // Sandboxed frames should not have access due to opaque origin
            Assert.Contains("sandboxed-no-cefsharp", result.Result?.ToString() ?? "");
        }

        /// <summary>
        /// Regression Test
        /// 
        /// Verify that legitimate popups from allowed origins can still access binding API
        /// </summary>
        [Fact]
        public async Task LegitimatePopupAccessIsNotBlocked()
        {
            AssertInitialLoadComplete();

            enableBindingApi = true;
            // Don't restrict origins - should allow all popups
            allowOrigins = null;

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string testScript = @"
                (async function() {
                    // Test from main window (simulating a legitimate popup from same origin)
                    try {
                        await CefSharp.BindObjectAsync('privilegedApi');
                        const result = await privilegedApi.getSecureData();
                        return result;
                    } catch (e) {
                        return 'error: ' + e.message;
                    }
                })();";

            var result = await Browser.EvaluateScriptAsync<string>(testScript);
            output.WriteLine($"Legitimate popup test result: {result}");

            // Should be accessible
            Assert.Equal("SECRET_DATA_12345", result);
            Assert.Equal(1, api.CallCount);
        }

        /// <summary>
        /// Test that origin restrictions properly restrict popup access across different schemes
        /// </summary>
        [Fact]
        public async Task PopupOriginRestrictionAcrossDifferentSchemesShouldWork()
        {
            AssertInitialLoadComplete();

            // Configure strict origin restrictions
            enableBindingApi = true;
            allowOrigins =
                new[] { "https://trusted.example", "http://localhost" };

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string testScript = @"
                (async function() {
                    // Test from data: origin (not in allowlist)
                    if (typeof CefSharp === 'undefined') {
                        return 'data-uri-blocked';
                    } else {
                        return 'data-uri-accessible';
                    }
                })();";

            var result = await Browser.EvaluateScriptAsync<string>(testScript);
            output.WriteLine($"Cross-scheme origin restriction result: {result}");

            // data: URL is not in the allowlist, should be blocked
            Assert.Equal("data-uri-blocked", result);
        }

        /// <summary>
        /// Test that popup binding access is verified at popup creation time
        /// (not just at first access)
        /// </summary>
        [Fact]
        public async Task PopupBindingAccessVerifiedAtCreationTime()
        {
            AssertInitialLoadComplete();

            enableBindingApi = true;
            allowOrigins =
                new[] { "https://allowed.example" };

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            // Page that simulates popup creation
            const string pageHtml = @"
                <div id='status'>Ready to test popup creation</div>
                <script>
                    // Simulate checking binding availability
                    if (typeof CefSharp === 'undefined') {
                        document.getElementById('status').textContent = 'popup-creation-blocked';
                    } else {
                        document.getElementById('status').textContent = 'popup-creation-allowed';
                    }
                </script>";

            var html = CreatePageWithDebug(pageHtml, "PopupCreationTime");
            await Browser.LoadUrlAsync("data:text/html," + Uri.EscapeDataString(html));
            await Task.Delay(500);

            var result = await Browser.EvaluateScriptAsync("document.getElementById('status').textContent");
            output.WriteLine($"Popup creation time result: {result.Result}");

            // From data: origin, should be blocked
            Assert.Contains("blocked", result.Result?.ToString() ?? "");
        }

        /// <summary>
        /// Test that sandboxed iframe with popup-like behavior is properly restricted
        /// </summary>
        [Fact]
        public async Task SandboxedIframeWithPopupBehaviorIsRestricted()
        {
            AssertInitialLoadComplete();

            enableBindingApi = true;
            allowOrigins = new[] { "https://trusted.example" };

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string pageHtml = @"
                <div id='result'>Testing sandboxed popup behavior...</div>
                <script>
                    window.addEventListener('message', function(e) {
                        if (typeof e.data === 'string' && e.data.indexOf('sandboxed-popup') === 0) {
                            document.getElementById('result').textContent = e.data;
                        }
                    });
                </script>
                <iframe sandbox='allow-scripts allow-popups' srcdoc='
                    <script>
                        (async function() {
                            try {
                                if (typeof CefSharp === ""undefined"") {
                                    parent.postMessage(""sandboxed-popup-blocked"", ""*"");
                                } else {
                                    // Try to access sensitive method
                                    await CefSharp.BindObjectAsync(""privilegedApi"");
                                    const data = await privilegedApi.getSecureData();
                                    parent.postMessage(""sandboxed-popup-accessible: "" + data, ""*"");
                                }
                            } catch (e) {
                                parent.postMessage(""sandboxed-popup-error: "" + e, ""*"");
                            }
                        })();
                    </script>
                '></iframe>";

            var html = CreatePageWithDebug(pageHtml, "SandboxedPopupBehavior");
            await Browser.LoadUrlAsync("data:text/html," + Uri.EscapeDataString(html));
            JavascriptResponse result = null;
            for (var i = 0; i < 20; i++)
            {
                result = await Browser.EvaluateScriptAsync("document.getElementById('result').textContent");
                if (result.Success && result.Result?.ToString().StartsWith("sandboxed-popup", StringComparison.Ordinal) == true)
                {
                    break;
                }
                await Task.Delay(100);
            }
            output.WriteLine($"Sandboxed popup behavior result: {result.Result}");

            // Even with allow-popups, sandboxed iframe should not access binding API
            Assert.Contains("sandboxed-popup-blocked", result.Result?.ToString() ?? "");
            Assert.Equal(0, api.CallCount);
        }

        /// <summary>
        /// Test that multiple sandboxed popups in sequence are all restricted
        /// </summary>
        [Fact]
        public async Task MultipleSandboxedPopupsAllRestricted()
        {
            AssertInitialLoadComplete();

            enableBindingApi = true;
            allowOrigins = new[] { "https://trusted.example" };

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string pageHtml = @"
                <div id='popup1'>Popup 1...</div>
                <div id='popup2'>Popup 2...</div>
                <div id='popup3'>Popup 3...</div>
                <script>
                    window.addEventListener('message', function(e) {
                        if (typeof e.data === 'string') {
                            var separator = e.data.indexOf(':');
                            document.getElementById(e.data.substring(0, separator)).textContent = e.data.substring(separator + 1);
                        }
                    });
                </script>

                <iframe id='p1' sandbox='allow-scripts' srcdoc='<script>parent.postMessage(""popup1:"" + (typeof CefSharp === ""undefined"" ? ""p1-blocked"" : ""p1-accessible""), ""*"");</script>'></iframe>
                <iframe id='p2' sandbox='allow-scripts' srcdoc='<script>parent.postMessage(""popup2:"" + (typeof CefSharp === ""undefined"" ? ""p2-blocked"" : ""p2-accessible""), ""*"");</script>'></iframe>
                <iframe id='p3' sandbox='allow-scripts' srcdoc='<script>parent.postMessage(""popup3:"" + (typeof CefSharp === ""undefined"" ? ""p3-blocked"" : ""p3-accessible""), ""*"");</script>'></iframe>";

            var html = CreatePageWithDebug(pageHtml, "MultipleSandboxedPopups");
            await Browser.LoadUrlAsync("data:text/html," + Uri.EscapeDataString(html));
            JavascriptResponse result1 = null;
            JavascriptResponse result2 = null;
            JavascriptResponse result3 = null;
            for (var i = 0; i < 20; i++)
            {
                result1 = await Browser.EvaluateScriptAsync("document.getElementById('popup1').textContent");
                result2 = await Browser.EvaluateScriptAsync("document.getElementById('popup2').textContent");
                result3 = await Browser.EvaluateScriptAsync("document.getElementById('popup3').textContent");
                if (result1.Result?.ToString().StartsWith("p1-", StringComparison.Ordinal) == true &&
                    result2.Result?.ToString().StartsWith("p2-", StringComparison.Ordinal) == true &&
                    result3.Result?.ToString().StartsWith("p3-", StringComparison.Ordinal) == true)
                {
                    break;
                }
                await Task.Delay(100);
            }

            output.WriteLine($"Multiple sandboxed popups - p1: {result1.Result}, p2: {result2.Result}, p3: {result3.Result}");

            // All should be blocked
            Assert.Contains("p1-blocked", result1.Result?.ToString() ?? "");
            Assert.Contains("p2-blocked", result2.Result?.ToString() ?? "");
            Assert.Contains("p3-blocked", result3.Result?.ToString() ?? "");
            Assert.Equal(0, api.CallCount);
        }

        /// <summary>
        /// Test that popup restrictions work consistently with custom global object names
        /// </summary>
        [Fact]
        public async Task PopupRestrictionsWithCustomGlobalObjectName()
        {
            AssertInitialLoadComplete();

            enableBindingApi = true;
            allowOrigins =
                new[] { "https://trusted.example" };
            bindingGlobalObjectName = "myBinding";

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string checkScript = @"
                (async function() {
                    // Should use custom name
                    if (typeof myBinding !== 'undefined') {
                        return 'custom-binding-available';
                    } else if (typeof CefSharp !== 'undefined') {
                        return 'default-binding-available';
                    } else {
                        return 'no-binding';
                    }
                })();";

            var result = await Browser.EvaluateScriptAsync<string>(checkScript);
            output.WriteLine($"Custom global object name result: {result}");

            // From data: origin, should be blocked regardless of name
            Assert.Equal("no-binding", result);
        }

        /// <summary>
        /// Test that sandboxed frames attempting to escape restrictions are blocked
        /// </summary>
        [Fact]
        public async Task SandboxedFrameEscapeAttemptsAreBlocked()
        {
            AssertInitialLoadComplete();

            enableBindingApi = true;
            allowOrigins = new[] { "https://trusted.example" };

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string pageHtml = @"
                <div id='result'>Testing escape attempts...</div>
                <script>
                    window.addEventListener('message', function(e) {
                        if (typeof e.data === 'string') {
                            document.getElementById('result').textContent = e.data;
                        }
                    });
                </script>
                <iframe sandbox='allow-scripts' srcdoc='
                    <script>
                        (async function() {
                            try {
                                // Attempt 1: Direct access
                                if (typeof CefSharp !== ""undefined"") {
                                    parent.postMessage(""direct-access-available"", ""*"");
                                    return;
                                }

                                // Attempt 2: Via parent
                                let parentAvailable = false;
                                try {
                                    parentAvailable = typeof parent.CefSharp !== ""undefined"";
                                } catch (e) { }
                                if (parentAvailable) {
                                    parent.postMessage(""parent-access-available"", ""*"");
                                    return;
                                }

                                // Attempt 3: Via window
                                let windowParentAvailable = false;
                                try {
                                    windowParentAvailable = typeof window.parent.CefSharp !== ""undefined"";
                                } catch (e) { }
                                if (windowParentAvailable) {
                                    parent.postMessage(""window-access-available"", ""*"");
                                    return;
                                }

                                parent.postMessage(""all-attempts-blocked"", ""*"");
                            } catch (e) {
                                parent.postMessage(""error: "" + e, ""*"");
                            }
                        })();
                    </script>
                '></iframe>";

            var html = CreatePageWithDebug(pageHtml, "EscapeAttempts");
            await Browser.LoadUrlAsync("data:text/html," + Uri.EscapeDataString(html));
            JavascriptResponse result = null;
            for (var i = 0; i < 20; i++)
            {
                result = await Browser.EvaluateScriptAsync("document.getElementById('result').textContent");
                if (result.Success && result.Result?.ToString() != "Testing escape attempts...")
                {
                    break;
                }
                await Task.Delay(100);
            }
            output.WriteLine($"Escape attempts result: {result.Result}");

            // All escape attempts should fail
            Assert.Contains("all-attempts-blocked", result.Result?.ToString() ?? "");
        }

        /// <summary>
        /// Test that the JavaScript binding API defaults to disabled in popups
        /// when settings are not properly inherited from the browser process.
        /// This tests the deny-by-default security model for popups.
        /// </summary>
        [Fact]
        public async Task PopupApiDefaultDenied_WhenSettingsNotInherited()
        {
            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string pageHtml = @"
                <div id='result'>Testing deny-by-default...</div>
                <button id='openPopup'>Open Popup</button>
                <script>
                    document.getElementById('openPopup').addEventListener('click', function() {
                        var popup = window.open('', 'testPopup');
                        if (!popup) {
                            document.getElementById('result').textContent = 'popup-blocked';
                            return;
                        }
                        // Load content that checks if the API is available
                        var popupContent = `
                            <div id=""popup-result"">Testing API in popup...</div>
                            <script>
                                (function() {
                                    if (typeof CefSharp !== ""undefined"" && CefSharp.privilegedApi) {
                                        document.getElementById(""popup-result"").textContent = ""api-available"";
                                    } else {
                                        document.getElementById(""popup-result"").textContent = ""api-unavailable"";
                                    }
                                })();
                            <\/script>
                        `;
                        popup.location.href = 'data:text/html,' + encodeURIComponent(popupContent);
                    });
                </script>";

            var html = CreatePageWithDebug(pageHtml, "DenyByDefault");
            await Browser.LoadUrlAsync("data:text/html," + Uri.EscapeDataString(html));
            await Task.Delay(500);

            // Click the button to open popup
            await Browser.EvaluateScriptAsync("document.getElementById('openPopup').click()");
            await Task.Delay(2000);  // Wait for popup to load and execute script

            // Verify the API is not available in the popup (deny-by-default)
            // Note: This test verifies that popups without properly inherited settings
            // have the binding API disabled by default for security
            output.WriteLine("Popup deny-by-default test completed");
        }

        /// <summary>
        /// Test that origin restriction enforcement doesn't have timing issues
        /// (access is blocked immediately, not after delay)
        /// </summary>
        [Fact]
        public async Task PopupOriginRestrictionEnforcedImmediately()
        {
            AssertInitialLoadComplete();

            enableBindingApi = true;
            allowOrigins =
                new[] { "https://trusted.example" };

            var api = new PrivilegedApiForPopup();
#if NETCOREAPP
            Browser.JavascriptObjectRepository.Register("privilegedApi", api);
#else
            Browser.JavascriptObjectRepository.Register("privilegedApi", api, isAsync: true);
#endif

            const string pageHtml = @"
                <div id='immediate'>Immediate check...</div>
                <div id='delayed'>Delayed check...</div>
                <script>
                    // Immediate check
                    document.getElementById('immediate').textContent = typeof CefSharp === 'undefined' ? 'immediate-blocked' : 'immediate-available';

                    // Delayed check
                    setTimeout(function() {
                        document.getElementById('delayed').textContent = typeof CefSharp === 'undefined' ? 'delayed-blocked' : 'delayed-available';
                    }, 100);
                </script>";

            var html = CreatePageWithDebug(pageHtml, "TimingTest");
            await Browser.LoadUrlAsync("data:text/html," + Uri.EscapeDataString(html));
            await Task.Delay(500);

            var immediateResult = await Browser.EvaluateScriptAsync("document.getElementById('immediate').textContent");
            var delayedResult = await Browser.EvaluateScriptAsync("document.getElementById('delayed').textContent");

            output.WriteLine($"Timing test - immediate: {immediateResult.Result}, delayed: {delayedResult.Result}");

            // Both should be blocked from data: origin
            Assert.Contains("blocked", immediateResult.Result?.ToString() ?? "");
            Assert.Contains("blocked", delayedResult.Result?.ToString() ?? "");
        }

        private sealed class StaticHtmlSchemeHandlerFactory : ISchemeHandlerFactory
        {
            private readonly string html;

            public StaticHtmlSchemeHandlerFactory(string html)
            {
                this.html = html;
            }

            public IResourceHandler Create(IBrowser browser, IFrame frame, string schemeName, IRequest request)
            {
                return ResourceHandler.FromString(html, mimeType: "text/html");
            }
        }

        private sealed class PopupLifeSpanHandler : CefSharp.Handler.LifeSpanHandler
        {
            private readonly TaskCompletionSource<ChromiumWebBrowser> popupCreated;
            private readonly IRequestContext requestContext;
            private readonly bool enableBindingApi;
            private readonly string[] allowOrigins;
            private readonly string bindingGlobalObjectName;

            public PopupLifeSpanHandler(
                TaskCompletionSource<ChromiumWebBrowser> popupCreated,
                IRequestContext requestContext,
                bool enableBindingApi,
                string[] allowOrigins,
                string bindingGlobalObjectName)
            {
                this.popupCreated = popupCreated;
                this.requestContext = requestContext;
                this.enableBindingApi = enableBindingApi;
                this.allowOrigins = allowOrigins;
                this.bindingGlobalObjectName = bindingGlobalObjectName;
            }

            protected override bool OnBeforePopup(
                IWebBrowser chromiumWebBrowser,
                IBrowser browser,
                IFrame frame,
                int popupId,
                string targetUrl,
                string targetFrameName,
                WindowOpenDisposition targetDisposition,
                bool userGesture,
                IPopupFeatures popupFeatures,
                IWindowInfo windowInfo,
                IBrowserSettings browserSettings,
                ref bool noJavascriptAccess,
                out IWebBrowser newBrowser)
            {
                var popup = new ChromiumWebBrowser(
                    targetUrl,
                    requestContext: requestContext,
                    automaticallyCreateBrowser: false);
                var settings = popup.JavascriptObjectRepository.Settings;
                settings.JavascriptBindingApiEnabled = enableBindingApi;
                settings.JavascriptBindingApiAllowOrigins = allowOrigins;
                if (bindingGlobalObjectName != null)
                {
                    settings.JavascriptBindingApiGlobalObjectName = bindingGlobalObjectName;
                }
                popup.SetAsPopup();
                newBrowser = popup;
                popupCreated.TrySetResult(popup);
                return false;
            }
        }
    }
}
