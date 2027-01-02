# Using Pinglo 2.27.1

## Get started

Download and open **Pinglo.exe** on Windows 10 or 11 with .NET Framework 4.8. The window opens directly to the dashboard. The number by the clock shows router latency. If it is hidden, look in the **↑** menu.

## Understand your connection

To reduce motion, open **••• → Settings → Motion**. Pinglo also follows the Windows animation setting.

- **Overview.** Choose Latency, Download, Upload or Wi-Fi signal to change the chart.
- **Latency chart.** Above the chart you can see jitter (the average difference between successive replies) and the share of unanswered router probes for the selected period.
- **Diagnostics (from Overview).** Pinglo compares recent replies from the router and Wi-Fi readings. A weak signal and a spike at the same time suggest trying another reading closer to the router. A missed ping reply can also come from a router that filters ping.
- **Check internet access.** Click to check DNS and HTTPS for example.org and www.microsoft.com over the system route, not necessarily through the selected adapter. A reply only establishes reachability of that test endpoint at the time. HTTPS response time is separate from router latency. Automatic readings stay local.
- **History.** Disruptions shows recent episodes from the current session. Events shows connection changes.

**My Network** lists Windows cache entries. Select a private IPv4 device on your subnet and pin it for periodic checks. Monitoring stops on network change or exit. If a record disappears, Pinglo waits for its MAC. With alerts enabled, a reply after three missed checks or absences triggers one notification if the device previously replied. Map and Radar use the same Windows cache. Positions are illustrative. Name devices under Details. Pinglo reads the Windows neighbor list on launch and about every two seconds while My Network is open. Older records are collapsed. New records without recent activity move there after a minute. Active records keep their new badge for up to ten minutes. Search includes older records.

Find devices runs a bounded current private IPv4 subnet search only after confirmation. It is not a continuous background scan. [Details](local-network-refresh.md). Vendor matching runs locally against the embedded IEEE MA-L, MA-M and MA-S registries. A match may identify the adapter maker. Device types are estimates. Locally assigned addresses are excluded. A randomized address may change.

**Traffic → Open PCAP** shows up to 24 busiest IPs in your current private subnet from a router LAN capture. Classic PCAP only, up to 64 MiB and 200,000 packets, IPv4 only. Both ends of local transfers are counted. Address assignments may have changed. A WAN capture may hide clients behind NAT.

**Diagnostics → Details → Copy JSON** copies numeric metrics to the clipboard. No automatic upload.
A timeout alone does not establish that the device is offline.

Expand **Device details** for IP, MAC and the latest measured latency. Open **Details** in Diagnostics to see and copy the full readings.

The current router status is shared by the dashboard, widget and notifications. It takes three matching readings to change the router assessment. The last disruption opens with available 30-second context before and after the event, plus observed network changes (not proven causes). On-demand website checks show their own result and time. DNS, HTTPS and recent jitter readings are under **Details**.

The Diagnostics advice uses local rules. Helper offers an optional request to an installed local Ollama after confirmation. [Details](assistant.md).

## Reports

Select **Overview → ••• above the chart → History → Reports** for hourly summaries across all connections. Hover over an hour for details. The report flags weak Wi-Fi (below 45%) coinciding with router latency of at least 100 ms or a missed reply. Try comparing closer to the router. Earlier totals carry over. New measurements start after the update.

**↓ PDF** saves a one-page image-based report to **Documents → Pinglo** without IP, MAC or network names. Your Documents folder may sync with your cloud provider. CSV covers the current session only. Clearing history removes all 30 days of local summaries and leaves exported PDFs intact.

Overview samples about once per second, My Network about every two seconds, and other views and background about every four seconds. Invalid measurements are excluded from missed-reply statistics. Hover to compare readings at the same time. Minimize to the tray or close to quit.

The period menu above the chart contains the time range, combined traffic view and connection details. Click the result below the chart to open recent disruptions.

## Make it yours

Hover over the number by the clock to open the widget. Click the chart to switch between latency and traffic. Use **Pin** to keep it open and **•••** for widget settings and notification thresholds.

Open **••• → Settings → Language** to follow Windows, switch to Russian or switch to English. Other system languages use English. Use the Liquid Glass or Graphite options in Settings to change the material. Settings has light and dark palettes, reduced motion and the update check under **About Pinglo**.

## Advanced tools

Tools include the device list, traffic views and local connection utilities. Some advanced dialogs still use Russian. Packet capture uses a separate Windows permission request. Changing firewall rules requires administrator rights.

[Download](https://github.com/Elae7/Pulse/releases/latest/download/Pinglo.exe) · [English demo](https://elae7.github.io/Pulse/en.html) · [Русская инструкция](guide.md)
