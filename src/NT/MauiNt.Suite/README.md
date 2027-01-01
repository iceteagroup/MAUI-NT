[![MAUI-NT: the MAUI you know, on New Technology. Run the live demo in your browser, no install.](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/banner/banner-dark.svg)](https://maui-nt.org)

[Live demo](https://maui-nt.org) · [Gallery](https://maui-nt.org/gallery) · [Docs](https://maui-nt.org/docs/) · [Designer](https://maui-nt.org/designer)

# MAUI-NT Suite

`IceTeaGroup.MAUI-NT.Suite` adds the larger controls of business applications to
[MAUI-NT](https://github.com/iceteagroup/MAUI-NT). They are drawn like all of its controls, so they look and work the
same on Windows, Linux, macOS, Android, iOS and in the browser, and follow the theme of the application.

| Control | |
|---|---|
| `TreeView` | Nodes written in XAML or made from items, loaded on demand, with check boxes, search, sorting, text editing and moving by drag and drop. Made for 100,000 nodes and more |
| `TreeDataGrid` | A tree with columns or a flat table: rows with children, text, check box and template columns, sorting, filtering, selection of rows or cells, editing, moving by drag and drop. Made for 100,000 rows and more |
| `LookupBox` | A field that takes one or several items of a list with columns or of a tree: search while writing, tokens, check boxes, items from a server, new items. Made for 100,000 items and more |

## Install

```shell
dotnet add package IceTeaGroup.MAUI-NT.Suite --prerelease
```

Use the version of your `IceTeaGroup.MAUI-NT` SDK. Nothing is registered at startup.

```xml
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             xmlns:suite="http://schemas.iceteagroup.com/maui-nt/suite">
  <suite:TreeView ItemsSource="{Binding Folders}"
                  TextBinding="{Binding Name}"
                  ChildrenBinding="{Binding Folders}"
                  SelectedItem="{Binding Selected}" />
</ContentPage>
```

The guide is [docs/SUITE.md](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/SUITE.md).
