// Copyright © 2026 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System;

namespace CefSharp
{
    /// <summary>
    /// Callback interface used for continuation of custom quick menu display.
    /// </summary>
    public interface IRunQuickMenuCallback : IDisposable
    {
        /// <summary>
        /// Complete quick menu display by selecting the specified command Id and event flags.
        /// </summary>
        /// <param name="commandId">the command Id</param>
        /// <param name="eventFlags">the event flags</param>
        void Continue(CefMenuCommand commandId, CefEventFlags eventFlags);

        /// <summary>
        /// Cancel quick menu display.
        /// </summary>
        void Cancel();

        /// <summary>
        /// Gets a value indicating whether the callback has been disposed of.
        /// </summary>
        bool IsDisposed { get; }
    }
}
