// Copyright © 2027 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System.Threading;

namespace CefSharp.Internals
{
    public sealed class ChromiumWebBrowserState
    {
        public enum ControlState
        {
            Initial = 0,
            BrowserCreated = 1,
            BrowserInitialized = 2,
            Disposed = 3
        }

        private int state;

        public ControlState State
        {
            get { return (ControlState)Interlocked.CompareExchange(ref state, (int)ControlState.Initial, (int)ControlState.Initial); }
        }

        public bool IsBrowserCreated
        {
            get
            {
                var currentState = State;

                return currentState == ControlState.BrowserCreated || currentState == ControlState.BrowserInitialized;
            }
        }

        public bool IsBrowserCreationPending
        {
            get { return State == ControlState.BrowserCreated; }
        }

        public bool IsBrowserInitialized
        {
            get { return State == ControlState.BrowserInitialized; }
        }

        public bool IsDisposed
        {
            get { return State == ControlState.Disposed; }
        }

        public bool TrySetBrowserCreated()
        {
            return Interlocked.CompareExchange(ref state, (int)ControlState.BrowserCreated, (int)ControlState.Initial) == (int)ControlState.Initial;
        }

        public bool TrySetBrowserInitialized()
        {
            return Interlocked.CompareExchange(ref state, (int)ControlState.BrowserInitialized, (int)ControlState.BrowserCreated) == (int)ControlState.BrowserCreated;
        }

        public bool TrySetDisposed()
        {
            return Interlocked.Exchange(ref state, (int)ControlState.Disposed) != (int)ControlState.Disposed;
        }
    }
}
