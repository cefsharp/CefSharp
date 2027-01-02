// Copyright © 2014 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace CefSharp.Internals
{
    [DataContract]
    public class JavascriptMethod
    {
        /// <summary>
        /// Gets or sets a delegate which is used to invoke the method if the member is a method. 
        /// </summary>
        public Func<object, object[], object> Function { get; set; }

        /// <summary>
        /// Identifies the <see cref="JavascriptMethod" /> for BrowserProcess to RenderProcess communication
        /// </summary>
        [DataMember]
        public long Id { get; set; }

        /// <summary>
        /// Gets or sets the name of the managed property.
        /// </summary>
        [DataMember]
        public string ManagedName { get; set; }

        /// <summary>
        /// Gets or sets the name of the property in the JavaScript runtime.
        /// </summary>
        [DataMember]
        public string JavascriptName { get; set; }

        /// <summary>
        /// Params this method expects
        /// </summary>
        public List<MethodParameter> Parameters { get; set; }

        public bool HasParamArray { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether this metadata entry represents a public static method.
        /// </summary>
        public bool IsStatic { get; set; }

        /// <summary>
        /// Number of Params this function exepects
        /// </summary>
        public int ParameterCount { get; set; }

        /// <summary>
        /// The Return type of the method
        /// </summary>
        public Type ReturnType { get; set; }

        public override string ToString()
        {
            return ManagedName ?? base.ToString();
        }
    }
}
