# Instructions for coding agents

This is a MAUI NT app, from the NuGet package IceTeaGroup.MAUI-NT. Docs: https://maui-nt.org (MCP: https://maui-nt.org/mcp).

## XAML changes through the designer's tools, never by editing the .xaml files

- The project's `.xaml` files (pages, views, resource dictionaries) belong to the MAUI NT designer. Do not change them with your file editing
  tools, not even a one-line change: the designer checks each edit against the live element tree, writes the XAML
  itself, and overwrites a hand edit on its next save.
- Change XAML with the `maui-nt-designer` MCP server, which the MAUI NT designer extension (Visual Studio, VS Code,
  Rider) registers: `maui_get_context` (the open document and the selection), `maui_open_document` (open another
  file), `maui_apply` (add, move and delete elements, set properties and bindings, wire events, in one call) or
  `maui_write_source` (markup as text: styles, templates, resources), then `maui_check`, `maui_render` and `maui_save`.
- If those tools are missing or answer that no designer is running, ask the user to open the file in the MAUI NT
  designer. Do not fall back to editing the `.xaml` file.
- Event handler bodies and the rest of the code go in the code-behind (`.xaml.cs`): edit it normally.
- New XAML files come from the item templates (`dotnet new maui-nt-<item> -n Name`, run in the project folder); then
  change them in the designer.

## Running the app

The `maui-nt` MCP server (`maui-nt mcp`, registered in `.mcp.json`) launches the app, reads its element tree, clicks,
types and takes screenshots.
