// Copyright © 2021 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using CefSharp.Example.ModelBinding;
using CefSharp.Internals;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

internal class NoNamespaceClass
{
    public SomeElseClass SomeElseClass { get; set; }
    public int Year { get; set; }

    public string GetExampleString()
    {
        return "ok";
    }
}

internal class SomeElseClass
{

}


namespace CefSharp.Test.JavascriptBinding
{  
    public class JavaScriptObjectRepositoryTests
    {
        private class StaticMethodBaseObject
        {
            public static string InheritedStaticMethod()
            {
                return "static";
            }
        }

        private class StaticMethodBoundObject : StaticMethodBaseObject
        {
            public static int StaticMethodCallCount { get; private set; }
            public static int StaticOverloadCallCount { get; private set; }

            public static void ResetStaticMethodCallCount()
            {
                StaticMethodCallCount = 0;
            }

            public static void ResetStaticOverloadCallCount()
            {
                StaticOverloadCallCount = 0;
            }

            public static string StaticMethod()
            {
                StaticMethodCallCount++;

                return "static";
            }

            public static string StaticOverload()
            {
                StaticOverloadCallCount++;

                return "static";
            }

            public static string StaticOverload(int value)
            {
                StaticOverloadCallCount++;

                return value.ToString();
            }

            [JavascriptIgnore]
            public static string IgnoredStaticMethod()
            {
                return "ignored";
            }

            public static Type TypeReturningStaticMethod()
            {
                StaticMethodCallCount++;

                return typeof(string);
            }

            private static string PrivateStaticMethod()
            {
                return "private";
            }

            public static string SharedName(int value)
            {
                StaticMethodCallCount++;

                return value.ToString();
            }

            public string SharedName()
            {
                return "instance";
            }
        }

        [Fact]
        public void ShouldRegisterJavascriptObjectBindWhenNamespaceIsNull()
        {
            IJavascriptObjectRepositoryInternal javascriptObjectRepository = new JavascriptObjectRepository();
            var name = nameof(NoNamespaceClass);
#if NETCOREAPP
            javascriptObjectRepository.Register(name, new NoNamespaceClass(), new BindingOptions());
#else
            javascriptObjectRepository.Register(name, new NoNamespaceClass(), false, new BindingOptions());
#endif
            Assert.True(javascriptObjectRepository.IsBound(name));

            var boundObjects = javascriptObjectRepository.GetObjects("example.com", new List<string> { name });
            Assert.Single(boundObjects);

            var result = javascriptObjectRepository.TryCallMethod(boundObjects[0].Id, "getExampleString", new object[0]);
            Assert.True(result.Success);
            Assert.Equal("ok", result.ReturnValue.ToString());
        }

        [Fact]
        public void ShouldReturnErrorMessageForObjectInvalidId()
        {
            IJavascriptObjectRepositoryInternal javascriptObjectRepository = new JavascriptObjectRepository();
            
            var result = javascriptObjectRepository.TryCallMethod(100, "getExampleString", new object[0]);
            Assert.False(result.Success);
            Assert.StartsWith("Object Not Found Matching Id", result.Exception);
        }

        [Fact]
        public async Task ShouldExposeStaticMethodDiagnosticByDefault()
        {
            StaticMethodBoundObject.ResetStaticMethodCallCount();
            IJavascriptObjectRepositoryInternal javascriptObjectRepository = new JavascriptObjectRepository();

            Register(javascriptObjectRepository, "bound", new StaticMethodBoundObject());

            var boundObject = Assert.Single(javascriptObjectRepository.GetObjects("example.com", new List<string> { "bound" }));
            var method = Assert.Single(boundObject.Methods, m => m.JavascriptName == "staticMethod");
            Assert.True(method.IsStatic);
            Assert.True(Assert.Single(boundObject.Methods, m => m.JavascriptName == "inheritedStaticMethod").IsStatic);
            Assert.True(Assert.Single(boundObject.Methods, m => m.JavascriptName == "typeReturningStaticMethod").IsStatic);

            var result = javascriptObjectRepository.TryCallMethod(boundObject.Id, "staticMethod", new object[0]);
            Assert.False(result.Success);
            Assert.Contains("Cannot call static .NET method", result.Exception);

            result = await javascriptObjectRepository.TryCallMethodAsync(boundObject.Id, "staticMethod", new object[0]);
            Assert.False(result.Success);
            Assert.Contains("Cannot call static .NET method", result.Exception);

            result = javascriptObjectRepository.TryCallMethod(boundObject.Id, "typeReturningStaticMethod", new object[0]);
            Assert.False(result.Success);
            Assert.Contains("Cannot call static .NET method", result.Exception);
            Assert.Equal(0, StaticMethodBoundObject.StaticMethodCallCount);
        }

