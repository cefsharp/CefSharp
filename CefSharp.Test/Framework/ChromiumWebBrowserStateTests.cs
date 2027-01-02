// Copyright © 2027 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System.Threading;
using System.Threading.Tasks;
using CefSharp.Internals;
using Xunit;

namespace CefSharp.Test.Framework
{
    public class ChromiumWebBrowserStateTests
    {
        [Fact]
        public void InitialStateIsReadable()
        {
            var state = new ChromiumWebBrowserState();

            Assert.Equal(0, (int)ChromiumWebBrowserState.ControlState.Initial);
            Assert.Equal(1, (int)ChromiumWebBrowserState.ControlState.BrowserCreated);
            Assert.Equal(2, (int)ChromiumWebBrowserState.ControlState.BrowserInitialized);
            Assert.Equal(3, (int)ChromiumWebBrowserState.ControlState.Disposed);
            Assert.Equal(ChromiumWebBrowserState.ControlState.Initial, state.State);
            Assert.False(state.IsBrowserCreated);
            Assert.False(state.IsBrowserCreationPending);
            Assert.False(state.IsBrowserInitialized);
            Assert.False(state.IsDisposed);
            Assert.False(state.TrySetBrowserInitialized());
        }

        [Fact]
        public void BrowserInitializationTransitionsInOrder()
        {
            var state = new ChromiumWebBrowserState();

            Assert.True(state.TrySetBrowserCreated());
            Assert.Equal(ChromiumWebBrowserState.ControlState.BrowserCreated, state.State);
            Assert.True(state.IsBrowserCreated);
            Assert.True(state.IsBrowserCreationPending);
            Assert.False(state.IsBrowserInitialized);
            Assert.False(state.TrySetBrowserCreated());

            Assert.True(state.TrySetBrowserInitialized());
            Assert.Equal(ChromiumWebBrowserState.ControlState.BrowserInitialized, state.State);
            Assert.True(state.IsBrowserCreated);
            Assert.False(state.IsBrowserCreationPending);
            Assert.True(state.IsBrowserInitialized);
            Assert.False(state.TrySetBrowserCreated());
            Assert.False(state.TrySetBrowserInitialized());
        }

        [Fact]
        public void DisposalIsTerminal()
        {
            var state = new ChromiumWebBrowserState();

            Assert.True(state.TrySetDisposed());
            Assert.Equal(ChromiumWebBrowserState.ControlState.Disposed, state.State);
            Assert.True(state.IsDisposed);
            Assert.False(state.TrySetDisposed());
            Assert.False(state.TrySetBrowserCreated());
            Assert.False(state.TrySetBrowserInitialized());
        }

        [Fact]
        public async Task OnlyOneBrowserCreationCanSucceed()
        {
            var state = new ChromiumWebBrowserState();
            var transitionCount = 0;
            var tasks = new Task[100];

            for (var i = 0; i < tasks.Length; i++)
            {
                tasks[i] = Task.Run(() =>
                {
                    if (state.TrySetBrowserCreated())
                    {
                        Interlocked.Increment(ref transitionCount);
                    }
                });
            }

            await Task.WhenAll(tasks);

            Assert.Equal(1, transitionCount);
            Assert.Equal(ChromiumWebBrowserState.ControlState.BrowserCreated, state.State);
        }

        [Fact]
        public async Task DisposalCannotBeReversedByInitialization()
        {
            var state = new ChromiumWebBrowserState();
            state.TrySetBrowserCreated();

            await Task.WhenAll(
                Task.Run(() => state.TrySetBrowserInitialized()),
                Task.Run(() => state.TrySetDisposed()));

            Assert.True(state.IsDisposed);
            Assert.False(state.IsBrowserCreated);
            Assert.False(state.IsBrowserInitialized);
            Assert.False(state.TrySetBrowserCreated());
            Assert.False(state.TrySetBrowserInitialized());
        }
    }
}
