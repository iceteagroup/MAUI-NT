// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Text.Json;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.Web.WebKitGtk;

/// <summary>
/// The drags a page starts. WebKit would hand one to GTK, whose drag grabs the pointer: in an offscreen window that fails,
/// and the drag ends where it began. This script takes the drag over after the page's own <c>dragstart</c> handlers ran,
/// and posts its data; the window then moves it, and WebKit gets it back as a drag over the page
/// (<see cref="WebKitGtkDrop"/>). What such a drag does not carry, the script adds: the types only the page knows, and the
/// source's <c>drag</c> and <c>dragend</c>.
/// </summary>
internal static class WebKitGtkDragScript
{
    private const string EndName = "__mauintDragEnd";

    private const string Script = """
        (function () {
            if (window.__END__) return;
            var channel = window.webkit.messageHandlers.__HANDLER__;
            var active = null, swallow = false;

            function normalize(type) {
                type = String(type).toLowerCase();
                return type === 'text' ? 'text/plain' : type === 'url' ? 'text/uri-list' : type;
            }

            // What the browser drags when the page sets nothing: the selection, an image or a link.
            function defaults(element, data) {
                var link = element.closest && element.closest('a[href]');
                if (!element.draggable) {
                    if (typeof element.selectionStart === 'number') {
                        data['text/plain'] = element.value.substring(element.selectionStart, element.selectionEnd);
                        return element.getBoundingClientRect();
                    }
                    var selection = window.getSelection();
                    if (!selection || !selection.rangeCount) return null;
                    var range = selection.getRangeAt(0), holder = document.createElement('div');
                    holder.appendChild(range.cloneContents());
                    data['text/plain'] = selection.toString();
                    data['text/html'] = holder.innerHTML;
                    return range.getBoundingClientRect();
                }
                if (link) {
                    data['text/uri-list'] = link.href;
                    data['text/plain'] = link.href;
                    data['text/html'] = link.outerHTML;
                } else if (element.tagName === 'IMG' && element.src) {
                    data['text/uri-list'] = element.src;
                    data['text/html'] = element.outerHTML;
                }
                return null;
            }

            function start(e) {
                var element = e.target && e.target.nodeType === 1 ? e.target : e.target && e.target.parentElement;
                e.preventDefault();
                if (!element || element.type === 'password') return;
                var transfer = e.dataTransfer, data = {}, types = [], effect = transfer.effectAllowed;
                Array.prototype.forEach.call(transfer.types, function (type) {
                    if (type !== 'Files') data[type] = transfer.getData(type);
                });
                var rect = null;
                if (!Object.keys(data).length) {
                    rect = defaults(element, data);
                    if (!element.draggable) effect = 'copy';
                }
                types = Object.keys(data);
                rect = rect || element.getBoundingClientRect();
                active = { element: element, data: data, types: types, x: 0, y: 0 };
                swallow = true;
                channel.postMessage(JSON.stringify({
                    k: 'drag', text: data['text/plain'], html: data['text/html'], uris: data['text/uri-list'], effect: effect,
                    x: rect.left - e.clientX, y: rect.top - e.clientY, width: rect.width, height: rect.height
                }));
                element.dispatchEvent(new PointerEvent('pointercancel', { bubbles: true, composed: true, pointerId: 1, pointerType: 'mouse', isPrimary: true }));
            }

            function fire(type, element, transfer, x, y) {
                element.dispatchEvent(new DragEvent(type, {
                    bubbles: true, composed: true, cancelable: type === 'drag', view: window, clientX: x, clientY: y, dataTransfer: transfer
                }));
            }

            // Runs a handler in the bubbling phase of the window, after the page's handlers, or right after the one that stops the event.
            function last(type, handler) {
                window.addEventListener(type, function (e) {
                    if (!e.isTrusted) return;
                    var done = false;
                    function finish() {
                        if (done) return;
                        done = true;
                        window.removeEventListener(type, finish);
                        if (!e.defaultPrevented) handler(e);
                    }
                    ['stopPropagation', 'stopImmediatePropagation'].forEach(function (name) {
                        var stop = e[name];
                        Object.defineProperty(e, name, { configurable: true, value: function () { stop.call(e); queueMicrotask(finish); } });
                    });
                    window.addEventListener(type, finish);
                    setTimeout(function () { done = true; window.removeEventListener(type, finish); }, 0);
                }, true);
            }

            last('dragstart', function (e) {
                if (active) end('none');
                start(e);
            });

            // Whether the engine itself takes a drop there. Anywhere else it would load the file or the link in place of the page.
            function takesDrop(element) {
                if (!element || element.nodeType !== 1) element = element && element.parentElement;
                if (!element) return false;
                if (element.isContentEditable || element.ownerDocument.designMode === 'on') return true;
                if (element.disabled) return false;
                if (element.tagName === 'TEXTAREA') return !element.readOnly;
                if (element.tagName !== 'INPUT') return false;
                if (element.type === 'file' || element.type === 'color') return true;
                return !element.readOnly && !/^(button|checkbox|hidden|image|radio|range|reset|submit)$/.test(element.type);
            }
            ['dragover', 'drop'].forEach(function (type) {
                last(type, function (e) {
                    if (takesDrop(e.composedPath()[0] || e.target)) return;
                    e.preventDefault();
                    if (e.dataTransfer) e.dataTransfer.dropEffect = 'none';
                });
            });

            ['dragenter', 'dragover', 'dragleave', 'drop'].forEach(function (type) {
                window.addEventListener(type, function (e) {
                    if (!active || !e.isTrusted) return;
                    var current = active, transfer = e.dataTransfer;
                    if (type === 'dragover') {
                        current.x = e.clientX;
                        current.y = e.clientY;
                        fire('drag', current.element, new DataTransfer(), e.clientX, e.clientY);
                    }
                    if (!transfer) return;
                    Object.defineProperty(transfer, 'types', { configurable: true, value: Object.freeze(current.types.slice()) });
                    Object.defineProperty(transfer, 'getData', {
                        configurable: true,
                        value: function (format) {
                            var value = type === 'drop' && current.data[normalize(format)] || '';
                            return String(format).toLowerCase() === 'url' ? value.split(/\r?\n/).filter(function (line) { return line && line[0] !== '#'; })[0] || '' : value;
                        }
                    });
                }, true);
            });

            // The release that ends a drag is no click of the page.
            ['mouseup', 'pointerup', 'click'].forEach(function (type) {
                window.addEventListener(type, function (e) {
                    if (!swallow || !e.isTrusted) return;
                    e.stopImmediatePropagation();
                    e.preventDefault();
                    if (type === 'mouseup') setTimeout(function () { swallow = false; }, 0);
                }, true);
            });
            window.addEventListener('pointerdown', function (e) {
                if (!e.isTrusted) return;
                swallow = false;
                if (active) end('none');
            }, true);

            function end(effect) {
                var ended = active;
                active = null;
                if (ended) {
                    var transfer = new DataTransfer();
                    Object.defineProperty(transfer, 'dropEffect', { configurable: true, value: effect });
                    fire('dragend', ended.element, transfer, ended.x, ended.y);
                }
                for (var i = 0; i < window.length; i++) {
                    try { if (window[i].__END__) window[i].__END__(effect); } catch (error) { }
                }
            }
            Object.defineProperty(window, '__END__', { value: end });
        })();
        """;

