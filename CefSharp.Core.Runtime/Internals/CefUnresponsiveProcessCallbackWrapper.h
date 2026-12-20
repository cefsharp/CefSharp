// Copyright © 2026 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

#pragma once

#include "Stdafx.h"

#include "include\cef_unresponsive_process_callback.h"
#include "CefWrapper.h"

namespace CefSharp
{
    namespace Internals
    {
        private ref class CefUnresponsiveProcessCallbackWrapper : public IUnresponsiveProcessCallback, public CefWrapper
        {
        private:
            MCefRefPtr<CefUnresponsiveProcessCallback> _callback;

        public:
            CefUnresponsiveProcessCallbackWrapper(CefRefPtr<CefUnresponsiveProcessCallback>& callback) :
                _callback(callback)
            {

            }

            !CefUnresponsiveProcessCallbackWrapper()
            {
                _callback = nullptr;
            }

            ~CefUnresponsiveProcessCallbackWrapper()
            {
                this->!CefUnresponsiveProcessCallbackWrapper();

                _disposed = true;
            }

            virtual void Wait()
            {
                ThrowIfDisposed();

                _callback->Wait();

                delete this;
            }

            virtual void Terminate()
            {
                ThrowIfDisposed();

                _callback->Terminate();

                delete this;
            }
        };
    }
}
