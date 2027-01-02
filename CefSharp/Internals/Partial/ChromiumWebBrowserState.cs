// Copyright © 2027 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System.Threading;

namespace CefSharp.Internals
{
    internal sealed class ChromiumWebBrowserState
    {
        internal enum ControlState
        {
            Initial = 0,
            BrowserCreated = 1,
            BrowserInitialized = 2,
            Disposed = 3
        }

        private int state;

        internal ControlState State
        {
            get { return (ControlState)Interlocked.CompareExchange(ref state, (int)ControlState.Initial, (int)ControlState.Initial); }
        }

        internal bool IsBrowserCreated
        {
            get
            {
                var currentState = State;

                return currentState == ControlState.BrowserCreated || currentState == ControlState.BrowserInitialized;
            }
        }

        internal bool IsBrowserCreationPending
        {
            get { return State == ControlState.BrowserCreated; }
        }

        internal bool IsBrowserInitialized
        {
            get { return State == ControlState.BrowserInitialized; }
        }

        internal bool IsDisposed
        {
            get { return State == ControlState.Disposed; }
        }

        internal bool TrySetBrowserCreated()
        {
            return Interlocked.CompareExchange(ref state, (int)ControlState.BrowserCreated, (int)ControlState.Initial) == (int)ControlState.Initial;
        }

        internal bool TrySetBrowserInitialized()
        {
            return Interlocked.CompareExchange(ref state, (int)ControlState.BrowserInitialized, (int)ControlState.BrowserCreated) == (int)ControlState.BrowserCreated;
        }

        internal bool TrySetDisposed()
        {
            return Interlocked.Exchange(ref state, (int)ControlState.Disposed) != (int)ControlState.Disposed;
        }
    }
}
