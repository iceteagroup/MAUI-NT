// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
//
// The wait of the MAUI NT dispatcher loop in a web page, for builds that link dotnet.native.wasm (AOT, or any publish
// with the wasm-tools workload installed; docs/WASM.md, "JSPI with and without a native build").
//
// The loop calls mauint_wait (a P/Invoke) when it has nothing to do. mauint_wait calls the JavaScript import
// mauint_js_wait (mauint_browser.lib.js), which maui-nt.js wraps with WebAssembly.Suspending (JavaScript Promise
// Integration) when the module is instantiated: the import returns the armed wait's promise and the whole WebAssembly
// stack is suspended until an event, a wake-up or the timeout resolves it. Builds that use the runtime as it ships
// (the interpreter without the workload) have no such import; there maui-nt.js wraps the import behind Console.Clear().

extern void mauint_js_wait(void);

void mauint_wait(void)
{
    mauint_js_wait();
}