        [Fact]
        public void ShouldNotExposeStaticMethodDiagnosticWhenDisabled()
        {
            IJavascriptObjectRepositoryInternal javascriptObjectRepository = new JavascriptObjectRepository();

            Register(
                javascriptObjectRepository,
                "bound",
                new StaticMethodBoundObject(),
                new BindingOptions { EnableStaticMethodDiagnostics = false });

            var boundObject = Assert.Single(javascriptObjectRepository.GetObjects("example.com", new List<string> { "bound" }));
            Assert.DoesNotContain(boundObject.Methods, m => m.JavascriptName == "staticMethod");
        }

        [Fact]
        public async Task StaticOverloadsShouldExposeOneDiagnosticFunctionRegardlessOfArguments()
        {
            StaticMethodBoundObject.ResetStaticOverloadCallCount();
            IJavascriptObjectRepositoryInternal javascriptObjectRepository = new JavascriptObjectRepository();

            Register(javascriptObjectRepository, "bound", new StaticMethodBoundObject());

            var boundObject = Assert.Single(javascriptObjectRepository.GetObjects("example.com", new List<string> { "bound" }));
            var method = Assert.Single(boundObject.Methods, m => m.JavascriptName == "staticOverload");
            Assert.True(method.IsStatic);

            var noArgumentResult = javascriptObjectRepository.TryCallMethod(boundObject.Id, "staticOverload", new object[0]);
            var oneArgumentResult = await javascriptObjectRepository.TryCallMethodAsync(boundObject.Id, "staticOverload", new object[] { 10 });

            Assert.False(noArgumentResult.Success);
            Assert.Contains("Cannot call static .NET method", noArgumentResult.Exception);
            Assert.False(oneArgumentResult.Success);
            Assert.Contains("Cannot call static .NET method", oneArgumentResult.Exception);
            Assert.Equal(0, StaticMethodBoundObject.StaticOverloadCallCount);
        }

        [Fact]
        public void ShouldExcludeUnsupportedStaticMethods()
        {
            IJavascriptObjectRepositoryInternal javascriptObjectRepository = new JavascriptObjectRepository();

            Register(javascriptObjectRepository, "bound", new StaticMethodBoundObject());

            var boundObject = Assert.Single(javascriptObjectRepository.GetObjects("example.com", new List<string> { "bound" }));
            Assert.DoesNotContain(boundObject.Methods, m => m.JavascriptName == "ignoredStaticMethod");
            Assert.DoesNotContain(boundObject.Methods, m => m.JavascriptName == "privateStaticMethod");
        }

        [Fact]
        public void InstanceMethodShouldWinStaticMethodNameCollision()
        {
            StaticMethodBoundObject.ResetStaticMethodCallCount();
            IJavascriptObjectRepositoryInternal javascriptObjectRepository = new JavascriptObjectRepository();

            Register(javascriptObjectRepository, "bound", new StaticMethodBoundObject());

            var boundObject = Assert.Single(javascriptObjectRepository.GetObjects("example.com", new List<string> { "bound" }));
            var method = Assert.Single(boundObject.Methods, m => m.JavascriptName == "sharedName");
            Assert.False(method.IsStatic);
            var result = javascriptObjectRepository.TryCallMethod(boundObject.Id, "sharedName", new object[0]);
            Assert.True(result.Success);
            Assert.Equal("instance", result.ReturnValue);
            Assert.Equal(0, StaticMethodBoundObject.StaticMethodCallCount);
        }

#if !NETCOREAPP
        [Fact]
        public void ShouldRegisterJavascriptObjectPropertyBindWhenNamespaceIsNull()
        {
            IJavascriptObjectRepositoryInternal javascriptObjectRepository = new JavascriptObjectRepository();
            var name = nameof(NoNamespaceClass);

            BindingOptions bindingOptions = new BindingOptions()
            {
                Binder = BindingOptions.DefaultBinder.Binder,
                PropertyInterceptor = new PropertyInterceptorLogger()
            };
            javascriptObjectRepository.Register(name, new NoNamespaceClass(), false, bindingOptions);
            Assert.True(javascriptObjectRepository.IsBound(name));

            var boundObjects = javascriptObjectRepository.GetObjects("example.com", new List<string> { name });
            Assert.Single(boundObjects);

            object getResult, setResult = 100;
            string exception;
            NoNamespaceClass noNamespaceClass = new NoNamespaceClass();
            bool retValue = javascriptObjectRepository.TrySetProperty(boundObjects[0].Id, "year", setResult, out exception);
            Assert.True(retValue);

            retValue = javascriptObjectRepository.TryGetProperty(boundObjects[0].Id, "year", out getResult, out exception);
            Assert.True(retValue);
            Assert.Equal(100, Convert.ToInt32(getResult));
        }
#endif

        private static void Register(
            IJavascriptObjectRepositoryInternal javascriptObjectRepository,
            string name,
            object value,
            BindingOptions options = null)
        {
#if NETCOREAPP
            javascriptObjectRepository.Register(name, value, options);
#else
            javascriptObjectRepository.Register(name, value, true, options);
#endif
        }
    }

}