    /// <summary>The script, run in every frame before the page's own.</summary>
    internal static string Source(string messageHandler) => Script.Replace("__HANDLER__", messageHandler, StringComparison.Ordinal).Replace("__END__", EndName, StringComparison.Ordinal);

    /// <summary>The script that tells the page its drag is over.</summary>
    internal static string End(PlatformDragEffects effect) => "if(window." + EndName + ")window." + EndName + "('" + effect switch
    {
        PlatformDragEffects.Copy => "copy",
        PlatformDragEffects.Move => "move",
        PlatformDragEffects.Link => "link",
        _ => "none",
    } + "');";

    /// <summary>Reads the drag a page posted, or null when it is not one. Any page can post it: files are never taken from it.</summary>
    internal static PlatformWebDragStart? Read(JsonElement message, double zoom)
    {
        string? text = Text(message, "text"), html = Text(message, "html");
        var uris = new List<string>();
        foreach (string line in (Text(message, "uris") ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (IsAddress(line))
            {
                uris.Add(line);
            }
        }

        double x = Number(message, "x"), y = Number(message, "y"), width = Number(message, "width"), height = Number(message, "height");
        if (!double.IsFinite(x + y + width + height))
        {
            return null;
        }

        return new PlatformWebDragStart(
            // (WebKit takes no drag without data; the page's handlers see the types it set.)
            new PlatformWebDragData { Text = text ?? (html is null && uris.Count == 0 ? "" : null), Html = html, Uris = uris },
            Effects(Text(message, "effect")),
            new PlatformWebRect(x * zoom, y * zoom, width * zoom, height * zoom));
    }

    /// <summary>An absolute address that is not a file: a page cannot drag the user's files into itself.</summary>
    internal static bool IsAddress(string line)
    {
        foreach (char c in line)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                return false;
            }
        }

        return Uri.TryCreate(line, UriKind.Absolute, out Uri? uri) && !uri.IsFile && !uri.Scheme.Equals("file", StringComparison.OrdinalIgnoreCase);
    }

    private static string? Text(JsonElement message, string name) =>
        message.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double Number(JsonElement message, string name) =>
        message.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) ? number : double.NaN;

    // DataTransfer.effectAllowed ("uninitialized" allows all).
    private static PlatformDragEffects Effects(string? effect) => effect switch
    {
        "none" => PlatformDragEffects.None,
        "copy" => PlatformDragEffects.Copy,
        "move" => PlatformDragEffects.Move,
        "link" => PlatformDragEffects.Link,
        "copyMove" => PlatformDragEffects.Copy | PlatformDragEffects.Move,
        "copyLink" => PlatformDragEffects.Copy | PlatformDragEffects.Link,
        "linkMove" => PlatformDragEffects.Link | PlatformDragEffects.Move,
        _ => PlatformDragEffects.Copy | PlatformDragEffects.Move | PlatformDragEffects.Link,
    };
}
