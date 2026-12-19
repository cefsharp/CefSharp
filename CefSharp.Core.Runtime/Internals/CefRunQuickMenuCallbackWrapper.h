// Copyright © 2026 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

#pragma once

#include "Stdafx.h"

#include "include\cef_context_menu_handler.h"
#include "CefWrapper.h"

namespace CefSharp
{
    namespace Internals
    {
        private ref class CefRunQuickMenuCallbackWrapper : public IRunQuickMenuCallback, public CefWrapper
        {
        private:
            MCefRefPtr<CefRunQuickMenuCallback> _callback;

        public:
            CefRunQuickMenuCallbackWrapper(CefRefPtr<CefRunQuickMenuCallback>& callback) :
                _callback(callback)
            {

            }

            !CefRunQuickMenuCallbackWrapper()
            {
                _callback = nullptr;
            }

            ~CefRunQuickMenuCallbackWrapper()
            {
                this->!CefRunQuickMenuCallbackWrapper();

                _disposed = true;
            }

            virtual void Cancel()
            {
                ThrowIfDisposed();

                _callback->Cancel();

                delete this;
            }

            virtual void Continue(CefMenuCommand commandId, CefEventFlags eventFlags)
            {
                ThrowIfDisposed();

                _callback->Continue((int)commandId, (cef_event_flags_t)eventFlags);

                delete this;
            }
        };
    }
}
