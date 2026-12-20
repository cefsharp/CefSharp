// Copyright © 2026 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System;

namespace CefSharp
{
    /// <summary>
    /// Callback interface for asynchronous handling of an unresponsive process.
    /// </summary>
    public interface IUnresponsiveProcessCallback : IDisposable
    {
        /// <summary>
        /// Reset the timeout for the unresponsive process.
        /// </summary>
        void Wait();

        /// <summary>
        /// Terminate the unresponsive process.
        /// </summary>
        void Terminate();

        /// <summary>
        /// Gets a value indicating whether the callback has been disposed of.
        /// </summary>
        bool IsDisposed { get; }
    }
}
