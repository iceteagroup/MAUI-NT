// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

namespace Microsoft.Maui.Controls
{
    /// <summary>
    /// MAUI NT: <c>Application.EnableMcp</c>, as WinForms NT and WPF NT have it (docs/MCP.md). The members extend
    /// <see cref="Application"/>: an application calls <c>Application.EnableMcp(...)</c>.
    /// </summary>
    public static class ApplicationMcpExtensions
    {
        extension(Application)
        {
            /// <summary>
            /// Lets an AI agent (or the <c>maui-nt mcp</c> command line) see and drive this application through the Model
            /// Context Protocol: its windows, elements and properties, screenshots, pointer and keyboard input, actions,
            /// exceptions (docs/MCP.md). The application registers itself, under <paramref name="name"/> (default: the
            /// name of the entry assembly), in a per-user directory and serves the requests on a pipe that only the
            /// current user can open. Off unless this is called or the environment variable MAUINT_MCP is set (<c>1</c>,
            /// or a name); MAUINT_MCP_READONLY=1 allows reading only. Call it in <c>MauiProgram.CreateMauiApp</c> or the
            /// application's constructor.
            /// </summary>
            public static void EnableMcp(string? name = null) => MauiNt.Mcp.McpStartup.Enable(new McpOptions { Name = name });

            /// <summary>
            /// Enables MCP (as <c>EnableMcp(string)</c>) with <paramref name="options"/>: the name, what an agent may do,
            /// and the hooks that see every call (<see cref="McpOptions.BeforeCall"/>, <see cref="McpOptions.AfterCall"/>;
            /// docs/MCP.md, "Hooks"). They also hold when the application is started with MAUINT_MCP.
            /// </summary>
            public static void EnableMcp(McpOptions options) => MauiNt.Mcp.McpStartup.Enable(options ?? throw new ArgumentNullException(nameof(options)));
        }
    }
}
