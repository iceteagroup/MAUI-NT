# Your first app on iPhone

[![Watch the video](images/ios-video.jpg)](videos/ios.mp4)

[Watch the video](videos/ios.mp4) · [All targets](README.md)

## What you need

- A Mac with [Xcode](https://developer.apple.com/xcode/)
- The [.NET SDK](https://dotnet.microsoft.com/download), version 10 or later
- The iOS tools of .NET: `dotnet workload install ios`

## Build and run

```bash
dotnet new install IceTeaGroup.MAUI-NT.Templates
dotnet new maui-nt -n FirstApp --ios
cd FirstApp
```

Now add [the two pages](README.md#the-code-of-the-two-pages).

Run the app in the iPhone simulator:

```bash
dotnet build -t:Run -f net10.0-ios
```

![The app running](images/ios-order.png)

## Give it to others

A real iPhone, TestFlight and the App Store need an [Apple developer account](https://developer.apple.com/programs/).
Microsoft explains the signing and the publishing step by step:
[Publish an iOS app](https://learn.microsoft.com/dotnet/maui/ios/deployment/).

No account? The [browser version](browser.md) also works on an iPhone.
