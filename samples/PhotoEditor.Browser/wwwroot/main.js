// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
//
// Starts the .NET runtime and MAUI NT (docs/WASM.md): maui-nt.js installs its hooks before the WebAssembly module is
// instantiated (JavaScript Promise Integration), registers itself for [JSImport], creates the desktop and runs the
// application's Main. The MAUI-NT project SDK uses this file unless the project has its own wwwroot/main.js.
import { dotnet } from './_framework/dotnet.js';
import * as mauint from './maui-nt.js';

await mauint.start(dotnet, mauint);
