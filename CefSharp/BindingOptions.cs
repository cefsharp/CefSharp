// Copyright © 2016 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using CefSharp.ModelBinding;

namespace CefSharp
{
    /// <summary>
    /// Javascript binding options
    /// </summary>
    public class BindingOptions
    {
        private bool enableStaticMethodDiagnostics = true;

        /// <summary>
        /// Set of options with the default binding
        /// </summary>
        public static BindingOptions DefaultBinder
        {
            get { return new BindingOptions { Binder = new DefaultBinder() }; }
        }

        /// <summary>
        /// Model binder used for passing complex classes as params to methods
        /// </summary>
        public IBinder Binder { get; set; }

        /// <summary>
        /// Interceptor used for intercepting calls to the target object methods. For instance, can be used 
        /// for logging calls (from js) to .net methods.
        /// </summary>
        public IMethodInterceptor MethodInterceptor { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether public static methods are included in the
        /// JavaScript object metadata so calls to them fail with a diagnostic error.
        /// </summary>
        /// <remarks>
        /// Static methods are not invoked. Set this property to <c>false</c> to preserve the
        /// previous behavior where public static methods are not included in the bound object.
        /// </remarks>
        public bool EnableStaticMethodDiagnostics
        {
            get { return enableStaticMethodDiagnostics; }
            set { enableStaticMethodDiagnostics = value; }
        }

#if !NETCOREAPP
        /// <summary>
        /// Interceptor used for intercepting get/set calls to the target object property. For instance, can be used 
        /// for logging calls to .net property (from js)
        /// </summary>
        public IPropertyInterceptor PropertyInterceptor { get; set; }
#endif

    }
}
