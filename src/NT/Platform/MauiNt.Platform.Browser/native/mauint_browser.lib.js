// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
//
// Emscripten library (linked with --js-library): the import that suspends the WebAssembly stack (mauint_browser.c).
// The marker lets maui-nt.js find the function among the imports, whatever their names are after the link, and wrap it
// with WebAssembly.Suspending before the module is instantiated.
mergeInto(LibraryManager.library, {
  mauint_js_wait: function () {
    return globalThis.__mauintWait ? globalThis.__mauintWait() : undefined;
  },
  mauint_js_wait__postset: '_mauint_js_wait.__mauintSuspending = true;',
});
