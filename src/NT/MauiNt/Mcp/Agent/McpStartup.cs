// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace MauiNt.Mcp
{
    /// <summary>
    /// What MAUI NT does when the application started (its Application object exists, on the UI thread; docs/MCP.md):
    /// <c>MAUINT_MCP</c> starts the agent, as <c>Application.EnableMcp</c> does, and the
    /// application's own command line options <c>--script</c>, <c>--do</c>, <c>--shot</c>, <c>--out</c>,
    /// <c>--stay</c> and <c>--timeout</c> run a script.
    /// </summary>
    internal static class McpStartup
    {
        private const string ScriptsSwitch = "MauiNt.Scripts.IsSupported";

        private static int s_started;

        /// <summary>Whether the script engine is part of the application (false: the options are ignored).</summary>
        [FeatureSwitchDefinition(ScriptsSwitch)]
        internal static bool ScriptsSupported => !AppContext.TryGetSwitch(ScriptsSwitch, out bool supported) || supported;

        private static McpOptions? s_requested;

        /// <summary><c>Application.EnableMcp</c>: the agent starts with the application, or now if it runs already.</summary>
        internal static void Enable(McpOptions options)
        {
            s_requested = options;
            if (Volatile.Read(ref s_started) != 0)
            {
                McpAgent.Enable(options);
            }
        }

        /// <summary>The application started: scripts of the command line, and the agent when asked for.</summary>
        internal static void OnStarted()
        {
            if (Interlocked.Exchange(ref s_started, 1) != 0)
            {
                return;
            }

            var options = s_requested;
            try
            {
                if (ScriptsSupported && ScriptOptions.FromCommandLine() is { } script)
                {
                    script.Start();
                }

                if (options is not null)
                {
                    McpAgent.Enable(options);
                }

                McpAgent.OnFrameworkStarted();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not ExitException)
            {
                Console.Error.WriteLine(McpScript.Prefix + "MCP and scripts did not start: " + ex.Message);
            }
        }

        /// <summary>The arguments without the script options.</summary>
        internal static string[] WithoutScriptOptions(string[] args)
            => ScriptsSupported && ScriptOptions.Parse(args, out List<int> used) is not null ? [.. args.Where((_, i) => !used.Contains(i))] : args;

        private sealed class ExitException : Exception;

        /// <summary>The script options of a command line (docs/MCP.md, Scripts).</summary>
        internal sealed class ScriptOptions
        {
            public List<string> Steps { get; } = [];

            public string? OutDirectory { get; set; }

            public bool Stay { get; set; }

            public int TimeoutSeconds { get; set; } = 120;

            /// <summary>The options of the application's own command line, or null when it has no --script, --do or --shot.</summary>
            internal static ScriptOptions? FromCommandLine()
            {
                string[] all = Environment.GetCommandLineArgs();
                return Parse(all.Length > 1 ? all[1..] : [], out _);
            }

            /// <summary>
            /// Reads --script &lt;file&gt;, --do "&lt;command&gt;" (repeatable), --shot &lt;png&gt;, --out &lt;dir&gt;,
            /// --stay, --timeout &lt;s&gt; (also --name=value); <paramref name="used"/> are the indexes they took. Null
            /// when none of --script, --do and --shot is given: then the others are the application's own.
            /// </summary>
            internal static ScriptOptions? Parse(string[] args, out List<int> used)
            {
                used = [];
                var options = new ScriptOptions();
                string? script = null, shot = null;
                var commands = new List<string>();
                bool unattended = false;
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i];
                    string name = arg, inline = "";
                    int equals = arg.IndexOf('=');
                    if (arg.StartsWith("--", StringComparison.Ordinal) && equals > 2)
                    {
                        name = arg[..equals];
                        inline = arg[(equals + 1)..];
                    }

                    if (name is not ("--script" or "--do" or "--shot" or "--out" or "--stay" or "--timeout"))
                    {
                        continue;
                    }

                    int start = i;
                    string Value()
                    {
                        if (equals > 2)
                        {
                            return inline;
                        }

                        if (i + 1 >= args.Length)
                        {
                            Fail($"{name} needs a value");
                        }

                        return args[++i];
                    }

                    switch (name)
                    {
                        case "--script":
                            script = Value();
                            unattended = true;
                            break;
                        case "--do":
                            commands.Add(Value());
                            unattended = true;
                            break;
                        case "--shot":
                            shot = Value();
                            unattended = true;
                            break;
                        case "--out":
                            options.OutDirectory = Value();
                            break;
                        case "--stay":
                            options.Stay = true;
                            break;
                        case "--timeout":
                        {
                            string text = Value();
                            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) || seconds <= 0)
                            {
                                Fail($"--timeout {text}: a number of seconds is needed");
                            }

                            options.TimeoutSeconds = seconds;
                            break;
                        }
                    }

                    for (int j = start; j <= i; j++)
                    {
                        used.Add(j);
                    }
                }

                if (!unattended)
                {
                    used.Clear();
                    return null;
                }

                if (script is not null)
                {
                    if (!File.Exists(script))
                    {
                        Fail($"--script {script}: the file does not exist");
                    }

                    options.Steps.AddRange(McpScript.Steps(File.ReadAllLines(script)));
                }

                options.Steps.AddRange(commands.Select(c => c.Trim()).Where(c => c.Length > 0));
                if (shot is not null)
                {
                    options.Steps.Add("wait 400");
                    options.Steps.Add("shot " + shot);
                }

                return options;
            }

            /// <summary>A command line error: reported, and the application ends with exit code 2.</summary>
            [DoesNotReturn]
            private static void Fail(string message)
            {
                Console.Error.WriteLine(McpScript.Prefix + message);
                Console.Error.Flush();
                Environment.Exit(2);
                throw new ExitException();
            }

            internal void Start()
            {
                if (OutDirectory is not null)
                {
                    McpScript.OutDirectory = Path.GetFullPath(OutDirectory);
                    Directory.CreateDirectory(McpScript.OutDirectory);
                }

                McpScript.StartUnattended(Steps, TimeoutSeconds, Stay);
            }
        }
    }
}
