// Copyright © 2026 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System;

namespace CefSharp
{
    /// <summary>
    /// Supported quick menu edit state bit flags.
    /// </summary>
    [Flags]
    public enum QuickMenuEditState
    {
        /// <summary>
        /// A binary constant representing the none flag.
        /// </summary>
        None = 0,

        /// <summary>
        /// A binary constant representing the can ellipsis flag.
        /// </summary>
        CanEllipsis = 1 << 0,

        /// <summary>
        /// A binary constant representing the can cut flag.
        /// </summary>
        CanCut = 1 << 1,

        /// <summary>
        /// A binary constant representing the can copy flag.
        /// </summary>
        CanCopy = 1 << 2,

        /// <summary>
        /// A binary constant representing the can paste flag.
        /// </summary>
        CanPaste = 1 << 3,
    }
}
