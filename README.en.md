# Pinglo

**Pulse** was the project’s working name. The app is now **Pinglo**; the repository retains its original URL so existing download and website links keep working.

Network monitoring and diagnostics for Windows. See how your router responds and what to check when your connection drops.

[Download Pinglo.exe](https://github.com/Elae7/Pulse/releases/latest/download/Pinglo.exe) · [Website](https://elae7.github.io/Pulse/en.html) · [Русский](README.md)

![Pinglo dashboard in Liquid Glass](docs/ping-en.png)

- **Overview** puts the current connection status above the chart. The widget and notifications use the same status, and past disruptions open with available 30-second context before and after the event, plus network changes. History includes free 7 or 30 day PDF reports.
- [**Smart Diagnostics**](docs/health-en.png) opens from Overview and separates router status from on-demand checks of two test websites, with plain-language observations and advice. Reports and technical readings are under Details.
- [**My Network**](docs/network-en.png) lists Windows neighbor records and offers an explicitly confirmed private-subnet discovery. Select one to check it, view its addresses or monitor it for this session.

**2.27.2** · [Radar](docs/radar-en.png) · [Map](docs/netmap-en.png)

My Network matches MAC prefixes locally and suggests likely device types. New records appear first and older ones stay collapsed. Pinglo can notify you when a monitored device responds again. Import a router LAN PCAP to compare traffic by IP. Diagnostics separates router ping from website request time.

Live app speeds on demand, recent devices first and quieter alerts for familiar Wi-Fi. Windows requests permission for live speeds. Collection stops when the traffic view closes. Local traffic is included.

Open **•••** for the widget, tools and compact settings. The [helper](docs/assistant.md) uses local rules; installed local Ollama is optional. [Device discovery details](docs/local-network-refresh.md).

## Get started

Open **Pinglo.exe** on Windows 10 or 11 with .NET Framework 4.8. No installation is needed. When updating, quit the previous version from the tray first. The build is currently unsigned. [Why Windows may show a warning](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation)

[English guide](docs/guide.en.md) · [Changelog](CHANGELOG.md) · [Report a bug](https://github.com/Elae7/Pulse/issues)

**License.** A license file has yet to be published.

Created by **Elae7**.
